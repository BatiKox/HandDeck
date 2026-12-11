package app.handdeck.ui

import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.automirrored.filled.VolumeOff
import androidx.compose.material.icons.automirrored.filled.VolumeUp
import androidx.compose.material.icons.filled.MusicNote
import androidx.compose.material.icons.filled.Pause
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material.icons.filled.SkipNext
import androidx.compose.material.icons.filled.SkipPrevious
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Slider
import androidx.compose.material3.SliderDefaults
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.min
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.handdeck.R
import app.handdeck.core.net.ConnectionStatus
import app.handdeck.core.net.ErrorCode
import app.handdeck.core.net.Phase
import app.handdeck.core.net.TransportKind
import app.handdeck.core.protocol.MediaCommands
import app.handdeck.core.protocol.MediaState
import app.handdeck.core.protocol.Permissions
import app.handdeck.core.protocol.StatsSnapshot
import kotlinx.coroutines.delay
import java.util.Locale

// ------------------------------------------------------------------ połączenie

@Composable
internal fun ConnectionCard(status: ConnectionStatus, onRepair: () -> Unit, onRetry: () -> Unit, options: Map<String, String> = emptyMap()) {
    fun on(key: String) = app.handdeck.dash.WidgetFields.shown(options, key)
    val phaseText = when (status.phase) {
        Phase.IDLE -> R.string.phase_idle
        Phase.SEARCHING -> R.string.phase_searching
        Phase.CONNECTING -> R.string.phase_connecting
        Phase.CONNECTED -> R.string.phase_connected
        Phase.RECONNECTING -> R.string.phase_reconnecting
        Phase.PAUSED -> R.string.phase_paused
        Phase.AUTH_FAILED -> R.string.phase_auth_failed
        Phase.ERROR -> R.string.phase_error
    }
    val phaseColor = when (status.phase) {
        Phase.CONNECTED -> DockColors.Ok
        Phase.AUTH_FAILED, Phase.ERROR -> DockColors.Danger
        else -> DockColors.Warn
    }
    DockCard {
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
            StatusChip(stringResource(phaseText).takeIf { status.phase != Phase.AUTH_FAILED } ?: stringResource(R.string.auth_no), phaseColor)
        }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            if (on("show_transport")) StatusChip(
                when (status.transport) {
                    TransportKind.WIFI -> stringResource(R.string.transport_wifi)
                    TransportKind.USB -> stringResource(R.string.transport_usb)
                    null -> stringResource(R.string.transport_none)
                },
                DockColors.Accent2,
            )
            if (on("show_latency")) status.latencyMs?.let { StatusChip(stringResource(R.string.latency_ms, it), DockColors.Accent) }
            StatusChip(
                stringResource(if (status.authenticated) R.string.auth_ok else R.string.auth_no),
                if (status.authenticated) DockColors.Ok else DockColors.SubText,
            )
        }
        if (on("show_host")) status.host?.let { SubText(it) }
        val error = when (status.error) {
            ErrorCode.NONE -> null
            ErrorCode.NOT_FOUND -> stringResource(R.string.err_not_found)
            ErrorCode.TOKEN_UNREADABLE -> stringResource(R.string.err_token)
            ErrorCode.NO_USB -> stringResource(R.string.err_no_usb)
            ErrorCode.NO_WIFI -> stringResource(R.string.err_no_wifi)
            ErrorCode.NO_ROUTE -> stringResource(R.string.err_no_route)
            ErrorCode.CONNECTION_LOST -> stringResource(R.string.err_lost, status.errorDetail ?: "")
        }
        if (status.phase == Phase.AUTH_FAILED) Text(stringResource(R.string.phase_auth_failed), color = DockColors.Danger, style = MaterialTheme.typography.bodyMedium)
        if (error != null) Text(error, color = DockColors.Warn, style = MaterialTheme.typography.bodyMedium)
        if (status.usbAvailable && status.transport != TransportKind.USB) SubText(stringResource(R.string.usb_available_hint))
        if (status.phase == Phase.AUTH_FAILED) TextButton(onClick = onRepair) { Text(stringResource(R.string.add_computer)) }
        else if (status.phase == Phase.ERROR) TextButton(onClick = onRetry) { Text(stringResource(R.string.phase_connecting)) }
    }
}

