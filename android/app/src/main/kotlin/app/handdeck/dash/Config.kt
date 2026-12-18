package app.handdeck.dash

import kotlinx.serialization.Serializable
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.util.UUID

fun newId(): String = UUID.randomUUID().toString().replace("-", "").take(16)

/** Widget na siatce: położenie i rozmiar w komórkach, opcje tekstowe zależne od typu. */
@Serializable
data class WidgetInstance(
    val id: String = newId(),
    val type: String,
    val col: Int = 0,
    val row: Int = 0,
    val w: Int = 1,
    val h: Int = 1,
    val options: Map<String, String> = emptyMap(),
)

@Serializable
data class DashPage(val id: String = newId(), val name: String = "", val widgets: List<WidgetInstance> = emptyList())

@Serializable
data class DashLayout(val pages: List<DashPage> = listOf(DashPage()))

/** Profil pulpitu (np. Gaming, Music); osobne układy dla orientacji pionowej i poziomej. */
@Serializable
data class DashProfile(
    val id: String = newId(),
    val name: String,
    val portrait: DashLayout = DashLayout(),
    val landscape: DashLayout = DashLayout(),
)

@Serializable
data class ThemeSettings(
    /** dark | light | amoled */
    val mode: String = "dark",
    val accent: String = "#19D3C5",
    /** solid | gradient | image */
    val background: String = "gradient",
    val gradientStart: String = "#0B1020",
    val gradientEnd: String = "#151C2E",
    /** nazwa pliku tła w pamięci aplikacji (kopia wybranego zdjęcia) */
    val backgroundImage: String? = null,
    val widgetOpacity: Float = 0.88f,
    val glass: Boolean = false,
    /** default | sans | serif | mono | cursive */
    val font: String = "sans",
    /** rounded | pill | square */
    val shape: String = "rounded",
    val uiScale: Float = 1f,
    val albumColors: Boolean = true,
    /** Miękkie tło pulpitu z kolorów/okładki albumu (gdy gra muzyka). */
    val albumAmbient: Boolean = true,
    /** compact | comfortable | large */
    val density: String = "comfortable",
    /** card | soft | flat – domyślnie soft (mniej „pudełek”) */
    val panelStyle: String = "soft",
    /** never | scroll | always – domyślnie always (zminimalizowany pasek) */
    val hideTopBar: String = "always",
    /** widget | indicator */
    val connectionStyle: String = "indicator",
    /** normal (4/8) | fine (8/16) */
    val grid: String = "normal",
    /** Skala całej planszy pulpitu: 0.6 | 0.75 | 0.9 | 1.0 | 1.25 (niezależna od uiScale). */
    val boardScale: Float = 1f,
    /** Mini-pasek na dole: CPU / GPU / RAM / status połączenia. */
    val systemStrip: Boolean = false,
    /** Ukrywa pasek nawigacji Androida (Wstecz / Home / Ostatnie) na pulpicie; pojawia się po gestie z krawędzi. */
    val hideSystemBars: Boolean = true,
) {
    companion object {
        val boardScales = listOf(0.6f, 0.75f, 0.9f, 1f, 1.25f)
    }
}

@Serializable
data class DeskSettings(
    val keepScreenOn: Boolean = true,
    val autoOnCharging: Boolean = false,
    val landscape: Boolean = false,
    val hideBars: Boolean = true,
    /** profil wyświetlany w trybie biurkowym; null = sam duży zegar */
    val profileId: String? = null,
    val autoDim: Boolean = true,
    val dimAfterSeconds: Int = 30,
    val dimLevel: Float = 0.25f,
    val dayBrightness: Float = 0.8f,
    val nightEnabled: Boolean = false,
    val nightStart: String = "22:00",
    val nightEnd: String = "07:00",
    val nightBrightness: Float = 0.05f,
    /** przesuwanie statycznych elementów i przyciemnienie – ochrona OLED przed wypaleniem */
    val burnInProtection: Boolean = true,
)

@Serializable
data class WeatherLocation(val name: String, val lat: Double, val lon: Double)

@Serializable
data class AppConfig(
    val version: Int = CURRENT_VERSION,
    val activeProfileId: String = "",
    val profiles: List<DashProfile> = emptyList(),
    /** blokada edycji pulpitu */
    val locked: Boolean = false,
    val theme: ThemeSettings = ThemeSettings(),
    val desk: DeskSettings = DeskSettings(),
    val weather: WeatherLocation? = null,
    /** żądany interwał statystyk (ms): 250–10000 */
    val statsIntervalMs: Int = 1000,
) {
    companion object {
        const val CURRENT_VERSION = 1
    }

    val activeProfile: DashProfile get() = profiles.firstOrNull { it.id == activeProfileId } ?: profiles.first()
}

