package app.handdeck.ui

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.AcUnit
import androidx.compose.material.icons.filled.Cloud
import androidx.compose.material.icons.filled.Thunderstorm
import androidx.compose.material.icons.filled.WaterDrop
import androidx.compose.material.icons.filled.WbSunny
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.handdeck.R
import app.handdeck.core.protocol.Permissions
import app.handdeck.dash.WeatherCodes
import app.handdeck.dash.WeatherLocation
import app.handdeck.dash.WidgetInstance
import kotlinx.coroutines.launch
import java.util.Locale

@Composable
fun widgetTitle(type: String): String = stringResource(
    when (type) {
        "connection" -> R.string.w_connection
        "macros" -> R.string.macros
        "media" -> R.string.media
        "volume" -> R.string.volume
        "mixer" -> R.string.mixer
        "audio_devices" -> R.string.audio_devices
        "cpu" -> R.string.cpu
        "gpu" -> R.string.gpu
        "ram" -> R.string.ram
        "disks" -> R.string.disks
        "network" -> R.string.network
        "battery" -> R.string.battery
        "chart" -> R.string.w_chart
        "clock_digital" -> R.string.w_clock_digital
        "clock_analog" -> R.string.w_clock_analog
        "date" -> R.string.w_date
        "calendar" -> R.string.w_calendar
        "alarm" -> R.string.w_alarm
        "stopwatch" -> R.string.w_stopwatch
        "timer" -> R.string.w_timer
        "weather" -> R.string.w_weather
        "focus" -> R.string.focus
        else -> R.string.unavailable
    },
)

@Composable
fun metricTitle(metric: String): String = stringResource(
    when (metric) {
        "cpu" -> R.string.m_cpu
        "gpu" -> R.string.m_gpu
        "ram" -> R.string.m_ram
        "net_down" -> R.string.m_net_down
        "net_up" -> R.string.m_net_up
        "cpu_temp" -> R.string.m_cpu_temp
        "gpu_temp" -> R.string.m_gpu_temp
        else -> R.string.unavailable
    },
)

/** Treść widgetu o danym typie. Każdy widget sam zbiera tylko te dane, których potrzebuje. */
@Composable
fun WidgetContent(w: WidgetInstance, vm: DashboardViewModel, cfg: ConfigViewModel, onRepair: () -> Unit) {
    val perms by vm.permissions.collectAsStateWithLifecycle()
    val loading = perms.isEmpty()
    when (w.type) {
        "connection" -> { val s by vm.status.collectAsStateWithLifecycle(); ConnectionCard(s, onRepair, vm::retry, w.options) }
        "macros" -> {
            val m by vm.macros.collectAsStateWithLifecycle()
            val i by vm.macroIcons.collectAsStateWithLifecycle()
            val st by vm.macroStatus.collectAsStateWithLifecycle()
            MacrosCard(vm, m, i, st, Permissions.MACROS in perms, loading)
        }
        "media" -> {
            val m by vm.media.collectAsStateWithLifecycle()
            val a by vm.art.collectAsStateWithLifecycle()
            MediaCard(vm, m, a, Permissions.MEDIA in perms, loading, w.options)
        }
        "volume" -> { val v by vm.volume.collectAsStateWithLifecycle(); VolumeCard(vm, v, Permissions.VOLUME in perms, loading, w.options) }
        "mixer" -> {
            val m by vm.mixer.collectAsStateWithLifecycle()
            val i by vm.icons.collectAsStateWithLifecycle()
            MixerCard(vm, m, i, Permissions.VOLUME in perms, loading)
        }
        "audio_devices" -> { val d by vm.audioDevices.collectAsStateWithLifecycle(); AudioDevicesCard(vm, d, Permissions.AUDIO_DEVICES in perms, loading) }
        "cpu" -> { val s by vm.stats.collectAsStateWithLifecycle(); CpuCard(s, Permissions.MONITOR in perms, loading, w.options) }
        "gpu" -> { val s by vm.stats.collectAsStateWithLifecycle(); if (Permissions.MONITOR in perms) GpuCards(s?.gpus.orEmpty(), w.options) else NoPermissionCard(R.string.gpu, loading) }
        "ram" -> { val s by vm.stats.collectAsStateWithLifecycle(); RamCard(s, Permissions.MONITOR in perms, loading, w.options) }
        "disks" -> { val s by vm.stats.collectAsStateWithLifecycle(); if (Permissions.MONITOR in perms) DisksCard(s?.disks.orEmpty(), w.options) else NoPermissionCard(R.string.disks, loading) }
        "network" -> { val s by vm.stats.collectAsStateWithLifecycle(); if (Permissions.MONITOR in perms) NetworkCard(s?.network.orEmpty(), w.options) else NoPermissionCard(R.string.network, loading) }
        "battery" -> { val s by vm.stats.collectAsStateWithLifecycle(); if (Permissions.MONITOR in perms) BatteryCard(s?.battery, w.options) else NoPermissionCard(R.string.battery, loading) }
        "chart" -> ChartWidget(vm, w.options["metric"] ?: "cpu", Permissions.MONITOR in perms, loading, w.options["color"])
        "clock_digital" -> DigitalClockWidget(seconds = w.options["seconds"] == "true", h24 = w.options["h24"] != "false")
        "clock_analog" -> AnalogClockWidget()
        "date" -> DateWidget()
        "calendar" -> CalendarWidget(showEvents = w.options["events"] == "true")
        "alarm" -> AlarmWidget(cfg)
        "stopwatch" -> StopwatchWidget(vm)
        "timer" -> TimerWidget(vm)
        "weather" -> WeatherWidget(vm, cfg)
        "focus" -> {
            val f by vm.focus.collectAsStateWithLifecycle()
            FocusCard(vm, f, Permissions.MONITOR in perms, Permissions.VOLUME in perms, loading, w.options)
        }
    }
}

