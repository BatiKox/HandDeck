package app.handdeck.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.Canvas
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.KeyboardArrowLeft
import androidx.compose.material.icons.automirrored.filled.KeyboardArrowRight
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.filled.Delete
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TimePicker
import androidx.compose.material3.rememberTimePickerState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.State
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.ui.text.input.KeyboardType
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.handdeck.R
import app.handdeck.dash.AlarmItem
import app.handdeck.dash.AlarmMath
import kotlinx.coroutines.delay
import java.time.DayOfWeek
import java.time.LocalDate
import java.time.LocalDateTime
import java.time.YearMonth
import java.time.format.DateTimeFormatter
import java.time.format.TextStyle
import java.util.Locale
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.sin

/** Bieżące ustawienia regionalne (obserwowalne – zmiana języka odświeża widgety). */
@Composable
fun currentLocale(): Locale = androidx.compose.ui.platform.LocalConfiguration.current.locales[0]

/** Bieżący czas odświeżany co [intervalMs]. */
@Composable
fun rememberNow(intervalMs: Long = 1000): State<LocalDateTime> = produceState(LocalDateTime.now(), intervalMs) {
    while (true) {
        value = LocalDateTime.now()
        delay(intervalMs)
    }
}

// ------------------------------------------------------------------ zegary

@Composable
fun DigitalClockWidget(seconds: Boolean, h24: Boolean) {
    val now by rememberNow(if (seconds) 250 else 1000)
    val pattern = (if (h24) "HH:mm" else "h:mm") + (if (seconds) ":ss" else "") + (if (h24) "" else " a")
    val text = now.format(DateTimeFormatter.ofPattern(pattern, currentLocale()))
    DockCard(scroll = false) {
        BoxWithConstraints(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
            // rozmiar czcionki dopasowany do komórki: wysokość i szerokość ograniczają tekst
            val size = minOf(maxHeight.value * 0.75f, maxWidth.value / (text.length * 0.56f)).coerceIn(14f, 220f)
            Text(
                text,
                color = DockColors.Text,
                style = MaterialTheme.typography.displayLarge,
                fontSize = size.sp,
                lineHeight = size.sp,
                maxLines = 1,
                softWrap = false,
                textAlign = TextAlign.Center,
            )
        }
    }
}

@Composable
fun AnalogClockWidget() {
    val now by rememberNow(1000)
    val face = DockColors.Text
    val sub = DockColors.SubText
    val accent = DockColors.Accent
    DockCard(scroll = false) {
        Canvas(Modifier.fillMaxSize()) {
            val r = size.minDimension / 2 * 0.92f
            val c = Offset(size.width / 2, size.height / 2)
            drawCircle(sub, r, c, style = androidx.compose.ui.graphics.drawscope.Stroke(width = 3f))
            for (i in 0 until 12) {
                val a = i * PI / 6
                val inner = if (i % 3 == 0) 0.82f else 0.9f
                drawLine(face, Offset(c.x + (r * inner * sin(a)).toFloat(), c.y - (r * inner * cos(a)).toFloat()), Offset(c.x + (r * 0.97f * sin(a)).toFloat(), c.y - (r * 0.97f * cos(a)).toFloat()), strokeWidth = if (i % 3 == 0) 5f else 2.5f, cap = StrokeCap.Round)
            }
            fun hand(fraction: Double, len: Float, width: Float, color: androidx.compose.ui.graphics.Color) {
                val a = fraction * 2 * PI
                drawLine(color, c, Offset(c.x + (r * len * sin(a)).toFloat(), c.y - (r * len * cos(a)).toFloat()), strokeWidth = width, cap = StrokeCap.Round)
            }
            hand(((now.hour % 12) + now.minute / 60.0) / 12.0, 0.5f, 8f, face)
            hand((now.minute + now.second / 60.0) / 60.0, 0.75f, 5f, face)
            hand(now.second / 60.0, 0.85f, 2.5f, accent)
            drawCircle(accent, 6f, c)
        }
    }
}

@Composable
fun DateWidget() {
    val now by rememberNow(30_000)
    val text = now.format(DateTimeFormatter.ofPattern("EEEE, d MMMM yyyy", currentLocale())).replaceFirstChar { it.titlecase(currentLocale()) }
    DockCard(scroll = false) {
        Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
            Text(text, color = DockColors.Text, style = MaterialTheme.typography.titleMedium, textAlign = TextAlign.Center)
        }
    }
}

