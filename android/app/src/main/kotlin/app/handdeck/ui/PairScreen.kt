package app.handdeck.ui

import android.Manifest
import android.content.pm.PackageManager
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.camera.core.CameraSelector
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.ImageProxy
import androidx.camera.core.Preview
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.view.PreviewView
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material3.Button
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Tab
import androidx.compose.material3.TabRow
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalLifecycleOwner
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.core.content.ContextCompat
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.handdeck.R
import app.handdeck.core.net.PairResult
import com.google.zxing.BinaryBitmap
import com.google.zxing.DecodeHintType
import com.google.zxing.MultiFormatReader
import com.google.zxing.PlanarYUVLuminanceSource
import com.google.zxing.common.HybridBinarizer
import com.google.zxing.BarcodeFormat
import java.util.concurrent.Executors

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun PairScreen(vm: PairViewModel, onBack: () -> Unit, onPaired: (String) -> Unit) {
    val state by vm.state.collectAsStateWithLifecycle()
    var tab by rememberSaveable { mutableStateOf(0) }

    LaunchedEffect(state) {
        (state as? PairUiState.Done)?.let { onPaired(it.serverId) }
    }

    Scaffold(
        containerColor = DockColors.Screen,
        topBar = {
            TopAppBar(
                title = { Text(stringResource(R.string.pair_title)) },
                navigationIcon = { IconButton(onClick = onBack) { Icon(Icons.AutoMirrored.Filled.ArrowBack, stringResource(R.string.back)) } },
                colors = TopAppBarDefaults.topAppBarColors(containerColor = DockColors.Screen),
            )
        },
    ) { padding ->
        Column(Modifier.fillMaxSize().padding(padding)) {
            TabRow(selectedTabIndex = tab, containerColor = DockColors.Screen, contentColor = DockColors.Accent) {
                Tab(selected = tab == 0, onClick = { tab = 0 }, text = { Text(stringResource(R.string.tab_qr)) })
                Tab(selected = tab == 1, onClick = { tab = 1 }, text = { Text(stringResource(R.string.tab_manual)) })
            }
            PairStatus(state)
            if (tab == 0) QrTab(vm, state) else ManualTab(vm, state)
        }
    }
}

@Composable
private fun PairStatus(state: PairUiState) {
    val text = when (state) {
        PairUiState.Busy -> stringResource(R.string.pairing_in_progress)
        is PairUiState.Error -> when {
            state.invalidQr -> stringResource(R.string.qr_invalid)
            else -> when (state.result?.reason) {
                PairResult.Reason.UNREACHABLE -> stringResource(R.string.pair_err_unreachable)
                PairResult.Reason.FINGERPRINT_MISMATCH -> stringResource(R.string.pair_err_fingerprint)
                PairResult.Reason.REJECTED -> stringResource(R.string.pair_err_rejected)
                PairResult.Reason.RATE_LIMITED -> stringResource(R.string.pair_err_ratelimited)
                PairResult.Reason.SERVER_MISMATCH -> stringResource(R.string.pair_err_server_mismatch)
                PairResult.Reason.INVALID_CODE -> stringResource(R.string.pair_err_invalid_code)
                else -> stringResource(R.string.pair_err_generic, state.result?.detail ?: "")
            }
        }
        else -> null
    }
    if (text != null) {
        Row(Modifier.fillMaxWidth().padding(16.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            if (state == PairUiState.Busy) CircularProgressIndicator(Modifier.height(20.dp), strokeWidth = 2.dp)
            Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                Text(text, color = if (state is PairUiState.Error) DockColors.Danger else DockColors.Text, style = MaterialTheme.typography.bodyMedium)
                // szczegóły techniczne (np. wyjątek połączenia) pomagają w diagnozie
                (state as? PairUiState.Error)?.result?.detail?.takeIf { it.isNotBlank() }?.let { SubText(it) }
            }
        }
    }
}

// ------------------------------------------------------------------ QR

