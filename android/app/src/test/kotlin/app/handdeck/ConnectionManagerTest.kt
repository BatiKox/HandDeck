package app.handdeck

import app.handdeck.core.net.*
import app.handdeck.core.protocol.PairProof
import app.handdeck.core.protocol.PairRequest
import app.handdeck.data.ComputerDao
import app.handdeck.data.ComputerEntity
import app.handdeck.data.ComputerRepository
import app.handdeck.data.ConnectionMode
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.withTimeout
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.int
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeNotNull
import org.junit.Test
import java.util.concurrent.atomic.AtomicReference

private class FakeTransport(override val kind: TransportKind, private val port: Int) : Transport {
    @Volatile var available = true
    override fun isAvailable() = available
    override suspend fun resolve(computer: KnownComputer): Endpoint? = if (available) Endpoint("127.0.0.1", port, kind) else null
}

private class FakeDao : ComputerDao {
    private val items = MutableStateFlow<List<ComputerEntity>>(emptyList())
    override fun observeAll(): Flow<List<ComputerEntity>> = items
    override suspend fun get(id: String) = items.value.firstOrNull { it.serverId == id }
    override suspend fun upsert(entity: ComputerEntity) { items.value = items.value.filter { it.serverId != entity.serverId } + entity }
    override suspend fun delete(id: String) { items.value = items.value.filter { it.serverId != id } }
    override suspend fun updateAddresses(id: String, addresses: String, transport: String?) {
        items.value = items.value.map { if (it.serverId == id) it.copy(addresses = addresses, lastTransport = transport) else it }
    }
}

/**
 * Logika trybów połączenia (Automatyczny / Tylko Wi-Fi / Tylko USB) wobec PRAWDZIWEGO serwera .NET.
 * Media USB i Wi-Fi są symulowane atrapami transportu; sesje, TLS, uwierzytelnianie i WebSocket są prawdziwe.
 */
class ConnectionManagerTest {
    private val cfg = System.getenv("HANDDECK_TEST_SERVER")?.let { Json.parseToJsonElement(it).jsonObject }

    private suspend fun await(timeoutMs: Long = 10_000, what: String, cond: () -> Boolean) {
        try {
            withTimeout(timeoutMs) { while (!cond()) delay(50) }
        } catch (e: kotlinx.coroutines.TimeoutCancellationException) {
            throw AssertionError("Timeout: $what")
        }
    }

    @Test
    fun modesPreferUsbFallBackToWifiAndReturn() {
        assumeNotNull(cfg)
        val c = cfg!!
        val port = c["port"]!!.jsonPrimitive.int
        val fp = c["fingerprint"]!!.jsonPrimitive.content
        val scope = CoroutineScope(Dispatchers.Default + Job())
        try {
            runBlocking {
                // parowanie
                val seen = AtomicReference<String?>(null)
                DeskApi("127.0.0.1", port, Tls.client(null, seen)).info()
                val code = java.io.File(c["codeFile"]!!.jsonPrimitive.content).readText().trim()
                val deviceId = "phone-cm-" + System.nanoTime()
                val nonce = "nonce" + System.nanoTime()
                val resp = DeskApi("127.0.0.1", port, Tls.client(fp))
                    .pair(PairRequest(deviceId, "CM test", nonce, PairProof.compute(code, fp, nonce, deviceId)))

                val dao = FakeDao()
                val repo = ComputerRepository(dao)
                dao.upsert(ComputerEntity(resp.serverId, resp.serverName, port, fp, "127.0.0.1", resp.token, 0))

                val wifi = FakeTransport(TransportKind.WIFI, port)
                val usb = FakeTransport(TransportKind.USB, port)
                var mode = ConnectionMode.AUTO
                val m = ConnectionManager(scope, repo, { mode }, wifi, usb, decryptToken = { it }, usbPollMs = 200)

                // AUTO: USB dostępne -> preferowane
                m.connect(resp.serverId)
                await(what = "połączenie przez USB") { m.status.value.phase == Phase.CONNECTED && m.status.value.transport == TransportKind.USB }
                assertTrue(m.status.value.authenticated)
                await(what = "opóźnienie") { m.status.value.latencyMs != null }

                // odłączenie kabla: sesja USB ginie, AUTO przełącza na Wi-Fi
                usb.available = false
                m.session.value!!.close()
                await(what = "przełączenie na Wi-Fi") { m.status.value.phase == Phase.CONNECTED && m.status.value.transport == TransportKind.WIFI }

                // ponowne podłączenie kabla: automatyczny powrót na USB
                usb.available = true
                await(what = "powrót na USB") { m.status.value.phase == Phase.CONNECTED && m.status.value.transport == TransportKind.USB }

                // Tylko Wi-Fi: używa Wi-Fi nawet przy dostępnym USB
                mode = ConnectionMode.WIFI_ONLY
                m.reconnectNow()
                await(what = "tryb Tylko Wi-Fi") { m.status.value.phase == Phase.CONNECTED && m.status.value.transport == TransportKind.WIFI }
                delay(600)
                assertEquals(TransportKind.WIFI, m.status.value.transport) // brak samowolnego przełączenia na USB

                // Tylko USB bez kabla: błąd NO_USB, brak połączenia
                mode = ConnectionMode.USB_ONLY
                usb.available = false
                m.reconnectNow()
                await(what = "błąd NO_USB") { m.status.value.error == ErrorCode.NO_USB }
                assertTrue(m.session.value == null)

                // Tylko USB z kablem: łączy się przez USB
                usb.available = true
                await(what = "tryb Tylko USB") { m.status.value.phase == Phase.CONNECTED && m.status.value.transport == TransportKind.USB }

                // wstrzymanie w tle zwalnia połączenie, powrót je odtwarza
                m.setForeground(false)
                assertEquals(Phase.PAUSED, m.status.value.phase)
                assertTrue(m.session.value == null)
                m.setForeground(true)
                await(what = "wznowienie") { m.status.value.phase == Phase.CONNECTED }

                m.disconnect()
                assertEquals(Phase.IDLE, m.status.value.phase)
            }
        } finally {
            scope.cancel()
        }
    }

    @Test
    fun revokedOrInvalidTokenEndsInAuthFailed() {
        assumeNotNull(cfg)
        val c = cfg!!
        val scope = CoroutineScope(Dispatchers.Default + Job())
        try {
            runBlocking {
                val port = c["port"]!!.jsonPrimitive.int
                val dao = FakeDao()
                dao.upsert(ComputerEntity("test-server-id", "PC", port, c["fingerprint"]!!.jsonPrimitive.content, "127.0.0.1", "unknown-token", 0))
                val m = ConnectionManager(scope, ComputerRepository(dao), { ConnectionMode.WIFI_ONLY },
                    FakeTransport(TransportKind.WIFI, port), FakeTransport(TransportKind.USB, port), decryptToken = { it })
                m.connect("test-server-id")
                await(what = "AUTH_FAILED") { m.status.value.phase == Phase.AUTH_FAILED }
                assertTrue(m.session.value == null)
            }
        } finally {
            scope.cancel()
        }
    }
}