// ------------------------------------------------------------------ kalendarz

@Composable
fun CalendarWidget(showEvents: Boolean) {
    val context = androidx.compose.ui.platform.LocalContext.current
    var month by remember { mutableStateOf(YearMonth.now()) }
    var selected by remember { mutableStateOf(LocalDate.now()) }
    val today = LocalDate.now()
    var granted by remember { mutableStateOf(CalendarEvents.hasPermission(context)) }
    val launcher = androidx.activity.compose.rememberLauncherForActivityResult(androidx.activity.result.contract.ActivityResultContracts.RequestPermission()) { granted = it }

    val events by produceState(emptyList<CalendarEvents.Event>(), month, showEvents, granted) {
        value = if (showEvents && granted) CalendarEvents.query(context, month.atDay(1), month.atEndOfMonth()) else emptyList()
    }
    val busyDays = events.map { it.date }.toSet()

    DockCard {
        Row(verticalAlignment = Alignment.CenterVertically) {
            IconButton(onClick = { month = month.minusMonths(1) }, modifier = Modifier.size(32.dp)) { Icon(Icons.AutoMirrored.Filled.KeyboardArrowLeft, null) }
            Text(
                month.format(DateTimeFormatter.ofPattern("LLLL yyyy", currentLocale())).replaceFirstChar { it.titlecase(currentLocale()) },
                Modifier.weight(1f).clickable { month = YearMonth.now(); selected = today },
                textAlign = TextAlign.Center, color = DockColors.Text, style = MaterialTheme.typography.titleMedium,
            )
            IconButton(onClick = { month = month.plusMonths(1) }, modifier = Modifier.size(32.dp)) { Icon(Icons.AutoMirrored.Filled.KeyboardArrowRight, null) }
        }
        Row(Modifier.fillMaxWidth()) {
            for (i in 0 until 7) {
                val d = DayOfWeek.of(i + 1)
                Text(d.getDisplayName(TextStyle.NARROW, currentLocale()), Modifier.weight(1f), textAlign = TextAlign.Center, color = DockColors.SubText, style = MaterialTheme.typography.labelSmall)
            }
        }
        val offset = month.atDay(1).dayOfWeek.value - 1
        val rows = (offset + month.lengthOfMonth() + 6) / 7
        for (r in 0 until rows) {
            Row(Modifier.fillMaxWidth()) {
                for (cIdx in 0 until 7) {
                    val dayNo = r * 7 + cIdx - offset + 1
                    Box(Modifier.weight(1f).height(32.dp), contentAlignment = Alignment.Center) {
                        if (dayNo in 1..month.lengthOfMonth()) {
                            val date = month.atDay(dayNo)
                            val isToday = date == today
                            val isSel = date == selected
                            Box(
                                Modifier.size(28.dp)
                                    .background(if (isToday) DockColors.Accent else if (isSel) DockColors.Surface else androidx.compose.ui.graphics.Color.Transparent, CircleShape)
                                    .clickable { selected = date },
                                contentAlignment = Alignment.Center,
                            ) {
                                Text("$dayNo", color = if (isToday) DockColors.OnAccent else DockColors.Text, style = MaterialTheme.typography.bodySmall)
                                if (date in busyDays) Box(Modifier.align(Alignment.BottomCenter).size(4.dp).background(if (isToday) DockColors.OnAccent else DockColors.Accent2, CircleShape))
                            }
                        }
                    }
                }
            }
        }
        if (showEvents) {
            if (!granted) {
                SubText(stringResource(R.string.cal_permission_needed))
                OutlinedButton(onClick = { launcher.launch(android.Manifest.permission.READ_CALENDAR) }) { Text(stringResource(R.string.cal_grant)) }
            } else {
                val dayEvents = events.filter { it.date == selected }
                if (dayEvents.isEmpty()) SubText(stringResource(R.string.cal_no_events))
                dayEvents.forEach { e ->
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        SubText(if (e.allDay) stringResource(R.string.cal_all_day) else e.time)
                        Text(e.title, color = DockColors.Text, style = MaterialTheme.typography.bodySmall, maxLines = 2)
                    }
                }
            }
        }
    }
}

