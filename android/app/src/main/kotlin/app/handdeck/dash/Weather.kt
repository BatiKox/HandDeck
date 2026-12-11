package app.handdeck.dash

import app.handdeck.core.net.await
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.contentOrNull
import kotlinx.serialization.json.doubleOrNull
import kotlinx.serialization.json.intOrNull
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import okhttp3.HttpUrl
import okhttp3.OkHttpClient
import okhttp3.Request
import java.io.IOException
import java.util.concurrent.TimeUnit

data class WeatherNow(
    val temperature: Double,
    val feelsLike: Double?,
    val humidity: Int?,
    val windKmh: Double?,
    val code: Int,
    val high: Double?,
    val low: Double?,
)

/** Kategorie pogody (kody WMO z Open-Meteo) – UI mapuje je na opis i ikonę. */
object WeatherCodes {
    fun category(code: Int): String = when (code) {
        0 -> "clear"
        1, 2 -> "partly"
        3 -> "cloudy"
        45, 48 -> "fog"
        in 51..57 -> "drizzle"
        in 61..67, in 80..82 -> "rain"
        in 71..77, 85, 86 -> "snow"
        95, 96, 99 -> "thunder"
        else -> "unknown"
    }
}

/**
 * Open-Meteo (https://open-meteo.com, dane CC BY 4.0): darmowe, bez klucza i konta. To jedyna funkcja aplikacji
 * łącząca się poza siecią lokalną (decyzja D22) – opcjonalna, uruchamiana tylko po dodaniu widgetu pogody.
 * Lokalizacja pochodzi z nazwy miasta wpisanej ręcznie (brak uprawnienia lokalizacji).
 */
class WeatherApi(private val client: OkHttpClient = defaultClient) {
    companion object {
        val defaultClient: OkHttpClient = OkHttpClient.Builder()
            .connectTimeout(6, TimeUnit.SECONDS).readTimeout(8, TimeUnit.SECONDS).callTimeout(12, TimeUnit.SECONDS).build()

        private val json = Json { ignoreUnknownKeys = true }

        fun parseGeocoding(text: String): List<WeatherLocation> {
            val results = json.parseToJsonElement(text).jsonObject["results"]?.jsonArray ?: return emptyList()
            return results.mapNotNull { e ->
                val o = e.jsonObject
                val name = o["name"]?.jsonPrimitive?.contentOrNull ?: return@mapNotNull null
                val lat = o["latitude"]?.jsonPrimitive?.doubleOrNull ?: return@mapNotNull null
                val lon = o["longitude"]?.jsonPrimitive?.doubleOrNull ?: return@mapNotNull null
                val region = o["admin1"]?.jsonPrimitive?.contentOrNull
                val country = o["country"]?.jsonPrimitive?.contentOrNull
                WeatherLocation(listOfNotNull(name, region, country).joinToString(", "), lat, lon)
            }.filter { it.lat in -90.0..90.0 && it.lon in -180.0..180.0 }
        }

        fun parseForecast(text: String): WeatherNow? {
            val root = json.parseToJsonElement(text).jsonObject
            val cur = root["current"] as? JsonObject ?: return null
            val temp = cur["temperature_2m"]?.jsonPrimitive?.doubleOrNull ?: return null
            val daily = root["daily"] as? JsonObject
            fun first(key: String) = daily?.get(key)?.jsonArray?.firstOrNull()?.jsonPrimitive?.doubleOrNull
            return WeatherNow(
                temperature = temp,
                feelsLike = cur["apparent_temperature"]?.jsonPrimitive?.doubleOrNull,
                humidity = cur["relative_humidity_2m"]?.jsonPrimitive?.intOrNull,
                windKmh = cur["wind_speed_10m"]?.jsonPrimitive?.doubleOrNull,
                code = cur["weather_code"]?.jsonPrimitive?.intOrNull ?: -1,
                high = first("temperature_2m_max"),
                low = first("temperature_2m_min"),
            )
        }
    }

    suspend fun search(city: String, language: String): List<WeatherLocation> {
        val q = city.trim().take(80)
        if (q.length < 2) return emptyList()
        val url = HttpUrl.Builder().scheme("https").host("geocoding-api.open-meteo.com").addPathSegments("v1/search")
            .addQueryParameter("name", q).addQueryParameter("count", "5").addQueryParameter("language", language).addQueryParameter("format", "json").build()
        return parseGeocoding(get(url))
    }

    suspend fun forecast(loc: WeatherLocation): WeatherNow? {
        val url = HttpUrl.Builder().scheme("https").host("api.open-meteo.com").addPathSegments("v1/forecast")
            .addQueryParameter("latitude", loc.lat.toString()).addQueryParameter("longitude", loc.lon.toString())
            .addQueryParameter("current", "temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m")
            .addQueryParameter("daily", "temperature_2m_max,temperature_2m_min").addQueryParameter("forecast_days", "1")
            .addQueryParameter("timezone", "auto").build()
        return parseForecast(get(url))
    }

    private suspend fun get(url: HttpUrl): String = withContext(Dispatchers.IO) {
        client.newCall(Request.Builder().url(url).header("Accept", "application/json").build()).await().use { r ->
            val body = r.body.string()
            if (!r.isSuccessful) throw IOException("HTTP ${r.code}")
            if (body.length > 200_000) throw IOException("response too large")
            body
        }
    }
}