@Composable
private fun QrTab(vm: PairViewModel, state: PairUiState) {
    val context = LocalContext.current
    var granted by remember { mutableStateOf(ContextCompat.checkSelfPermission(context, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) }
    val launcher = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { granted = it }

    Column(Modifier.fillMaxSize().padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        SubText(stringResource(R.string.pair_scan_hint))
        if (!granted) {
            Text(stringResource(R.string.camera_needed), color = DockColors.Text)
            Button(onClick = { launcher.launch(Manifest.permission.CAMERA) }) { Text(stringResource(R.string.grant_camera)) }
        } else {
            QrScanner(enabled = state !is PairUiState.Busy, onResult = vm::pairWithQr, modifier = Modifier.fillMaxWidth().weight(1f))
        }
    }
}

@Composable
private fun QrScanner(enabled: Boolean, onResult: (String) -> Unit, modifier: Modifier) {
    val context = LocalContext.current
    val lifecycleOwner = LocalLifecycleOwner.current
    val executor = remember { Executors.newSingleThreadExecutor() }
    val reader = remember {
        MultiFormatReader().apply {
            setHints(mapOf(DecodeHintType.POSSIBLE_FORMATS to listOf(BarcodeFormat.QR_CODE), DecodeHintType.TRY_HARDER to true))
        }
    }
    var lastText by remember { mutableStateOf<String?>(null) }
    val currentEnabled by rememberUpdatedStateCompat(enabled)
    val currentOnResult by rememberUpdatedStateCompat(onResult)

    DisposableEffect(Unit) {
        onDispose { executor.shutdown() }
    }

    AndroidView(
        modifier = modifier.padding(4.dp),
        factory = { ctx ->
            val previewView = PreviewView(ctx).apply { scaleType = PreviewView.ScaleType.FILL_CENTER }
            val providerFuture = ProcessCameraProvider.getInstance(ctx)
            providerFuture.addListener({
                val provider = providerFuture.get()
                val preview = Preview.Builder().build().also { it.surfaceProvider = previewView.surfaceProvider }
                val analysis = ImageAnalysis.Builder()
                    .setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
                    .build()
                analysis.setAnalyzer(executor) { image: ImageProxy ->
                    try {
                        if (!currentEnabled) return@setAnalyzer
                        val plane = image.planes[0]
                        val buffer = plane.buffer
                        val data = ByteArray(buffer.remaining()).also { buffer.get(it) }
                        val source = PlanarYUVLuminanceSource(data, plane.rowStride, image.height, 0, 0, image.width, image.height, false)
                        val result = runCatching { reader.decodeWithState(BinaryBitmap(HybridBinarizer(source))) }.getOrNull()
                        reader.reset()
                        val text = result?.text
                        if (text != null && text != lastText) {
                            lastText = text
                            previewView.post { currentOnResult(text) }
                        }
                    } finally {
                        image.close()
                    }
                }
                runCatching {
                    provider.unbindAll()
                    provider.bindToLifecycle(lifecycleOwner, CameraSelector.DEFAULT_BACK_CAMERA, preview, analysis)
                }
            }, ContextCompat.getMainExecutor(ctx))
            previewView
        },
        onRelease = { runCatching { ProcessCameraProvider.getInstance(context).get().unbindAll() } },
    )
}

@Composable
private fun <T> rememberUpdatedStateCompat(value: T) = androidx.compose.runtime.rememberUpdatedState(value)

// ------------------------------------------------------------------ Ręcznie

@Composable
private fun ManualTab(vm: PairViewModel, state: PairUiState) {
    var host by rememberSaveable { mutableStateOf("") }
    var port by rememberSaveable { mutableStateOf("47800") }
    var code by rememberSaveable { mutableStateOf("") }
    val found by vm.found.collectAsStateWithLifecycle()
    val scanning by vm.scanning.collectAsStateWithLifecycle()
    val scanned by vm.scanned.collectAsStateWithLifecycle()
    val busy = state is PairUiState.Busy

    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        OutlinedButton(onClick = vm::scanNetwork, enabled = !scanning && !busy) {
            Text(stringResource(if (scanning) R.string.searching_network else R.string.search_network))
        }
        if (found.isNotEmpty()) {
            SubText(stringResource(R.string.found_computers))
            found.forEach { d ->
                DockCard(Modifier.clickable { host = d.host; port = d.reply.port.toString() }) {
                    Text(d.reply.name, style = MaterialTheme.typography.titleSmall, color = DockColors.Text)
                    SubText("${d.host}:${d.reply.port}")
                }
            }
        } else if (scanned && !scanning) {
            SubText(stringResource(R.string.nothing_found))
        }
        OutlinedTextField(
            value = host, onValueChange = { host = it.filter { c -> c.isDigit() || c == '.' }.take(15) },
            label = { Text(stringResource(R.string.address)) }, singleLine = true, modifier = Modifier.fillMaxWidth(),
            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Decimal),
        )
        OutlinedTextField(
            value = port, onValueChange = { port = it.filter(Char::isDigit).take(5) },
            label = { Text(stringResource(R.string.port)) }, singleLine = true, modifier = Modifier.fillMaxWidth(),
            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
        )
        OutlinedTextField(
            value = code, onValueChange = { code = it.filter { c -> c.isLetterOrDigit() || c == '-' }.take(19).uppercase() },
            label = { Text(stringResource(R.string.pairing_code)) }, singleLine = true, modifier = Modifier.fillMaxWidth(),
            keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Characters),
        )
        val portNum = port.toIntOrNull()
        Button(
            onClick = { vm.pairManual(host, portNum ?: 47800, code) },
            enabled = !busy && host.isNotBlank() && portNum in 1..65535 && code.count { it.isLetterOrDigit() } == 16,
            modifier = Modifier.fillMaxWidth(),
        ) { Text(stringResource(R.string.pair_button)) }
    }
}