// ------------------------------------------------------------------ budziki

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun AlarmWidget(cfg: ConfigViewModel) {
    val alarms by cfg.alarms.collectAsStateWithLifecycle()
    var editing by remember { mutableStateOf<AlarmItem?>(null) }
    val now by rememberNow(30_000)
    DockCard(title = stringResource(R.string.w_alarm)) {
        if (alarms.isEmpty()) SubText(stringResource(R.string.alarm_none))
        alarms.sortedWith(compareBy({ it.hour }, { it.minute })).forEach { a ->
            Row(Modifier.fillMaxWidth().clickable { editing = a }, verticalAlignment = Alignment.CenterVertically) {
                Column(Modifier.weight(1f)) {
                    Text(String.format(Locale.US, "%02d:%02d", a.hour, a.minute), color = if (a.enabled) DockColors.Text else DockColors.SubText, style = MaterialTheme.typography.headlineSmall)
                    val until = AlarmMath.untilText(a, now)
                    val info = buildString {
                        if (a.label.isNotBlank()) append(a.label).append(" · ")
                        append(if (a.days == 0) stringResource(R.string.alarm_once) else daysText(a.days))
                        if (until != null) append(" · ").append(stringResource(R.string.alarm_in, until.first.toInt(), until.second.toInt()))
                    }
                    SubText(info)
                }
                Switch(checked = a.enabled, onCheckedChange = { cfg.upsertAlarm(a.copy(enabled = it)) })
            }
        }
        OutlinedButton(onClick = { editing = AlarmItem(hour = 7, minute = 0, enabled = true) }) {
            Icon(Icons.Filled.Add, null, Modifier.size(18.dp)); Spacer(Modifier.width(6.dp)); Text(stringResource(R.string.alarm_add))
        }
        SubText(stringResource(R.string.alarm_limit_note))
    }
    editing?.let { item ->
        val isNew = alarms.none { it.id == item.id }
        val state = rememberTimePickerState(item.hour, item.minute, true)
        var days by remember(item.id) { mutableIntStateOf(item.days) }
        var label by remember(item.id) { mutableStateOf(item.label) }
        AlertDialog(
            onDismissRequest = { editing = null },
            title = { Text(stringResource(R.string.w_alarm)) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.verticalScroll(rememberScrollState())) {
                    TimePicker(state)
                    Row(horizontalArrangement = Arrangement.spacedBy(2.dp)) {
                        for (i in 0 until 7) {
                            val bit = 1 shl i
                            FilterChip(
                                selected = days and bit != 0,
                                onClick = { days = days xor bit },
                                label = { Text(DayOfWeek.of(i + 1).getDisplayName(TextStyle.NARROW, currentLocale())) },
                                modifier = Modifier.weight(1f),
                            )
                        }
                    }
                    OutlinedTextField(label, { label = it.take(40) }, label = { Text(stringResource(R.string.alarm_label)) }, singleLine = true, modifier = Modifier.fillMaxWidth())
                }
            },
            confirmButton = {
                TextButton(onClick = { cfg.upsertAlarm(item.copy(hour = state.hour, minute = state.minute, days = days, label = label.trim(), enabled = true)); editing = null }) { Text(stringResource(R.string.save)) }
            },
            dismissButton = {
                Row {
                    if (!isNew) IconButton(onClick = { cfg.removeAlarm(item.id); editing = null }) { Icon(Icons.Filled.Delete, stringResource(R.string.delete)) }
                    TextButton(onClick = { editing = null }) { Text(stringResource(R.string.cancel)) }
                }
            },
        )
    }
}

@Composable
private fun daysText(mask: Int): String {
    val loc = currentLocale()
    return (0 until 7).filter { mask and (1 shl it) != 0 }.joinToString(" ") { DayOfWeek.of(it + 1).getDisplayName(TextStyle.SHORT, loc) }
}

// ------------------------------------------------------------------ stoper

fun formatStopwatch(ms: Long): String {
    val cs = (ms / 10) % 100
    val s = (ms / 1000) % 60
    val m = (ms / 60000) % 60
    val h = ms / 3_600_000
    return if (h > 0) String.format(Locale.US, "%d:%02d:%02d.%02d", h, m, s, cs) else String.format(Locale.US, "%02d:%02d.%02d", m, s, cs)
}