/** Typy widgetów, ich rozmiary (w komórkach) i ograniczenia. */
object WidgetTypes {
    data class Spec(val type: String, val w: Int, val h: Int, val minW: Int, val minH: Int, val maxW: Int = 8, val maxH: Int = 8, val options: Map<String, String> = emptyMap())

    val all: List<Spec> = listOf(
        Spec("connection", 4, 2, 2, 2),
        Spec("macros", 4, 3, 2, 2),
        Spec("media", 4, 4, 3, 3, maxH = 10),
        Spec("volume", 4, 2, 2, 2),
        Spec("mixer", 4, 4, 2, 2),
        Spec("audio_devices", 4, 4, 2, 3),
        Spec("cpu", 4, 3, 2, 2),
        Spec("gpu", 4, 3, 2, 2),
        Spec("ram", 4, 2, 2, 2),
        Spec("disks", 4, 4, 2, 2),
        Spec("network", 4, 3, 2, 2),
        Spec("battery", 4, 2, 2, 2),
        Spec("chart", 4, 3, 2, 2, options = mapOf("metric" to "cpu")),
        Spec("clock_digital", 4, 2, 2, 1, options = mapOf("seconds" to "false", "h24" to "true")),
        Spec("clock_analog", 3, 3, 2, 2),
        Spec("date", 4, 1, 2, 1),
        Spec("calendar", 4, 4, 3, 3, options = mapOf("events" to "false")),
        Spec("alarm", 4, 3, 3, 2),
        Spec("stopwatch", 4, 3, 3, 2),
        Spec("timer", 4, 3, 3, 2),
        Spec("weather", 4, 2, 2, 2),
        Spec("focus", 4, 2, 2, 2, options = mapOf("show_process" to "true", "show_mute" to "true")),
    )

    private val byType = all.associateBy { it.type }

    fun spec(type: String): Spec? = byType[type]

    fun isKnown(type: String) = byType.containsKey(type)

    val chartMetrics = listOf("cpu", "gpu", "ram", "net_down", "net_up", "cpu_temp", "gpu_temp")
}

/** Siatka: komórki są kwadratowe; kolumny zależne od orientacji. */
object GridEngine {
    const val PORTRAIT_COLUMNS = 4
    const val LANDSCAPE_COLUMNS = 8
    const val PORTRAIT_FINE = 8
    const val LANDSCAPE_FINE = 16
    const val MAX_ROWS = 60

    fun columns(landscape: Boolean, fine: Boolean = false) = when {
        fine && landscape -> LANDSCAPE_FINE
        fine -> PORTRAIT_FINE
        landscape -> LANDSCAPE_COLUMNS
        else -> PORTRAIT_COLUMNS
    }

    fun cellScale(fine: Boolean) = if (fine) 2 else 1

    fun overlaps(a: WidgetInstance, b: WidgetInstance) =
        a.col < b.col + b.w && b.col < a.col + a.w && a.row < b.row + b.h && b.row < a.row + a.h

    /** Przycina widget do granic siatki i do ograniczeń rozmiaru jego typu. [fine] skaluje min/max ×2. */
    fun clamp(wi: WidgetInstance, cols: Int, fine: Boolean = false): WidgetInstance {
        val scale = cellScale(fine)
        val spec = WidgetTypes.spec(wi.type)
        val minW = minOf((spec?.minW ?: 1) * scale, cols)
        val maxW = minOf((spec?.maxW ?: (cols / scale)) * scale, cols)
        val w = wi.w.coerceIn(minW, maxOf(minW, maxW))
        val h = wi.h.coerceIn((spec?.minH ?: 1) * scale, (spec?.maxH ?: 8) * scale)
        return wi.copy(w = w, h = h, col = wi.col.coerceIn(0, cols - w), row = wi.row.coerceIn(0, MAX_ROWS))
    }

    /** Ustawia [fixed] w jego miejscu, a kolidujące widgety przesuwa w dół (kolejność: od góry, od lewej). */
    private fun resolve(fixed: WidgetInstance?, others: List<WidgetInstance>): List<WidgetInstance> {
        val placed = mutableListOf<WidgetInstance>()
        if (fixed != null) placed += fixed
        for (w in others.sortedWith(compareBy({ it.row }, { it.col }))) {
            var cur = w
            while (true) {
                val blocker = placed.firstOrNull { overlaps(it, cur) } ?: break
                cur = cur.copy(row = blocker.row + blocker.h)
            }
            placed += cur
        }
        return placed
    }