@Composable
private fun NoPermissionCard(title: Int, loading: Boolean) {
    DockCard(title = stringResource(title)) { SubText(stringResource(if (loading) R.string.waiting_data else R.string.no_permission)) }
}

// ------------------------------------------------------------------ wykres historii

@Composable
fun ChartWidget(vm: DashboardViewModel, metric: String, allowed: Boolean, loadingPerms: Boolean, color: String? = null) {
    val tick by vm.historyTick.collectAsStateWithLifecycle()
    val data = remember(tick, metric) { vm.history.series(metric) }
    val accent = color?.takeIf { it.matches(Regex("#[0-9a-fA-F]{6}")) }
        ?.let { androidx.compose.ui.graphics.Color(android.graphics.Color.parseColor(it)) } ?: DockColors.Accent
    val grid = DockColors.Outline
    val percent = metric in listOf("cpu", "gpu", "ram")
    val unit = when (metric) {
        "cpu_temp", "gpu_temp" -> " °C"
        "cpu", "gpu", "ram" -> "%"
        else -> ""
    }
    DockCard(title = metricTitle(metric)) {
        if (!allowed) { SubText(stringResource(if (loadingPerms) R.string.waiting_data else R.string.no_permission)); return@DockCard }
        val last = data.lastOrNull()?.takeIf { !it.isNaN() }
        Text(
            when {
                last == null -> stringResource(R.string.unavailable)
                metric.startsWith("net") -> Units.rate(last.toDouble())
                else -> String.format(Locale.US, "%.0f%s", last, unit)
            },
            color = DockColors.Text, style = MaterialTheme.typography.titleLarge,
        )
        val valid = data.filter { !it.isNaN() }
        Canvas(Modifier.fillMaxWidth().height(90.dp)) {
            drawLine(grid, Offset(0f, size.height), Offset(size.width, size.height), strokeWidth = 2f)
            if (data.size < 2 || valid.isEmpty()) return@Canvas
            val maxV = if (percent) 100f else maxOf(valid.max(), 1f)
            val minV = if (percent || metric.startsWith("net")) 0f else (valid.min() - 5f).coerceAtLeast(0f)
            val range = (maxV - minV).coerceAtLeast(1f)
            val path = Path()
            var open = false
            data.forEachIndexed { i, v ->
                if (v.isNaN()) { open = false; return@forEachIndexed }
                val x = size.width * i / (data.size - 1)
                val y = size.height - size.height * ((v - minV) / range).coerceIn(0f, 1f)
                if (!open) { path.moveTo(x, y); open = true } else path.lineTo(x, y)
            }
            drawPath(path, accent, style = Stroke(width = 4f, cap = StrokeCap.Round))
        }
        SubText(stringResource(R.string.chart_window))
    }
}

// ------------------------------------------------------------------ pogoda

