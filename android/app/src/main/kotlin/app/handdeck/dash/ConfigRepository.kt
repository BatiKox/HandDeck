package app.handdeck.dash

import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.media.AudioAttributes
import android.media.Ringtone
import android.media.RingtoneManager
import android.net.Uri
import android.os.Build
import android.os.VibrationEffect
import android.os.Vibrator
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.datastore.core.DataStore
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.withContext
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.io.File

private val Context.dashStore: DataStore<Preferences> by preferencesDataStore("handdeck_dashboard")

/**
 * Konfiguracja pulpitu (profile, układy, motyw, tryb biurkowy) i budziki – zapisywane jako JSON w DataStore.
 * Każdy zapis przechodzi przez [ConfigSanitizer], więc uszkodzone lub zaimportowane dane nie mogą zepsuć aplikacji.
 */
class ConfigRepository(private val context: Context) {
    private val configKey = stringPreferencesKey("config")
    private val alarmsKey = stringPreferencesKey("alarms")
    private val json = Json { ignoreUnknownKeys = true; encodeDefaults = true }

    val config: Flow<AppConfig> = context.dashStore.data.map { ConfigIO.load(it[configKey]) }

    suspend fun update(transform: (AppConfig) -> AppConfig) {
        context.dashStore.edit { prefs ->
            val current = ConfigIO.load(prefs[configKey])
            prefs[configKey] = ConfigIO.export(ConfigSanitizer.sanitize(transform(current)))
        }
    }

    val alarms: Flow<List<AlarmItem>> = context.dashStore.data.map { prefs ->
        runCatching { json.decodeFromString<List<AlarmItem>>(prefs[alarmsKey] ?: "[]") }.getOrDefault(emptyList())
            .filter { it.hour in 0..23 && it.minute in 0..59 }.take(30)
    }

    suspend fun saveAlarms(list: List<AlarmItem>) {
        context.dashStore.edit { it[alarmsKey] = json.encodeToString(list.take(30).map { a -> a.copy(label = a.label.take(40)) }) }
    }
}

/** Tło z własnego zdjęcia: kopia pomniejszona do 1920 px w pamięci aplikacji (bez uprawnień do pamięci masowej). */
class BackgroundStore(private val context: Context) {
    private val dir get() = File(context.filesDir, "backgrounds").apply { mkdirs() }
    private val safeName = Regex("^[A-Za-z0-9_.-]{1,64}$")

    /** Zwraca nazwę zapisanego pliku albo null, gdy wybrany plik nie jest obrazem. */
    suspend fun import(uri: Uri): String? = withContext(Dispatchers.IO) {
        try {
            val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
            context.contentResolver.openInputStream(uri)?.use { BitmapFactory.decodeStream(it, null, bounds) }
            if (bounds.outWidth <= 0 || bounds.outHeight <= 0) return@withContext null
            var sample = 1
            while (maxOf(bounds.outWidth, bounds.outHeight) / sample > 1920) sample *= 2
            val bmp = context.contentResolver.openInputStream(uri)?.use {
                BitmapFactory.decodeStream(it, null, BitmapFactory.Options().apply { inSampleSize = sample })
            } ?: return@withContext null
            dir.listFiles()?.forEach { it.delete() }
            val name = "bg-${System.currentTimeMillis()}.jpg"
            File(dir, name).outputStream().use { bmp.compress(Bitmap.CompressFormat.JPEG, 85, it) }
            bmp.recycle()
            name
        } catch (e: Exception) {
            null
        }
    }

    suspend fun load(name: String?): ImageBitmap? = withContext(Dispatchers.IO) {
        if (name == null || !safeName.matches(name)) return@withContext null
        val f = File(dir, name)
        if (!f.exists()) null else BitmapFactory.decodeFile(f.absolutePath)?.asImageBitmap()
    }

    suspend fun clear() = withContext(Dispatchers.IO) { dir.listFiles()?.forEach { it.delete() } }
}

/** Dźwięk i wibracja alarmu (domyślny dzwonek alarmu systemowego). */
class AndroidRinger(private val context: Context) : Ringer {
    private var ringtone: Ringtone? = null

    @Suppress("DEPRECATION")
    override fun start() {
        runCatching {
            val uri = RingtoneManager.getDefaultUri(RingtoneManager.TYPE_ALARM) ?: RingtoneManager.getDefaultUri(RingtoneManager.TYPE_RINGTONE)
            ringtone = RingtoneManager.getRingtone(context, uri)?.apply {
                audioAttributes = AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_ALARM).setContentType(AudioAttributes.CONTENT_TYPE_SONIFICATION).build()
                if (Build.VERSION.SDK_INT >= 28) isLooping = true
                play()
            }
            val vibrator = context.getSystemService(Context.VIBRATOR_SERVICE) as? Vibrator
            vibrator?.vibrate(VibrationEffect.createWaveform(longArrayOf(0, 600, 400), 0))
        }
    }

    @Suppress("DEPRECATION")
    override fun stop() {
        runCatching { ringtone?.stop() }
        ringtone = null
        runCatching { (context.getSystemService(Context.VIBRATOR_SERVICE) as? Vibrator)?.cancel() }
    }
}
