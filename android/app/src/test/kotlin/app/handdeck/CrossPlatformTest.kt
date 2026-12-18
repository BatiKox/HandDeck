package app.handdeck

import app.handdeck.dash.*
import kotlinx.coroutines.flow.first
import app.handdeck.core.net.ApiException
import app.handdeck.core.net.DeskApi
import app.handdeck.core.net.DeskSession
import app.handdeck.core.net.Endpoint
import app.handdeck.core.net.Tls
import app.handdeck.core.net.TransportKind
import app.handdeck.core.protocol.PairProof
import app.handdeck.core.protocol.PairRequest
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.withTimeout
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.int
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Assume.assumeNotNull
import org.junit.Test
import java.util.concurrent.atomic.AtomicReference

/**
 * Test międzyplatformowy: klient Kotlin kontra PRAWDZIWY serwer .NET (tests/HandDeck.TestServer).
 * Uruchamiany przez scripts/run-integration.ps1, który ustawia zmienną HANDDECK_TEST_SERVER
 * (JSON: port, fingerprint, serverId, codeFile). Bez niej testy są pomijane.
 */
class CrossPlatformTest {
    private val cfg = System.getenv("HANDDECK_TEST_SERVER")?.let { Json.parseToJsonElement(it).jsonObject }

    // Serwer ogranicza parowanie do 5 prób/min na IP – jedno parowanie jest współdzielone przez testy tej klasy.
    private fun pair(): Triple<String, String, Int> = cached ?: doPair().also { cached = it }

    private companion object {
        @Volatile var cached: Triple<String, String, Int>? = null
    }

    private fun doPair(name: String = "JVM test"): Triple<String, String, Int> = runBlocking {
        val c = cfg!!
        val port = c["port"]!!.jsonPrimitive.int
        val fp = c["fingerprint"]!!.jsonPrimitive.content
        val seen = AtomicReference<String?>(null)
        val info = DeskApi("127.0.0.1", port, Tls.client(null, seen)).info()
        assertEquals(c["serverId"]!!.jsonPrimitive.content, info.serverId)
        assertEquals(fp, seen.get()) // odcisk widziany w TLS = odcisk zgłoszony przez serwer
        val nonce = "nonce" + System.nanoTime()
        val deviceId = "phone-" + System.nanoTime()
        // kod jest jednorazowy; serwer testowy po każdym użyciu zapisuje nowy w pliku
        val code = java.io.File(c["codeFile"]!!.jsonPrimitive.content).readText().trim()
        val proof = PairProof.compute(code, seen.get()!!, nonce, deviceId)
        val resp = DeskApi("127.0.0.1", port, Tls.client(fp)).pair(PairRequest(deviceId, name, nonce, proof))
        assertEquals(fp, resp.fingerprint)
        Triple(resp.token, fp, port)
    }

    @Test
    fun dashboardRoundTrip() {
        assumeNotNull(cfg)
        val (token, fp, port) = doPair("JVM dashboard")
        val scope = CoroutineScope(Job() + Dispatchers.IO)
        val s = DeskSession(Endpoint("127.0.0.1", port, TransportKind.WIFI), fp, token, scope)
        try {
            runBlocking {
                withTimeout(25000) {
                    assertTrue(s.open())
                    suspend fun ticket(previous: String?) = s.layoutTicket.first { it != null && it != previous }!!
                    val id = ticket(null)
                    val request = s.api.layout(id)
                    val start = AppConfig(profiles = listOf(DashProfile(name = "Original")))
                    val next = start.receiveLayout(request, start.activeFile())
                    assertEquals("cpu", next.activeProfile.portrait.pages.first().widgets.first().type)
                    s.api.replyLayout(LayoutReply(id, "ok"))
                    val pull = ticket(id)
                    assertEquals("pull", s.api.layout(pull).action)
                    s.api.replyLayout(LayoutReply(pull, "ok", next.activeFile()))
                    val replace = ticket(pull)
                    assertEquals(next.activeFile(), s.api.layout(replace).file)
                    s.api.replyLayout(LayoutReply(replace, "declined"))
                }
            }
        } finally { s.close(); scope.cancel() }
    }

