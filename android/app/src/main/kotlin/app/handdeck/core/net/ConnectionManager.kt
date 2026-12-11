package app.handdeck.core.net

import app.handdeck.data.ComputerRepository
import app.handdeck.data.ConnectionMode
import app.handdeck.data.TokenVault
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.yield

enum class Phase { IDLE, SEARCHING, CONNECTING, CONNECTED, RECONNECTING, AUTH_FAILED, ERROR, PAUSED }

enum class ErrorCode { NONE, NOT_FOUND, TOKEN_UNREADABLE, NO_USB, NO_WIFI, NO_ROUTE, CONNECTION_LOST }

/** Stan połączenia widoczny w UI: rodzaj połączenia, status, opóźnienie, uwierzytelnienie i błędy. */
data class ConnectionStatus(
    val computerId: String? = null,
    val computerName: String? = null,
    val phase: Phase = Phase.IDLE,
    val transport: TransportKind? = null,
    val host: String? = null,
    val latencyMs: Int? = null,
    val authenticated: Boolean = false,
    val error: ErrorCode = ErrorCode.NONE,
    val errorDetail: String? = null,
    val usbAvailable: Boolean = false,
)

/**
 * Zarządza cyklem życia połączenia niezależnie od medium. Tryby: Automatyczny (preferuje USB, po odłączeniu kabla
 * przełącza na Wi-Fi i wraca na USB po ponownym podłączeniu), Tylko Wi-Fi, Tylko USB. Automatycznie odnawia
 * połączenie (wykładniczy backoff) i zwalnia zasoby, gdy aplikacja jest w tle.
 */