    private fun keepOrder(original: List<WidgetInstance>, resolved: List<WidgetInstance>): List<WidgetInstance> {
        val map = resolved.associateBy { it.id }
        return original.mapNotNull { map[it.id] }
    }

    fun move(widgets: List<WidgetInstance>, id: String, col: Int, row: Int, cols: Int, fine: Boolean = false): List<WidgetInstance> {
        val target = widgets.firstOrNull { it.id == id } ?: return widgets
        val moved = clamp(target.copy(col = col, row = row), cols, fine)
        return keepOrder(widgets, resolve(moved, widgets.filter { it.id != id }))
    }

    fun resize(widgets: List<WidgetInstance>, id: String, w: Int, h: Int, cols: Int, fine: Boolean = false): List<WidgetInstance> {
        val target = widgets.firstOrNull { it.id == id } ?: return widgets
        val resized = clamp(target.copy(w = w, h = h), cols, fine)
        return keepOrder(widgets, resolve(resized, widgets.filter { it.id != id }))
    }

    /** Dodaje widget w pierwszym wolnym miejscu (skanowanie od góry); zwraca null, gdy typ jest nieznany. */
    fun add(widgets: List<WidgetInstance>, type: String, cols: Int, options: Map<String, String>? = null, fine: Boolean = false): List<WidgetInstance>? {
        val scale = cellScale(fine)
        val spec = WidgetTypes.spec(type) ?: return null
        val base = clamp(WidgetInstance(type = type, w = spec.w * scale, h = spec.h * scale, options = options ?: spec.options), cols, fine)
        var row = 0
        while (row <= MAX_ROWS) {
            for (col in 0..(cols - base.w)) {
                val candidate = base.copy(col = col, row = row)
                if (widgets.none { overlaps(it, candidate) }) return widgets + candidate
            }
            row++
        }
        return null
    }

    fun remove(widgets: List<WidgetInstance>, id: String) = widgets.filter { it.id != id }

    /** Naprawia dowolną listę (granice, rozmiary, kolizje) – używane przy imporcie i wczytywaniu. */
    fun normalize(widgets: List<WidgetInstance>, cols: Int, fine: Boolean = false): List<WidgetInstance> =
        keepOrder(widgets, resolve(null, widgets.map { clamp(it, cols, fine) }))

    fun heightInCells(widgets: List<WidgetInstance>): Int = widgets.maxOfOrNull { it.row + it.h } ?: 1

    /** Układ pionowy z poziomego: widgety w kolejności odczytu układane jeden pod drugim. */
    fun stackToPortrait(landscape: List<WidgetInstance>, fine: Boolean = false): List<WidgetInstance> {
        val cols = columns(false, fine)
        var row = 0
        return landscape.sortedWith(compareBy({ it.row }, { it.col })).map { w ->
            val placed = clamp(w.copy(col = 0, row = row), cols, fine)
            row = placed.row + placed.h
            placed
        }
    }

    /**
     * Układ poziomy z pionowego: widgety trafiają na krótszą z dwóch połówek (4+4 lub 8+8 przy fine),
     * dzięki czemu po zmianie orientacji nic nie znika.
     */
    fun twoColumnPack(portrait: List<WidgetInstance>, fine: Boolean = false): List<WidgetInstance> {
        val cols = columns(true, fine)
        val half = cols / 2
        val heights = intArrayOf(0, 0)
        return portrait.sortedWith(compareBy({ it.row }, { it.col })).map { w ->
            val side = if (heights[0] <= heights[1]) 0 else 1
            val placed = clamp(w.copy(col = side * half, row = heights[side], w = minOf(w.w, half)), cols, fine)
            heights[side] = placed.row + placed.h
            placed
        }
    }
}

object DashProfiles {
    private fun w(type: String, col: Int, row: Int, width: Int, height: Int, options: Map<String, String> = emptyMap()) =
        WidgetInstance(type = type, col = col, row = row, w = width, h = height, options = options.ifEmpty { WidgetTypes.spec(type)?.options ?: emptyMap() })

    private fun page(name: String, cols: Int, widgets: List<WidgetInstance>) =
        DashPage(name = name, widgets = GridEngine.normalize(widgets, cols))

