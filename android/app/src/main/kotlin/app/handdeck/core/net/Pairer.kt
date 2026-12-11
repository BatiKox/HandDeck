package app.handdeck.core.net

import app.handdeck.core.protocol.PairProof
import app.handdeck.core.protocol.PairRequest
import app.handdeck.data.ComputerEntity
import app.handdeck.data.ComputerRepository
import app.handdeck.data.SettingsRepository
import app.handdeck.data.TokenVault
import java.util.UUID
import java.util.concurrent.atomic.AtomicReference

sealed interface PairResult {
    data class Success(val serverId: String, val name: String) : PairResult
    data class Failure(val reason: Reason, val detail: String? = null) : PairResult
    enum class Reason { UNREACHABLE, FINGERPRINT_MISMATCH, REJECTED, RATE_LIMITED, SERVER_MISMATCH, INVALID_CODE, ERROR }
}

/**
 * Parowanie z komputerem:
 *  1. Połączenie TLS w trybie przechwytywania – zapamiętujemy odcisk certyfikatu serwera (jeśli kod QR zawierał
 *     odcisk, musi być identyczny).
 *  2. Dowód HMAC powiązany z tym odciskiem – sekret nie jest przesyłany, a podstawiony certyfikat (MITM) unieważnia dowód.
 *  3. Dalsze żądania idą wyłącznie przez połączenie przypięte do odcisku.
 */
class Pairer(private val repo: ComputerRepository, private val settings: SettingsRepository, private val deviceName: String) {

    suspend fun pair(hosts: List<String>, port: Int, code: String, expectedFingerprint: String?, expectedServerId: String?): PairResult {
        if (PairProof.normalize(code).length != 16) return PairResult.Failure(PairResult.Reason.INVALID_CODE)
        var lastError: Throwable? = null
        val errors = mutableListOf<String>()
        for (host in hosts) {
            val seen = AtomicReference<String?>(null)
            val infoApi = DeskApi(host, port, Tls.client(expectedFingerprint, seen))
            val info = try {
                infoApi.info()
            } catch (e: Exception) {
                lastError = e
                errors += "$host: ${e.javaClass.simpleName}: ${(e.cause ?: e).message}"
                continue
            }
            val fp = seen.get() ?: continue
            if (expectedServerId != null && info.serverId != expectedServerId) return PairResult.Failure(PairResult.Reason.SERVER_MISMATCH)

            val deviceId = settings.deviceId()
            val nonce = UUID.randomUUID().toString().replace("-", "")
            val proof = PairProof.compute(code, fp, nonce, deviceId)
            val api = DeskApi(host, port, Tls.client(fp)) // ten sam certyfikat co przy odczycie informacji
            return try {
                val resp = api.pair(PairRequest(deviceId, deviceName, nonce, proof))
                if (!resp.fingerprint.equals(fp, ignoreCase = true) || resp.serverId != info.serverId) {
                    return PairResult.Failure(PairResult.Reason.FINGERPRINT_MISMATCH)
                }
                val previous = repo.get(resp.serverId)
                val addresses = (listOf(host) + (previous?.addresses?.split(',').orEmpty()) + hosts).filter { it.isNotBlank() }.distinct().take(8)
                repo.save(
                    ComputerEntity(
                        serverId = resp.serverId,
                        name = resp.serverName,
                        port = port,
                        fingerprint = fp.lowercase(),
                        addresses = addresses.joinToString(","),
                        tokenEnc = TokenVault.encrypt(resp.token),
                        pairedAt = System.currentTimeMillis(),
                    ),
                )
                PairResult.Success(resp.serverId, resp.serverName)
            } catch (e: ApiException) {
                PairResult.Failure(
                    when (e.code) {
                        429 -> PairResult.Reason.RATE_LIMITED
                        403 -> PairResult.Reason.REJECTED
                        else -> PairResult.Reason.ERROR
                    },
                    e.message,
                )
            } catch (e: Exception) {
                PairResult.Failure(PairResult.Reason.ERROR, e.message)
            }
        }
        val msg = errors.joinToString("; ").ifBlank { lastError?.message }
        return if (lastError?.message?.contains("Odcisk", ignoreCase = true) == true ||
            lastError?.cause?.message?.contains("Odcisk", ignoreCase = true) == true
        ) PairResult.Failure(PairResult.Reason.FINGERPRINT_MISMATCH, msg)
        else PairResult.Failure(PairResult.Reason.UNREACHABLE, msg)
    }
}
