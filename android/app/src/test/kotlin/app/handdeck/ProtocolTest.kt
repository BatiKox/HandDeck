package app.handdeck

import app.handdeck.core.net.LocalNet
import app.handdeck.core.net.LocalNetworks
import app.handdeck.core.net.TransportKind
import app.handdeck.core.protocol.Hex
import app.handdeck.core.protocol.PairProof
import app.handdeck.core.protocol.PairingUri
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import kotlinx.serialization.json.int
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File
import java.net.Inet4Address
import java.net.InetAddress

/** Wektory testowe są wspólne z implementacją Windows (protocol/test-vectors.json). */
class ProtocolTest {
    private val vectors = Json.parseToJsonElement(File("../../protocol/test-vectors.json").readText()).jsonObject

    @Test
    fun pairProofMatchesSharedVector() {
        val v = vectors["pairProof"]!!.jsonObject
        val proof = PairProof.compute(
            v["code"]!!.jsonPrimitive.content, v["fingerprint"]!!.jsonPrimitive.content,
            v["clientNonce"]!!.jsonPrimitive.content, v["deviceId"]!!.jsonPrimitive.content,
        )
        assertEquals(v["proof"]!!.jsonPrimitive.content, proof)
    }

    @Test
    fun tokenHashMatchesSharedVector() {
        val v = vectors["tokenHash"]!!.jsonObject
        assertEquals(v["sha256"]!!.jsonPrimitive.content, Hex.sha256(v["token"]!!.jsonPrimitive.content.toByteArray()))
    }

    @Test
    fun pairingUriParsesSharedVector() {
        val v = vectors["pairingUri"]!!.jsonObject
        val uri = PairingUri.parse(v["uri"]!!.jsonPrimitive.content)
        assertNotNull(uri)
        assertEquals(v["serverId"]!!.jsonPrimitive.content, uri!!.serverId)
        assertEquals(v["name"]!!.jsonPrimitive.content, uri.name)
        assertEquals(v["addresses"]!!.jsonArray.map { it.jsonPrimitive.content }, uri.addresses)
        assertEquals(v["port"]!!.jsonPrimitive.int, uri.port)
        assertEquals(v["code"]!!.jsonPrimitive.content, uri.code)
    }

    @Test
    fun invalidPairingUrisAreRejected() {
        val fp = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"
        val ok = "handdeck://pair?v=1&id=s&n=PC&a=192.168.1.2&p=47800&fp=$fp&c=ABCDEFGHJKLMNPQR"
        assertNotNull(PairingUri.parse(ok))
        assertNull(PairingUri.parse(ok.replace("handdeck://", "http://")))
        assertNull(PairingUri.parse(ok.replace("v=1", "v=2")))
        assertNull(PairingUri.parse(ok.replace("&fp=$fp", "")))
        assertNull(PairingUri.parse(ok.replace(fp, "abc")))
        assertNull(PairingUri.parse(ok.replace("&c=ABCDEFGHJKLMNPQR", "&c=ABC")))
        assertNull(PairingUri.parse(ok.replace("p=47800", "p=0")))
        assertNull(PairingUri.parse(ok.replace("p=47800", "p=70000")))
        assertNull(PairingUri.parse(ok.replace("a=192.168.1.2", "a=192.168.1.2/../evil")))
        assertNull(PairingUri.parse(ok.replace("a=192.168.1.2", "a=")))
        assertNull(PairingUri.parse("handdeck://pair?" + "x".repeat(2000)))
    }

    @Test
    fun codeNormalizationIgnoresDashesAndCase() {
        assertEquals("ABCDEFGHJKLMNPQR", PairProof.normalize("abcd-efgh jklm-npqr"))
    }

    // ---------------------------------------------------------------- sieć

    private fun net(name: String, ip: String, prefix: Int = 24) =
        LocalNet(name, InetAddress.getByName(ip) as Inet4Address, prefix, LocalNetworks.classify(name, ip))

    @Test
    fun interfacesAreClassified() {
        assertEquals(TransportKind.USB, LocalNetworks.classify("rndis0", "192.168.42.129"))
        assertEquals(TransportKind.USB, LocalNetworks.classify("ncm0", "192.168.9.1"))
        assertEquals(TransportKind.USB, LocalNetworks.classify("eth0", "192.168.42.5"))
        assertEquals(TransportKind.WIFI, LocalNetworks.classify("wlan0", "192.168.1.20"))
        assertNull(LocalNetworks.classify("rmnet_data0", "10.1.2.3"))
        assertNull(LocalNetworks.classify("ap0", "192.168.43.1"))
    }

    @Test
    fun subnetContainsAndBroadcast() {
        val n = net("rndis0", "192.168.42.129")
        assertTrue(n.contains("192.168.42.7"))
        assertFalse(n.contains("192.168.43.7"))
        assertFalse(n.contains("not-an-ip-address-but-host.name.invalid"))
        assertEquals("192.168.42.255", n.broadcast.hostAddress)
        val wide = net("wlan0", "10.0.5.9", 16)
        assertTrue(wide.contains("10.0.200.1"))
        assertFalse(wide.contains("10.1.0.1"))
        assertEquals("10.0.255.255", wide.broadcast.hostAddress)
    }
}