    private fun profile(
        name: String,
        vararg pages: Pair<String, List<WidgetInstance>>,
        landscapePages: List<Pair<String, List<WidgetInstance>>>? = null,
    ): DashProfile {
        val portrait = DashLayout(pages.map { (n, ws) -> page(n, GridEngine.PORTRAIT_COLUMNS, ws) })
        val landscape = if (landscapePages != null) {
            DashLayout(landscapePages.map { (n, ws) -> page(n, GridEngine.LANDSCAPE_COLUMNS, ws) })
        } else {
            DashLayout(portrait.pages.map { DashPage(name = it.name, widgets = GridEngine.twoColumnPack(it.widgets)) })
        }
        return DashProfile(name = name, portrait = portrait, landscape = landscape)
    }

    /** Domyślny profil: zawiera wszystkie karty dotychczasowego Dashboardu (nic nie znika). */
    fun full() = profile(
        "Pełny",
        "Główna" to listOf(w("connection", 0, 0, 4, 2), w("macros", 0, 2, 4, 3), w("media", 0, 5, 4, 4), w("volume", 0, 9, 4, 2)),
        "Audio" to listOf(w("mixer", 0, 0, 4, 4), w("audio_devices", 0, 4, 4, 4)),
        "Sprzęt" to listOf(w("cpu", 0, 0, 4, 3), w("gpu", 0, 3, 4, 3), w("ram", 0, 6, 4, 2), w("disks", 0, 8, 4, 4), w("network", 0, 12, 4, 3), w("battery", 0, 15, 4, 2)),
        landscapePages = listOf(
            "Główna" to listOf(
                w("connection", 0, 0, 4, 2), w("macros", 4, 0, 4, 3),
                w("media", 0, 2, 4, 4, mapOf("layout" to "player", "show_source" to "false")),
                w("volume", 4, 3, 4, 2, mapOf("layout" to "minimal")),
            ),
            "Audio" to listOf(w("mixer", 0, 0, 4, 4), w("audio_devices", 4, 0, 4, 4)),
            "Sprzęt" to listOf(
                w("cpu", 0, 0, 4, 3, mapOf("layout" to "hero", "show_cores" to "false")),
                w("gpu", 4, 0, 4, 3), w("ram", 0, 3, 4, 2, mapOf("layout" to "hero")),
                w("network", 4, 3, 4, 2), w("disks", 0, 5, 4, 4), w("battery", 4, 5, 4, 2),
            ),
        ),
    )

    fun gaming() = profile(
        "Gaming",
        "Gaming" to listOf(w("macros", 0, 0, 4, 3), w("volume", 0, 3, 4, 2), w("chart", 0, 5, 4, 3, mapOf("metric" to "gpu")), w("chart", 0, 8, 4, 3, mapOf("metric" to "cpu")), w("gpu", 0, 11, 4, 3), w("cpu", 0, 14, 4, 3), w("mixer", 0, 17, 4, 4)),
        landscapePages = listOf(
            "Gaming" to listOf(
                w("macros", 0, 0, 4, 3), w("volume", 4, 0, 4, 2, mapOf("layout" to "minimal")),
                w("chart", 4, 2, 4, 3, mapOf("metric" to "gpu")), w("chart", 0, 3, 4, 3, mapOf("metric" to "cpu")),
                w("gpu", 0, 6, 4, 3), w("cpu", 4, 5, 4, 3, mapOf("layout" to "hero", "show_cores" to "false")),
                w("mixer", 0, 9, 8, 3),
            ),
        ),
    )

    fun music() = profile(
        "Music",
        "Muzyka" to listOf(w("media", 0, 0, 4, 4), w("volume", 0, 4, 4, 2), w("mixer", 0, 6, 4, 4), w("audio_devices", 0, 10, 4, 4)),
        landscapePages = listOf(
            "Muzyka" to listOf(
                w("media", 0, 0, 5, 5, mapOf("layout" to "player", "show_source" to "false", "show_album" to "false")),
                w("volume", 5, 0, 3, 2, mapOf("layout" to "minimal")),
                w("mixer", 5, 2, 3, 4),
                w("audio_devices", 0, 5, 5, 3),
            ),
        ),
    )

    /**
     * Profil w stylu pełnoekranowego odtwarzacza (duża okładka, seek, transport, głośność),
     * w poziomie: okładka | sterowanie (wewnątrz widgetu media).
     */
    fun nowPlaying(): DashProfile {
        val mediaOpts = mapOf(
            "layout" to "player",
            "show_art" to "true",
            "show_artist" to "true",
            "show_album" to "false",
            "show_source" to "false",
            "show_seek" to "true",
        )
        val volOpts = mapOf("layout" to "minimal", "show_device" to "false")
        return profile(
            "Now Playing",
            "Odtwarzacz" to listOf(w("media", 0, 0, 4, 8, mediaOpts), w("volume", 0, 8, 4, 2, volOpts)),
            landscapePages = listOf(
                "Odtwarzacz" to listOf(
                    w("media", 0, 0, 8, 5, mediaOpts),
                    w("volume", 0, 5, 8, 2, volOpts),
                ),
            ),
        )
    }

