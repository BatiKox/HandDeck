package app.handdeck.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.VolumeOff
import androidx.compose.material.icons.automirrored.filled.VolumeUp
import androidx.compose.material.icons.filled.DesktopWindows
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.handdeck.R
import app.handdeck.core.protocol.FocusState
import app.handdeck.dash.WidgetFields

/** Widget okna na pierwszym planie + opcjonalne wyciszenie aplikacji z miksera (po PID). */
@Composable
fun FocusCard(
    vm: DashboardViewModel,
    focus: FocusState?,
    allowedMonitor: Boolean,
    allowedVolume: Boolean,
    loadingPerms: Boolean,
    options: Map<String, String> = emptyMap(),
) {
    fun on(key: String) = WidgetFields.shown(options, key)
    val mixer by vm.mixer.collectAsStateWithLifecycle()
    val session = focus?.takeIf { it.available && it.processId > 0 }?.let { f ->
        mixer?.sessions?.firstOrNull { it.processId == f.processId && !it.isSystem }
    }

    DockCard(title = stringResource(R.string.focus)) {
        when {
            !allowedMonitor && !loadingPerms -> SubText(stringResource(R.string.no_permission))
            focus == null -> SubText(stringResource(R.string.waiting_data))
            !focus.available -> SubText(stringResource(R.string.focus_none))
            else -> {
                Row(
                    Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(10.dp),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Icon(Icons.Filled.DesktopWindows, null, tint = DockColors.Accent)
                    Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                        Text(
                            focus.title?.ifBlank { null } ?: focus.processName ?: stringResource(R.string.focus_untitled),
                            style = MaterialTheme.typography.titleMedium,
                            color = DockColors.Text,
                            maxLines = 2,
                            overflow = TextOverflow.Ellipsis,
                        )
                        if (on("show_process")) focus.processName?.let { SubText(it) }
                    }
                    if (on("show_mute") && allowedVolume && session != null) {
                        IconButton(onClick = { vm.setMixer(session.id, null, !session.muted) }) {
                            Icon(
                                if (session.muted) Icons.AutoMirrored.Filled.VolumeOff else Icons.AutoMirrored.Filled.VolumeUp,
                                stringResource(if (session.muted) R.string.unmute else R.string.mute),
                                tint = if (session.muted) DockColors.Warn else DockColors.Text,
                            )
                        }
                    }
                }
            }
        }
    }
}
