package app.handdeck.ui

import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.VolumeOff
import androidx.compose.material.icons.automirrored.filled.VolumeUp
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Slider
import androidx.compose.material3.SliderDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import app.handdeck.R
import app.handdeck.core.protocol.MixerSession
import app.handdeck.core.protocol.MixerState

/** Mikser głośności aplikacji: ikona, nazwa, wyciszenie i suwak dla każdej aplikacji odtwarzającej dźwięk na komputerze. */
@Composable
fun MixerCard(vm: DashboardViewModel, mixer: MixerState?, icons: Map<String, ImageBitmap>, allowed: Boolean, loadingPerms: Boolean) {
    DockCard(title = stringResource(R.string.mixer)) {
        when {
            !allowed && !loadingPerms -> SubText(stringResource(R.string.no_permission))
            mixer == null -> SubText(stringResource(R.string.waiting_data))
            mixer.sessions.isEmpty() -> SubText(stringResource(R.string.mixer_empty))
            else -> Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                mixer.sessions.forEach { s -> key(s.id) { MixerRow(vm, s, s.iconId?.let { icons[it] }) } }
            }
        }
    }
}

@Composable
private fun MixerRow(vm: DashboardViewModel, s: MixerSession, icon: ImageBitmap?) {
    var dragging by remember { mutableStateOf(false) }
    var local by remember { mutableFloatStateOf(s.volume.toFloat()) }
    var lastSent by remember { mutableLongStateOf(0L) }
    LaunchedEffect(s.volume) { if (!dragging) local = s.volume.toFloat() }
    val name = if (s.isSystem) stringResource(R.string.mixer_system) else s.name

    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp)) {
        Box(Modifier.size(36.dp).clip(RoundedCornerShape(10.dp)).background(DockColors.Surface), contentAlignment = Alignment.Center) {
            if (icon != null) Image(icon, null, Modifier.fillMaxSize().padding4())
            else Text(name.take(1).uppercase(), color = DockColors.SubText, style = MaterialTheme.typography.titleSmall)
        }
        Column(Modifier.weight(1f)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Text(name, Modifier.weight(1f), color = if (s.active) DockColors.Text else DockColors.SubText,
                    style = MaterialTheme.typography.bodyMedium, maxLines = 1)
                Text("${local.toInt()}%", Modifier.width(44.dp), color = DockColors.SubText, style = MaterialTheme.typography.labelMedium)
            }
            Slider(
                value = local,
                onValueChange = {
                    dragging = true
                    local = it
                    val now = System.currentTimeMillis()
                    if (now - lastSent > 80) { lastSent = now; vm.setMixer(s.id, it.toInt(), null) }
                },
                onValueChangeFinished = { dragging = false; vm.setMixer(s.id, local.toInt(), null) },
                valueRange = 0f..100f,
                colors = SliderDefaults.colors(thumbColor = DockColors.Accent, activeTrackColor = DockColors.Accent),
            )
        }
        IconButton(onClick = { vm.setMixer(s.id, null, !s.muted) }) {
            Icon(
                if (s.muted) Icons.AutoMirrored.Filled.VolumeOff else Icons.AutoMirrored.Filled.VolumeUp,
                stringResource(if (s.muted) R.string.unmute else R.string.mute),
                tint = if (s.muted) DockColors.Danger else DockColors.Accent,
            )
        }
    }
}

private fun Modifier.padding4(): Modifier = this.then(Modifier.padding(4.dp))