    fun productivity() = profile(
        "Productivity",
        "Praca" to listOf(w("clock_digital", 0, 0, 2, 2), w("date", 2, 0, 2, 2), w("macros", 0, 2, 4, 3), w("calendar", 0, 5, 4, 4), w("timer", 0, 9, 4, 3), w("volume", 0, 12, 4, 2)),
        landscapePages = listOf(
            "Praca" to listOf(
                w("clock_digital", 0, 0, 3, 3, mapOf("h24" to "true", "layout" to "hero")),
                w("date", 0, 3, 3, 1), w("timer", 0, 4, 3, 3),
                w("calendar", 3, 0, 5, 5),
                w("macros", 3, 5, 3, 3), w("volume", 6, 5, 2, 2, mapOf("layout" to "minimal")),
            ),
        ),
    )

    fun hardware() = profile(
        "Hardware Monitoring",
        "Sprzęt" to listOf(
            w("cpu", 0, 0, 4, 3, mapOf("layout" to "hero", "show_cores" to "false", "show_clock" to "false", "show_power" to "false")),
            w("gpu", 0, 3, 4, 3, mapOf("show_fan" to "false", "show_clock" to "false")),
            w("ram", 0, 6, 4, 2, mapOf("layout" to "hero", "show_uptime" to "false")),
            w("chart", 0, 8, 4, 3, mapOf("metric" to "cpu")),
            w("chart", 0, 11, 4, 3, mapOf("metric" to "gpu")),
            w("network", 0, 14, 4, 3),
            w("disks", 0, 17, 4, 4),
            w("battery", 0, 21, 4, 2),
        ),
        landscapePages = listOf(
            "Sprzęt" to listOf(
                w("cpu", 0, 0, 4, 3, mapOf("layout" to "hero", "show_cores" to "false", "show_clock" to "false", "show_power" to "false")),
                w("gpu", 4, 0, 4, 3, mapOf("show_fan" to "false", "show_clock" to "false")),
                w("ram", 0, 3, 4, 2, mapOf("layout" to "hero", "show_uptime" to "false")),
                w("network", 4, 3, 4, 2),
                w("chart", 0, 5, 4, 3, mapOf("metric" to "cpu")),
                w("chart", 4, 5, 4, 3, mapOf("metric" to "gpu")),
                w("disks", 0, 8, 5, 3), w("battery", 5, 8, 3, 2),
            ),
        ),
    )

    fun nightstand() = profile(
        "Nightstand",
        "Zegar" to listOf(
            w("clock_digital", 0, 0, 4, 4, mapOf("seconds" to "false", "h24" to "true", "layout" to "hero")),
            w("date", 0, 4, 4, 1),
            w("weather", 0, 5, 4, 2),
            w("alarm", 0, 7, 4, 3),
            w("media", 0, 10, 4, 4, mapOf("layout" to "player", "show_album" to "false", "show_source" to "false")),
        ),
        landscapePages = listOf(
            "Zegar" to listOf(
                w("clock_digital", 0, 0, 5, 4, mapOf("seconds" to "false", "h24" to "true", "layout" to "hero")),
                w("date", 5, 0, 3, 1), w("weather", 5, 1, 3, 2), w("alarm", 5, 3, 3, 3),
                w("media", 0, 4, 8, 3, mapOf("layout" to "player", "show_album" to "false", "show_source" to "false")),
            ),
        ),
    )

