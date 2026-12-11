package app.handdeck.data

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import androidx.datastore.core.DataStore
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import androidx.room.Dao
import androidx.room.Database
import androidx.room.Entity
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.PrimaryKey
import androidx.room.Query
import androidx.room.Room
import androidx.room.RoomDatabase
import app.handdeck.core.net.KnownComputer
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.map
import java.security.KeyStore
import java.util.UUID
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

// ------------------------------------------------------------------ Room

@Entity(tableName = "computers")
data class ComputerEntity(
    @PrimaryKey val serverId: String,
    val name: String,
    val port: Int,
    val fingerprint: String,
    /** Adresy IPv4 oddzielone przecinkami (ostatnio znane). */
    val addresses: String,
    /** Token zaszyfrowany kluczem z Android Keystore (AES-GCM), Base64. */
    val tokenEnc: String,
    val pairedAt: Long,
    val lastTransport: String? = null,
)

@Dao
interface ComputerDao {
    @Query("SELECT * FROM computers ORDER BY pairedAt DESC")
    fun observeAll(): Flow<List<ComputerEntity>>

    @Query("SELECT * FROM computers WHERE serverId = :id")
    suspend fun get(id: String): ComputerEntity?

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun upsert(entity: ComputerEntity)

    @Query("DELETE FROM computers WHERE serverId = :id")
    suspend fun delete(id: String)

    @Query("UPDATE computers SET addresses = :addresses, lastTransport = :transport WHERE serverId = :id")
    suspend fun updateAddresses(id: String, addresses: String, transport: String?)
}

@Database(entities = [ComputerEntity::class], version = 1, exportSchema = false)
abstract class AppDatabase : RoomDatabase() {
    abstract fun computers(): ComputerDao

    companion object {
        fun create(context: Context): AppDatabase =
            Room.databaseBuilder(context, AppDatabase::class.java, "handdeck.db").build()
    }
}

// ------------------------------------------------------------------ Keystore

/** Szyfrowanie tokenów kluczem AES-256-GCM przechowywanym w Android Keystore (klucz nie opuszcza modułu). */
object TokenVault {
    private const val ALIAS = "handdeck_token_key"
    private const val PROVIDER = "AndroidKeyStore"

    private fun key(): SecretKey {
        val ks = KeyStore.getInstance(PROVIDER).apply { load(null) }
        (ks.getKey(ALIAS, null) as? SecretKey)?.let { return it }
        val gen = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, PROVIDER)
        gen.init(
            KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setKeySize(256)
                .build(),
        )
        return gen.generateKey()
    }

    fun encrypt(plain: String): String {
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.ENCRYPT_MODE, key())
        val ct = c.doFinal(plain.toByteArray(Charsets.UTF_8))
        return Base64.encodeToString(c.iv + ct, Base64.NO_WRAP)
    }

    fun decrypt(encoded: String): String? = runCatching {
        val raw = Base64.decode(encoded, Base64.NO_WRAP)
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.DECRYPT_MODE, key(), GCMParameterSpec(128, raw.copyOfRange(0, 12)))
        String(c.doFinal(raw.copyOfRange(12, raw.size)), Charsets.UTF_8)
    }.getOrNull()
}

// ------------------------------------------------------------------ DataStore

private val Context.dataStore: DataStore<Preferences> by preferencesDataStore("handdeck_settings")

enum class ConnectionMode { AUTO, WIFI_ONLY, USB_ONLY }

class SettingsRepository(private val context: Context) {
    private val modeKey = stringPreferencesKey("connection_mode")
    private val deviceIdKey = stringPreferencesKey("device_id")
    private val lastComputerKey = stringPreferencesKey("last_computer")

    val mode: Flow<ConnectionMode> = context.dataStore.data.map { p ->
        runCatching { ConnectionMode.valueOf(p[modeKey] ?: "AUTO") }.getOrDefault(ConnectionMode.AUTO)
    }

    suspend fun setMode(mode: ConnectionMode) {
        context.dataStore.edit { it[modeKey] = mode.name }
    }

    val lastComputer: Flow<String?> = context.dataStore.data.map { it[lastComputerKey] }

    suspend fun setLastComputer(id: String?) {
        context.dataStore.edit { if (id == null) it.remove(lastComputerKey) else it[lastComputerKey] = id }
    }

    /** Stały, losowy identyfikator tej instalacji (używany jako deviceId przy parowaniu). */
    suspend fun deviceId(): String {
        var id: String? = null
        context.dataStore.edit { p ->
            id = p[deviceIdKey] ?: ("phone-" + UUID.randomUUID().toString().replace("-", "")).also { p[deviceIdKey] = it }
        }
        return id!!
    }
}

class ComputerRepository(private val dao: ComputerDao) {
    val all: Flow<List<ComputerEntity>> = dao.observeAll()

    suspend fun get(id: String) = dao.get(id)

    suspend fun save(entity: ComputerEntity) = dao.upsert(entity)

    suspend fun delete(id: String) = dao.delete(id)

    suspend fun updateAddresses(id: String, addresses: List<String>, transport: String?) =
        dao.updateAddresses(id, addresses.joinToString(","), transport)

    fun toKnown(e: ComputerEntity) = KnownComputer(
        e.serverId, e.name, e.port, e.fingerprint, e.addresses.split(',').filter { it.isNotBlank() },
    )
}
