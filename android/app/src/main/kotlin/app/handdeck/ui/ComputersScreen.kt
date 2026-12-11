package app.handdeck.ui

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.filled.Delete
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.ExtendedFloatingActionButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.handdeck.R
import app.handdeck.data.ComputerEntity

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun ComputersScreen(vm: ComputersViewModel, onOpen: (String) -> Unit, onAdd: () -> Unit, onSettings: () -> Unit) {
    val computers by vm.computers.collectAsStateWithLifecycle()
    var toRemove by remember { mutableStateOf<ComputerEntity?>(null) }

    Scaffold(
        containerColor = DockColors.Screen,
        topBar = {
            TopAppBar(
                title = { Text(stringResource(R.string.computers_title)) },
                colors = TopAppBarDefaults.topAppBarColors(containerColor = DockColors.Screen),
                actions = {
                    IconButton(onClick = onSettings) { Icon(Icons.Filled.Settings, stringResource(R.string.settings)) }
                },
            )
        },
        floatingActionButton = {
            ExtendedFloatingActionButton(
                onClick = onAdd,
                icon = { Icon(Icons.Filled.Add, null) },
                text = { Text(stringResource(R.string.add_computer)) },
                containerColor = DockColors.Accent,
                contentColor = DockColors.OnAccent,
            )
        },
    ) { padding ->
        if (computers.isEmpty()) {
            Column(Modifier.fillMaxSize().padding(padding).padding(32.dp), verticalArrangement = Arrangement.Center, horizontalAlignment = Alignment.CenterHorizontally) {
                Text(stringResource(R.string.computers_empty), style = MaterialTheme.typography.bodyLarge, color = DockColors.SubText)
            }
        } else {
            LazyColumn(
                Modifier.fillMaxSize().padding(padding),
                contentPadding = PaddingValues(16.dp, 8.dp, 16.dp, 96.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp),
            ) {
                items(computers, key = { it.serverId }) { c ->
                    DockCard(Modifier.clickable { onOpen(c.serverId) }) {
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Column(Modifier.weight(1f)) {
                                Text(c.name, style = MaterialTheme.typography.titleMedium, color = DockColors.Text)
                                SubText(c.addresses.split(',').firstOrNull().orEmpty() + ":" + c.port)
                                c.lastTransport?.let {
                                    SubText(
                                        stringResource(
                                            R.string.last_transport,
                                            stringResource(if (it == "USB") R.string.transport_usb else R.string.transport_wifi),
                                        ),
                                    )
                                }
                            }
                            IconButton(onClick = { toRemove = c }) {
                                Icon(Icons.Filled.Delete, stringResource(R.string.remove_computer), tint = DockColors.SubText)
                            }
                        }
                    }
                }
            }
        }
    }

    toRemove?.let { c ->
        AlertDialog(
            onDismissRequest = { toRemove = null },
            title = { Text(stringResource(R.string.remove_computer)) },
            text = { Text(stringResource(R.string.remove_confirm, c.name)) },
            confirmButton = { TextButton(onClick = { vm.remove(c.serverId); toRemove = null }) { Text(stringResource(R.string.remove)) } },
            dismissButton = { TextButton(onClick = { toRemove = null }) { Text(stringResource(R.string.cancel)) } },
        )
    }
}
