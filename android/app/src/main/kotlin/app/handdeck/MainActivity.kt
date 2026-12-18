package app.handdeck

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.saveable.listSaver
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.runtime.toMutableStateList
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asAndroidBitmap
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.core.content.ContextCompat
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import androidx.palette.graphics.Palette
import app.handdeck.ui.AppearanceScreen
import app.handdeck.ui.ComputersScreen
import app.handdeck.ui.ComputersViewModel
import app.handdeck.ui.ConfigViewModel
import app.handdeck.ui.DashboardViewModel
import app.handdeck.ui.DeskModeScreen
import app.handdeck.ui.DockBackground
import app.handdeck.ui.HandDeckTheme
import app.handdeck.ui.Factory
import app.handdeck.ui.PairScreen
import app.handdeck.ui.PairViewModel
import app.handdeck.ui.PlayerOnlyScreen
import app.handdeck.ui.SettingsScreen
import app.handdeck.ui.SettingsViewModel
import app.handdeck.ui.WidgetDashboardScreen
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent { AppRoot() }
    }
}

private const val ROUTE_COMPUTERS = "computers"
private const val ROUTE_PAIR = "pair"
private const val ROUTE_SETTINGS = "settings"
private const val ROUTE_APPEARANCE = "appearance"
private const val ROUTE_DESK = "desk"
private const val ROUTE_PLAYER = "player"
private const val ROUTE_DASH = "dash:"