@Composable
fun WeatherWidget(vm: DashboardViewModel, cfg: ConfigViewModel) {
    val config by cfg.config.collectAsStateWithLifecycle()
    val state by vm.weather.collectAsStateWithLifecycle()
    var dialog by remember { mutableStateOf(false) }
    LaunchedEffect(config.weather) { vm.refreshWeather() }
    DockCard(title = stringResource(R.string.w_weather)) {
        val loc = config.weather
        when {
            loc == null -> {
                SubText(stringResource(R.string.weather_no_city))
                OutlinedButton(onClick = { dialog = true }) { Text(stringResource(R.string.weather_set_city)) }
            }
            state is DashboardViewModel.WeatherUi.Loading -> CircularProgressIndicator(Modifier.size(28.dp))
            state is DashboardViewModel.WeatherUi.Ok -> {
                val ok = state as DashboardViewModel.WeatherUi.Ok
                val n = ok.now
                Row(Modifier.fillMaxWidth().clickable { vm.refreshWeather(force = true) }, verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                    val cat = WeatherCodes.category(n.code)
                    Icon(
                        when (cat) {
                            "clear", "partly" -> Icons.Filled.WbSunny
                            "drizzle", "rain" -> Icons.Filled.WaterDrop
                            "snow" -> Icons.Filled.AcUnit
                            "thunder" -> Icons.Filled.Thunderstorm
                            else -> Icons.Filled.Cloud
                        },
                        null, Modifier.size(40.dp), tint = DockColors.Accent,
                    )
                    Column {
                        Text(String.format(Locale.US, "%.0f °C", n.temperature), color = DockColors.Text, style = MaterialTheme.typography.headlineMedium)
                        SubText(stringResource(weatherText(cat)))
                    }
                }
                SubText(loc.name)
                if (n.feelsLike != null) SubText(stringResource(R.string.weather_feels, String.format(Locale.US, "%.0f °C", n.feelsLike)))
                if (n.high != null && n.low != null) SubText(String.format(Locale.US, "↑ %.0f °C  ↓ %.0f °C", n.high, n.low))
                n.humidity?.let { SubText(stringResource(R.string.weather_humidity, it)) }
                n.windKmh?.let { SubText(stringResource(R.string.weather_wind, String.format(Locale.US, "%.0f", it))) }
                SubText(stringResource(R.string.weather_source))
                TextButton(onClick = { dialog = true }) { Text(stringResource(R.string.weather_set_city)) }
            }
            else -> {
                SubText(stringResource(R.string.weather_failed))
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedButton(onClick = { vm.refreshWeather(force = true) }) { Text(stringResource(R.string.refresh)) }
                    TextButton(onClick = { dialog = true }) { Text(stringResource(R.string.weather_set_city)) }
                }
            }
        }
    }
    if (dialog) CityDialog(vm, onPick = { cfg.setWeather(it); dialog = false }, onClear = { cfg.setWeather(null); dialog = false }, onDismiss = { dialog = false })
}

private fun weatherText(cat: String): Int = when (cat) {
    "clear" -> R.string.weather_clear
    "partly" -> R.string.weather_partly
    "cloudy" -> R.string.weather_cloudy
    "fog" -> R.string.weather_fog
    "drizzle" -> R.string.weather_drizzle
    "rain" -> R.string.weather_rain
    "snow" -> R.string.weather_snow
    "thunder" -> R.string.weather_thunder
    else -> R.string.unavailable
}

@Composable
fun CityDialog(vm: DashboardViewModel, onPick: (WeatherLocation) -> Unit, onClear: () -> Unit, onDismiss: () -> Unit) {
    var query by remember { mutableStateOf("") }
    var results by remember { mutableStateOf<List<WeatherLocation>?>(emptyList()) }
    var searching by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val lang = currentLocale().language
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.weather_set_city)) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedTextField(query, { query = it.take(80) }, label = { Text(stringResource(R.string.weather_city)) }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedButton(
                    enabled = query.isNotBlank() && !searching,
                    onClick = { searching = true; scope.launch { results = vm.searchCity(query, lang); searching = false } },
                ) { Text(stringResource(R.string.weather_search)) }
                if (searching) CircularProgressIndicator(Modifier.size(24.dp))
                if (results == null) SubText(stringResource(R.string.weather_failed))
                else if (results!!.isEmpty() && !searching && query.isNotBlank()) SubText(stringResource(R.string.weather_not_found))
                results.orEmpty().forEach { r ->
                    Text(r.name, Modifier.fillMaxWidth().clickable { onPick(r) }.padding4(), color = DockColors.Text, style = MaterialTheme.typography.bodyMedium)
                }
                SubText(stringResource(R.string.weather_privacy))
            }
        },
        confirmButton = { TextButton(onClick = onClear) { Text(stringResource(R.string.weather_remove)) } },
        dismissButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.cancel)) } },
    )
}

private fun Modifier.padding4(): Modifier = this.then(Modifier.padding(vertical = 8.dp))
