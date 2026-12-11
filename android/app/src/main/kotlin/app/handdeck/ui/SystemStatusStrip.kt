package app.handdeck.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.handdeck.R
import app.handdeck.core.net.ConnectionStatus
import app.handdeck.core.net.Phase
import app.handdeck.core.protocol.StatsSnapshot
import java.util.Locale

/** Mały pasek systemowy na dole pulpitu: CPU, GPU, RAM i status połączenia. */
@Composable
fun SystemStatusStrip(
    status: ConnectionStatus,
    stats: StatsSnapshot?,
    modifier: Modifier = Modifier,
) {
    val cpu = stats?.cpu?.usagePercent
    val gpu = stats?.gpus?.firstOrNull()?.usagePercent
    val ram = stats?.ram?.usagePercent
    val phaseColor = when (status.phase) {
        Phase.CONNECTED -> DockColors.Ok
        Phase.AUTH_FAILED, Phase.ERROR -> DockColors.Danger
        else -> DockColors.Warn
    }
    val phaseLabel = when (status.phase) {
        Phase.CONNECTED -> stringResource(R.string.strip_ok)
        Phase.SEARCHING, Phase.CONNECTING, Phase.RECONNECTING -> stringResource(R.string.strip_wait)
        Phase.AUTH_FAILED -> stringResource(R.string.strip_auth)
        Phase.ERROR -> stringResource(R.string.strip_err)
        Phase.PAUSED -> stringResource(R.string.strip_paused)
        Phase.IDLE -> stringResource(R.string.strip_idle)
    }
    Row(
        modifier
            .fillMaxWidth()
            .background(DockColors.Surface.copy(alpha = 0.92f))
            .padding(horizontal = 12.dp, vertical = 6.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.SpaceBetween,
    ) {
        StripMetric(stringResource(R.string.cpu), cpu)
        StripMetric(stringResource(R.string.gpu), gpu)
        StripMetric(stringResource(R.string.ram), ram)
        Row(
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(6.dp),
        ) {
            Box(Modifier.size(7.dp).background(phaseColor, CircleShape))
            Text(
                phaseLabel,
                color = phaseColor,
                style = MaterialTheme.typography.labelSmall,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
            status.latencyMs?.let {
                Text(
                    "${it}ms",
                    color = DockColors.SubText,
                    style = MaterialTheme.typography.labelSmall.copy(fontFamily = FontFamily.Monospace, fontSize = 11.sp),
                    maxLines = 1,
                )
            }
        }
    }
}

@Composable
private fun StripMetric(label: String, value: Double?) {
    val text = value?.let { String.format(Locale.US, "%.0f%%", it) } ?: "—"
    val color = when {
        value == null -> DockColors.SubText
        value >= 90.0 -> DockColors.Danger
        value >= 75.0 -> DockColors.Warn
        else -> DockColors.Text
    }
    Row(horizontalArrangement = Arrangement.spacedBy(4.dp), verticalAlignment = Alignment.CenterVertically) {
        Text(label, color = DockColors.SubText, style = MaterialTheme.typography.labelSmall, maxLines = 1)
        Text(
            text,
            color = color,
            style = MaterialTheme.typography.labelSmall.copy(fontFamily = FontFamily.Monospace, fontSize = 12.sp),
            maxLines = 1,
        )
    }
}
