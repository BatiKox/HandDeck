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
import app.handdeck.core.protocol.GpuStats
import java.util.Locale

/** Karty graficzne komputera: użycie, temperatura, taktowanie, VRAM, moc, wentylator. Brak czujnika = „Niedostępne”. */
@Composable
fun GpuCards(gpus: List<GpuStats>, options: Map<String, String> = emptyMap()) {
    val na = stringResource(R.string.unavailable)
    fun on(key: String) = app.handdeck.dash.WidgetFields.shown(options, key)
    if (gpus.isEmpty()) {
        DockCard(title = stringResource(R.string.gpu)) { SubText(na) }
        return
    }
    gpus.forEach { g ->
        DockCard(title = stringResource(R.string.gpu)) {
            if (on("show_name") && g.name.isNotBlank()) SubText(g.name)
            if (on("show_usage")) {
                Text(
                    g.usagePercent?.let { String.format(Locale.US, "%.1f%%", it) } ?: na,
                    style = MaterialTheme.typography.headlineMedium, color = DockColors.Text,
                )
            }
            if (on("show_bar")) DockMeter(((g.usagePercent ?: 0.0) / 100.0).toFloat(), DockColors.Accent2)
            if (on("show_temp")) GpuRow(stringResource(R.string.temperature), g.temperatureC?.let { String.format(Locale.US, "%.1f °C", it) } ?: na, na)
            if (on("show_clock")) {
                GpuRow(stringResource(R.string.clock), g.clockMhz?.let { String.format(Locale.US, "%.0f MHz", it) } ?: na, na)
                GpuRow(stringResource(R.string.gpu_memory_clock), g.memoryClockMhz?.let { String.format(Locale.US, "%.0f MHz", it) } ?: na, na)
            }
            if (on("show_power")) GpuRow(stringResource(R.string.power), g.powerW?.let { String.format(Locale.US, "%.1f W", it) } ?: na, na)
            if (on("show_fan")) GpuRow(stringResource(R.string.gpu_fan), g.fanRpm?.let { String.format(Locale.US, "%.0f RPM", it) } ?: na, na)
            if (on("show_vram")) {
                val used = g.vramUsedBytes
                val total = g.vramTotalBytes
                if (used != null && total != null && total > 0) {
                    SubText(stringResource(R.string.vram))
                    LinearProgressIndicator(
                        progress = { (used.toDouble() / total).toFloat().coerceIn(0f, 1f) },
                        modifier = Modifier.fillMaxWidth().height(8.dp).clip(RoundedCornerShape(4.dp)),
                        color = DockColors.Accent, trackColor = DockColors.Surface,
                    )
                    SubText(stringResource(R.string.used_total, gigabytes(used), gigabytes(total)))
                } else {
                    GpuRow(stringResource(R.string.vram), na, na)
                }
            }
        }
    }
}

private fun gigabytes(bytes: Long) = String.format(Locale.US, "%.1f GB", bytes / 1073741824.0)

@Composable
private fun GpuRow(label: String, value: String, unavailable: String) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
        SubText(label)
        Text(value, color = if (value == unavailable) DockColors.SubText else DockColors.Text, style = MaterialTheme.typography.bodyMedium)
    }
}
