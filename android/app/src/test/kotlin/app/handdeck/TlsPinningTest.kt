package app.handdeck

import app.handdeck.core.net.DeskApi
import app.handdeck.core.net.Tls
import app.handdeck.core.protocol.Hex
import kotlinx.coroutines.runBlocking
import mockwebserver3.MockResponse
import mockwebserver3.MockWebServer
import okhttp3.tls.HandshakeCertificates
import okhttp3.tls.HeldCertificate
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Before
import org.junit.Test
import java.util.concurrent.atomic.AtomicReference

class TlsPinningTest {
    private lateinit var server: MockWebServer
    private lateinit var fingerprint: String

    @Before
    fun setUp() {
        val held = HeldCertificate.Builder().commonName("handdeck-test").build()
        val certs = HandshakeCertificates.Builder().heldCertificate(held).build()
        fingerprint = Hex.sha256(held.certificate.encoded)
        server = MockWebServer()
        server.useHttps(certs.sslSocketFactory())
        server.start()
    }

    @After
    fun tearDown() = server.close()

    private val infoJson = """{"app":"HandDeck","protocol":1,"serverId":"s1","name":"PC","pairingActive":false}"""

    @Test
    fun matchingFingerprintIsAccepted() = runBlocking {
        server.enqueue(MockResponse.Builder().body(infoJson).build())
        val info = DeskApi(server.hostName, server.port, Tls.client(fingerprint)).info()
        assertEquals("s1", info.serverId)
    }

    @Test
    fun differentFingerprintIsRejected() = runBlocking {
        server.enqueue(MockResponse.Builder().body(infoJson).build())
        try {
            DeskApi(server.hostName, server.port, Tls.client("0".repeat(64))).info()
            fail("Połączenie z nieprzypiętym certyfikatem powinno zostać odrzucone")
        } catch (e: Exception) {
            assertTrue(e is java.io.IOException)
        }
    }

    @Test
    fun captureModeRecordsServerFingerprint() = runBlocking {
        server.enqueue(MockResponse.Builder().body(infoJson).build())
        val seen = AtomicReference<String?>(null)
        DeskApi(server.hostName, server.port, Tls.client(null, seen)).info()
        assertEquals(fingerprint, seen.get())
    }

    @Test
    fun mutatingRequestsCarryNonceAndTimestamp() = runBlocking {
        server.enqueue(MockResponse.Builder().body("""{"level":50,"muted":false,"available":true,"deviceName":"x"}""").build())
        DeskApi(server.hostName, server.port, Tls.client(fingerprint), token = "tok", clockOffsetMs = 5000).setVolume(50, null)
        val req = server.takeRequest()
        assertEquals("Bearer tok", req.headers["Authorization"])
        val nonce = req.headers["X-HD-Nonce"]
        assertTrue(nonce != null && nonce.length in 8..64)
        val ts = req.headers["X-HD-Timestamp"]!!.toLong()
        assertTrue(kotlin.math.abs(ts - (System.currentTimeMillis() + 5000)) < 5000)
    }
}
