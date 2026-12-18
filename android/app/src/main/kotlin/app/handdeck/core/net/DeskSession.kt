package app.handdeck.core.net

import app.handdeck.core.protocol.*
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.withTimeoutOrNull
import kotlinx.serialization.decodeFromString
import kotlinx.serialization.json.*
import okhttp3.HttpUrl
import okhttp3.Request
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import java.util.UUID
import java.util.concurrent.TimeUnit

data class SessionClosed(val reason: String, val unauthorized: Boolean)

/**
 * Jedna sesja WebSocket z komputerem (WSS, przypięty certyfikat, token w nagłówku). Transport (Wi-Fi/USB) jest tu
 * nieistotny – sesja dostaje gotowy [Endpoint].
 */
class DeskSession(
    val endpoint: Endpoint,
    fingerprint: String,
    private val token: String,
    private val scope: CoroutineScope,
) {
    private val client = Tls.client(fingerprint).newBuilder().pingInterval(15, TimeUnit.SECONDS).build()
    val api = DeskApi(endpoint.host, endpoint.port, Tls.client(fingerprint), token)

    private val _volume = MutableStateFlow<VolumeState?>(null)
    private val _media = MutableStateFlow<MediaState?>(null)
    private val _stats = MutableStateFlow<StatsSnapshot?>(null)
    private val _mixer = MutableStateFlow<MixerState?>(null)
    private val _devices = MutableStateFlow<AudioDevicesState?>(null)
    private val _macros = MutableStateFlow<MacroCatalog?>(null)
    private val _focus = MutableStateFlow<FocusState?>(null)
    private val _ticket = MutableStateFlow<String?>(null)
    val layoutTicket = _ticket.asStateFlow()
    private val _latency = MutableStateFlow<Int?>(null)
    private val _permissions = MutableStateFlow<Set<String>>(emptySet())

    val volume: StateFlow<VolumeState?> = _volume.asStateFlow()
    val media: StateFlow<MediaState?> = _media.asStateFlow()
    val stats: StateFlow<StatsSnapshot?> = _stats.asStateFlow()
    val mixer: StateFlow<MixerState?> = _mixer.asStateFlow()
    val devices: StateFlow<AudioDevicesState?> = _devices.asStateFlow()
    val macros: StateFlow<MacroCatalog?> = _macros.asStateFlow()
    val focus: StateFlow<FocusState?> = _focus.asStateFlow()
    val latencyMs: StateFlow<Int?> = _latency.asStateFlow()
    val permissions: StateFlow<Set<String>> = _permissions.asStateFlow()

    /** Różnica zegarów serwer − telefon (ms), wyznaczona z komunikatu hello. */
    @Volatile var clockOffsetMs: Long = 0
        private set

    val closed = CompletableDeferred<SessionClosed>()

    private val opened = CompletableDeferred<Boolean>()
    private var socket: WebSocket? = null
    private var pingJob: Job? = null
    @Volatile private var lastRx = System.currentTimeMillis()
    @Volatile private var wantStats = false
    @Volatile private var wantMixer = false
    @Volatile private var wantDevices = false
    @Volatile private var wantMacros = false
    @Volatile private var wantFocus = false
    @Volatile private var statsIntervalMs: Int? = null

    /** Otwiera połączenie. Zwraca true po poprawnym uwierzytelnieniu i nawiązaniu WSS. */
    suspend fun open(timeoutMs: Long = 5000): Boolean {
        val url = HttpUrl.Builder().scheme("https").host(endpoint.host).port(endpoint.port).encodedPath("/ws").build()
        val req = Request.Builder().url(url).header("Authorization", "Bearer $token").build()
        socket = client.newWebSocket(req, listener)
        val ok = withTimeoutOrNull(timeoutMs) { opened.await() } ?: false
        if (!ok) {
            socket?.cancel()
            closed.complete(SessionClosed("timeout", false))
        }
        return ok
    }

    fun close() {
        pingJob?.cancel()
        socket?.close(1000, null)
        socket?.cancel()
        closed.complete(SessionClosed("closed", false))
    }

    /** Statystyki są subskrybowane tylko wtedy, gdy ekran ich potrzebuje (oszczędność baterii i transferu). */
    fun setStatsWanted(wanted: Boolean) {
        wantStats = wanted
        sendSubscribe()
    }

    /** Mikser jest subskrybowany tylko, gdy jest widoczny (komputer odpytuje sesje audio wyłącznie wtedy). */
    fun setMixerWanted(wanted: Boolean) {
        wantMixer = wanted
        if (!wanted) _mixer.value = null
        sendSubscribe()
    }

    /** Lista urządzeń audio jest zdarzeniowa (bez odpytywania po stronie komputera), więc subskrypcja jest tania. */
    fun setDevicesWanted(wanted: Boolean) {
        wantDevices = wanted
        if (!wanted) _devices.value = null
        sendSubscribe()
    }

    /** Katalog makr jest zdarzeniowy (komputer wysyła go przy zmianie w edytorze) – subskrypcja jest tania. */
    fun setMacrosWanted(wanted: Boolean) {
        wantMacros = wanted
        if (!wanted) _macros.value = null
        sendSubscribe()
    }

    /** Okno na pierwszym planie – odpytywane na PC tylko przy subskrypcji. */
    fun setFocusWanted(wanted: Boolean) {
        wantFocus = wanted
        if (!wanted) _focus.value = null
        sendSubscribe()
    }

    /** Żądany interwał statystyk (250–10000 ms); komputer używa najkrótszego z żądań wszystkich telefonów. */
    fun setStatsInterval(ms: Int) {
        statsIntervalMs = ms.coerceIn(250, 10_000)
        sendSubscribe()
    }

    private fun sendSubscribe() {
        val channels = buildJsonArray {
            add("volume"); add("media")
            if (wantStats) add("stats")
            if (wantMixer) add("mixer")
            if (wantDevices) add("devices")
            if (wantMacros) add("macros")
            if (wantFocus) add("focus")
        }
        socket?.send(buildJsonObject {
            put("type", "subscribe")
            put("channels", channels)
            if (wantStats) statsIntervalMs?.let { put("statsIntervalMs", it) }
        }.toString())
    }

    private fun serverNow() = System.currentTimeMillis() + clockOffsetMs

    fun setVolume(level: Int?, muted: Boolean?): Boolean = sendCmd("volume.set") {
        level?.let { put("level", it) }
        muted?.let { put("muted", it) }
    }

    fun setMixer(sessionId: String, level: Int?, muted: Boolean?): Boolean = sendCmd("mixer.set") {
        put("sessionId", sessionId)
        level?.let { put("level", it) }
        muted?.let { put("muted", it) }
    }

    fun setDefaultAudioDevice(flow: String, deviceId: String): Boolean = sendCmd("audio.setDefault") {
        put("flow", flow)
        put("deviceId", deviceId)
    }

    fun mediaCommand(command: String, positionMs: Long? = null): Boolean = sendCmd("media.command") {
        put("command", command)
        positionMs?.let { put("positionMs", it) }
    }

    private fun sendCmd(action: String, extra: JsonObjectBuilder.() -> Unit): Boolean {
        val s = socket ?: return false
        val msg = buildJsonObject {
            put("type", "cmd")
            put("id", UUID.randomUUID().toString())
            put("ts", serverNow())
            put("action", action)
            extra()
        }
        return s.send(msg.toString())
    }

    private val listener = object : WebSocketListener() {
        override fun onOpen(webSocket: WebSocket, response: Response) {
            lastRx = System.currentTimeMillis()
            socket = webSocket
            sendSubscribe()
            pingJob = scope.launch {
                while (true) {
                    webSocket.send(buildJsonObject { put("type", "ping"); put("t", System.nanoTime() / 1_000_000) }.toString())
                    delay(4000)
                    if (System.currentTimeMillis() - lastRx > 20_000) {
                        webSocket.cancel() // brak odpowiedzi – połączenie martwe, ConnectionManager odtworzy sesję
                        break
                    }
                }
            }
            opened.complete(true)
        }

        override fun onMessage(webSocket: WebSocket, text: String) {
            lastRx = System.currentTimeMillis()
            val obj = runCatching { Json.parseToJsonElement(text).jsonObject }.getOrNull() ?: return
            val data = obj["data"]
            when (obj["type"]?.jsonPrimitive?.contentOrNull) {
                "hello" -> data?.jsonObject?.let { d ->
                    d["time"]?.jsonPrimitive?.longOrNull?.let { clockOffsetMs = it - System.currentTimeMillis(); api.clockOffsetMs = clockOffsetMs }
                    d["permissions"]?.jsonArray?.let { arr -> _permissions.value = arr.map { it.jsonPrimitive.content }.toSet() }
                }
                "permissions" -> data?.jsonArray?.let { arr -> _permissions.value = arr.map { it.jsonPrimitive.content }.toSet() }
                "volume" -> data?.let { runCatching { AppJson.decodeFromJsonElement<VolumeState>(it) }.getOrNull() }?.let { _volume.value = it }
                "media" -> data?.let { runCatching { AppJson.decodeFromJsonElement<MediaState>(it) }.getOrNull() }?.let { _media.value = it }
                "macros" -> data?.let { runCatching { AppJson.decodeFromJsonElement<MacroCatalog>(it) }.getOrNull() }?.let { _macros.value = it }
                "devices" -> data?.let { runCatching { AppJson.decodeFromJsonElement<AudioDevicesState>(it) }.getOrNull() }?.let { _devices.value = it }
                "mixer" -> data?.let { runCatching { AppJson.decodeFromJsonElement<MixerState>(it) }.getOrNull() }?.let { _mixer.value = it }
                "focus" -> data?.let { runCatching { AppJson.decodeFromJsonElement<FocusState>(it) }.getOrNull() }?.let { _focus.value = it }
                "stats" -> data?.let { runCatching { AppJson.decodeFromJsonElement<StatsSnapshot>(it) }.getOrNull() }?.let { _stats.value = it }
                "pong" -> obj["t"]?.jsonPrimitive?.longOrNull?.let { t ->
                    _ticket.value = obj["dashboard"]?.jsonPrimitive?.contentOrNull?.takeIf { it.matches(Regex("[a-f0-9]{32}")) }
                    val rtt = (System.nanoTime() / 1_000_000 - t).toInt().coerceIn(0, 59_999)
                    _latency.value = rtt
                    webSocket.send(buildJsonObject { put("type", "latency"); put("ms", rtt) }.toString())
                }
            }
        }

        override fun onClosing(webSocket: WebSocket, code: Int, reason: String) {
            webSocket.close(1000, null)
        }

        override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
            pingJob?.cancel()
            closed.complete(SessionClosed(reason.ifBlank { "closed($code)" }, false))
        }

        override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) {
            pingJob?.cancel()
            val unauthorized = response?.code == 401
            opened.complete(false)
            closed.complete(SessionClosed(if (unauthorized) "unauthorized" else (t.message ?: t.javaClass.simpleName), unauthorized))
        }
    }
}