    /**
     * Kompaktowy „pulpit PC” jak w mockupie: zegar+pogoda, media, CPU/GPU/RAM w rzędzie (poziom),
     * makra i głośność na dole. Status połączenia = kropka w motywie (connectionStyle=indicator).
     */
    fun dashboard(): DashProfile {
        val mediaOpts = mapOf(
            "show_album" to "false",
            "show_source" to "false",
            "show_seek" to "false",
        )
        val cpuOpts = mapOf(
            "show_cores" to "false",
            "show_clock" to "false",
            "show_power" to "false",
            "show_name" to "true",
            "show_bar" to "true",
        )
        val gpuOpts = mapOf(
            "show_fan" to "false",
            "show_clock" to "false",
            "show_vram" to "false",
            "show_power" to "false",
            "show_bar" to "true",
        )
        val ramOpts = mapOf("layout" to "hero", "show_uptime" to "false", "show_bar" to "true")
        val volOpts = mapOf("layout" to "minimal", "show_device" to "false")
        return profile(
            "Dashboard",
            "Pulpit" to listOf(
                w("clock_digital", 0, 0, 2, 2, mapOf("seconds" to "false", "h24" to "true")),
                w("weather", 2, 0, 2, 2),
                w("media", 0, 2, 4, 3, mediaOpts),
                w("cpu", 0, 5, 2, 3, cpuOpts),
                w("gpu", 2, 5, 2, 3, gpuOpts),
                w("ram", 0, 8, 4, 2, ramOpts),
                w("macros", 0, 10, 4, 3),
                w("volume", 0, 13, 4, 2, volOpts),
            ),
            landscapePages = listOf(
                "Pulpit" to listOf(
                    w("clock_digital", 0, 0, 2, 2, mapOf("seconds" to "false", "h24" to "true")),
                    w("weather", 2, 0, 3, 2),
                    w("media", 0, 2, 8, 3, mediaOpts),
                    w("cpu", 0, 5, 3, 3, cpuOpts),
                    w("gpu", 3, 5, 3, 3, gpuOpts),
                    w("ram", 6, 5, 2, 3, ramOpts),
                    w("macros", 0, 8, 5, 3),
                    w("volume", 5, 8, 3, 2, volOpts),
                ),
            ),
        )
    }

    fun templates(): List<DashProfile> = listOf(full(), gaming(), music(), nowPlaying(), dashboard(), productivity(), hardware(), nightstand())

    fun empty(name: String) = DashProfile(name = name)

    fun defaultConfig(): AppConfig {
        val profiles = templates()
        return AppConfig(activeProfileId = profiles.first().id, profiles = profiles)
    }
}

/** Widoczne pola w widgetach (options["show_x"]; brak klucza = widoczne). */
object WidgetFields {
    fun shown(options: Map<String, String>, key: String, default: Boolean = true): Boolean =
        options[key]?.let { it == "true" } ?: default

    val byType: Map<String, List<String>> = mapOf(
        "cpu" to listOf("show_name", "show_usage", "show_bar", "show_temp", "show_clock", "show_power", "show_cores"),
        "gpu" to listOf("show_name", "show_usage", "show_bar", "show_temp", "show_clock", "show_power", "show_vram", "show_fan"),
        "ram" to listOf("show_usage", "show_bar", "show_detail", "show_uptime"),
        "network" to listOf("show_name", "show_down", "show_up"),
        "disks" to listOf("show_usage", "show_free", "show_temp"),
        "battery" to listOf("show_level", "show_status", "show_time"),
        "media" to listOf("show_art", "show_artist", "show_album", "show_seek", "show_source"),
        "volume" to listOf("show_device"),
        "connection" to listOf("show_host", "show_latency", "show_transport"),
        "focus" to listOf("show_process", "show_mute"),
    )

    fun hasFields(type: String) = byType.containsKey(type)
}

/** Gotowe zestawy wygladu: Minimal, Monitor, Desk. */
object ThemePresets {
    fun minimal() = ThemeSettings(
        mode = "amoled", accent = "#E0E0E0", background = "solid", widgetOpacity = 0.55f, glass = false,
        font = "sans", shape = "square", uiScale = 1f, density = "compact", panelStyle = "flat",
        hideTopBar = "scroll", connectionStyle = "indicator", grid = "fine", albumColors = false,
    )

    fun monitor() = ThemeSettings(
        mode = "dark", accent = "#19D3C5", background = "solid", widgetOpacity = 0.92f, glass = false,
        font = "mono", shape = "rounded", uiScale = 1f, density = "comfortable", panelStyle = "soft",
        hideTopBar = "never", connectionStyle = "indicator", grid = "normal", albumColors = false,
    )

    fun desk() = ThemeSettings(
        mode = "dark", accent = "#FFC83D", background = "gradient", gradientStart = "#0B1020", gradientEnd = "#1A1430",
        widgetOpacity = 0.75f, glass = true, font = "serif", shape = "pill", uiScale = 1.1f,
        density = "large", panelStyle = "soft", hideTopBar = "always", connectionStyle = "indicator",
        grid = "normal", albumColors = true,
    )

    fun all(): List<Pair<String, ThemeSettings>> = listOf("minimal" to minimal(), "monitor" to monitor(), "desk" to desk())
}

