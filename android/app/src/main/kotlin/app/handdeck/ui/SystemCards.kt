package app.handdeck.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import app.handdeck.R
import app.handdeck.core.protocol.BatteryStats
import app.handdeck.core.protocol.DiskStats
import app.handdeck.core.protocol.NetworkStats
import java.util.Locale

/** Formatowanie wartości (bajty, prędkości) – czysta logika, testowana jednostkowo. */
object Units {
    fun bytes(value: Long): String {
        val units = arrayOf("B", "KB", "MB", "GB", "TB", "PB")
        var v = value.toDouble().coerceAtLeast(0.0)
        var i = 0
        while (v >= 1024 && i < units.lastIndex) { v /= 1024; i++ }
        return if (i == 0) "${v.toLong()} B" else String.format(Locale.US, if (v >= 100) "%.0f %s" else "%.1f %s", v, units[i])
    }

    fun rate(bytesPerSec: Double): String = bytes(bytesPerSec.toLong()) + "/s"

    fun minutes(total: Int): String = if (total >= 60) "${total / 60} h ${total % 60} min" else "$total min"
}

@Composable
private fun Row2(label: String, value: String, unavailable: String) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
        SubText(label)
        Text(value, color = if (value == unavailable) DockColors.SubText else DockColors.Text, style = MaterialTheme.typography.bodyMedium)
    }
}

/** Dyski: pojemność, wolne miejsce, prędkość odczytu i zapisu, temperatura (jeśli dostępna). */
@Composable
fun DisksCard(disks: List<DiskStats>, options: Map<String, String> = emptyMap()) {
    val na = stringResource(R.string.unavailable)
    fun on(key: String) = app.handdeck.dash.WidgetFields.shown(options, key)
    DockCard(title = stringResource(R.string.disks)) {
        if (disks.isEmpty()) SubText(na)
        disks.forEach { d ->
            Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                Text(
                    buildString { append(d.name); d.label?.let { append("  ·  ").append(it) } },
                    color = DockColors.Text, style = MaterialTheme.typography.titleSmall,
                )
                d.model?.let { SubText(it) }
                val total = d.totalBytes
                val free = d.freeBytes
                if (total != null && free != null && total > 0) {
                    val used = (total - free).coerceAtLeast(0)
                    if (on("show_usage")) {
                        LinearProgressIndicator(
                            progress = { (used.toDouble() / total).toFloat().coerceIn(0f, 1f) },
                            modifier = Modifier.fillMaxWidth().height(8.dp).clip(RoundedCornerShape(4.dp)),
                            color = if (used.toDouble() / total > 0.9) DockColors.Danger else DockColors.Accent,
                            trackColor = DockColors.Surface,
                        )
                    }
                    if (on("show_free")) SubText(stringResource(R.string.disk_free, Units.bytes(free), Units.bytes(total)))
                } else if (on("show_free")) Row2(stringResource(R.string.disk_capacity), na, na)
                if (on("show_usage")) {
                    Row2(stringResource(R.string.disk_read), d.readBytesPerSec?.let { Units.rate(it) } ?: na, na)
                    Row2(stringResource(R.string.disk_write), d.writeBytesPerSec?.let { Units.rate(it) } ?: na, na)
                }
                if (on("show_temp")) Row2(stringResource(R.string.temperature), d.temperatureC?.let { String.format(Locale.US, "%.0f °C", it) } ?: na, na)
            }
        }
    }
}

/** Sieć: łączna prędkość pobierania/wysyłania oraz ilość przesłanych danych (suma kart i szczegóły per karta). */
@Composable
fun NetworkCard(adapters: List<NetworkStats>, options: Map<String, String> = emptyMap()) {
    val na = stringResource(R.string.unavailable)
    fun on(key: String) = app.handdeck.dash.WidgetFields.shown(options, key)
    DockCard(title = stringResource(R.string.network)) {
        if (adapters.isEmpty()) { SubText(na); return@DockCard }
        val main = adapters.maxByOrNull { (it.totalReceivedBytes ?: 0) + (it.totalSentBytes ?: 0) }!!
        if (on("show_down")) Row2(stringResource(R.string.net_download), main.downBytesPerSec?.let { Units.rate(it) } ?: na, na)
        if (on("show_up")) Row2(stringResource(R.string.net_upload), main.upBytesPerSec?.let { Units.rate(it) } ?: na, na)
        if (on("show_down")) Row2(stringResource(R.string.net_received), main.totalReceivedBytes?.let { Units.bytes(it) } ?: na, na)
        if (on("show_up")) Row2(stringResource(R.string.net_sent), main.totalSentBytes?.let { Units.bytes(it) } ?: na, na)
        if (on("show_name")) {
            SubText(main.name)
            adapters.filter { it !== main }.take(3).forEach { a ->
                SubText("${a.name}: ↓ ${a.downBytesPerSec?.let { Units.rate(it) } ?: na}  ↑ ${a.upBytesPerSec?.let { Units.rate(it) } ?: na}")
            }
        }
    }
}

/** Bateria laptopa: poziom, ładowanie/zasilanie sieciowe, szacowany czas. Komputer stacjonarny: informacja o braku baterii. */
@Composable
fun BatteryCard(battery: BatteryStats?, options: Map<String, String> = emptyMap()) {
    val na = stringResource(R.string.unavailable)
    fun on(key: String) = app.handdeck.dash.WidgetFields.shown(options, key)
    DockCard(title = stringResource(R.string.battery)) {
        when {
            battery == null -> SubText(na)
            !battery.hasBattery -> SubText(stringResource(R.string.battery_none))
            else -> {
                val pct = battery.percent
                if (on("show_level")) {
                    Text(pct?.let { "$it%" } ?: na, style = MaterialTheme.typography.headlineMedium, color = DockColors.Text)
                    LinearProgressIndicator(
                        progress = { ((pct ?: 0) / 100f).coerceIn(0f, 1f) },
                        modifier = Modifier.fillMaxWidth().height(8.dp).clip(RoundedCornerShape(4.dp)),
                        color = if ((pct ?: 100) <= 20 && battery.isCharging != true) DockColors.Danger else DockColors.Ok,
                        trackColor = DockColors.Surface,
                    )
                }
                if (on("show_status")) {
                    Row2(
                        stringResource(R.string.battery_status),
                        when {
                            battery.isCharging == true -> stringResource(R.string.battery_charging)
                            battery.isPluggedIn == true -> stringResource(R.string.battery_plugged)
                            battery.isPluggedIn == false -> stringResource(R.string.battery_discharging)
                            else -> na
                        },
                        na,
                    )
                }
                if (on("show_time")) battery.remainingMinutes?.let { Row2(stringResource(R.string.battery_remaining), Units.minutes(it), na) }
            }
        }
    }
}

/** Dyski, sieć i bateria komputera (wymaga uprawnienia monitorowania). */
@Composable
fun SystemCards(stats: app.handdeck.core.protocol.StatsSnapshot?, allowed: Boolean) {
    if (!allowed || stats == null) return
    DisksCard(stats.disks.orEmpty())
    NetworkCard(stats.network.orEmpty())
    BatteryCard(stats.battery)
}