// ------------------------------------------------------------------ głośność

@Composable
internal fun VolumeCard(vm: DashboardViewModel, volume: app.handdeck.core.protocol.VolumeState?, allowed: Boolean, loadingPerms: Boolean, options: Map<String, String> = emptyMap()) {
    val minimal = options["layout"] == "minimal"
    DockCard(title = if (minimal) null else stringResource(R.string.volume)) {
        when {
            !allowed && !loadingPerms -> SubText(stringResource(R.string.no_permission))
            volume == null -> SubText(stringResource(R.string.waiting_data))
            !volume.available -> SubText(stringResource(R.string.unavailable))
            else -> {
                var dragging by remember { mutableStateOf(false) }
                var local by remember { mutableFloatStateOf(volume.level.toFloat()) }
                var lastSent by remember { mutableLongStateOf(0L) }
                LaunchedEffect(volume.level) { if (!dragging) local = volume.level.toFloat() }
                Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(4.dp)) {
                    IconButton(onClick = { vm.setVolume(null, !volume.muted) }) {
                        Icon(
                            if (volume.muted) Icons.AutoMirrored.Filled.VolumeOff else Icons.AutoMirrored.Filled.VolumeUp,
                            stringResource(if (volume.muted) R.string.unmute else R.string.mute),
                            tint = if (volume.muted) DockColors.Danger else DockColors.Text,
                        )
                    }
                    DockSlider(
                        value = local,
                        onValueChange = {
                            dragging = true
                            local = it
                            val now = System.currentTimeMillis()
                            if (now - lastSent > 80) { lastSent = now; vm.setVolume(it.toInt(), null) }
                        },
                        onValueChangeFinished = { dragging = false; vm.setVolume(local.toInt(), null) },
                        valueRange = 0f..100f,
                        modifier = Modifier.weight(1f),
                    )
                    Text("${local.toInt()}%", Modifier.width(44.dp), color = DockColors.Text, style = MaterialTheme.typography.labelLarge)
                }
                if (app.handdeck.dash.WidgetFields.shown(options, "show_device")) volume.deviceName?.let { SubText(it) }
            }
        }
    }
}

// ------------------------------------------------------------------ multimedia

private fun formatTime(ms: Long): String {
    val s = (ms / 1000).coerceAtLeast(0)
    return if (s >= 3600) String.format(Locale.US, "%d:%02d:%02d", s / 3600, (s / 60) % 60, s % 60)
    else String.format(Locale.US, "%d:%02d", s / 60, s % 60)
}

@Composable
internal fun MediaCard(vm: DashboardViewModel, media: MediaState?, art: androidx.compose.ui.graphics.ImageBitmap?, allowed: Boolean, loadingPerms: Boolean, options: Map<String, String> = emptyMap()) {
    fun on(key: String) = app.handdeck.dash.WidgetFields.shown(options, key)
    val player = options["layout"] == "player"
    DockCard(title = if (player) null else stringResource(R.string.media), scroll = !player) {
        when {
            !allowed && !loadingPerms -> SubText(stringResource(R.string.no_permission))
            media == null -> SubText(stringResource(R.string.waiting_data))
            !media.hasSession -> SubText(stringResource(R.string.nothing_playing))
            player -> NowPlayingPlayer(vm, media, art, ::on)
            else -> {
                Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                    if (on("show_art")) {
                        Box(
                            Modifier.size(96.dp).clip(RoundedCornerShape(14.dp)).background(DockColors.Surface),
                            contentAlignment = Alignment.Center,
                        ) {
                            if (art != null) Image(art, null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
                            else Icon(Icons.Filled.MusicNote, null, tint = DockColors.SubText, modifier = Modifier.size(40.dp))
                        }
                    }
                    Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                        Text(media.title ?: "–", style = MaterialTheme.typography.titleMedium, color = DockColors.Text, maxLines = 2)
                        if (on("show_artist")) media.artist?.let { Text(it, color = DockColors.Text, style = MaterialTheme.typography.bodyMedium, maxLines = 1) }
                        if (on("show_album")) media.album?.let { SubText(it) }
                        if (on("show_source")) media.source?.let { SubText(stringResource(R.string.from_source, it)) }
                    }
                }
                if (on("show_seek")) SeekBar(vm, media)
                MediaTransport(vm, media, compact = true)
            }
        }
    }
}