@Composable
private fun AppRoot() {
    val context = LocalContext.current
    val container = remember { (context.applicationContext as HandDeckApp).container }
    val stack = rememberSaveable(saver = listSaver(save = { it.toList() }, restore = { it.toMutableStateList() })) {
        mutableListOf(ROUTE_COMPUTERS).toMutableStateList()
    }
    var autoOpened by rememberSaveable { mutableStateOf(false) }

    val computersVm: ComputersViewModel = viewModel(factory = Factory(container) { ComputersViewModel(it) })
    val pairVm: PairViewModel = viewModel(factory = Factory(container) { PairViewModel(it) })
    val dashVm: DashboardViewModel = viewModel(factory = Factory(container) { DashboardViewModel(it) })
    val settingsVm: SettingsViewModel = viewModel(factory = Factory(container) { SettingsViewModel(it) })
    val cfgVm: ConfigViewModel = viewModel(factory = Factory(container) { ConfigViewModel(it) })

    val config by cfgVm.config.collectAsStateWithLifecycle()
    val art by dashVm.art.collectAsStateWithLifecycle()
    val theme = config.theme

    // kolor akcentu z okładki albumu (opcjonalnie) i tło ze zdjęcia użytkownika
    val albumAccent by produceState<Color?>(null, art, theme.albumColors) {
        value = if (theme.albumColors && art != null) accentFromArt(art!!) else null
    }
    val backgroundImage by produceState<ImageBitmap?>(null, theme.backgroundImage, theme.background) {
        value = if (theme.background == "image") container.backgrounds.load(theme.backgroundImage) else null
    }

    // Przy starcie aplikacji wracamy do ostatnio używanego komputera.
    LaunchedEffect(Unit) {
        if (!autoOpened) {
            autoOpened = true
            computersVm.lastComputerId()?.let {
                computersVm.connect(it)
                stack.add(ROUTE_DASH + it)
            }
        }
    }

    // Opcjonalnie: po podłączeniu ładowarki (gdy aplikacja jest na pierwszym planie) włącz tryb biurkowy.
    val autoDesk by rememberUpdatedState(config.desk.autoOnCharging)
    DisposableEffect(Unit) {
        val receiver = object : BroadcastReceiver() {
            override fun onReceive(c: Context, intent: Intent) {
                if (autoDesk && stack.last().startsWith(ROUTE_DASH)) stack.add(ROUTE_DESK)
            }
        }
        ContextCompat.registerReceiver(context, receiver, IntentFilter(Intent.ACTION_POWER_CONNECTED), ContextCompat.RECEIVER_NOT_EXPORTED)
        onDispose { context.unregisterReceiver(receiver) }
    }

    BackHandler(enabled = stack.size > 1) { stack.removeAt(stack.lastIndex) }

    HandDeckTheme(theme, albumAccent) {
        DockBackground(theme, backgroundImage, albumArt = art, ambientAccent = albumAccent) {
            val route = stack.last()
            when {
                route == ROUTE_COMPUTERS -> ComputersScreen(
                    computersVm,
                    onOpen = { id -> computersVm.connect(id); stack.add(ROUTE_DASH + id) },
                    onAdd = { pairVm.reset(); stack.add(ROUTE_PAIR) },
                    onSettings = { stack.add(ROUTE_SETTINGS) },
                )
                route == ROUTE_PAIR -> PairScreen(
                    pairVm,
                    onBack = { stack.removeAt(stack.lastIndex) },
                    onPaired = { id ->
                        pairVm.reset()
                        pairVm.startConnection(id)
                        stack.clear()
                        stack.add(ROUTE_COMPUTERS)
                        stack.add(ROUTE_DASH + id)
                    },
                )
                route == ROUTE_SETTINGS -> SettingsScreen(settingsVm, onBack = { stack.removeAt(stack.lastIndex) }, onAppearance = { stack.add(ROUTE_APPEARANCE) })
                route == ROUTE_APPEARANCE -> AppearanceScreen(cfgVm, onBack = { stack.removeAt(stack.lastIndex) })
                route == ROUTE_DESK -> DeskModeScreen(
                    dashVm, cfgVm,
                    onExit = { stack.removeAt(stack.lastIndex) },
                    onRepair = { pairVm.reset(); stack.add(ROUTE_PAIR) },
                )
                route == ROUTE_PLAYER -> PlayerOnlyScreen(
                    dashVm,
                    onExit = { stack.removeAt(stack.lastIndex) },
                )
                route.startsWith(ROUTE_DASH) -> WidgetDashboardScreen(
                    dashVm, cfgVm,
                    onBack = { dashVm.disconnect(); stack.removeAt(stack.lastIndex) },
                    onSettings = { stack.add(ROUTE_SETTINGS) },
                    onAppearance = { stack.add(ROUTE_APPEARANCE) },
                    onDesk = { stack.add(ROUTE_DESK) },
                    onPlayer = { stack.add(ROUTE_PLAYER) },
                    onRepair = { pairVm.reset(); stack.add(ROUTE_PAIR) },
                )
            }
            app.handdeck.ui.LayoutTransferDialog(container)
            RingingDialog(container)
        }
    }
}

/** Budzik/minutnik dzwoni, dopóki użytkownik go nie zatrzyma (działa tylko przy uruchomionej aplikacji – D23). */
@Composable
private fun RingingDialog(container: AppContainer) {
    val ringing by container.ringing.collectAsStateWithLifecycle()
    val event = ringing ?: return
    AlertDialog(
        onDismissRequest = {},
        title = { Text(stringResource(if (event.kind == "timer") R.string.timer_ring else R.string.alarm_ring)) },
        text = { if (event.label.isNotBlank()) Text(event.label) },
        confirmButton = { TextButton(onClick = { container.stopRinging() }) { Text(stringResource(R.string.stop)) } },
        dismissButton = {
            if (event.kind == "alarm") TextButton(onClick = { container.snoozeRinging() }) { Text(stringResource(R.string.snooze)) }
        },
    )
}

/** Najbardziej wyrazisty kolor okładki (Palette); null, gdy okładka nie ma użytecznych kolorów. */
private suspend fun accentFromArt(art: ImageBitmap): Color? = withContext(Dispatchers.Default) {
    runCatching {
        val bmp = art.asAndroidBitmap()
        val p = Palette.from(bmp).maximumColorCount(16).generate()
        val sw = p.vibrantSwatch ?: p.lightVibrantSwatch ?: p.dominantSwatch
        sw?.let { Color(it.rgb) }
    }.getOrNull()
}
