package app.handdeck.ui

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.Logout
import androidx.compose.material.icons.filled.Bedtime
import androidx.compose.material.icons.filled.CalendarMonth
import androidx.compose.material.icons.filled.Chat
import androidx.compose.material.icons.filled.Code
import androidx.compose.material.icons.filled.DesktopWindows
import androidx.compose.material.icons.filled.Download
import androidx.compose.material.icons.filled.Folder
import androidx.compose.material.icons.filled.Home
import androidx.compose.material.icons.filled.Keyboard
import androidx.compose.material.icons.filled.Lock
import androidx.compose.material.icons.filled.Mail
import androidx.compose.material.icons.filled.MusicNote
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material.icons.filled.PowerSettingsNew
import androidx.compose.material.icons.filled.Public
import androidx.compose.material.icons.filled.RestartAlt
import androidx.compose.material.icons.filled.RocketLaunch
import androidx.compose.material.icons.filled.ScreenshotMonitor
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material.icons.filled.SportsEsports
import androidx.compose.material.icons.filled.Star
import androidx.compose.material.icons.filled.Videocam
import androidx.compose.material.icons.filled.Work
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.handdeck.R
import app.handdeck.core.protocol.MacroButton
import app.handdeck.core.protocol.MacroCatalog
import app.handdeck.core.protocol.MacroRunOutcome

/** Mapowanie kluczy ikon z edytora makr (komputer) na ikony Material. Nieznany klucz = gwiazdka. */
object MacroIcons {
    val keys = listOf(
        "star", "launch", "folder", "web", "keyboard", "lock", "logout", "sleep", "power", "restart", "desktop", "screenshot",
        "music", "play", "game", "code", "mail", "chat", "video", "settings", "home", "work", "download", "calendar",
    )

    fun vector(key: String): ImageVector = when (key) {
        "launch" -> Icons.Filled.RocketLaunch
        "folder" -> Icons.Filled.Folder
        "web" -> Icons.Filled.Public
        "keyboard" -> Icons.Filled.Keyboard
        "lock" -> Icons.Filled.Lock
        "logout" -> Icons.AutoMirrored.Filled.Logout
        "sleep" -> Icons.Filled.Bedtime
        "power" -> Icons.Filled.PowerSettingsNew
        "restart" -> Icons.Filled.RestartAlt
        "desktop" -> Icons.Filled.DesktopWindows
        "screenshot" -> Icons.Filled.ScreenshotMonitor
        "music" -> Icons.Filled.MusicNote
        "play" -> Icons.Filled.PlayArrow
        "game" -> Icons.Filled.SportsEsports
        "code" -> Icons.Filled.Code
        "mail" -> Icons.Filled.Mail
        "chat" -> Icons.Filled.Chat
        "video" -> Icons.Filled.Videocam
        "settings" -> Icons.Filled.Settings
        "home" -> Icons.Filled.Home
        "work" -> Icons.Filled.Work
        "download" -> Icons.Filled.Download
        "calendar" -> Icons.Filled.CalendarMonth
        else -> Icons.Filled.Star
    }

    /** Kolor "#RRGGBB" z komputera; niepoprawny → kolor akcentu (telefon nie ufa danym bez walidacji). */
    fun parseColor(hex: String, fallback: Color): Color = ThemeColors.parse(hex, fallback)
}

