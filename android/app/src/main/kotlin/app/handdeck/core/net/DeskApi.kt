package app.handdeck.core.net

import app.handdeck.core.protocol.*
import app.handdeck.dash.LayoutReply
import app.handdeck.dash.LayoutRequest
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.coroutines.withContext
import kotlinx.serialization.encodeToString
import okhttp3.Call
import okhttp3.Callback
import okhttp3.HttpUrl
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import okhttp3.Response
import java.io.IOException
import java.util.UUID
import kotlin.coroutines.resume
import kotlin.coroutines.resumeWithException

class ApiException(val code: Int, message: String) : IOException(message) {
    val isUnauthorized get() = code == 401
    val isForbidden get() = code == 403
}

suspend fun Call.await(): Response = suspendCancellableCoroutine { cont ->
    cont.invokeOnCancellation { cancel() }
    enqueue(object : Callback {
        override fun onFailure(call: Call, e: IOException) {
            if (cont.isActive) cont.resumeWithException(e)
        }

        override fun onResponse(call: Call, response: Response) {
            if (cont.isActive) cont.resume(response) else response.close()
        }
    })
}

/** Klient REST (HTTPS, przypięty certyfikat). Żądania modyfikujące niosą nonce i znacznik czasu (anty-replay). */
class DeskApi(
    val host: String,
    val port: Int,
    private val client: OkHttpClient,
    private val token: String? = null,
    /** Różnica zegarów serwer − telefon (ms); wymagana przez okno czasowe anty-replay (±30 s). */
    @Volatile var clockOffsetMs: Long = 0,
) {
    private val json = "application/json".toMediaType()

    private fun url(path: String): HttpUrl = HttpUrl.Builder().scheme("https").host(host).port(port).encodedPath(path).build()

    private fun builder(path: String, mutating: Boolean): Request.Builder {
        val b = Request.Builder().url(url(path))
        token?.let { b.header("Authorization", "Bearer $it") }
        if (mutating) {
            b.header(ProtocolConstants.HEADER_NONCE, UUID.randomUUID().toString())
            b.header(ProtocolConstants.HEADER_TIMESTAMP, (System.currentTimeMillis() + clockOffsetMs).toString())
        }
        return b
    }

    // Odczyt ciała odpowiedzi to operacja sieciowa – musi iść poza wątkiem głównym (Android: NetworkOnMainThreadException).
    private suspend fun exec(req: Request): String = withContext(Dispatchers.IO) { client.newCall(req).await().use { r ->
        val body = r.body.string()
        if (!r.isSuccessful) throw ApiException(r.code, "HTTP ${r.code}: ${body.take(120)}")
        body
    } }

    suspend fun info(): ServerInfo = AppJson.decodeFromString(exec(builder("/api/v1/info", false).get().build()))

    suspend fun pair(req: PairRequest): PairResponse =
        AppJson.decodeFromString(exec(builder("/api/v1/pair", false).post(AppJson.encodeToString(req).toRequestBody(json)).build()))

    suspend fun state(): StateResponse = AppJson.decodeFromString(exec(builder("/api/v1/state", false).get().build()))

    /** Zwraca czas serwera (ms od epoki) i RTT w ms. */
    suspend fun ping(): Pair<Long, Long> {
        val t0 = System.nanoTime()
        val resp: PingResponse = AppJson.decodeFromString(exec(builder("/api/v1/ping", false).get().build()))
        return resp.t to (System.nanoTime() - t0) / 1_000_000
    }

    suspend fun setVolume(level: Int?, muted: Boolean?): VolumeState =
        AppJson.decodeFromString(exec(builder("/api/v1/volume", true).post(AppJson.encodeToString(VolumeRequest(level, muted)).toRequestBody(json)).build()))

    suspend fun layout(id: String): LayoutRequest =
        AppJson.decodeFromString(exec(builder("/api/v1/dashboard/$id", false).get().build()))

    suspend fun replyLayout(reply: LayoutReply) {
        val body = AppJson.encodeToString(reply)
        require(body.toByteArray().size <= 1_000_000)
        exec(builder("/api/v1/dashboard/${reply.id}", true).post(body.toRequestBody(json)).build())
    }

    suspend fun macros(): MacroCatalog = AppJson.decodeFromString(exec(builder("/api/v1/macros", false).get().build()))

    /** Uruchamia makro po identyfikatorze przycisku (opcjonalnie choiceId z listy zatwierdzonej na PC). */
    suspend fun runMacro(buttonId: String, confirmed: Boolean, choiceId: String? = null): MacroRunOutcome = try {
        exec(builder("/api/v1/macros/run", true).post(AppJson.encodeToString(MacroRunRequest(buttonId, confirmed, choiceId)).toRequestBody(json)).build())
        MacroRunOutcome.STARTED
    } catch (e: ApiException) {
        when (e.code) {
            409 -> MacroRunOutcome.CONFIRMATION_REQUIRED
            404 -> MacroRunOutcome.NOT_FOUND
            429 -> MacroRunOutcome.BUSY
            503 -> MacroRunOutcome.DISABLED
            422 -> MacroRunOutcome.INVALID
            403 -> MacroRunOutcome.FORBIDDEN
            else -> throw e
        }
    }

    suspend fun macroIcon(id: String): ByteArray? {
        if (!id.matches(Regex("^[0-9a-f]{8,64}$"))) return null
        return withContext(Dispatchers.IO) {
            client.newCall(builder("/api/v1/macros/icon/$id", false).get().build()).await().use { r ->
                if (r.isSuccessful) r.body.bytes() else null
            }
        }
    }

    suspend fun audioDevices(): AudioDevicesState = AppJson.decodeFromString(exec(builder("/api/v1/audio/devices", false).get().build()))

    suspend fun setDefaultAudioDevice(flow: String, deviceId: String): AudioDevicesState =
        AppJson.decodeFromString(exec(builder("/api/v1/audio/devices/default", true).post(AppJson.encodeToString(AudioDeviceSetRequest(flow, deviceId)).toRequestBody(json)).build()))

    suspend fun mixer(): MixerState = AppJson.decodeFromString(exec(builder("/api/v1/mixer", false).get().build()))

    suspend fun setMixer(sessionId: String, level: Int?, muted: Boolean?): MixerState =
        AppJson.decodeFromString(exec(builder("/api/v1/mixer/session", true).post(AppJson.encodeToString(MixerSetRequest(sessionId, level, muted)).toRequestBody(json)).build()))

    suspend fun mixerIcon(id: String): ByteArray? {
        if (!id.matches(Regex("^[0-9a-f]{8,64}$"))) return null
        return withContext(Dispatchers.IO) {
            client.newCall(builder("/api/v1/mixer/icon/$id", false).get().build()).await().use { r ->
                if (r.isSuccessful) r.body.bytes() else null
            }
        }
    }

    suspend fun mediaCommand(command: String, positionMs: Long? = null): MediaState =
        AppJson.decodeFromString(exec(builder("/api/v1/media/command", true).post(AppJson.encodeToString(MediaCommandRequest(command, positionMs)).toRequestBody(json)).build()))

    suspend fun unpair() {
        exec(builder("/api/v1/pair", true).delete().build())
    }

    suspend fun thumbnail(id: String): ByteArray? {
        if (!id.matches(Regex("^[0-9a-f]{8,64}$"))) return null
        return withContext(Dispatchers.IO) {
            client.newCall(builder("/api/v1/media/thumbnail/$id", false).get().build()).await().use { r ->
                if (r.isSuccessful) r.body.bytes() else null
            }
        }
    }
}
