package app.handdeck.ui

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewModelScope
import androidx.lifecycle.viewmodel.CreationExtras
import app.handdeck.AppContainer
import app.handdeck.HandDeckApp
import app.handdeck.core.net.ConnectionStatus
import app.handdeck.core.net.Discovery
import app.handdeck.core.net.LocalNetworks
import app.handdeck.core.net.PairResult
import app.handdeck.core.protocol.DiscoveryReply
import app.handdeck.core.protocol.AudioDevicesState
import app.handdeck.core.protocol.MacroButton
import app.handdeck.dash.StatsHistory
import app.handdeck.dash.WeatherApi
import app.handdeck.dash.WeatherLocation
import app.handdeck.dash.WeatherNow
import app.handdeck.core.protocol.FocusState
import app.handdeck.core.protocol.MacroCatalog
import app.handdeck.core.protocol.MacroRunOutcome
import app.handdeck.core.protocol.MediaState
import app.handdeck.core.protocol.MixerState
import app.handdeck.core.protocol.PairingUri
import app.handdeck.core.protocol.StatsSnapshot
import app.handdeck.core.protocol.VolumeState
import app.handdeck.data.ComputerEntity
import app.handdeck.data.ConnectionMode
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.flatMapLatest
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.flowOf
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

class Factory(private val container: AppContainer, private val create: (AppContainer) -> ViewModel) : ViewModelProvider.Factory {
    @Suppress("UNCHECKED_CAST")
    override fun <T : ViewModel> create(modelClass: Class<T>, extras: CreationExtras): T = create(container) as T
}

// ------------------------------------------------------------------ Komputery

data class DiscoveredComputer(val host: String, val reply: DiscoveryReply)

class ComputersViewModel(private val c: AppContainer) : ViewModel() {
    val computers: StateFlow<List<ComputerEntity>> =
        c.computers.all.stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), emptyList())

    fun remove(id: String) {
        viewModelScope.launch {
            if (c.connection.status.value.computerId == id) c.connection.disconnect()
            c.computers.delete(id)
        }
    }

    fun connect(id: String) {
        viewModelScope.launch { c.settings.setLastComputer(id) }
        c.connection.connect(id)
    }

    suspend fun lastComputerId(): String? =
        c.settings.lastComputer.first()?.takeIf { c.computers.get(it) != null }
}

// ------------------------------------------------------------------ Parowanie

sealed interface PairUiState {
    data object Idle : PairUiState
    data object Busy : PairUiState
    data class Done(val serverId: String, val name: String) : PairUiState
    data class Error(val result: PairResult.Failure?, val invalidQr: Boolean = false) : PairUiState
}

class PairViewModel(private val c: AppContainer) : ViewModel() {
    private val _state = MutableStateFlow<PairUiState>(PairUiState.Idle)
    val state: StateFlow<PairUiState> = _state.asStateFlow()

    private val _found = MutableStateFlow<List<DiscoveredComputer>>(emptyList())
    val found: StateFlow<List<DiscoveredComputer>> = _found.asStateFlow()
    private val _scanning = MutableStateFlow(false)
    val scanning: StateFlow<Boolean> = _scanning.asStateFlow()
    private val _scanned = MutableStateFlow(false)
    val scanned: StateFlow<Boolean> = _scanned.asStateFlow()

    fun reset() { _state.value = PairUiState.Idle }

    fun pairWithQr(text: String) {
        if (_state.value is PairUiState.Busy) return
        val uri = PairingUri.parse(text)
        if (uri == null) { _state.value = PairUiState.Error(null, invalidQr = true); return }
        launchPair {
            c.pairer.pair(uri.addresses, uri.port, uri.code, uri.fingerprint, uri.serverId)
        }
    }

    fun pairManual(host: String, port: Int, code: String) {
        if (_state.value is PairUiState.Busy) return
        launchPair { c.pairer.pair(listOf(host.trim()), port, code, null, null) }
    }

    private fun launchPair(block: suspend () -> PairResult) {
        _state.value = PairUiState.Busy
        viewModelScope.launch {
            _state.value = when (val r = block()) {
                is PairResult.Success -> PairUiState.Done(r.serverId, r.name)
                is PairResult.Failure -> PairUiState.Error(r)
            }
        }
    }

    fun scanNetwork() {
        if (_scanning.value) return
        _scanning.value = true
        viewModelScope.launch {
            val nets = LocalNetworks.all().filter { it.kind != null }
            _found.value = Discovery.scan(nets).map { DiscoveredComputer(it.first, it.second) }
            _scanned.value = true
            _scanning.value = false
        }
    }

    fun startConnection(serverId: String) {
        viewModelScope.launch { c.settings.setLastComputer(serverId) }
        c.connection.connect(serverId)
    }
}

// ------------------------------------------------------------------ Dashboard

@OptIn(ExperimentalCoroutinesApi::class)
class DashboardViewModel(private val c: AppContainer) : ViewModel() {
    val status: StateFlow<ConnectionStatus> = c.connection.status