/** Układ odtwarzacza: pion = okładka nad sterowaniem; poziom = okładka | meta+seek+transport. */
@Composable
internal fun NowPlayingPlayer(
    vm: DashboardViewModel,
    media: MediaState,
    art: androidx.compose.ui.graphics.ImageBitmap?,
    on: (String) -> Boolean,
) {
    BoxWithConstraints(Modifier.fillMaxSize()) {
        val landscape = maxWidth > maxHeight * 1.05f
        if (landscape) {
            Row(
                Modifier.fillMaxSize().padding(horizontal = 8.dp, vertical = 4.dp),
                horizontalArrangement = Arrangement.spacedBy(20.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                if (on("show_art")) {
                    Box(Modifier.weight(0.42f).fillMaxHeight(), contentAlignment = Alignment.Center) {
                        AlbumArt(art, sideFraction = 0.92f)
                    }
                }
                Column(
                    Modifier.weight(0.58f).fillMaxHeight(),
                    verticalArrangement = Arrangement.SpaceEvenly,
                    horizontalAlignment = Alignment.CenterHorizontally,
                ) {
                    NowPlayingMeta(media, on, centered = true)
                    if (on("show_seek")) SeekBar(vm, media)
                    MediaTransport(vm, media, compact = false)
                }
            }
        } else {
            Column(
                Modifier.fillMaxSize(),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.SpaceBetween,
            ) {
                Spacer(Modifier.height(8.dp))
                if (on("show_art")) {
                    Box(Modifier.fillMaxWidth().weight(1f, fill = true), contentAlignment = Alignment.Center) {
                        AlbumArt(art, sideFraction = 0.94f)
                    }
                }
                NowPlayingMeta(media, on, centered = true)
                if (on("show_seek")) {
                    Column(Modifier.fillMaxWidth().padding(horizontal = 4.dp, vertical = 10.dp)) { SeekBar(vm, media) }
                }
                MediaTransport(vm, media, compact = false)
                Spacer(Modifier.height(8.dp))
            }
        }
    }
}

@Composable
private fun AlbumArt(art: androidx.compose.ui.graphics.ImageBitmap?, sideFraction: Float) {
    BoxWithConstraints(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
        val side = minOf(maxWidth, maxHeight) * sideFraction
        Box(
            Modifier
                .size(side)
                .clip(RoundedCornerShape(24.dp))
                .background(DockColors.Accent.copy(alpha = 0.18f))
                .padding(3.dp)
                .clip(RoundedCornerShape(22.dp))
                .background(DockColors.Surface),
            contentAlignment = Alignment.Center,
        ) {
            if (art != null) Image(art, null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
            else Icon(Icons.Filled.MusicNote, null, tint = DockColors.SubText, modifier = Modifier.size(72.dp))
        }
    }
}

@Composable
private fun NowPlayingMeta(media: MediaState, on: (String) -> Boolean, centered: Boolean) {
    Column(
        Modifier.fillMaxWidth().padding(horizontal = 8.dp),
        horizontalAlignment = if (centered) Alignment.CenterHorizontally else Alignment.Start,
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        Text(media.title ?: "–", style = MaterialTheme.typography.headlineSmall, color = DockColors.Text, maxLines = 2)
        if (on("show_artist")) {
            Text(media.artist ?: "–", style = MaterialTheme.typography.titleMedium, color = DockColors.SubText, maxLines = 1)
        }
        if (on("show_album")) media.album?.let { SubText(it) }
        if (on("show_source")) media.source?.let { SubText(stringResource(R.string.from_source, it)) }
    }
}

@Composable
private fun MediaTransport(vm: DashboardViewModel, media: MediaState, compact: Boolean) {
    val skip = if (compact) 32.dp else 38.dp
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceEvenly, verticalAlignment = Alignment.CenterVertically) {
        IconButton(onClick = { vm.mediaCommand(MediaCommands.PREVIOUS) }, enabled = media.canPrevious) {
            Icon(Icons.Filled.SkipPrevious, stringResource(R.string.previous), Modifier.size(skip), tint = DockColors.Text)
        }
        IconButton(
            onClick = { vm.mediaCommand(MediaCommands.TOGGLE) },
            enabled = media.canPlayPause,
            modifier = Modifier
                .size(if (compact) 64.dp else 72.dp)
                .background(DockColors.Surface.copy(alpha = 0.95f), CircleShape),
        ) {
            Icon(
                if (media.isPlaying) Icons.Filled.Pause else Icons.Filled.PlayArrow,
                stringResource(R.string.play_pause),
                Modifier.size(if (compact) 36.dp else 42.dp),
                tint = DockColors.Text,
            )
        }
        IconButton(onClick = { vm.mediaCommand(MediaCommands.NEXT) }, enabled = media.canNext) {
            Icon(Icons.Filled.SkipNext, stringResource(R.string.next), Modifier.size(skip), tint = DockColors.Text)
        }
    }
}

@Composable
private fun SeekBar(vm: DashboardViewModel, media: MediaState) {
    val playing = media.isPlaying
    val now by produceState(System.currentTimeMillis(), playing, media.updatedAtMs) {
        value = System.currentTimeMillis()
        while (playing) {
            delay(500)
            value = System.currentTimeMillis()
        }
    }
    val duration = media.durationMs
    val position = if (playing) (media.positionMs + (now + vm.clockOffsetMs - media.updatedAtMs)).coerceIn(0, duration.coerceAtLeast(0)) else media.positionMs
    var dragging by remember { mutableStateOf(false) }
    var dragValue by remember { mutableFloatStateOf(0f) }
    val shown = if (dragging) dragValue else position.toFloat()
    val max = duration.coerceAtLeast(1).toFloat()

    Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
        DockSlider(
            value = shown.coerceIn(0f, max),
            onValueChange = { dragging = true; dragValue = it },
            onValueChangeFinished = { dragging = false; vm.mediaCommand(MediaCommands.SEEK, dragValue.toLong()) },
            valueRange = 0f..max,
            enabled = media.canSeek,
            trackHeight = 3.dp,
            thumbSize = 11.dp,
        )
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
            SubText(formatTime(shown.toLong()))
            SubText(formatTime(duration))
        }
    }
}