/** Makra: profile (chipy), przyciski i foldery. Dotknięcie uruchamia makro na komputerze; groźne akcje wymagają potwierdzenia. */
@OptIn(ExperimentalLayoutApi::class, ExperimentalMaterial3Api::class)
@Composable
fun MacrosCard(
    vm: DashboardViewModel,
    catalog: MacroCatalog?,
    icons: Map<String, ImageBitmap>,
    status: DashboardViewModel.MacroRunUi?,
    allowed: Boolean,
    loadingPerms: Boolean,
) {
    var profileId by rememberSaveable { mutableStateOf<String?>(null) }
    var openFolderId by rememberSaveable { mutableStateOf<String?>(null) }
    var pending by remember { mutableStateOf<MacroButton?>(null) }
    var pickFor by remember { mutableStateOf<Pair<MacroButton, Boolean>?>(null) }

    DockCard(title = stringResource(R.string.macros)) {
        when {
            !allowed && !loadingPerms -> SubText(stringResource(R.string.macros_no_permission))
            catalog == null -> SubText(stringResource(R.string.waiting_data))
            !catalog.enabled -> SubText(stringResource(R.string.macros_disabled))
            catalog.profiles.isEmpty() -> SubText(stringResource(R.string.macros_empty))
            else -> {
                val profile = catalog.profiles.firstOrNull { it.id == profileId } ?: catalog.profiles.first()
                if (catalog.profiles.size > 1) {
                    LazyRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        items(catalog.profiles, key = { it.id }) { p ->
                            FilterChip(selected = p.id == profile.id, onClick = { profileId = p.id; openFolderId = null }, label = { Text(p.name) })
                        }
                    }
                }
                FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    profile.buttons.forEach { b -> Tile(b.name, b.iconKey, b.color, b.iconId?.let { icons[it] }) { onTap(vm, b, { pending = it }, { pickFor = it to false }) } }
                    profile.folders.forEach { f ->
                        Tile(f.name, f.iconKey, f.color, null, selected = openFolderId == f.id) { openFolderId = if (openFolderId == f.id) null else f.id }
                    }
                }
                profile.folders.firstOrNull { it.id == openFolderId }?.let { f ->
                    SubText(f.name)
                    FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                        f.buttons.forEach { b -> Tile(b.name, b.iconKey, b.color, b.iconId?.let { icons[it] }) { onTap(vm, b, { pending = it }, { pickFor = it to false }) } }
                    }
                }
            }
        }
        status?.let { s ->
            val text = when (s.outcome) {
                MacroRunOutcome.STARTED -> stringResource(R.string.macro_started, s.buttonName)
                MacroRunOutcome.CONFIRMATION_REQUIRED -> stringResource(R.string.macro_confirmation_required)
                MacroRunOutcome.NOT_FOUND -> stringResource(R.string.macro_not_found)
                MacroRunOutcome.BUSY -> stringResource(R.string.macro_busy)
                MacroRunOutcome.DISABLED -> stringResource(R.string.macros_disabled)
                MacroRunOutcome.INVALID -> stringResource(R.string.macro_invalid)
                MacroRunOutcome.FORBIDDEN -> stringResource(R.string.macros_no_permission)
                null -> stringResource(R.string.macro_error, s.error ?: "")
            }
            Text(text, color = if (s.outcome == MacroRunOutcome.STARTED) DockColors.Ok else DockColors.Warn, style = MaterialTheme.typography.bodyMedium)
        }
    }

    pending?.let { b ->
        AlertDialog(
            onDismissRequest = { pending = null },
            title = { Text(b.name) },
            text = { Text(stringResource(if (b.dangerous) R.string.macro_confirm_dangerous else R.string.macro_confirm)) },
            confirmButton = {
                TextButton(onClick = {
                    pending = null
                    if (!b.choices.isNullOrEmpty()) pickFor = b to true
                    else vm.runMacro(b, confirmed = true)
                }) { Text(stringResource(R.string.macro_run)) }
            },
            dismissButton = { TextButton(onClick = { pending = null }) { Text(stringResource(R.string.cancel)) } },
        )
    }

    pickFor?.let { (b, confirmed) ->
        val choices = b.choices.orEmpty()
        AlertDialog(
            onDismissRequest = { pickFor = null },
            title = { Text(b.name) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    Text(stringResource(R.string.macro_pick_choice))
                    choices.forEach { c ->
                        TextButton(onClick = {
                            pickFor = null
                            vm.runMacro(b, confirmed = confirmed, choiceId = c.id)
                        }) { Text(c.label) }
                    }
                }
            },
            confirmButton = {},
            dismissButton = { TextButton(onClick = { pickFor = null }) { Text(stringResource(R.string.cancel)) } },
        )
    }
}

/** Przycisk z listą wyboru → picker; wymagający potwierdzenia → dialog; pozostałe od razu. */
private fun onTap(vm: DashboardViewModel, b: MacroButton, ask: (MacroButton) -> Unit, pick: (MacroButton) -> Unit) {
    when {
        !b.choices.isNullOrEmpty() && b.requireConfirmation -> ask(b)
        !b.choices.isNullOrEmpty() -> pick(b)
        b.requireConfirmation -> ask(b)
        else -> vm.runMacro(b, confirmed = false)
    }
}

@OptIn(ExperimentalFoundationApi::class)
@Composable
private fun Tile(name: String, iconKey: String, colorHex: String, custom: ImageBitmap?, selected: Boolean = false, onClick: () -> Unit) {
    val color = MacroIcons.parseColor(colorHex, DockColors.Accent)
    Column(
        Modifier
            .size(width = 96.dp, height = 92.dp)
            .clip(MaterialTheme.shapes.medium)
            .background(color.copy(alpha = if (selected) 0.30f else 0.16f))
            .clickable(onClick = onClick)
            .padding(8.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.Center,
    ) {
        Box(Modifier.size(34.dp), contentAlignment = Alignment.Center) {
            if (custom != null) Image(custom, null, Modifier.fillMaxSize().clip(RoundedCornerShape(8.dp)), contentScale = ContentScale.Fit)
            else Icon(MacroIcons.vector(iconKey), null, tint = color, modifier = Modifier.size(30.dp))
        }
        Text(
            name, color = DockColors.Text, style = MaterialTheme.typography.labelMedium,
            maxLines = 2, overflow = TextOverflow.Ellipsis, textAlign = TextAlign.Center, modifier = Modifier.padding(top = 4.dp),
        )
    }
}
