package app.handdeck.ui

import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Slider
import androidx.compose.material3.SliderDefaults
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TimePicker
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.material3.rememberTimePickerState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.handdeck.R
import app.handdeck.dash.AppConfig
import app.handdeck.dash.ConfigIO
import app.handdeck.dash.DeskLogic
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.util.Locale

private val ACCENTS = listOf("#19D3C5", "#4C8DFF", "#A06BFF", "#FF5C8A", "#FF8A3D", "#FFC83D", "#4CD964", "#E0E0E0")
private val HEX = Regex("^#[0-9A-Fa-f]{6}$")

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun AppearanceScreen(cfg: ConfigViewModel, onBack: () -> Unit) {
    val config by cfg.config.collectAsStateWithLifecycle()
    val snackbar = remember { SnackbarHostState() }
    val scope = rememberCoroutineScope()
    val context = LocalContext.current
    val t = config.theme
    val d = config.desk
    val msgImported = stringResource(R.string.import_ok)
    val msgInvalid = stringResource(R.string.import_invalid)
    val msgPhoto = stringResource(R.string.photo_failed)
    val msgSaved = stringResource(R.string.export_ok)

    val photo = rememberLauncherForActivityResult(ActivityResultContracts.PickVisualMedia()) { uri ->
        if (uri != null) cfg.importBackground(uri) { ok -> if (!ok) scope.launch { snackbar.showSnackbar(msgPhoto) } }
    }
    val export = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/json")) { uri ->
        if (uri != null) scope.launch {
            val json = cfg.exportJson()
            withContext(Dispatchers.IO) { context.contentResolver.openOutputStream(uri)?.use { it.write(json.toByteArray(Charsets.UTF_8)) } }
            snackbar.showSnackbar(msgSaved)
        }
    }
    val import = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
        if (uri != null) scope.launch {
            // czytamy z limitem rozmiaru – plik zewnętrzny nie może wyczerpać pamięci
            val text = withContext(Dispatchers.IO) {
                context.contentResolver.openInputStream(uri)?.use { s ->
                    val out = java.io.ByteArrayOutputStream()
                    val buf = ByteArray(8192)
                    var total = 0
                    while (true) {
                        val n = s.read(buf)
                        if (n < 0) break
                        total += n
                        if (total > ConfigIO.MAX_IMPORT_BYTES) return@use null
                        out.write(buf, 0, n)
                    }
                    String(out.toByteArray(), Charsets.UTF_8)
                }
            }
            if (text == null) snackbar.showSnackbar(msgInvalid)
            else cfg.importJson(text) { r -> scope.launch { snackbar.showSnackbar(if (r is ConfigIO.ImportResult.Ok) msgImported else msgInvalid) } }
        }
    }

    Scaffold(
        containerColor = DockColors.Screen,
        snackbarHost = { SnackbarHost(snackbar) },
        topBar = {
            TopAppBar(
                title = { Text(stringResource(R.string.appearance)) },
                navigationIcon = { IconButton(onClick = onBack) { Icon(Icons.AutoMirrored.Filled.ArrowBack, stringResource(R.string.back)) } },
                colors = TopAppBarDefaults.topAppBarColors(containerColor = DockColors.Screen),
            )
        },
    ) { padding ->
        Column(Modifier.fillMaxSize().padding(padding).verticalScroll(rememberScrollState()).padding(16.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
            DockCard(title = stringResource(R.string.theme_presets)) {
                SubText(stringResource(R.string.theme_presets_note))
                Chips(
                    listOf("minimal" to R.string.preset_minimal, "monitor" to R.string.preset_monitor, "desk" to R.string.preset_desk),
                    selected = "",
                ) { key -> cfg.applyPreset(key) }
            }
            DockCard(title = stringResource(R.string.theme)) {
                Chips(listOf("dark" to R.string.mode_dark, "light" to R.string.mode_light, "amoled" to R.string.mode_amoled), t.mode) { v -> cfg.setTheme { it.copy(mode = v) } }
                SubText(stringResource(R.string.accent))
                FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    ACCENTS.forEach { hex ->
                        Box(
                            Modifier.size(36.dp).background(ThemeColors.parse(hex, DockColors.Accent), CircleShape)
                                .border(if (hex.equals(t.accent, true)) 3.dp else 0.dp, DockColors.Text, CircleShape)
                                .clickable { cfg.setTheme { it.copy(accent = hex) } },
                        )
                    }
                }
                HexField(stringResource(R.string.hex_color), t.accent) { v -> cfg.setTheme { it.copy(accent = v) } }
                SwitchRow(stringResource(R.string.album_colors), t.albumColors) { v -> cfg.setTheme { it.copy(albumColors = v) } }
                SwitchRow(stringResource(R.string.album_ambient), t.albumAmbient) { v -> cfg.setTheme { it.copy(albumAmbient = v) } }
            }
            DockCard(title = stringResource(R.string.background)) {
                Chips(listOf("solid" to R.string.bg_solid, "gradient" to R.string.bg_gradient, "image" to R.string.bg_image), t.background) { v ->
                    if (v == "image" && t.backgroundImage == null) photo.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly))
                    else cfg.setTheme { it.copy(background = v) }
                }
                if (t.background == "gradient") {
                    HexField(stringResource(R.string.gradient_start), t.gradientStart) { v -> cfg.setTheme { it.copy(gradientStart = v) } }
                    HexField(stringResource(R.string.gradient_end), t.gradientEnd) { v -> cfg.setTheme { it.copy(gradientEnd = v) } }
                }
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedButton(onClick = { photo.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly)) }) { Text(stringResource(R.string.pick_photo)) }
                    if (t.backgroundImage != null) TextButton(onClick = { cfg.clearBackground() }) { Text(stringResource(R.string.remove_photo)) }
                }
            }
            DockCard(title = stringResource(R.string.widgets_style)) {
                SubText(stringResource(R.string.density))
                Chips(listOf("compact" to R.string.density_compact, "comfortable" to R.string.density_comfortable, "large" to R.string.density_large), t.density) { v -> cfg.setTheme { it.copy(density = v) } }
                SubText(stringResource(R.string.panel_style))
                Chips(listOf("card" to R.string.panel_card, "soft" to R.string.panel_soft, "flat" to R.string.panel_flat), t.panelStyle) { v -> cfg.setTheme { it.copy(panelStyle = v) } }
                LabeledSlider(stringResource(R.string.widget_opacity), t.widgetOpacity, 0.2f..1f) { v -> cfg.setTheme { it.copy(widgetOpacity = v) } }
                SwitchRow(stringResource(R.string.glass), t.glass) { v -> cfg.setTheme { it.copy(glass = v) } }
                SubText(stringResource(R.string.font))
                Chips(listOf("default" to R.string.font_default, "sans" to R.string.font_sans, "serif" to R.string.font_serif, "mono" to R.string.font_mono, "cursive" to R.string.font_cursive), t.font) { v -> cfg.setTheme { it.copy(font = v) } }
                SubText(stringResource(R.string.shape))
                Chips(listOf("rounded" to R.string.shape_rounded, "pill" to R.string.shape_pill, "square" to R.string.shape_square), t.shape) { v -> cfg.setTheme { it.copy(shape = v) } }
                LabeledSlider(stringResource(R.string.ui_scale), t.uiScale, 0.8f..1.4f) { v -> cfg.setTheme { it.copy(uiScale = v) } }
            }
            DockCard(title = stringResource(R.string.dashboard)) {
                SubText(stringResource(R.string.hide_top_bar))
                Chips(listOf("never" to R.string.hide_bar_never, "scroll" to R.string.hide_bar_scroll, "always" to R.string.hide_bar_always), t.hideTopBar) { v -> cfg.setTheme { it.copy(hideTopBar = v) } }
                SubText(stringResource(R.string.connection_style))
                Chips(listOf("indicator" to R.string.conn_indicator, "widget" to R.string.conn_widget), t.connectionStyle) { v -> cfg.setTheme { it.copy(connectionStyle = v) } }
                SubText(stringResource(R.string.grid_density))
                Chips(listOf("normal" to R.string.grid_normal, "fine" to R.string.grid_fine), t.grid) { v -> cfg.setTheme { it.copy(grid = v) } }
                SubText(stringResource(R.string.grid_fine_note))
                SubText(stringResource(R.string.board_scale))
                Chips(
                    listOf("0.6" to 0, "0.75" to 0, "0.9" to 0, "1.0" to 0, "1.25" to 0),
                    selected = when (t.boardScale) {
                        0.6f -> "0.6"; 0.75f -> "0.75"; 0.9f -> "0.9"; 1.25f -> "1.25"; else -> "1.0"
                    },
                    labels = mapOf("0.6" to "60%", "0.75" to "75%", "0.9" to "90%", "1.0" to "100%", "1.25" to "125%"),
                ) { v -> cfg.setTheme { it.copy(boardScale = v.toFloat()) } }
                SubText(stringResource(R.string.board_scale_note))
                SwitchRow(stringResource(R.string.system_strip), t.systemStrip) { v -> cfg.setTheme { it.copy(systemStrip = v) } }
                SubText(stringResource(R.string.system_strip_note))
                SwitchRow(stringResource(R.string.hide_system_nav), t.hideSystemBars) { v -> cfg.setTheme { it.copy(hideSystemBars = v) } }
                SubText(stringResource(R.string.hide_system_nav_note))
                SubText(stringResource(R.string.stats_interval))
                Chips(listOf(250, 500, 1000, 2000, 5000).map { it.toString() to 0 }, config.statsIntervalMs.toString(), suffix = " ms") { v -> cfg.setStatsInterval(v.toInt()) }
                SubText(stringResource(R.string.stats_interval_note))
                SwitchRow(stringResource(R.string.lock_layout), config.locked) { cfg.setLocked(it) }
            }
            DeskCard(cfg, config)
            DockCard(title = stringResource(R.string.config_backup)) {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    Button(onClick = { export.launch("handdeck-layout.json") }) { Text(stringResource(R.string.export_config)) }
                    OutlinedButton(onClick = { import.launch(arrayOf("application/json", "text/plain", "application/octet-stream")) }) { Text(stringResource(R.string.import_config)) }
                }
                SubText(stringResource(R.string.config_backup_note))
            }
        }
    }
}

