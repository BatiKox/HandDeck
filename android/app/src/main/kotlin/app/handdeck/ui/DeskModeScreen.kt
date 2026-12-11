package app.handdeck.ui

import android.app.Activity
import android.content.pm.ActivityInfo
import android.view.WindowManager
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.pager.HorizontalPager
import androidx.compose.foundation.pager.rememberPagerState
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Close
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.handdeck.R
import app.handdeck.dash.DeskLogic
import app.handdeck.dash.GridEngine
import java.time.LocalTime

/**
 * Tryb biurkowy/nocny: pełny ekran, ekran nie gaśnie, ukryte paski systemowe, automatyczne przyciemnianie po bezczynności,
 * jasność wg harmonogramu nocnego oraz przesuwanie zawartości co minutę (ochrona OLED przed wypaleniem).
 * Wszystkie zmiany okna są cofane po wyjściu z trybu.
 */
@Composable
fun DeskModeScreen(vm: DashboardViewModel, cfg: ConfigViewModel, onExit: () -> Unit, onRepair: () -> Unit) {
    val config by cfg.config.collectAsStateWithLifecycle()
    val desk = config.desk
    val view = LocalView.current
    val context = LocalContext.current
    val activity = context as? Activity
    val now by rememberNow(1000)
    var lastTouch by remember { mutableLongStateOf(System.currentTimeMillis()) }

    // dane potrzebne widgetom
    DisposableEffect(Unit) {
        vm.setStatsWanted(true); vm.setMixerWanted(true); vm.setDevicesWanted(true); vm.setMacrosWanted(true)
        onDispose { vm.setStatsWanted(false); vm.setMixerWanted(false); vm.setDevicesWanted(false); vm.setMacrosWanted(false) }
    }
    LaunchedEffect(config.statsIntervalMs) { vm.setStatsInterval(config.statsIntervalMs) }

    // okno: ekran włączony, orientacja, paski systemowe
    DisposableEffect(desk.keepScreenOn, desk.landscape, desk.hideBars) {
        val window = activity?.window
        if (window != null) {
            if (desk.keepScreenOn) window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
            val controller = WindowCompat.getInsetsController(window, view)
            if (desk.hideBars) {
                controller.systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
                controller.hide(WindowInsetsCompat.Type.systemBars())
            }
            if (desk.landscape) activity.requestedOrientation = ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE
        }
        onDispose {
            if (window != null) {
                window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
                WindowCompat.getInsetsController(window, view).show(WindowInsetsCompat.Type.systemBars())
                val attrs = window.attributes
                attrs.screenBrightness = WindowManager.LayoutParams.BRIGHTNESS_OVERRIDE_NONE
                window.attributes = attrs
            }
            activity?.requestedOrientation = ActivityInfo.SCREEN_ORIENTATION_UNSPECIFIED
        }
    }

    // jasność: dzień / noc / przyciemnienie po bezczynności
    val idle = (System.currentTimeMillis() - lastTouch) / 1000
    val dimmed = desk.autoDim && idle >= desk.dimAfterSeconds
    val brightness = DeskLogic.brightness(desk, LocalTime.of(now.hour, now.minute), dimmed)
    LaunchedEffect(brightness) {
        activity?.window?.let { w ->
            val attrs = w.attributes
            attrs.screenBrightness = brightness.coerceIn(0.01f, 1f)
            w.attributes = attrs
        }
    }

    val profile = desk.profileId?.let { id -> config.profiles.firstOrNull { it.id == id } } ?: config.activeProfile
    val (ox, oy) = if (desk.burnInProtection) DeskLogic.burnInOffset(System.currentTimeMillis() / 60_000, 10) else (0 to 0)

    BoxWithConstraints(
        Modifier.fillMaxSize()
            .pointerInput(Unit) {
                // każdy dotyk wybudza ekran (przejście Initial – nie przechwytuje zdarzeń widgetom)
                awaitPointerEventScope {
                    while (true) { awaitPointerEvent(PointerEventPass.Initial); lastTouch = System.currentTimeMillis() }
                }
            },
    ) {
        val landscape = maxWidth > maxHeight
        val pages = (if (landscape) profile.landscape else profile.portrait).pages
        val pager = rememberPagerState { pages.size }
        val status by vm.status.collectAsStateWithLifecycle()
        val stats by vm.stats.collectAsStateWithLifecycle()
        Column(Modifier.fillMaxSize().offset(ox.dp, oy.dp)) {
            Box(Modifier.weight(1f).fillMaxSize()) {
                HorizontalPager(pager, Modifier.fillMaxSize(), key = { pages.getOrNull(it)?.id ?: it }) { index ->
                    GridPage(
                        page = pages[index],
                        cols = GridEngine.columns(landscape, config.theme.grid == "fine"),
                        editing = false, profile = profile, landscape = landscape,
                        vm = vm, cfg = cfg, onRepair = onRepair, onOptions = {},
                        boardScale = config.theme.boardScale,
                    )
                }
                IconButton(onClick = onExit, modifier = Modifier.align(Alignment.TopEnd).padding(4.dp).size(40.dp)) {
                    Icon(Icons.Filled.Close, stringResource(R.string.desk_exit), tint = Color.White.copy(alpha = 0.55f))
                }
            }
            if (config.theme.systemStrip) {
                SystemStatusStrip(status = status, stats = stats)
            }
        }
    }
}