/** Skaluje uklad przy przelaczaniu siatki normal <-> fine (x2 lub /2). */
object GridScale {
    fun scaleWidgets(widgets: List<WidgetInstance>, toFine: Boolean): List<WidgetInstance> {
        val f = if (toFine) 2 else 1
        val d = if (toFine) 1 else 2
        return widgets.map { w ->
            w.copy(
                col = (w.col * f / d).coerceAtLeast(0),
                row = (w.row * f / d).coerceAtLeast(0),
                w = (w.w * f / d).coerceAtLeast(1),
                h = (w.h * f / d).coerceAtLeast(1),
            )
        }
    }

    fun scaleLayout(layout: DashLayout, toFine: Boolean, landscape: Boolean): DashLayout {
        val cols = GridEngine.columns(landscape, toFine)
        return DashLayout(layout.pages.map { p ->
            DashPage(p.id, p.name, GridEngine.normalize(scaleWidgets(p.widgets, toFine), cols, toFine))
        })
    }

    fun scaleProfile(p: DashProfile, toFine: Boolean) = p.copy(
        portrait = scaleLayout(p.portrait, toFine, false),
        landscape = scaleLayout(p.landscape, toFine, true),
    )
}

/** Walidacja i naprawa konfiguracji (wczytanej lub zaimportowanej z pliku JSON). */
object ConfigSanitizer {
    const val MAX_PROFILES = 12
    const val MAX_PAGES = 8
    const val MAX_WIDGETS_PER_PAGE = 60
    const val MAX_NAME = 40
    const val MAX_OPTION_VALUE = 200
    const val MAX_OPTIONS = 20
    private val color = Regex("^#[0-9A-Fa-f]{6}$")
    private val time = Regex("^([01]\\d|2[0-3]):[0-5]\\d$")

    private fun name(s: String, fallback: String) = s.trim().take(MAX_NAME).ifBlank { fallback }
    private fun col(s: String, fallback: String) = if (color.matches(s)) s else fallback
    private fun oneOf(s: String, allowed: Set<String>, fallback: String) = if (s in allowed) s else fallback