@Composable
fun StopwatchWidget(vm: DashboardViewModel) {
    val sw = vm.time.stopwatch
    val tick by produceState(0L, sw.running) { while (true) { value = System.nanoTime(); delay(if (sw.running) 40 else 250) } }
    @Suppress("UNUSED_EXPRESSION") tick
    DockCard(title = stringResource(R.string.w_stopwatch)) {
        Text(formatStopwatch(sw.elapsedMs()), color = DockColors.Text, style = MaterialTheme.typography.headlineLarge, maxLines = 1)
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Button(onClick = { if (sw.running) sw.stop() else sw.start() }) { Text(stringResource(if (sw.running) R.string.pause else R.string.start)) }
            OutlinedButton(onClick = { sw.lap() }, enabled = sw.running || sw.elapsedMs() > 0) { Text(stringResource(R.string.lap)) }
            OutlinedButton(onClick = { sw.reset() }) { Text(stringResource(R.string.reset)) }
        }
        sw.laps.takeLast(5).reversed().forEachIndexed { i, ms -> SubText("#${sw.laps.size - i}  ${formatStopwatch(ms)}") }
    }
}

// ------------------------------------------------------------------ minutnik

@Composable
fun TimerWidget(vm: DashboardViewModel) {
    val t = vm.time.timer
    val tick by produceState(0L, t.running) { while (true) { value = System.nanoTime(); delay(if (t.running) 200 else 500) } }
    @Suppress("UNUSED_EXPRESSION") tick
    var dialog by remember { mutableStateOf(false) }
    val remaining = t.remainingMs()
    val shown = if (t.running || remaining > 0) remaining else t.durationMs
    DockCard(title = stringResource(R.string.w_timer)) {
        val sec = (shown + 999) / 1000
        Text(String.format(Locale.US, "%d:%02d:%02d", sec / 3600, (sec / 60) % 60, sec % 60), color = DockColors.Text, style = MaterialTheme.typography.headlineLarge, maxLines = 1, modifier = Modifier.clickable(enabled = !t.running) { dialog = true })
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Button(onClick = { if (t.running) t.pause() else t.start() }, enabled = t.durationMs > 0) { Text(stringResource(if (t.running) R.string.pause else R.string.start)) }
            OutlinedButton(onClick = { t.reset() }) { Text(stringResource(R.string.reset)) }
            OutlinedButton(onClick = { dialog = true }, enabled = !t.running) { Text(stringResource(R.string.timer_set)) }
        }
        SubText(stringResource(R.string.alarm_limit_note))
    }
    if (dialog) {
        val initial = t.durationMs / 1000
        var h by remember { mutableStateOf((initial / 3600).toString()) }
        var m by remember { mutableStateOf(((initial / 60) % 60).let { if (initial == 0L) "5" else it.toString() }) }
        var s by remember { mutableStateOf((initial % 60).toString()) }
        AlertDialog(
            onDismissRequest = { dialog = false },
            title = { Text(stringResource(R.string.w_timer)) },
            text = {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    NumberField(h, { h = it }, "h", Modifier.weight(1f))
                    NumberField(m, { m = it }, "min", Modifier.weight(1f))
                    NumberField(s, { s = it }, "s", Modifier.weight(1f))
                }
            },
            confirmButton = {
                TextButton(onClick = {
                    val total = (h.toLongOrNull() ?: 0) * 3600 + (m.toLongOrNull() ?: 0) * 60 + (s.toLongOrNull() ?: 0)
                    t.set(total * 1000)
                    dialog = false
                }) { Text(stringResource(R.string.save)) }
            },
            dismissButton = { TextButton(onClick = { dialog = false }) { Text(stringResource(R.string.cancel)) } },
        )
    }
}

@Composable
fun NumberField(value: String, onChange: (String) -> Unit, label: String, modifier: Modifier = Modifier) {
    OutlinedTextField(
        value, { onChange(it.filter(Char::isDigit).take(2)) },
        label = { Text(label) }, singleLine = true, modifier = modifier,
        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
    )
}
