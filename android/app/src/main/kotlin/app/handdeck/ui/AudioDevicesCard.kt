package app.handdeck.ui

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.RadioButtonDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import app.handdeck.R
import app.handdeck.core.protocol.AudioDevice
import app.handdeck.core.protocol.AudioDevicesState

/** Przełączanie domyślnego urządzenia wyjściowego i wejściowego (głośniki / słuchawki / mikrofon) na komputerze. */
@Composable
fun AudioDevicesCard(vm: DashboardViewModel, state: AudioDevicesState?, allowed: Boolean, loadingPerms: Boolean) {
    DockCard(title = stringResource(R.string.audio_devices)) {
        when {
            !allowed && !loadingPerms -> SubText(stringResource(R.string.no_permission))
            state == null -> SubText(stringResource(R.string.waiting_data))
            else -> Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                DeviceGroup(stringResource(R.string.audio_output), state.output) { vm.setDefaultAudioDevice("output", it.id) }
                DeviceGroup(stringResource(R.string.audio_input), state.input) { vm.setDefaultAudioDevice("input", it.id) }
            }
        }
    }
}

@Composable
private fun DeviceGroup(title: String, devices: List<AudioDevice>, onSelect: (AudioDevice) -> Unit) {
    Text(title, style = MaterialTheme.typography.labelLarge, color = DockColors.Accent, modifier = Modifier.padding(top = 4.dp))
    if (devices.isEmpty()) SubText(stringResource(R.string.audio_none))
    devices.forEach { d ->
        Row(
            Modifier.fillMaxWidth().clickable(enabled = !d.isDefault) { onSelect(d) },
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(4.dp),
        ) {
            RadioButton(
                selected = d.isDefault,
                onClick = null,
                colors = RadioButtonDefaults.colors(selectedColor = DockColors.Accent, unselectedColor = DockColors.SubText),
                modifier = Modifier.padding(end = 8.dp),
            )
            Text(
                d.name,
                color = if (d.isDefault) DockColors.Text else DockColors.SubText,
                style = MaterialTheme.typography.bodyMedium,
                modifier = Modifier.padding(vertical = 8.dp),
            )
        }
    }
}
