package app.handdeck.core.protocol

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import java.net.URLDecoder
import java.security.MessageDigest
import javax.crypto.Mac
import javax.crypto.spec.SecretKeySpec

/** Stałe protokołu HandDeck – patrz /protocol/PROTOCOL.md. */
object ProtocolConstants {
    const val VERSION = 1
    const val DEFAULT_PORT = 47800
    const val DISCOVERY_PORT = 47801
    const val DISCOVERY_REQUEST = "HANDDECK_DISCOVER_V1"
    const val PAIR_CONTEXT = "handdeck-pair-v1"
    const val HEADER_NONCE = "X-HD-Nonce"
    const val HEADER_TIMESTAMP = "X-HD-Timestamp"
}

val AppJson = Json {
    ignoreUnknownKeys = true
    encodeDefaults = true
    explicitNulls = true
    isLenient = false
}

@Serializable
data class ServerInfo(val app: String, val protocol: Int, val serverId: String, val name: String, val pairingActive: Boolean)

@Serializable
data class PairRequest(val deviceId: String, val deviceName: String, val clientNonce: String, val proof: String)

@Serializable
data class PairResponse(
    val token: String,
    val serverId: String,
    val serverName: String,
    val permissions: List<String> = emptyList(),
    val fingerprint: String,
)

@Serializable
data class DiscoveryReply(
    val app: String,
    val protocol: Int,
    val serverId: String,
    val name: String,
    val port: Int,
    val fingerprint: String,
    val addresses: List<String> = emptyList(),
)

@Serializable
data class VolumeState(val level: Int = 0, val muted: Boolean = false, val available: Boolean = false, val deviceName: String? = null)

@Serializable
data class MediaState(
    val hasSession: Boolean = false,
    val source: String? = null,
    val title: String? = null,
    val artist: String? = null,
    val album: String? = null,
    val playbackStatus: String = "stopped",
    val positionMs: Long = 0,
    val durationMs: Long = 0,
    val updatedAtMs: Long = 0,
    val canPlayPause: Boolean = false,
    val canNext: Boolean = false,
    val canPrevious: Boolean = false,
    val canSeek: Boolean = false,
    val thumbnailId: String? = null,
) {
    val isPlaying get() = playbackStatus == "playing"
}

@Serializable
data class CpuStats(
    val name: String? = null,
    val usagePercent: Double? = null,
    val temperatureC: Double? = null,
    val clockMhz: Double? = null,
    val powerW: Double? = null,
    val coreUsage: List<Double> = emptyList(),
)

@Serializable
data class RamStats(val totalBytes: Long? = null, val usedBytes: Long? = null, val availableBytes: Long? = null, val usagePercent: Double? = null)

/** Karta graficzna komputera. Brak czujnika = null (w UI: „Niedostępne”). VRAM w bajtach. */
@Serializable
data class GpuStats(
    val name: String = "",
    val usagePercent: Double? = null,
    val temperatureC: Double? = null,
    val clockMhz: Double? = null,
    val memoryClockMhz: Double? = null,
    val vramUsedBytes: Long? = null,
    val vramTotalBytes: Long? = null,
    val powerW: Double? = null,
    val fanRpm: Double? = null,
)

/** Wolumin dyskowy: pojemność/wolne miejsce w bajtach, prędkości w bajtach/s; temperatura tylko z rozszerzonymi czujnikami. */
@Serializable
data class DiskStats(
    val name: String = "",
    val label: String? = null,
    val model: String? = null,
    val totalBytes: Long? = null,
    val freeBytes: Long? = null,
    val readBytesPerSec: Double? = null,
    val writeBytesPerSec: Double? = null,
    val temperatureC: Double? = null,
)

/** Karta sieciowa: prędkości w bajtach/s i łączna ilość przesłanych danych (od uruchomienia interfejsu). */
@Serializable
data class NetworkStats(
    val name: String = "",
    val kind: String = "other",
    val downBytesPerSec: Double? = null,
    val upBytesPerSec: Double? = null,
    val totalReceivedBytes: Long? = null,
    val totalSentBytes: Long? = null,
)

/** Bateria komputera; hasBattery = false dla komputera stacjonarnego. */
@Serializable
data class BatteryStats(
    val hasBattery: Boolean = false,
    val percent: Int? = null,
    val isCharging: Boolean? = null,
    val isPluggedIn: Boolean? = null,
    val remainingMinutes: Int? = null,
)

@Serializable
data class StatsSnapshot(
    val timestamp: Long = 0,
    val cpu: CpuStats = CpuStats(),
    val ram: RamStats = RamStats(),
    val uptimeSeconds: Long = 0,
    val gpus: List<GpuStats>? = null,
    val disks: List<DiskStats>? = null,
    val network: List<NetworkStats>? = null,
    val battery: BatteryStats? = null,
)

@Serializable
data class StateResponse(val volume: VolumeState = VolumeState(), val media: MediaState = MediaState(), val stats: StatsSnapshot? = null)

/** Aplikacja w mikserze głośności (grupa sesji audio jednego programu). */
@Serializable
data class MixerSession(
    val id: String,
    val name: String,
    val processId: Int = 0,
    val volume: Int = 0,
    val muted: Boolean = false,
    val active: Boolean = false,
    val isSystem: Boolean = false,
    val iconId: String? = null,
)

@Serializable
data class MixerState(val sessions: List<MixerSession> = emptyList())

/**
 * Makra: telefon widzi tylko wygląd i flagi przycisków. Treść akcji (ścieżki, adresy, skróty) zostaje na komputerze;
 * uruchomienie polega wyłącznie na wysłaniu identyfikatora przycisku.
 */
/** Opcja zatwierdzona na PC – telefon widzi tylko etykietę. */
@Serializable
data class MacroChoice(val id: String, val label: String)

