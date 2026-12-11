package app.handdeck.dash

import app.handdeck.core.protocol.NetworkStats
import app.handdeck.core.protocol.StatsSnapshot
import kotlinx.serialization.Serializable
import java.time.DayOfWeek
import java.time.Duration
import java.time.LocalDateTime
import java.time.LocalTime

/** Karta sieciowa z największym ruchem (wspólna dla widgetów sieci i wykresów). */
fun mainAdapter(list: List<NetworkStats>?): NetworkStats? =
    list?.maxByOrNull { (it.totalReceivedBytes ?: 0) + (it.totalSentBytes ?: 0) }

/**
 * Historia statystyk trzymana wyłącznie w pamięci telefonu (ok. 5 minut): bez zapisu na dysku.
 * Brak odczytu = NaN (wykres pokazuje przerwę, a nie zmyśloną wartość).
 */
class StatsHistory(private val windowSeconds: Int = 300) {
    private val series = HashMap<String, ArrayDeque<Float>>()
    private val lock = Any()

    @Volatile var intervalMs: Int = 1000

    private fun maxPoints() = (windowSeconds * 1000 / intervalMs.coerceAtLeast(250)).coerceIn(30, 1200)

    fun add(s: StatsSnapshot) {
        val gpu = s.gpus?.firstOrNull()
        val net = mainAdapter(s.network)
        val values = mapOf(
            "cpu" to s.cpu.usagePercent,
            "gpu" to gpu?.usagePercent,
            "ram" to s.ram.usagePercent,
            "net_down" to net?.downBytesPerSec,
            "net_up" to net?.upBytesPerSec,
            "cpu_temp" to s.cpu.temperatureC,
            "gpu_temp" to gpu?.temperatureC,
        )
        synchronized(lock) {
            val max = maxPoints()
            for ((k, v) in values) {
                val q = series.getOrPut(k) { ArrayDeque() }
                q.addLast(v?.toFloat() ?: Float.NaN)
                while (q.size > max) q.removeFirst()
            }
        }
    }

    fun series(metric: String): List<Float> = synchronized(lock) { series[metric]?.toList() ?: emptyList() }

    fun clear() = synchronized(lock) { series.clear() }
}

/** Logika trybu biurkowego i nocnego (czysta – testowalna). */
object DeskLogic {
    fun parseTime(s: String): LocalTime = runCatching { LocalTime.parse(s) }.getOrDefault(LocalTime.of(22, 0))

    /** Okno nocne może przechodzić przez północ (np. 22:00–07:00). Równe godziny = brak okna. */
    fun isNight(now: LocalTime, start: LocalTime, end: LocalTime): Boolean = when {
        start == end -> false
        start < end -> now >= start && now < end
        else -> now >= start || now < end
    }

    /** Jasność ekranu (0–1): w nocy najniższa, po okresie bezczynności przyciemniona, w dzień ustawiona. */
    fun brightness(desk: DeskSettings, now: LocalTime, dimmed: Boolean): Float {
        val night = desk.nightEnabled && isNight(now, parseTime(desk.nightStart), parseTime(desk.nightEnd))
        return when {
            night -> if (dimmed) minOf(desk.nightBrightness, desk.dimLevel) else desk.nightBrightness
            dimmed && desk.autoDim -> desk.dimLevel
            else -> desk.dayBrightness
        }
    }

    /** Deterministyczne przesunięcie (px/dp) statycznych elementów co krok – ochrona OLED przed wypaleniem. */
    fun burnInOffset(step: Long, max: Int): Pair<Int, Int> {
        val r = java.util.Random(step * 7919L + 17)
        return (r.nextInt(2 * max + 1) - max) to (r.nextInt(2 * max + 1) - max)
    }
}

// ------------------------------------------------------------------ budzik, stoper, minutnik

@Serializable
data class AlarmItem(
    val id: String = newId(),
    val hour: Int,
    val minute: Int,
    val enabled: Boolean = true,
    val label: String = "",
    /** maska dni tygodnia: bit 0 = poniedziałek … bit 6 = niedziela; 0 = jednorazowy */
    val days: Int = 0,
)

object AlarmMath {
    private fun bit(d: DayOfWeek) = 1 shl (d.value - 1)

    fun matches(a: AlarmItem, now: LocalDateTime): Boolean =
        a.enabled && now.hour == a.hour && now.minute == a.minute && (a.days == 0 || (a.days and bit(now.dayOfWeek)) != 0)

    /** Najbliższe wystąpienie budzika po [from] (null dla wyłączonego). */
    fun next(a: AlarmItem, from: LocalDateTime): LocalDateTime? {
        if (!a.enabled) return null
        for (offset in 0..7) {
            val candidate = from.toLocalDate().plusDays(offset.toLong()).atTime(a.hour, a.minute)
            if (candidate.isAfter(from) && (a.days == 0 || (a.days and bit(candidate.dayOfWeek)) != 0)) return candidate
        }
        return null
    }