    @Test
    fun pairingAndRestAgainstRealServer() {
        assumeNotNull(cfg)
        val (token, fp, port) = pair()
        runBlocking {
            val api = DeskApi("127.0.0.1", port, Tls.client(fp), token)
            val state = api.state()
            assertTrue(state.volume.available)
            assertEquals(55, api.setVolume(55, null).level)
            assertEquals("Utwór", api.mediaCommand("next").title)
            val (serverTime, rtt) = api.ping()
            assertTrue(kotlin.math.abs(serverTime - System.currentTimeMillis()) < 5000)
            assertTrue(rtt >= 0)
            try {
                DeskApi("127.0.0.1", port, Tls.client(fp), "wrong-token").state()
                fail("Zły token powinien zostać odrzucony")
            } catch (e: ApiException) {
                assertTrue(e.isUnauthorized)
            }
        }
    }

    @Test
    fun wrongProofIsRejectedByRealServer() {
        assumeNotNull(cfg)
        val c = cfg!!
        val port = c["port"]!!.jsonPrimitive.int
        val fp = c["fingerprint"]!!.jsonPrimitive.content
        runBlocking {
            val bad = PairProof.compute("AAAA-AAAA-AAAA-AAAA", fp, "nonce12345678", "phone-12345678")
            try {
                DeskApi("127.0.0.1", port, Tls.client(fp)).pair(PairRequest("phone-12345678", "x", "nonce12345678", bad))
                fail("Błędny dowód powinien zostać odrzucony")
            } catch (e: ApiException) {
                assertTrue(e.isForbidden || e.code == 429)
            }
        }
    }

    @Test
    fun websocketSessionAgainstRealServer() {
        assumeNotNull(cfg)
        val (token, fp, port) = pair()
        val scope = CoroutineScope(Dispatchers.Default + Job())
        try {
            runBlocking {
                val s = DeskSession(Endpoint("127.0.0.1", port, TransportKind.WIFI), fp, token, scope)
                assertTrue("połączenie WSS powinno się udać", s.open())
                s.setStatsWanted(true)
                withTimeout(8000) {
                    while (s.volume.value == null || s.media.value == null || s.stats.value == null || s.latencyMs.value == null) delay(50)
                }
                assertEquals("Test CPU", s.stats.value!!.cpu.name)
                assertNotNull(s.stats.value!!.ram.totalBytes)
                val gpu = s.stats.value!!.gpus!!.first()
                assertEquals("Test GPU", gpu.name)
                assertEquals(33.3, gpu.usagePercent!!, 0.001)
                assertEquals(8L shl 30, gpu.vramTotalBytes)
                assertEquals(null, gpu.fanRpm) // brak czujnika = null
                val disk = s.stats.value!!.disks!!.first()
                assertEquals("C:", disk.name)
                assertEquals(500_000_000_000L, disk.totalBytes)
                assertEquals(null, disk.temperatureC)
                val net = s.stats.value!!.network!!.first()
                assertEquals(1000.0, net.downBytesPerSec!!, 0.001)
                assertEquals(false, s.stats.value!!.battery!!.hasBattery)
                assertTrue(s.permissions.value.containsAll(listOf("volume", "media", "monitor")))
                assertTrue(kotlin.math.abs(s.clockOffsetMs) < 5000)

                assertTrue(s.setVolume(71, null))
                withTimeout(5000) { while (s.volume.value?.level != 71) delay(50) }
                assertTrue(s.mediaCommand("toggle"))
                s.close()
                assertFalse(s.closed.await().unauthorized)
            }
        } finally {
            scope.cancel()
        }
    }

    @Test
    fun mixerAgainstRealServer() {
        assumeNotNull(cfg)
        val (token, fp, port) = pair()
        val scope = CoroutineScope(Dispatchers.Default + Job())
        try {
            runBlocking {
                val api = DeskApi("127.0.0.1", port, Tls.client(fp), token)
                val list = api.mixer()
                assertEquals(2, list.sessions.size)
                val app = list.sessions.first { !it.isSystem }
                assertEquals(33, api.setMixer(app.id, 33, null).sessions.first { it.id == app.id }.volume)
                assertNotNull(api.mixerIcon(app.iconId!!))

                val s = DeskSession(Endpoint("127.0.0.1", port, TransportKind.WIFI), fp, token, scope)
                assertTrue(s.open())
                s.setMixerWanted(true)
                withTimeout(5000) { while (s.mixer.value == null) delay(50) }
                assertTrue(s.setMixer(app.id, 77, true))
                withTimeout(5000) { while (s.mixer.value?.sessions?.firstOrNull { it.id == app.id }?.volume != 77) delay(50) }
                assertTrue(s.mixer.value!!.sessions.first { it.id == app.id }.muted)
                s.setMixerWanted(false)
                s.close()
            }
        } finally {
            scope.cancel()
        }
    }