// ------------------------------------------------------------------ statystyki

@Composable
internal fun CpuCard(stats: StatsSnapshot?, allowed: Boolean, loadingPerms: Boolean, options: Map<String, String> = emptyMap()) {
    val na = stringResource(R.string.unavailable)
    fun on(key: String) = app.handdeck.dash.WidgetFields.shown(options, key)
    val hero = options["layout"] == "hero"
    DockCard(title = if (hero) null else stringResource(R.string.cpu)) {
        when {
            !allowed && !loadingPerms -> SubText(stringResource(R.string.no_permission))
            stats == null -> SubText(stringResource(R.string.waiting_data))
            else -> {
                if (!hero && on("show_name")) stats.cpu.name?.let { SubText(it) }
                val usage = stats.cpu.usagePercent
                if (on("show_usage")) {
                    Text(
                        usage?.let { String.format(Locale.US, if (hero) "%.0f%%" else "%.1f%%", it) } ?: na,
                        style = if (hero) MaterialTheme.typography.displaySmall else MaterialTheme.typography.headlineMedium,
                        color = DockColors.Text,
                    )
                    if (hero) Text(stringResource(R.string.cpu), style = MaterialTheme.typography.labelLarge, color = DockColors.SubText)
                }
                if (on("show_bar")) {
                    DockMeter(((usage ?: 0.0) / 100.0).toFloat(), DockColors.Accent)
                }
                if (on("show_temp")) MetricRow(stringResource(R.string.temperature), stats.cpu.temperatureC?.let { String.format(Locale.US, "%.1f °C", it) } ?: na)
                if (on("show_clock")) MetricRow(stringResource(R.string.clock), stats.cpu.clockMhz?.let { String.format(Locale.US, "%.0f MHz", it) } ?: na)
                if (on("show_power")) MetricRow(stringResource(R.string.power), stats.cpu.powerW?.let { String.format(Locale.US, "%.1f W", it) } ?: na)
                if (on("show_cores") && stats.cpu.coreUsage.isNotEmpty()) {
                    SubText(stringResource(R.string.cores))
                    CoreBars(stats.cpu.coreUsage)
                }
            }
        }
    }
}