@Composable
private fun DeskCard(cfg: ConfigViewModel, config: AppConfig) {
    val d = config.desk
    var picker by remember { mutableStateOf<String?>(null) }
    DockCard(title = stringResource(R.string.desk_mode)) {
        SwitchRow(stringResource(R.string.keep_screen_on), d.keepScreenOn) { v -> cfg.setDesk { it.copy(keepScreenOn = v) } }
        SwitchRow(stringResource(R.string.desk_landscape), d.landscape) { v -> cfg.setDesk { it.copy(landscape = v) } }
        SwitchRow(stringResource(R.string.hide_bars), d.hideBars) { v -> cfg.setDesk { it.copy(hideBars = v) } }
        SwitchRow(stringResource(R.string.auto_on_charging), d.autoOnCharging) { v -> cfg.setDesk { it.copy(autoOnCharging = v) } }
        SubText(stringResource(R.string.desk_profile))
        Chips(listOf("" to R.string.desk_profile_active) + config.profiles.map { it.id to 0 }, d.profileId ?: "", labels = config.profiles.associate { it.id to it.name }) { v ->
            cfg.setDesk { it.copy(profileId = v.ifBlank { null }) }
        }
        SwitchRow(stringResource(R.string.auto_dim), d.autoDim) { v -> cfg.setDesk { it.copy(autoDim = v) } }
        if (d.autoDim) {
            Chips(listOf(15, 30, 60, 120, 300).map { it.toString() to 0 }, d.dimAfterSeconds.toString(), suffix = " s") { v -> cfg.setDesk { it.copy(dimAfterSeconds = v.toInt()) } }
            LabeledSlider(stringResource(R.string.dim_level), d.dimLevel, 0.01f..0.6f) { v -> cfg.setDesk { it.copy(dimLevel = v) } }
        }
        LabeledSlider(stringResource(R.string.day_brightness), d.dayBrightness, 0.05f..1f) { v -> cfg.setDesk { it.copy(dayBrightness = v) } }
        SwitchRow(stringResource(R.string.night_mode), d.nightEnabled) { v -> cfg.setDesk { it.copy(nightEnabled = v) } }
        if (d.nightEnabled) {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedButton(onClick = { picker = "start" }) { Text(stringResource(R.string.night_from, d.nightStart)) }
                OutlinedButton(onClick = { picker = "end" }) { Text(stringResource(R.string.night_to, d.nightEnd)) }
            }
            LabeledSlider(stringResource(R.string.night_brightness), d.nightBrightness, 0.01f..0.5f) { v -> cfg.setDesk { it.copy(nightBrightness = v) } }
        }
        SwitchRow(stringResource(R.string.burn_in), d.burnInProtection) { v -> cfg.setDesk { it.copy(burnInProtection = v) } }
        SubText(stringResource(R.string.desk_note))
    }
    picker?.let { which ->
        val time = DeskLogic.parseTime(if (which == "start") d.nightStart else d.nightEnd)
        TimeDialog(time.hour, time.minute, onDismiss = { picker = null }) { h, m ->
            val text = String.format(Locale.US, "%02d:%02d", h, m)
            cfg.setDesk { if (which == "start") it.copy(nightStart = text) else it.copy(nightEnd = text) }
            picker = null
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun TimeDialog(hour: Int, minute: Int, onDismiss: () -> Unit, onOk: (Int, Int) -> Unit) {
    val state = rememberTimePickerState(hour, minute, true)
    AlertDialog(
        onDismissRequest = onDismiss,
        text = { TimePicker(state) },
        confirmButton = { TextButton(onClick = { onOk(state.hour, state.minute) }) { Text(stringResource(R.string.save)) } },
        dismissButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.cancel)) } },
    )
}

