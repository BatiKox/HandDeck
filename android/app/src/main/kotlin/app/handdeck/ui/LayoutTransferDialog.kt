package app.handdeck.ui

import android.widget.Toast
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.handdeck.AppContainer
import app.handdeck.R
import app.handdeck.dash.*
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.flow.first

@Composable
fun LayoutTransferDialog(container: AppContainer) {
    val session by container.connection.session.collectAsStateWithLifecycle()
    val desk = session ?: return
    val ticket by desk.layoutTicket.collectAsStateWithLifecycle()
    val id = ticket ?: return
    val context = LocalContext.current
    val answer = remember(desk, id) { CompletableDeferred<Boolean>() }
    var pending by remember(desk, id) { mutableStateOf<Pair<LayoutRequest, LayoutFile>?>(null) }
    LaunchedEffect(desk, id) {
        var applied = false
        try {
            val request = desk.api.layout(id)
            require(request.id == id && request.action in listOf("pull", "add", "replace"))
            val current = container.config.config.first()
            val active = current.activeFile()
            val pull = request.action == "pull"
            if (!pull) {
                require(request.file != null)
                current.receiveLayout(request, active) // reject invalid or locked imports before prompting
            }
            pending = request to active
            val allowed = answer.await()
            pending = null
            if (allowed) {
                check(container.connection.session.value === desk && desk.layoutTicket.value == id)
                check(desk.api.layout(id) == request)
                if (!pull) {
                    container.config.update { it.receiveLayout(request, active) }
                    applied = true
                }
            }
            desk.api.replyLayout(LayoutReply(id, if (allowed) "ok" else "declined", if (allowed && pull) active else null))
            if (allowed) Toast.makeText(context, R.string.layout_done, Toast.LENGTH_SHORT).show()
        } catch (e: CancellationException) {
            throw e
        } catch (_: Exception) {
            pending = null
            if (!applied) runCatching { desk.api.replyLayout(LayoutReply(id, "error")) }
            Toast.makeText(context, if (applied) R.string.layout_ack else R.string.layout_error, Toast.LENGTH_LONG).show()
        }
    }
    val (request, active) = pending ?: return
    val pc = container.connection.status.value.computerName.orEmpty()
    val message = when (request.action) {
        "pull" -> stringResource(R.string.layout_pull, active.profile.name, pc)
        "replace" -> stringResource(R.string.layout_replace, active.profile.name, request.file!!.profile.name, pc)
        else -> stringResource(R.string.layout_add, request.file!!.profile.name, pc)
    }
    AlertDialog(
        onDismissRequest = { answer.complete(false) },
        title = { Text(stringResource(R.string.layout_title)) },
        text = { Text(message) },
        confirmButton = { TextButton(onClick = { answer.complete(true) }) { Text(stringResource(android.R.string.ok)) } },
        dismissButton = { TextButton(onClick = { answer.complete(false) }) { Text(stringResource(android.R.string.cancel)) } }
    )
}
