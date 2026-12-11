package app.handdeck

import android.app.Application
import android.os.Build
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import androidx.lifecycle.ProcessLifecycleOwner
import app.handdeck.core.net.ConnectionManager
import app.handdeck.core.net.Pairer
import app.handdeck.dash.AlarmItem
import app.handdeck.dash.AndroidRinger
import app.handdeck.dash.AppConfig
import app.handdeck.dash.BackgroundStore
import app.handdeck.dash.ConfigRepository
import app.handdeck.dash.DashProfiles
import app.handdeck.dash.RingEvent
import app.handdeck.dash.TimeEngine
import app.handdeck.data.AppDatabase
import app.handdeck.data.ComputerRepository
import app.handdeck.data.SettingsRepository
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch

/** Prosty kontener zależności (singletony na czas życia procesu). */
class AppContainer(app: Application) {
    val scope = CoroutineScope(SupervisorJob() + Dispatchers.Default)
    val database = AppDatabase.create(app)
    val computers = ComputerRepository(database.computers())
    val settings = SettingsRepository(app)
    val connection = ConnectionManager(scope, computers, modeProvider = { settings.mode.first() })
    val config = ConfigRepository(app)
    val backgrounds = BackgroundStore(app)
    /** Aktualna konfiguracja pulpitu (zawsze dostępna – wczytywana przy starcie). */
    val configState: StateFlow<AppConfig> = config.config.stateIn(scope, SharingStarted.Eagerly, DashProfiles.defaultConfig())

    // budziki, minutnik i stoper (decyzja D23: działają, gdy aplikacja jest otwarta lub proces żyje)
    val alarms = MutableStateFlow<List<AlarmItem>>(emptyList())
    val ringing = MutableStateFlow<RingEvent?>(null)
    val time = TimeEngine(clock = { android.os.SystemClock.elapsedRealtime() }, now = { java.time.LocalDateTime.now() }, ringer = AndroidRinger(app)) { list ->
        alarms.value = list
        scope.launch { config.saveAlarms(list) }
    }

    init {
        scope.launch {
            time.load(config.alarms.first())
            alarms.value = time.alarms
            while (true) {
                delay(1000)
                time.tick()
                if (ringing.value != time.ringing) ringing.value = time.ringing
            }
        }
    }

    fun stopRinging() { time.stopRinging(); ringing.value = null }

    fun snoozeRinging() { time.snooze(5); ringing.value = null }

    private val deviceName = "${Build.MANUFACTURER} ${Build.MODEL}".trim().take(64).ifBlank { "Android" }
    val pairer = Pairer(computers, settings, deviceName)
}

class HandDeckApp : Application() {
    lateinit var container: AppContainer
        private set

    override fun onCreate() {
        super.onCreate()
        container = AppContainer(this)
        // Oszczędność baterii: gdy aplikacja trafia w tło, zamykamy połączenie; po powrocie odtwarzamy je automatycznie.
        ProcessLifecycleOwner.get().lifecycle.addObserver(
            LifecycleEventObserver { _, event ->
                when (event) {
                    Lifecycle.Event.ON_START -> container.connection.setForeground(true)
                    Lifecycle.Event.ON_STOP -> container.connection.setForeground(false)
                    else -> Unit
                }
            },
        )
    }
}
