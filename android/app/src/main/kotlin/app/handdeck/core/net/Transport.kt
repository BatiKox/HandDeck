package app.handdeck.core.net

import app.handdeck.core.protocol.DiscoveryReply
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.withTimeoutOrNull

/** Zapisany komputer (bez tokenu – ten jest odszyfrowywany dopiero przy łączeniu). */
data class KnownComputer(
    val serverId: String,
    val name: String,
    val port: Int,
    val fingerprint: String,
    val addresses: List<String>,
)

/** Rozwiązany punkt końcowy: adres, na którym komputer faktycznie odpowiedział, wraz z medium. */
data class Endpoint(val host: String, val port: Int, val kind: TransportKind, val discovered: DiscoveryReply? = null)

/**
 * Warstwa transportu: odpowiada wyłącznie za znalezienie osiągalnego adresu komputera w danym medium.
 * Dalsza komunikacja (REST/WebSocket, TLS, uwierzytelnianie) jest identyczna i niezależna od medium.
 */
interface Transport {
    val kind: TransportKind

    /** Tanie sprawdzenie, czy medium jest w ogóle dostępne (np. interfejs USB tethering istnieje). */
    fun isAvailable(): Boolean

    /** Szuka osiągalnego komputera: najpierw zapisane adresy, potem wykrywanie UDP w podsieci medium. */
    suspend fun resolve(computer: KnownComputer): Endpoint?
}

abstract class BaseTransport : Transport {
    protected suspend fun probe(host: String, computer: KnownComputer, port: Int = computer.port): Boolean =
        withTimeoutOrNull(2500) {
            runCatching {
                val api = DeskApi(host, port, Tls.client(computer.fingerprint))
                api.info().serverId == computer.serverId // zgodny odcisk certyfikatu (pinning) i identyfikator
            }.getOrDefault(false)
        } ?: false

    protected suspend fun resolveIn(nets: List<LocalNet>, computer: KnownComputer): Endpoint? {
        if (nets.isEmpty()) return null
        // 1) zapisane adresy należące do podsieci tego medium (sprawdzane równolegle)
        val candidates = computer.addresses.filter { addr -> nets.any { it.contains(addr) } }
        val reachable = coroutineScope {
            candidates.map { addr -> async { addr.takeIf { probe(it, computer) } } }.awaitAll().firstOrNull { it != null }
        }
        if (reachable != null) return Endpoint(reachable, computer.port, kind)

        // 2) wykrywanie UDP – komputer mógł zmienić adres (DHCP)
        val replies = Discovery.scan(nets).filter { it.second.serverId == computer.serverId }
        for ((from, reply) in replies) {
            if (reply.fingerprint.equals(computer.fingerprint, ignoreCase = true) && probe(from, computer, reply.port)) {
                return Endpoint(from, reply.port, kind, reply)
            }
        }
        return null
    }
}

class WifiTransport : BaseTransport() {
    override val kind = TransportKind.WIFI
    override fun isAvailable() = LocalNetworks.of(TransportKind.WIFI).isNotEmpty()
    override suspend fun resolve(computer: KnownComputer): Endpoint? = resolveIn(LocalNetworks.of(TransportKind.WIFI), computer)
}

/**
 * USB tethering (RNDIS/NCM): po włączeniu "Udostępniania przez USB" telefon tworzy sieć (zwykle 192.168.42.0/24),
 * a komputer dostaje adres z DHCP telefonu. Nie wymaga ADB, rootowania ani debugowania USB.
 */
class UsbTetherTransport : BaseTransport() {
    override val kind = TransportKind.USB
    override fun isAvailable() = LocalNetworks.of(TransportKind.USB).isNotEmpty()
    override suspend fun resolve(computer: KnownComputer): Endpoint? = resolveIn(LocalNetworks.of(TransportKind.USB), computer)
}
