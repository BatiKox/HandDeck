package app.handdeck.ui

import android.Manifest
import android.content.ContentUris
import android.content.Context
import android.content.pm.PackageManager
import android.provider.CalendarContract
import androidx.core.content.ContextCompat
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter
import java.util.Locale

/**
 * Opcjonalne wydarzenia z kalendarza telefonu (tylko odczyt, decyzja D24). Uprawnienie READ_CALENDAR jest zgłaszane
 * dopiero po włączeniu tej opcji w widgecie kalendarza; dane nie opuszczają telefonu.
 */
object CalendarEvents {
    data class Event(val title: String, val date: LocalDate, val time: String, val allDay: Boolean)

    fun hasPermission(context: Context) =
        ContextCompat.checkSelfPermission(context, Manifest.permission.READ_CALENDAR) == PackageManager.PERMISSION_GRANTED

    suspend fun query(context: Context, from: LocalDate, to: LocalDate): List<Event> = withContext(Dispatchers.IO) {
        if (!hasPermission(context)) return@withContext emptyList()
        val zone = ZoneId.systemDefault()
        val start = from.atStartOfDay(zone).toInstant().toEpochMilli()
        val end = to.plusDays(1).atStartOfDay(zone).toInstant().toEpochMilli()
        val uri = CalendarContract.Instances.CONTENT_URI.buildUpon().also {
            ContentUris.appendId(it, start)
            ContentUris.appendId(it, end)
        }.build()
        val fmt = DateTimeFormatter.ofPattern("HH:mm", Locale.getDefault())
        val out = ArrayList<Event>()
        try {
            context.contentResolver.query(
                uri,
                arrayOf(CalendarContract.Instances.TITLE, CalendarContract.Instances.BEGIN, CalendarContract.Instances.ALL_DAY),
                null, null, "${CalendarContract.Instances.BEGIN} ASC",
            )?.use { c ->
                while (c.moveToNext() && out.size < 300) {
                    val allDay = c.getInt(2) == 1
                    val begin = c.getLong(1)
                    // wydarzenia całodniowe są zapisane w UTC – inaczej data przesunęłaby się o strefę czasową
                    val date = if (allDay) Instant.ofEpochMilli(begin).atZone(ZoneOffset.UTC).toLocalDate() else Instant.ofEpochMilli(begin).atZone(zone).toLocalDate()
                    out += Event(c.getString(0).orEmpty().ifBlank { "–" }.take(80), date, if (allDay) "" else Instant.ofEpochMilli(begin).atZone(zone).format(fmt), allDay)
                }
            }
        } catch (_: SecurityException) {
            // uprawnienie cofnięte w trakcie działania – brak wydarzeń
        }
        out
    }
}
