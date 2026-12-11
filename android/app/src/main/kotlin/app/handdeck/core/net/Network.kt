package app.handdeck.core.net

import app.handdeck.core.protocol.AppJson
import app.handdeck.core.protocol.DiscoveryReply
import app.handdeck.core.protocol.ProtocolConstants
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.Inet4Address
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.NetworkInterface
import java.net.SocketTimeoutException

enum class TransportKind { WIFI, USB }

/** Lokalny interfejs IPv4 telefonu wraz z klasyfikacją medium. */
data class LocalNet(val name: String, val address: Inet4Address, val prefix: Int, val kind: TransportKind?) {
    private val mask: Int get() = if (prefix <= 0) 0 else (-1 shl (32 - prefix))
    private fun Inet4Address.asInt(): Int = address.fold(0) { acc, b -> (acc shl 8) or (b.toInt() and 0xFF) }

    fun contains(other: String): Boolean {
        val a = runCatching { InetAddress.getByName(other) as? Inet4Address }.getOrNull() ?: return false
        return (address.asInt() and mask) == (a.asInt() and mask)
    }

    val broadcast: Inet4Address
        get() {
            val b = address.asInt() or mask.inv()
            return InetAddress.getByAddress(byteArrayOf((b ushr 24).toByte(), (b ushr 16).toByte(), (b ushr 8).toByte(), b.toByte())) as Inet4Address
        }
}

object LocalNetworks {
    /**
     * USB tethering: telefon jest "hostem" i udostępnia interfejs rndis0 / usb0 / ncm0 / (na części urządzeń) eth0.
     * Wi-Fi: wlan0 itp. Hotspot (ap0, swlan0) i dane komórkowe (rmnet*) nie są używane.
     */
    private val usbRegex = Regex("^(rndis|usb|ncm)\\d*$", RegexOption.IGNORE_CASE)
    private val ethRegex = Regex("^eth\\d+$", RegexOption.IGNORE_CASE)
    private val wifiRegex = Regex("^wlan\\d*$", RegexOption.IGNORE_CASE)

    fun classify(name: String, address: String): TransportKind? = when {
        usbRegex.matches(name) -> TransportKind.USB
        wifiRegex.matches(name) -> TransportKind.WIFI
        // eth0 bywa interfejsem tetheringu USB (np. część urządzeń z 192.168.42.x) albo adapterem Ethernet-USB (klient)
        ethRegex.matches(name) -> if (address.startsWith("192.168.42.")) TransportKind.USB else TransportKind.WIFI
        else -> null
    }

    fun all(): List<LocalNet> = runCatching {
        NetworkInterface.getNetworkInterfaces().toList().filter { it.isUp && !it.isLoopback }.flatMap { nif ->
            nif.interfaceAddresses.mapNotNull { ia ->
                val a = ia.address as? Inet4Address ?: return@mapNotNull null
                if (a.isLinkLocalAddress) return@mapNotNull null
                LocalNet(nif.name, a, ia.networkPrefixLength.toInt(), classify(nif.name, a.hostAddress.orEmpty()))
            }
        }
    }.getOrDefault(emptyList())

    fun of(kind: TransportKind): List<LocalNet> = all().filter { it.kind == kind }
}

object Discovery {
    /**
     * Wysyła broadcast UDP na podsieci podanych interfejsów i zbiera odpowiedzi komputerów HandDeck.
     * Odpowiedź zawiera tylko dane publiczne (nazwa, port, odcisk certyfikatu, adresy).
     */
    suspend fun scan(nets: List<LocalNet>, timeoutMs: Long = 1200): List<Pair<String, DiscoveryReply>> = withContext(Dispatchers.IO) {
        val found = LinkedHashMap<String, Pair<String, DiscoveryReply>>()
        for (net in nets) {
            runCatching {
                DatagramSocket(InetSocketAddress(net.address, 0)).use { sock ->
                    sock.broadcast = true
                    sock.soTimeout = 300
                    val req = ProtocolConstants.DISCOVERY_REQUEST.toByteArray(Charsets.US_ASCII)
                    sock.send(DatagramPacket(req, req.size, net.broadcast, ProtocolConstants.DISCOVERY_PORT))
                    sock.send(DatagramPacket(req, req.size, InetAddress.getByName("255.255.255.255"), ProtocolConstants.DISCOVERY_PORT))
                    val deadline = System.currentTimeMillis() + timeoutMs
                    val buf = ByteArray(2048)
                    while (System.currentTimeMillis() < deadline) {
                        try {
                            val p = DatagramPacket(buf, buf.size)
                            sock.receive(p)
                            val reply = runCatching { AppJson.decodeFromString<DiscoveryReply>(String(p.data, 0, p.length, Charsets.UTF_8)) }.getOrNull()
                            if (reply != null && reply.app == "HandDeck") {
                                found.putIfAbsent(reply.serverId, (p.address.hostAddress ?: "") to reply)
                            }
                        } catch (_: SocketTimeoutException) {
                            // kontynuuj do upływu limitu czasu
                        }
                    }
                }
            }
        }
        found.values.toList()
    }
}
