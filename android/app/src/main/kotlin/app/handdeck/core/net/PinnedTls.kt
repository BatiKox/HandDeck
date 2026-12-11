package app.handdeck.core.net

import app.handdeck.core.protocol.Hex
import okhttp3.OkHttpClient
import java.security.SecureRandom
import java.security.cert.CertificateException
import java.security.cert.X509Certificate
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicReference
import javax.net.ssl.SSLContext
import javax.net.ssl.X509TrustManager

/**
 * Zaufanie wyłącznie do certyfikatu o znanym odcisku SHA-256 (przypinanie). Serwer używa certyfikatu self-signed,
 * więc klasyczna weryfikacja łańcucha, nazwy hosta i okresu ważności nie ma zastosowania – tożsamość określa odcisk
 * (okres ważności nie jest sprawdzany, aby różnica zegarów telefon/komputer nie blokowała połączenia).
 *
 * Tryb "przechwytywania" (expected == null) służy wyłącznie do parowania: odcisk jest zapamiętywany, a tożsamość
 * serwera potwierdza dowód HMAC powiązany z tym odciskiem (podstawiony certyfikat = odrzucony dowód).
 */
class PinnedTrustManager(private val expected: String?, private val seen: AtomicReference<String?>) : X509TrustManager {
    override fun checkClientTrusted(chain: Array<out X509Certificate>?, authType: String?) =
        throw CertificateException("Klient nie jest obsługiwany")

    override fun checkServerTrusted(chain: Array<out X509Certificate>?, authType: String?) {
        val cert = chain?.firstOrNull() ?: throw CertificateException("Brak certyfikatu serwera")
        val fp = Hex.sha256(cert.encoded)
        seen.set(fp)
        if (expected != null && !fp.equals(expected, ignoreCase = true)) {
            throw CertificateException("Odcisk certyfikatu serwera nie zgadza się z zapamiętanym")
        }
    }

    override fun getAcceptedIssuers(): Array<X509Certificate> = emptyArray()
}

object Tls {
    /** Wspólny bazowy klient (pula połączeń i wątki są współdzielone). */
    val base: OkHttpClient = OkHttpClient.Builder()
        .connectTimeout(4, TimeUnit.SECONDS)
        .readTimeout(10, TimeUnit.SECONDS)
        .writeTimeout(10, TimeUnit.SECONDS)
        .retryOnConnectionFailure(false)
        .build()

    /** Klient przypięty do odcisku [fingerprint]. Dla null – tryb przechwytywania (tylko parowanie). */
    fun client(fingerprint: String?, seen: AtomicReference<String?> = AtomicReference(null)): OkHttpClient {
        val tm = PinnedTrustManager(fingerprint, seen)
        val ctx = SSLContext.getInstance("TLS").apply { init(null, arrayOf(tm), SecureRandom()) }
        return base.newBuilder()
            .sslSocketFactory(ctx.socketFactory, tm)
            .hostnameVerifier { _, _ -> true } // tożsamość zapewnia przypięty odcisk, nie nazwa hosta
            .build()
    }
}