@Composable
internal fun RamCard(stats: StatsSnapshot?, allowed: Boolean, loadingPerms: Boolean, options: Map<String, String> = emptyMap()) {
    val na = stringResource(R.string.unavailable)
    fun on(key: String) = app.handdeck.dash.WidgetFields.shown(options, key)
    val hero = options["layout"] == "hero"
    DockCard(title = if (hero) null else stringResource(R.string.ram)) {
        val ram = stats?.ram
        if (stats == null || !allowed) SubText(if (!allowed && !loadingPerms) stringResource(R.string.no_permission) else stringResource(R.string.waiting_data))
        else {
            val total = ram?.totalBytes
            val used = ram?.usedBytes
            if (total != null && used != null && ram.usagePercent != null) {
                if (on("show_usage")) {
                    Text(
                        String.format(Locale.US, if (hero) "%.0f%%" else "%.1f%%", ram.usagePercent),
                        style = if (hero) MaterialTheme.typography.displaySmall else MaterialTheme.typography.headlineMedium,
                        color = DockColors.Text,
                    )
                    if (hero) Text(stringResource(R.string.ram), style = MaterialTheme.typography.labelLarge, color = DockColors.SubText)
                }
                if (on("show_bar")) DockMeter((ram.usagePercent / 100.0).toFloat(), DockColors.Accent2)
                if (on("show_detail")) {
                    SubText(stringResource(R.string.used_total, gb(used), gb(total)))
                    ram.availableBytes?.let { MetricRow(stringResource(R.string.ram_available), gb(it)) }
                }
            } else Text(na, color = DockColors.SubText)
            if (on("show_uptime")) MetricRow(stringResource(R.string.uptime), formatUptime(stats.uptimeSeconds))
        }
    }
}

private fun gb(bytes: Long) = String.format(Locale.US, "%.1f GB", bytes / 1073741824.0)

private fun formatUptime(seconds: Long): String {
    val d = seconds / 86400
    val h = (seconds / 3600) % 24
    val m = (seconds / 60) % 60
    return if (d > 0) "${d}d ${h}h ${m}m" else "${h}h ${m}m"
}

@Composable
private fun MetricRow(label: String, value: String) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
        SubText(label)
        Text(value, color = if (value == stringResource(R.string.unavailable)) DockColors.SubText else DockColors.Text, style = MaterialTheme.typography.bodyMedium)
    }
}

@Composable
private fun CoreBars(cores: List<Double>) {
    Row(Modifier.fillMaxWidth().height(48.dp), horizontalArrangement = Arrangement.spacedBy(3.dp), verticalAlignment = Alignment.Bottom) {
        cores.forEach { u ->
            Box(Modifier.weight(1f).fillMaxHeight().clip(RoundedCornerShape(3.dp)).background(DockColors.Surface), contentAlignment = Alignment.BottomCenter) {
                Box(Modifier.fillMaxWidth().fillMaxHeight((u / 100.0).toFloat().coerceIn(0.03f, 1f)).background(Color(0xFF19D3C5)))
            }
        }
    }
}
