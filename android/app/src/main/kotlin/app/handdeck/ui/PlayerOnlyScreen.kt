package app.handdeck.ui

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.handdeck.R
import app.handdeck.core.protocol.Permissions
import androidx.compose.foundation.background

/** Pełnoekranowy odtwarzacz bez siatki widgetów – szybkie wyjście wraca do pulpitu. */
@Composable
fun PlayerOnlyScreen(vm: DashboardViewModel, onExit: () -> Unit) {
    val media by vm.media.collectAsStateWithLifecycle()
    val art by vm.art.collectAsStateWithLifecycle()
    val perms by vm.permissions.collectAsStateWithLifecycle()
    val allowed = Permissions.MEDIA in perms

    DisposableEffect(Unit) {
        // media/volume lecą zawsze; mikser niepotrzebny
        onDispose { }
    }

    Box(Modifier.fillMaxSize().padding(12.dp)) {
        when {
            !allowed && perms.isNotEmpty() -> Text(stringResource(R.string.no_permission), color = DockColors.SubText, modifier = Modifier.align(Alignment.Center))
            media == null -> Text(stringResource(R.string.waiting_data), color = DockColors.SubText, modifier = Modifier.align(Alignment.Center))
            !media!!.hasSession -> Text(stringResource(R.string.nothing_playing), color = DockColors.SubText, modifier = Modifier.align(Alignment.Center))
            else -> NowPlayingPlayer(vm, media!!, art) { true }
        }
        IconButton(
            onClick = onExit,
            modifier = Modifier
                .align(Alignment.TopStart)
                .padding(4.dp)
                .size(44.dp)
                .clip(CircleShape)
                .background(DockColors.Surface.copy(alpha = 0.8f)),
        ) {
            Icon(Icons.AutoMirrored.Filled.ArrowBack, stringResource(R.string.player_exit), tint = DockColors.Text)
        }
    }
}