    val volume: StateFlow<VolumeState?> = c.connection.session
        .flatMapLatest { it?.volume ?: flowOf(null) }
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), null)

    val media: StateFlow<MediaState?> = c.connection.session
        .flatMapLatest { it?.media ?: flowOf(null) }
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), null)

    val stats: StateFlow<StatsSnapshot?> = c.connection.session
        .flatMapLatest { it?.stats ?: flowOf(null) }
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), null)

    val permissions: StateFlow<Set<String>> = c.connection.session
        .flatMapLatest { it?.permissions ?: flowOf(emptySet()) }
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), emptySet())

    val mixer: StateFlow<MixerState?> = c.connection.session
        .flatMapLatest { it?.mixer ?: flowOf(null) }
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), null)

    val audioDevices: StateFlow<AudioDevicesState?> = c.connection.session
        .flatMapLatest { it?.devices ?: flowOf(null) }
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), null)

    private val _icons = MutableStateFlow<Map<String, ImageBitmap>>(emptyMap())
    /** Ikony aplikacji z miksera (iconId -> bitmapa), pobierane leniwie. */
    val icons: StateFlow<Map<String, ImageBitmap>> = _icons.asStateFlow()
    private val iconRequests = mutableSetOf<String>()

    val macros: StateFlow<MacroCatalog?> = c.connection.session
        .flatMapLatest { it?.macros ?: flowOf(null) }
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), null)

    val focus: StateFlow<FocusState?> = c.connection.session
        .flatMapLatest { it?.focus ?: flowOf(null) }
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), null)

    private val _macroIcons = MutableStateFlow<Map<String, ImageBitmap>>(emptyMap())
    /** Własne ikony przycisków makr (iconId -> bitmapa), pobierane leniwie. */
    val macroIcons: StateFlow<Map<String, ImageBitmap>> = _macroIcons.asStateFlow()
    private val macroIconRequests = mutableSetOf<String>()

    /** Wynik ostatniego uruchomienia makra (null = brak komunikatu). */
    data class MacroRunUi(val buttonName: String, val outcome: MacroRunOutcome?, val error: String? = null)

    private val _macroStatus = MutableStateFlow<MacroRunUi?>(null)
    val macroStatus: StateFlow<MacroRunUi?> = _macroStatus.asStateFlow()
    private var macroStatusJob: Job? = null

    // ---- historia statystyk (pamięć telefonu, ~5 min), pogoda, czas
    val history = StatsHistory()
    private val _historyTick = MutableStateFlow(0)
    /** Licznik zmieniany przy każdej nowej próbce – wykresy odświeżają się po jego zmianie. */
    val historyTick: StateFlow<Int> = _historyTick.asStateFlow()

    val time get() = c.time
    val alarms = c.alarms

    sealed interface WeatherUi {
        data object Idle : WeatherUi
        data object Loading : WeatherUi
        data class Ok(val now: WeatherNow, val place: String, val atMillis: Long) : WeatherUi
        data class Failed(val message: String?) : WeatherUi
    }

    private val weatherApi = WeatherApi()
    private val _weather = MutableStateFlow<WeatherUi>(WeatherUi.Idle)
    val weather: StateFlow<WeatherUi> = _weather.asStateFlow()

    /** Pobiera pogodę dla zapisanego miasta (cache 15 min). To jedyne połączenie poza siecią lokalną (D22). */
    fun refreshWeather(force: Boolean = false) {
        val loc = c.configState.value.weather
        if (loc == null) { _weather.value = WeatherUi.Idle; return }
        val cur = _weather.value
        if (!force && cur is WeatherUi.Ok && cur.place == loc.name && System.currentTimeMillis() - cur.atMillis < 15 * 60_000) return
        if (cur is WeatherUi.Loading) return
        _weather.value = WeatherUi.Loading
        viewModelScope.launch {
            _weather.value = try {
                weatherApi.forecast(loc)?.let { WeatherUi.Ok(it, loc.name, System.currentTimeMillis()) } ?: WeatherUi.Failed(null)
            } catch (e: Exception) {
                WeatherUi.Failed(e.message)
            }
        }
    }

    suspend fun searchCity(query: String, language: String): List<WeatherLocation>? =
        try { weatherApi.search(query, language) } catch (e: Exception) { null }

    fun setStatsInterval(ms: Int) {
        history.intervalMs = ms
        c.connection.setStatsInterval(ms)
    }

    fun stopRinging() = c.stopRinging()

    fun snoozeRinging() = c.snoozeRinging()

    val clockOffsetMs: Long get() = c.connection.session.value?.clockOffsetMs ?: 0

    private val _art = MutableStateFlow<ImageBitmap?>(null)
    val art: StateFlow<ImageBitmap?> = _art.asStateFlow()
    private var artId: String? = null
    private var artJob: Job? = null

    init {
        viewModelScope.launch {
            media.collect { m ->
                val id = m?.thumbnailId
                if (id == artId) return@collect
                artId = id
                artJob?.cancel()
                if (id == null) { _art.value = null; return@collect }
                artJob = launch {
                    val bytes = runCatching { c.connection.session.value?.api?.thumbnail(id) }.getOrNull()
                    _art.value = bytes?.let { decodeArt(it) }
                }
            }
        }
    }

    init {
        viewModelScope.launch {
            mixer.collect { m ->
                m?.sessions?.mapNotNull { it.iconId }?.distinct()?.filter { iconRequests.add(it) }?.forEach { id ->
                    launch {
                        val bytes = runCatching { c.connection.session.value?.api?.mixerIcon(id) }.getOrNull()
                        val bmp = bytes?.let { decodeArt(it) }
                        if (bmp != null) _icons.value = _icons.value + (id to bmp) else iconRequests.remove(id)
                    }
                }
            }
        }
    }

    init {
        viewModelScope.launch {
            macros.collect { cat ->
                cat?.let { all -> all.profiles.flatMap { p -> p.buttons + p.folders.flatMap { it.buttons } } }
                    ?.mapNotNull { it.iconId }?.distinct()?.filter { macroIconRequests.add(it) }?.forEach { id ->
                        launch {
                            val bytes = runCatching { c.connection.session.value?.api?.macroIcon(id) }.getOrNull()
                            val bmp = bytes?.let { decodeArt(it) }
                            if (bmp != null) _macroIcons.value = _macroIcons.value + (id to bmp) else macroIconRequests.remove(id)
                        }
                    }
            }
        }
    }

    init {
        viewModelScope.launch {
            stats.collect { s ->
                if (s != null) {
                    history.add(s)
                    _historyTick.value = _historyTick.value + 1
                }
            }
        }
    }

    private suspend fun decodeArt(bytes: ByteArray): ImageBitmap? = withContext(Dispatchers.Default) {
        val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
        BitmapFactory.decodeByteArray(bytes, 0, bytes.size, bounds)
        var sample = 1
        while (bounds.outWidth / sample > 600) sample *= 2
        val opts = BitmapFactory.Options().apply { inSampleSize = sample; inPreferredConfig = Bitmap.Config.ARGB_8888 }
        BitmapFactory.decodeByteArray(bytes, 0, bytes.size, opts)?.asImageBitmap()
    }

    fun setStatsWanted(wanted: Boolean) = c.connection.setStatsWanted(wanted)

    fun setMixerWanted(wanted: Boolean) = c.connection.setMixerWanted(wanted)

    fun setMacrosWanted(wanted: Boolean) = c.connection.setMacrosWanted(wanted)

    /** Uruchamia makro po identyfikatorze przycisku (REST – daje natychmiastową informację zwrotną). */
    fun runMacro(button: MacroButton, confirmed: Boolean, choiceId: String? = null) {
        viewModelScope.launch {
            val api = c.connection.session.value?.api
            val result = if (api == null) MacroRunUi(button.name, null, "offline") else try {
                MacroRunUi(button.name, api.runMacro(button.id, confirmed, choiceId))
            } catch (e: Exception) {
                MacroRunUi(button.name, null, e.message ?: e.javaClass.simpleName)
            }
            _macroStatus.value = result
            macroStatusJob?.cancel()
            macroStatusJob = launch { delay(4000); _macroStatus.value = null }
        }
    }

    fun setDevicesWanted(wanted: Boolean) = c.connection.setDevicesWanted(wanted)

    fun setFocusWanted(wanted: Boolean) = c.connection.setFocusWanted(wanted)

    fun setDefaultAudioDevice(flow: String, deviceId: String) { c.connection.session.value?.setDefaultAudioDevice(flow, deviceId) }

    fun setMixer(sessionId: String, level: Int?, muted: Boolean?) { c.connection.session.value?.setMixer(sessionId, level, muted) }

    fun setVolume(level: Int?, muted: Boolean?) { c.connection.session.value?.setVolume(level, muted) }

    fun mediaCommand(command: String, positionMs: Long? = null) { c.connection.session.value?.mediaCommand(command, positionMs) }

    fun disconnect() {
        c.connection.disconnect()
        viewModelScope.launch { c.settings.setLastComputer(null) } // świadome wyjście: nie otwieraj automatycznie przy starcie
    }

    fun retry() = c.connection.reconnectNow()
}

// ------------------------------------------------------------------ Ustawienia

class SettingsViewModel(private val c: AppContainer) : ViewModel() {
    val mode: StateFlow<ConnectionMode> = c.settings.mode.stateIn(viewModelScope, SharingStarted.Eagerly, ConnectionMode.AUTO)

    fun setMode(m: ConnectionMode) {
        viewModelScope.launch {
            c.settings.setMode(m)
            delay(50)
            c.connection.reconnectNow()
        }
    }
}