    fun sanitize(input: AppConfig): AppConfig {
        val seen = HashSet<String>()
        fun uniq(id: String) = if (id.isBlank() || id.length > 64 || !seen.add(id)) newId().also { seen.add(it) } else id

        val fineGrid = oneOf(input.theme.grid, setOf("normal", "fine"), "normal") == "fine"
        fun sanitizeLayout(layout: DashLayout, cols: Int, fine: Boolean): DashLayout {
            val pages = layout.pages.take(MAX_PAGES).map { p ->
                val widgets = p.widgets.filter { WidgetTypes.isKnown(it.type) }.take(MAX_WIDGETS_PER_PAGE).map { w ->
                    val opts = w.options.entries.take(MAX_OPTIONS).associate { (k, v) -> k.take(30) to v.take(MAX_OPTION_VALUE) }
                    val safeOpts = if (w.type == "chart" && opts["metric"] !in WidgetTypes.chartMetrics) opts + ("metric" to "cpu") else opts
                    w.copy(id = uniq(w.id), options = safeOpts)
                }
                DashPage(uniq(p.id), p.name.trim().take(MAX_NAME), GridEngine.normalize(widgets, cols, fine))
            }
            return DashLayout(pages.ifEmpty { listOf(DashPage(newId())) })
        }
        val profiles = input.profiles.take(MAX_PROFILES).mapIndexed { i, p ->
            DashProfile(
                uniq(p.id), name(p.name, "Profil ${i + 1}"),
                sanitizeLayout(p.portrait, GridEngine.columns(false, fineGrid), fineGrid),
                sanitizeLayout(p.landscape, GridEngine.columns(true, fineGrid), fineGrid),
            )
        }.ifEmpty { DashProfiles.templates().take(1) }

        val t = input.theme
        val theme = ThemeSettings(
            mode = oneOf(t.mode, setOf("dark", "light", "amoled"), "dark"),
            accent = col(t.accent, "#19D3C5"),
            background = oneOf(t.background, setOf("solid", "gradient", "image"), "solid"),
            gradientStart = col(t.gradientStart, "#0B1020"),
            gradientEnd = col(t.gradientEnd, "#1B2B4A"),
            // plik tła jest lokalny dla urządzenia – z importu przyjmujemy tylko bezpieczną nazwę pliku
            backgroundImage = t.backgroundImage?.takeIf { Regex("^[A-Za-z0-9_.-]{1,64}$").matches(it) && !it.contains("..") },
            widgetOpacity = t.widgetOpacity.takeIf { it.isFinite() }?.coerceIn(0.2f, 1f) ?: 1f,
            glass = t.glass,
            font = oneOf(t.font, setOf("default", "sans", "serif", "mono", "cursive"), "default"),
            shape = oneOf(t.shape, setOf("rounded", "pill", "square"), "rounded"),
            uiScale = t.uiScale.takeIf { it.isFinite() }?.coerceIn(0.8f, 1.4f) ?: 1f,
            albumColors = t.albumColors,
            albumAmbient = t.albumAmbient,
            density = oneOf(t.density, setOf("compact", "comfortable", "large"), "comfortable"),
            panelStyle = oneOf(t.panelStyle, setOf("card", "soft", "flat"), "soft"),
            hideTopBar = oneOf(t.hideTopBar, setOf("never", "scroll", "always"), "always"),
            connectionStyle = oneOf(t.connectionStyle, setOf("widget", "indicator"), "indicator"),
            grid = oneOf(t.grid, setOf("normal", "fine"), "normal"),
            boardScale = ThemeSettings.boardScales.minByOrNull { s -> kotlin.math.abs(s - (t.boardScale.takeIf { it.isFinite() } ?: 1f)) } ?: 1f,
            systemStrip = t.systemStrip,
            hideSystemBars = t.hideSystemBars,
        ).let { if (it.background == "image" && it.backgroundImage == null) it.copy(background = "solid") else it }

        val d = input.desk
        fun f(v: Float, lo: Float, hi: Float, def: Float) = v.takeIf { it.isFinite() }?.coerceIn(lo, hi) ?: def
        val desk = DeskSettings(
            keepScreenOn = d.keepScreenOn, autoOnCharging = d.autoOnCharging, landscape = d.landscape, hideBars = d.hideBars,
            profileId = d.profileId?.takeIf { id -> profiles.any { it.id == id } },
            autoDim = d.autoDim, dimAfterSeconds = d.dimAfterSeconds.coerceIn(5, 600),
            dimLevel = f(d.dimLevel, 0.01f, 1f, 0.25f), dayBrightness = f(d.dayBrightness, 0.05f, 1f, 0.8f),
            nightEnabled = d.nightEnabled,
            nightStart = if (time.matches(d.nightStart)) d.nightStart else "22:00",
            nightEnd = if (time.matches(d.nightEnd)) d.nightEnd else "07:00",
            nightBrightness = f(d.nightBrightness, 0.01f, 1f, 0.05f),
            burnInProtection = d.burnInProtection,
        )

        val weather = input.weather?.takeIf { it.lat in -90.0..90.0 && it.lon in -180.0..180.0 && it.name.isNotBlank() }
            ?.let { it.copy(name = it.name.trim().take(80)) }

        return AppConfig(
            version = AppConfig.CURRENT_VERSION,
            activeProfileId = profiles.firstOrNull { it.id == input.activeProfileId }?.id ?: profiles.first().id,
            profiles = profiles,
            locked = input.locked,
            theme = theme,
            desk = desk,
            weather = weather,
            statsIntervalMs = input.statsIntervalMs.coerceIn(250, 10_000),
        )
    }
}

/** Eksport i import konfiguracji w formacie JSON (z walidacją rozmiaru i wersji). */
object ConfigIO {
    const val MAX_IMPORT_BYTES = 1_000_000

    private val json = Json {
        ignoreUnknownKeys = true
        encodeDefaults = true
        prettyPrint = true
        coerceInputValues = true
    }

    fun export(config: AppConfig): String = json.encodeToString(config)

    sealed interface ImportResult {
        data class Ok(val config: AppConfig) : ImportResult
        data class Error(val reason: String) : ImportResult
    }

    fun parse(text: String): ImportResult {
        if (text.length > MAX_IMPORT_BYTES) return ImportResult.Error("too_large")
        return try {
            val cfg = json.decodeFromString<AppConfig>(text)
            if (cfg.version > AppConfig.CURRENT_VERSION) ImportResult.Error("newer_version")
            else if (cfg.profiles.isEmpty()) ImportResult.Error("no_profiles")
            else ImportResult.Ok(ConfigSanitizer.sanitize(cfg))
        } catch (e: Exception) {
            ImportResult.Error("invalid_json")
        }
    }

    /** Wczytanie zapisanej konfiguracji (wartości niepoprawne są naprawiane, a nie odrzucane). */
    fun load(text: String?): AppConfig {
        if (text.isNullOrBlank()) return DashProfiles.defaultConfig()
        return when (val r = parse(text)) {
            is ImportResult.Ok -> r.config
            is ImportResult.Error -> DashProfiles.defaultConfig()
        }
    }
}