class ConnectionManager(
    private val scope: CoroutineScope,
    private val repo: ComputerRepository,
    private val modeProvider: suspend () -> ConnectionMode,
    private val wifi: Transport = WifiTransport(),
    private val usb: Transport = UsbTetherTransport(),
    private val decryptToken: (String) -> String? = TokenVault::decrypt,
    private val usbPollMs: Long = 4000,
) {
    private val _status = MutableStateFlow(ConnectionStatus())
    private val _session = MutableStateFlow<DeskSession?>(null)
    val status: StateFlow<ConnectionStatus> = _status.asStateFlow()
    val session: StateFlow<DeskSession?> = _session.asStateFlow()

    private var job: Job? = null
    private var targetId: String? = null
    private var statsWanted = false
    private var mixerWanted = false
    private var devicesWanted = false
    private var macrosWanted = false
    private var focusWanted = false
    private var statsInterval: Int? = null

    fun connect(computerId: String) {
        targetId = computerId
        start()
    }

    fun disconnect() {
        targetId = null
        job?.cancel()
        _session.value?.close()
        _session.value = null
        _status.value = ConnectionStatus()
    }

    /** Ponowna próba natychmiast (np. po zmianie trybu połączenia). */
    fun reconnectNow() {
        if (targetId != null) start()
    }

    fun setForeground(foreground: Boolean) {
        if (targetId == null) return
        if (foreground) start()
        else {
            job?.cancel()
            _session.value?.close()
            _session.value = null
            _status.value = _status.value.copy(phase = Phase.PAUSED, transport = null, latencyMs = null, authenticated = false)
        }
    }

    fun setStatsWanted(wanted: Boolean) {
        statsWanted = wanted
        _session.value?.setStatsWanted(wanted)
    }

    fun setMixerWanted(wanted: Boolean) {
        mixerWanted = wanted
        _session.value?.setMixerWanted(wanted)
    }

    fun setDevicesWanted(wanted: Boolean) {
        devicesWanted = wanted
        _session.value?.setDevicesWanted(wanted)
    }

    fun setMacrosWanted(wanted: Boolean) {
        macrosWanted = wanted
        _session.value?.setMacrosWanted(wanted)
    }

    fun setFocusWanted(wanted: Boolean) {
        focusWanted = wanted
        _session.value?.setFocusWanted(wanted)
    }

    fun setStatsInterval(ms: Int) {
        statsInterval = ms
        _session.value?.setStatsInterval(ms)
    }

    private fun start() {
        job?.cancel()
        // poprzednia sesja jest zamykana synchronicznie, zanim ruszy nowa pętla (brak wyścigu stanów)
        _session.value?.close()
        _session.value = null
        val id = targetId ?: return
        job = scope.launch { runLoop(id) }
    }

    private suspend fun runLoop(id: String) {
        var backoff = 1000L
        while (scope.isActive) {
            val entity = repo.get(id)
            if (entity == null) {
                _status.value = ConnectionStatus(computerId = id, phase = Phase.ERROR, error = ErrorCode.NOT_FOUND)
                return
            }
            val token = decryptToken(entity.tokenEnc)
            if (token == null) {
                _status.value = ConnectionStatus(id, entity.name, Phase.ERROR, error = ErrorCode.TOKEN_UNREADABLE)
                return
            }
            val computer = repo.toKnown(entity)
            val mode = modeProvider()
            val order = when (mode) {
                ConnectionMode.AUTO -> listOf(usb, wifi)
                ConnectionMode.WIFI_ONLY -> listOf(wifi)
                ConnectionMode.USB_ONLY -> listOf(usb)
            }
            val usbAvail = usb.isAvailable()
            _status.value = ConnectionStatus(id, entity.name, Phase.SEARCHING, usbAvailable = usbAvail)

            var session: DeskSession? = null
            for (t in order) {
                if (!t.isAvailable()) continue
                _status.value = _status.value.copy(phase = Phase.CONNECTING, transport = t.kind)
                val ep = t.resolve(computer) ?: continue
                val s = DeskSession(ep, computer.fingerprint, token, scope)
                if (s.open()) {
                    session = s
                    break
                }
                val c = runCatching { s.closed.await() }.getOrNull()
                if (c?.unauthorized == true) {
                    _status.value = ConnectionStatus(id, entity.name, Phase.AUTH_FAILED, error = ErrorCode.NONE)
                    return // token unieważniony po stronie komputera – wymagane ponowne parowanie
                }
            }

            if (session == null) {
                val err = when {
                    mode == ConnectionMode.USB_ONLY && !usbAvail -> ErrorCode.NO_USB
                    mode == ConnectionMode.WIFI_ONLY && !wifi.isAvailable() -> ErrorCode.NO_WIFI
                    else -> ErrorCode.NO_ROUTE
                }
                _status.value = ConnectionStatus(id, entity.name, Phase.RECONNECTING, error = err, usbAvailable = usbAvail)
                delay(backoff)
                backoff = (backoff * 2).coerceAtMost(8000)
                continue
            }

            backoff = 1000
            val ep = session.endpoint
            _session.value = session
            statsInterval?.let { session.setStatsInterval(it) }
            session.setStatsWanted(statsWanted)
            session.setMixerWanted(mixerWanted)
            session.setDevicesWanted(devicesWanted)
            session.setMacrosWanted(macrosWanted)
            session.setFocusWanted(focusWanted)
            _status.value = ConnectionStatus(id, entity.name, Phase.CONNECTED, ep.kind, ep.host, null, true, usbAvailable = usbAvail)
            val addrs = (listOf(ep.host) + computer.addresses).distinct().take(8)
            repo.updateAddresses(id, addrs, ep.kind.name)

            val helpers = mutableListOf<Job>()
            helpers += scope.launch {
                session.latencyMs.collect { l -> _status.value = _status.value.copy(latencyMs = l) }
            }
            if (mode == ConnectionMode.AUTO && ep.kind == TransportKind.WIFI) {
                // Po podłączeniu kabla (USB tethering) wracamy na USB bez ręcznej interwencji.
                helpers += scope.launch {
                    while (true) {
                        delay(usbPollMs)
                        val avail = usb.isAvailable()
                        _status.value = _status.value.copy(usbAvailable = avail)
                        if (avail && usb.resolve(computer) != null) {
                            session.close()
                            break
                        }
                    }
                }
            }

            val closed = try {
                session.closed.await()
            } finally {
                helpers.forEach { it.cancel() }
                session.close()
                if (_session.value === session) _session.value = null
            }
            yield()
            if (closed.unauthorized) {
                _status.value = ConnectionStatus(id, entity.name, Phase.AUTH_FAILED)
                return
            }
            _status.value = ConnectionStatus(id, entity.name, Phase.RECONNECTING, error = ErrorCode.CONNECTION_LOST, errorDetail = closed.reason)
            delay(500)
        }
    }
}