    fun untilText(a: AlarmItem, now: LocalDateTime): Pair<Long, Long>? {
        val n = next(a, now) ?: return null
        val d = Duration.between(now, n)
        return d.toHours() to (d.toMinutes() % 60)
    }
}

/** Stoper na wstrzykiwanym zegarze (ms monotoniczne). */
class Stopwatch(private val clock: () -> Long) {
    private var startedAt = 0L
    private var accumulated = 0L
    var running = false
        private set
    val laps = mutableListOf<Long>()

    fun elapsedMs(): Long = accumulated + if (running) clock() - startedAt else 0

    fun start() { if (!running) { running = true; startedAt = clock() } }

    fun stop() { if (running) { accumulated += clock() - startedAt; running = false } }

    fun lap() { if (running || accumulated > 0) laps += elapsedMs() }

    fun reset() { running = false; accumulated = 0; laps.clear() }
}

/** Minutnik odliczający w dół; [consumeFinished] zwraca true dokładnie raz po osiągnięciu zera. */
class CountdownTimer(private val clock: () -> Long) {
    var durationMs = 0L
        private set
    private var endAt = 0L
    private var pausedRemaining = 0L
    var running = false
        private set
    private var finishedPending = false

    fun set(ms: Long) { durationMs = ms.coerceIn(0, 99L * 3_600_000); reset() }

    fun remainingMs(): Long = if (running) (endAt - clock()).coerceAtLeast(0) else pausedRemaining

    fun start() {
        if (running || durationMs <= 0) return
        val remaining = if (pausedRemaining > 0) pausedRemaining else durationMs
        endAt = clock() + remaining
        running = true
    }

    fun pause() { if (running) { pausedRemaining = remainingMs(); running = false } }

    fun reset() { running = false; pausedRemaining = durationMs; finishedPending = false }

    /** Wywoływane cyklicznie – przy zerze zatrzymuje minutnik i raz zgłasza zakończenie. */
    fun tick(): Boolean {
        if (running && clock() >= endAt) {
            running = false
            pausedRemaining = 0
            finishedPending = true
        }
        return consumeFinished()
    }

    fun consumeFinished(): Boolean = finishedPending.also { finishedPending = false }
}

/** Sygnalizator (dźwięk i wibracja) – implementacja Androida w warstwie UI; w testach atrapa. */
interface Ringer {
    fun start()
    fun stop()
}

data class RingEvent(val kind: String, val label: String)

/**
 * Silnik budzików/minutnika/stopera. Działa tylko, gdy aplikacja jest otwarta (decyzja D23) – dlatego tryb biurkowy
 * utrzymuje włączony ekran. [tick] jest wywoływane co sekundę; budzik dzwoni raz na daną minutę.
 */
class TimeEngine(
    private val clock: () -> Long,
    private val now: () -> LocalDateTime,
    private val ringer: Ringer,
    private val persist: (List<AlarmItem>) -> Unit = {},
) {
    private val lock = Any()
    private var lastFiredKey: String? = null
    private var snoozeAt: LocalDateTime? = null

    var alarms: List<AlarmItem> = emptyList()
        private set
    val stopwatch = Stopwatch(clock)
    val timer = CountdownTimer(clock)

    @Volatile var ringing: RingEvent? = null
        private set

    fun load(items: List<AlarmItem>) = synchronized(lock) { alarms = items }

    fun upsert(item: AlarmItem) = synchronized(lock) {
        alarms = if (alarms.any { it.id == item.id }) alarms.map { if (it.id == item.id) item else it } else alarms + item
        persist(alarms)
    }

    fun remove(id: String) = synchronized(lock) { alarms = alarms.filter { it.id != id }; persist(alarms) }

    fun tick() {
        val t = now()
        synchronized(lock) {
            if (ringing != null) return
            snoozeAt?.let { if (!t.isBefore(it)) { snoozeAt = null; ring(RingEvent("alarm", "")) ; return } }
            val key = "${t.toLocalDate()}T${t.hour}:${t.minute}"
            val hit = alarms.firstOrNull { AlarmMath.matches(it, t) }
            if (hit != null && key != lastFiredKey) {
                lastFiredKey = key
                if (hit.days == 0) { alarms = alarms.map { if (it.id == hit.id) it.copy(enabled = false) else it }; persist(alarms) } // jednorazowy
                ring(RingEvent("alarm", hit.label))
                return
            }
        }
        if (timer.tick()) synchronized(lock) { ring(RingEvent("timer", "")) }
    }

    private fun ring(e: RingEvent) {
        ringing = e
        ringer.start()
    }

    fun stopRinging() = synchronized(lock) {
        ringing = null
        ringer.stop()
    }

    /** Drzemka: ponowny dzwonek po [minutes] minutach (tylko dla budzika). */
    fun snooze(minutes: Int = 5) = synchronized(lock) {
        ringing = null
        ringer.stop()
        snoozeAt = now().plusMinutes(minutes.toLong())
    }
}