    @Test
    fun audioDevicesAgainstRealServer() {
        assumeNotNull(cfg)
        val (token, fp, port) = pair()
        val scope = CoroutineScope(Dispatchers.Default + Job())
        try {
            runBlocking {
                val api = DeskApi("127.0.0.1", port, Tls.client(fp), token)
                val before = api.audioDevices()
                assertEquals(2, before.output.size)
                assertEquals(1, before.output.count { it.isDefault })
                val other = before.output.first { !it.isDefault }
                val after = api.setDefaultAudioDevice("output", other.id)
                assertEquals(other.id, after.output.first { it.isDefault }.id)

                val s = DeskSession(Endpoint("127.0.0.1", port, TransportKind.WIFI), fp, token, scope)
                assertTrue(s.open())
                s.setDevicesWanted(true)
                withTimeout(5000) { while (s.devices.value == null) delay(50) }
                val target = s.devices.value!!.input.first { !it.isDefault }
                assertTrue(s.setDefaultAudioDevice("input", target.id))
                withTimeout(5000) { while (s.devices.value?.input?.firstOrNull { it.isDefault }?.id != target.id) delay(50) }
                try {
                    api.setDefaultAudioDevice("output", "not-a-device")
                    fail("Niepoprawny identyfikator powinien zostać odrzucony")
                } catch (e: ApiException) {
                    assertEquals(400, e.code)
                }
                s.close()
            }
        } finally {
            scope.cancel()
        }
    }

    @Test
    fun macrosAgainstRealServer() {
        assumeNotNull(cfg)
        val (token, fp, port) = pair()
        val scope = CoroutineScope(Dispatchers.Default + Job())
        try {
            runBlocking {
                val api = DeskApi("127.0.0.1", port, Tls.client(fp), token)
                val catalog = api.macros()
                assertTrue(catalog.enabled)
                val profile = catalog.profiles.first()
                val lock = profile.buttons.first { it.name == "Blokada" }
                val shutdown = profile.buttons.first { it.dangerous }
                assertTrue(shutdown.requireConfirmation)
                assertEquals(1, profile.folders.size)

                // groźne makro bez potwierdzenia jest odrzucane przez SERWER (telefon nie może go ominąć)
                assertEquals(app.handdeck.core.protocol.MacroRunOutcome.CONFIRMATION_REQUIRED, api.runMacro(shutdown.id, confirmed = false))
                assertEquals(app.handdeck.core.protocol.MacroRunOutcome.STARTED, api.runMacro(lock.id, confirmed = false))
                assertEquals(app.handdeck.core.protocol.MacroRunOutcome.STARTED, api.runMacro(shutdown.id, confirmed = true))
                assertEquals(app.handdeck.core.protocol.MacroRunOutcome.NOT_FOUND, api.runMacro("4".repeat(32), confirmed = true))

                val s = DeskSession(Endpoint("127.0.0.1", port, TransportKind.WIFI), fp, token, scope)
                assertTrue(s.open())
                s.setMacrosWanted(true)
                withTimeout(5000) { while (s.macros.value == null) delay(50) }
                assertEquals(catalog.version, s.macros.value!!.version)
                s.close()
            }
        } finally {
            scope.cancel()
        }
    }

    @Test
    fun websocketWithBadTokenIsUnauthorized() {
        assumeNotNull(cfg)
        val c = cfg!!
        val scope = CoroutineScope(Dispatchers.Default + Job())
        try {
            runBlocking {
                val s = DeskSession(Endpoint("127.0.0.1", c["port"]!!.jsonPrimitive.int, TransportKind.WIFI), c["fingerprint"]!!.jsonPrimitive.content, "bad-token", scope)
                assertFalse(s.open())
                assertTrue(s.closed.await().unauthorized)
            }
        } finally {
            scope.cancel()
        }
    }
}
