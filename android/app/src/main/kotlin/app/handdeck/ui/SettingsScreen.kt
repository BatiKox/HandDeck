package app.handdeck.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.handdeck.BuildConfig
import app.handdeck.R
import app.handdeck.data.ConnectionMode

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SettingsScreen(vm: SettingsViewModel, onBack: () -> Unit, onAppearance: () -> Unit) {
    val mode by vm.mode.collectAsStateWithLifecycle()
    Scaffold(
        containerColor = DockColors.Screen,
        topBar = {
            TopAppBar(
                title = { Text(stringResource(R.string.settings)) },
                navigationIcon = { IconButton(onClick = onBack) { Icon(Icons.AutoMirrored.Filled.ArrowBack, stringResource(R.string.back)) } },
                colors = TopAppBarDefaults.topAppBarColors(containerColor = DockColors.Screen),
            )
        },
    ) { padding ->
        Column(Modifier.fillMaxSize().padding(padding).verticalScroll(rememberScrollState()).padding(16.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
            DockCard(title = stringResource(R.string.connection_mode)) {
                Column(Modifier.selectableGroup()) {
                    ModeRow(mode == ConnectionMode.AUTO, R.string.mode_auto, R.string.mode_auto_desc) { vm.setMode(ConnectionMode.AUTO) }
                    ModeRow(mode == ConnectionMode.WIFI_ONLY, R.string.mode_wifi, R.string.mode_wifi_desc) { vm.setMode(ConnectionMode.WIFI_ONLY) }
                    ModeRow(mode == ConnectionMode.USB_ONLY, R.string.mode_usb, R.string.mode_usb_desc) { vm.setMode(ConnectionMode.USB_ONLY) }
                }
            }
            DockCard(title = stringResource(R.string.appearance)) {
            androidx.compose.material3.OutlinedButton(onClick = onAppearance) { Text(stringResource(R.string.appearance_open)) }
        }
        DockCard(title = stringResource(R.string.usb_help_title)) {
                Text(stringResource(R.string.usb_help), color = DockColors.SubText, style = MaterialTheme.typography.bodyMedium)
            }
            DockCard(title = stringResource(R.string.about)) {
                Text(stringResource(R.string.about_text), color = DockColors.SubText, style = MaterialTheme.typography.bodyMedium)
                SubText(stringResource(R.string.version, BuildConfig.VERSION_NAME))
            }
        }
    }
}

@Composable
private fun ModeRow(selected: Boolean, title: Int, desc: Int, onClick: () -> Unit) {
    Row(
        Modifier.fillMaxWidth().selectable(selected, onClick = onClick, role = Role.RadioButton).padding(vertical = 8.dp),
        verticalAlignment = Alignment.Top,
        horizontalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        RadioButton(selected = selected, onClick = null)
        Column {
            Text(stringResource(title), color = DockColors.Text, style = MaterialTheme.typography.titleSmall)
            SubText(stringResource(desc))
        }
    }
}