@Serializable
data class MacroButton(
    val id: String,
    val name: String,
    val iconKey: String = "star",
    val iconId: String? = null,
    val color: String = "#19D3C5",
    val requireConfirmation: Boolean = false,
    val dangerous: Boolean = false,
    /** Lista wyboru URL/folderu (bez ścieżek) – null gdy przycisk nie wymaga parametru. */
    val choices: List<MacroChoice>? = null,
)

@Serializable
data class MacroFolder(
    val id: String,
    val name: String,
    val iconKey: String = "folder",
    val color: String = "#3884FF",
    val buttons: List<MacroButton> = emptyList(),
)

@Serializable
data class MacroProfile(
    val id: String,
    val name: String,
    val buttons: List<MacroButton> = emptyList(),
    val folders: List<MacroFolder> = emptyList(),
)

@Serializable
data class MacroCatalog(val version: String = "0", val enabled: Boolean = true, val profiles: List<MacroProfile> = emptyList())

@Serializable
data class MacroRunRequest(val buttonId: String, val confirmed: Boolean = false, val choiceId: String? = null)

/** Okno na pierwszym planie komputera (uprawnienie monitor). */
@Serializable
data class FocusState(
    val available: Boolean = false,
    val title: String? = null,
    val processName: String? = null,
    val processId: Int = 0,
)

/** Wynik uruchomienia makra (kody odpowiedzi serwera: 202 / 409 / 404 / 429 / 503 / 422 / 403). */
enum class MacroRunOutcome { STARTED, CONFIRMATION_REQUIRED, NOT_FOUND, BUSY, DISABLED, INVALID, FORBIDDEN }

/** Urządzenie audio komputera; id = 16-znakowy skrót identyfikatora punktu końcowego. */
@Serializable
data class AudioDevice(val id: String, val name: String, val isDefault: Boolean = false)

@Serializable
data class AudioDevicesState(val output: List<AudioDevice> = emptyList(), val input: List<AudioDevice> = emptyList())

@Serializable
data class AudioDeviceSetRequest(val flow: String, val deviceId: String)

@Serializable
data class MixerSetRequest(val sessionId: String, val level: Int? = null, val muted: Boolean? = null)

@Serializable
data class VolumeRequest(val level: Int? = null, val muted: Boolean? = null)

@Serializable
data class MediaCommandRequest(val command: String, val positionMs: Long? = null)

@Serializable
data class PingResponse(val t: Long = 0)

object Permissions {
    const val VOLUME = "volume"
    const val MEDIA = "media"
    const val MONITOR = "monitor"
    const val AUDIO_DEVICES = "audiodevices"
    const val MACROS = "macros"
}

object MediaCommands {
    const val PLAY = "play"
    const val PAUSE = "pause"
    const val TOGGLE = "toggle"
    const val NEXT = "next"
    const val PREVIOUS = "previous"
    const val SEEK = "seek"
}

object Hex {
    fun encode(bytes: ByteArray): String = bytes.joinToString("") { "%02x".format(it) }
    fun sha256(bytes: ByteArray): String = encode(MessageDigest.getInstance("SHA-256").digest(bytes))
}

/** Dowód parowania (HMAC-SHA256) – identyczny z implementacją Windows (wektory w protocol/test-vectors.json). */
object PairProof {
    fun normalize(code: String): String = code.filter { it.isLetterOrDigit() && it.code < 128 }.uppercase()

    fun compute(code: String, fingerprint: String, clientNonce: String, deviceId: String): String {
        val mac = Mac.getInstance("HmacSHA256")
        mac.init(SecretKeySpec(normalize(code).toByteArray(Charsets.UTF_8), "HmacSHA256"))
        val data = "${ProtocolConstants.PAIR_CONTEXT}|$fingerprint|$clientNonce|$deviceId"
        return Hex.encode(mac.doFinal(data.toByteArray(Charsets.UTF_8)))
    }
}

/** Zawartość kodu QR: handdeck://pair?v=1&id=..&n=..&a=ip1,ip2&p=port&fp=..&c=KOD */
data class PairingUri(
    val serverId: String,
    val name: String,
    val addresses: List<String>,
    val port: Int,
    val fingerprint: String,
    val code: String,
) {
    companion object {
        private val FP = Regex("^[0-9a-fA-F]{64}$")
        private val ADDR = Regex("^[0-9A-Za-z.:\\-]{1,64}$")

        /** Zwraca null dla każdego niepoprawnego/niepełnego kodu (pełna walidacja danych wejściowych). */
        fun parse(text: String): PairingUri? {
            if (!text.startsWith("handdeck://pair?") || text.length > 1024) return null
            val params = text.substringAfter('?').split('&').mapNotNull {
                val i = it.indexOf('=')
                if (i <= 0) null else it.substring(0, i) to URLDecoder.decode(it.substring(i + 1), "UTF-8")
            }.toMap()
            if (params["v"] != ProtocolConstants.VERSION.toString()) return null
            val id = params["id"]?.takeIf { it.length in 1..64 } ?: return null
            val name = params["n"]?.takeIf { it.length in 1..64 } ?: return null
            val port = params["p"]?.toIntOrNull()?.takeIf { it in 1..65535 } ?: return null
            val fp = params["fp"]?.takeIf { FP.matches(it) }?.lowercase() ?: return null
            val code = params["c"]?.let { PairProof.normalize(it) }?.takeIf { it.length == 16 } ?: return null
            val addrs = params["a"].orEmpty().split(',').filter { it.isNotBlank() }
            if (addrs.isEmpty() || addrs.size > 16 || addrs.any { !ADDR.matches(it) }) return null
            return PairingUri(id, name, addrs, port, fp, code)
        }
    }
}