/** Rząd wyborów jednokrotnych; [labels] lub zasób tekstowy (0 = pokaż klucz z [suffix]). */
@Composable
private fun Chips(items: List<Pair<String, Int>>, selected: String, labels: Map<String, String> = emptyMap(), suffix: String = "", onSelect: (String) -> Unit) {
    FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        items.forEach { (key, res) ->
            FilterChip(
                selected = key == selected,
                onClick = { onSelect(key) },
                label = { Text(if (res != 0) stringResource(res) else (labels[key] ?: (key + suffix))) },
            )
        }
    }
}

@Composable
private fun HexField(label: String, value: String, onValid: (String) -> Unit) {
    var text by remember(value) { mutableStateOf(value) }
    OutlinedTextField(
        text,
        { text = it.take(7); if (HEX.matches(text)) onValid(text.uppercase(Locale.US)) },
        label = { Text(label) },
        singleLine = true,
        isError = !HEX.matches(text),
        modifier = Modifier.fillMaxWidth(),
    )
}

@Composable
private fun LabeledSlider(label: String, value: Float, range: ClosedFloatingPointRange<Float>, onDone: (Float) -> Unit) {
    var local by remember(value) { mutableFloatStateOf(value) }
    Column {
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
            Text(label, color = DockColors.Text, style = MaterialTheme.typography.bodyMedium)
            SubText(String.format(Locale.US, "%.2f", local))
        }
        Slider(
            value = local, onValueChange = { local = it }, onValueChangeFinished = { onDone(local) }, valueRange = range,
            colors = SliderDefaults.colors(thumbColor = DockColors.Accent, activeTrackColor = DockColors.Accent),
        )
    }
}
