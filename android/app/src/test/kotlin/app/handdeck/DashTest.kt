package app.handdeck

import app.handdeck.core.protocol.CpuStats
import app.handdeck.core.protocol.GpuStats
import app.handdeck.core.protocol.NetworkStats
import app.handdeck.core.protocol.RamStats
import app.handdeck.core.protocol.StatsSnapshot
import app.handdeck.dash.*
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.time.LocalDate
import java.time.LocalDateTime
import java.time.LocalTime

class GridEngineTest {
    private fun w(type: String, col: Int, row: Int, width: Int, height: Int, id: String = type + col + row) = WidgetInstance(id, type, col, row, width, height)

    @Test
    fun moveClampsToGrid() {
        val list = listOf(w("cpu", 0, 0, 4, 3))
        val moved = GridEngine.move(list, "cpu00", 3, -5, 4)
        assertEquals(0, moved[0].col) // szerokość 4 w 4 kolumnach: tylko kolumna 0
        assertEquals(0, moved[0].row)
    }

    @Test
    fun collidingWidgetsArePushedDown_withoutOverlap() {
        val a = w("cpu", 0, 0, 4, 3, "a")
        val b = w("gpu", 0, 3, 4, 3, "b")
        val c = w("ram", 0, 6, 4, 2, "c")
        val moved = GridEngine.move(listOf(a, b, c), "c", 0, 0, 4)
        val byId = moved.associateBy { it.id }
        assertEquals(0, byId["c"]!!.row)
        assertEquals(2, byId["c"]!!.row + 2 - 0) // c zajmuje wiersze 0-1
        assertTrue(byId["a"]!!.row >= 2)
        assertTrue(byId["b"]!!.row >= byId["a"]!!.row + 3)
        for (i in moved.indices) for (j in i + 1 until moved.size) assertFalse(GridEngine.overlaps(moved[i], moved[j]))
        assertEquals(listOf("a", "b", "c"), moved.map { it.id }) // kolejność listy zachowana
    }

    @Test
    fun resizeRespectsTypeLimitsAndGrid() {
        val list = listOf(w("media", 0, 0, 4, 4, "m"))
        val small = GridEngine.resize(list, "m", 1, 1, 4)[0]
        assertEquals(3, small.w) // minW media = 3
        assertEquals(3, small.h)
        val huge = GridEngine.resize(list, "m", 99, 99, 4)[0]
        assertEquals(4, huge.w)
        assertEquals(10, huge.h) // maxH media
    }

    @Test
    fun addFindsFirstFreeSlot_andUnknownTypeIsRejected() {
        val first = GridEngine.add(emptyList(), "cpu", 4)!!
        assertEquals(0, first[0].row)
        val second = GridEngine.add(first, "gpu", 4)!!
        assertEquals(3, second[1].row) // pod pierwszym
        assertNull(GridEngine.add(second, "bomba", 4))
        // dwa małe widgety obok siebie w poziomie
        val d = GridEngine.add(emptyList(), "date", 8)!!.let { GridEngine.add(it, "date", 8)!! }
        assertEquals(listOf(0, 4), d.map { it.col })
    }

    @Test
    fun normalizeFixesNegativeOversizedAndOverlapping() {
        val broken = listOf(
            WidgetInstance("1", "cpu", col = -3, row = -2, w = 100, h = 100),
            WidgetInstance("2", "gpu", col = 99, row = 0, w = 4, h = 3),
            WidgetInstance("3", "ram", col = 0, row = 0, w = 4, h = 2),
        )
        val fixed = GridEngine.normalize(broken, 4)
        assertEquals(3, fixed.size)
        for (i in fixed.indices) for (j in i + 1 until fixed.size) assertFalse(GridEngine.overlaps(fixed[i], fixed[j]))
        fixed.forEach { assertTrue(it.col >= 0 && it.col + it.w <= 4 && it.row >= 0 && it.h <= 8) }
    }

    @Test
    fun stackToPortraitKeepsReadingOrderWithoutOverlap() {
        val land = listOf(w("cpu", 4, 0, 4, 3, "b"), w("gpu", 0, 0, 4, 3, "a"), w("ram", 0, 3, 4, 2, "c"))
        val portrait = GridEngine.stackToPortrait(land)
        assertEquals(listOf("a", "b", "c"), portrait.map { it.id })
        assertTrue(portrait.all { it.col + it.w <= GridEngine.PORTRAIT_COLUMNS })
        for (i in portrait.indices) for (j in i + 1 until portrait.size) assertFalse(GridEngine.overlaps(portrait[i], portrait[j]))
    }

    @Test
    fun twoColumnPackUsesBothColumnsAndLosesNothing() {
        val portrait = listOf(w("cpu", 0, 0, 4, 3, "a"), w("gpu", 0, 3, 4, 3, "b"), w("ram", 0, 6, 4, 2, "c"), w("net", 0, 8, 4, 3, "d"))
            .map { it.copy(type = if (it.type == "net") "network" else it.type) }
        val land = GridEngine.twoColumnPack(portrait)
        assertEquals(4, land.size)
        assertEquals(setOf(0, 4), land.map { it.col }.toSet())
        for (i in land.indices) for (j in i + 1 until land.size) assertFalse(GridEngine.overlaps(land[i], land[j]))
        land.forEach { assertTrue(it.col + it.w <= 8) }
    }
}

class ConfigTest {
    @Test
    fun defaultConfigContainsAllCurrentCards_andTemplates() {
        val cfg = DashProfiles.defaultConfig()
        assertEquals(setOf("Pełny", "Gaming", "Music", "Now Playing", "Dashboard", "Productivity", "Hardware Monitoring", "Nightstand"), cfg.profiles.map { it.name }.toSet())
        val full = cfg.profiles.first { it.name == "Pełny" }.portrait.pages.flatMap { it.widgets }.map { it.type }.toSet()
        // wszystkie karty dotychczasowego Dashboardu muszą być w profilu „Pełny”
        assertTrue(full.containsAll(listOf("connection", "macros", "media", "volume", "mixer", "audio_devices", "cpu", "gpu", "ram", "disks", "network", "battery")))
        // układy poziome nie gubią widgetów
        cfg.profiles.forEach { p ->
            assertEquals(p.portrait.pages.sumOf { it.widgets.size }, p.landscape.pages.sumOf { it.widgets.size })
        }
    }

    @Test
    fun exportImportRoundTrips() {
        val cfg = DashProfiles.defaultConfig().copy(locked = true, statsIntervalMs = 2000, theme = ThemeSettings(mode = "amoled", accent = "#FF5C6C"))
        val text = ConfigIO.export(cfg)
        val r = ConfigIO.parse(text) as ConfigIO.ImportResult.Ok
        assertEquals(cfg.profiles.map { it.name }, r.config.profiles.map { it.name })
        assertTrue(r.config.locked)
        assertEquals("amoled", r.config.theme.mode)
        assertEquals(2000, r.config.statsIntervalMs)
    }

    @Test
    fun importRejectsGarbageHugeAndNewerVersions() {
        assertTrue(ConfigIO.parse("not json") is ConfigIO.ImportResult.Error)
        assertTrue(ConfigIO.parse("{}") is ConfigIO.ImportResult.Error) // brak profili
        assertTrue(ConfigIO.parse("x".repeat(ConfigIO.MAX_IMPORT_BYTES + 1)) is ConfigIO.ImportResult.Error)
        val newer = ConfigIO.export(DashProfiles.defaultConfig()).replace("\"version\": 1", "\"version\": 99")
        assertEquals("newer_version", (ConfigIO.parse(newer) as ConfigIO.ImportResult.Error).reason)
    }

    @Test
    fun sanitizerRepairsHostileValues() {
        val hostile = AppConfig(
            activeProfileId = "nie-istnieje",
            profiles = listOf(
                DashProfile(
                    id = "dup", name = "   ",
                    portrait = DashLayout(listOf(DashPage("p", "x".repeat(500), listOf(
                        WidgetInstance("w", "cpu", -9, -9, 99, 99),
                        WidgetInstance("w", "ukryty-typ", 0, 0, 1, 1),                               // nieznany typ
                        WidgetInstance("c", "chart", 0, 0, 4, 3, mapOf("metric" to "../../etc")),    // zła metryka
                        WidgetInstance("o", "clock_digital", 0, 9, 2, 2, (1..50).associate { "k$it" to "v".repeat(1000) }),
                    )))),
                ),
                DashProfile(id = "dup", name = "Drugi"),
            ),
            theme = ThemeSettings(mode = "neon", accent = "red", widgetOpacity = Float.NaN, uiScale = 50f, font = "Comic", shape = "star",
                background = "image", backgroundImage = "../../secret.png", gradientStart = "zzz"),
            desk = DeskSettings(nightStart = "25:99", dimAfterSeconds = -5, dimLevel = 9f, profileId = "brak"),
            weather = WeatherLocation("  ", 999.0, 0.0),
            statsIntervalMs = 5,
        )
        val s = ConfigSanitizer.sanitize(hostile)
        assertEquals(s.profiles.first().id, s.activeProfileId)
        assertNotEquals(s.profiles[0].id, s.profiles[1].id)
        assertEquals("Profil 1", s.profiles[0].name)
        val ws = s.profiles[0].portrait.pages[0].widgets
        assertEquals(setOf("cpu", "chart", "clock_digital"), ws.map { it.type }.toSet())
        assertEquals(ws.size, ws.map { it.id }.toSet().size) // identyfikatory unikalne
        assertEquals("cpu", ws.first { it.type == "chart" }.options["metric"])
        assertTrue(ws.first { it.type == "clock_digital" }.options.size <= ConfigSanitizer.MAX_OPTIONS)
        assertTrue(ws.first { it.type == "clock_digital" }.options.values.all { it.length <= ConfigSanitizer.MAX_OPTION_VALUE })
        assertEquals(ConfigSanitizer.MAX_NAME, s.profiles[0].portrait.pages[0].name.length)
        assertEquals("dark", s.theme.mode)
        assertEquals("#19D3C5", s.theme.accent)
        assertEquals(1f, s.theme.widgetOpacity, 0f)
        assertEquals(1.4f, s.theme.uiScale, 0f)
        assertEquals("default", s.theme.font)
        assertEquals("rounded", s.theme.shape)
        assertNull(s.theme.backgroundImage)       // ścieżka z ../ odrzucona
        assertEquals("solid", s.theme.background) // tło „image” bez poprawnego pliku → jednolite
        assertEquals("22:00", s.desk.nightStart)
        assertEquals(5, s.desk.dimAfterSeconds)
        assertEquals(1f, s.desk.dimLevel, 0f)
        assertNull(s.desk.profileId)
        assertNull(s.weather)
        assertEquals(250, s.statsIntervalMs)
    }

    @Test
    fun sanitizerLimitsCounts() {
        val many = AppConfig(profiles = (1..40).map { DashProfile(name = "P$it") })
        assertEquals(ConfigSanitizer.MAX_PROFILES, ConfigSanitizer.sanitize(many).profiles.size)
        val pages = DashLayout((1..30).map { DashPage() })
        assertEquals(ConfigSanitizer.MAX_PAGES, ConfigSanitizer.sanitize(AppConfig(profiles = listOf(DashProfile(name = "x", portrait = pages)))).profiles[0].portrait.pages.size)
    }

    @Test
    fun loadFallsBackToDefaultsOnCorruption() {
        assertEquals(8, ConfigIO.load("{ złamany").profiles.size)
        assertEquals(8, ConfigIO.load(null).profiles.size)
    }
}

class StatsHistoryTest {
    private fun snap(cpu: Double?, gpu: Double? = null) = StatsSnapshot(
        cpu = CpuStats(usagePercent = cpu), ram = RamStats(usagePercent = 50.0),
        gpus = gpu?.let { listOf(GpuStats(name = "G", usagePercent = it)) },
        network = listOf(NetworkStats("a", "ethernet", 10.0, 5.0, 1, 1), NetworkStats("b", "ethernet", 99.0, 9.0, 1000, 1000)),
    )

    @Test
    fun keepsRollingWindow_andNaNForMissing() {
        val h = StatsHistory(windowSeconds = 30)
        h.intervalMs = 1000
        repeat(100) { h.add(snap(it.toDouble(), if (it % 2 == 0) 10.0 else null)) }
        val cpu = h.series("cpu")
        assertEquals(30, cpu.size) // minimum 30 punktów
        assertEquals(99f, cpu.last(), 0f)
        assertTrue(h.series("gpu").any { it.isNaN() })
        assertEquals(99f, h.series("net_down").last(), 0f) // karta z największym ruchem
        assertTrue(h.series("cpu_temp").all { it.isNaN() })
    }

    @Test
    fun windowDependsOnInterval_andClear() {
        val h = StatsHistory(windowSeconds = 300)
        h.intervalMs = 500
        repeat(1000) { h.add(snap(1.0)) }
        assertEquals(600, h.series("cpu").size)
        h.clear()
        assertTrue(h.series("cpu").isEmpty())
    }
}

class DeskLogicTest {
    private fun t(s: String) = LocalTime.parse(s)

    @Test
    fun nightWindowWrapsOverMidnight() {
        assertTrue(DeskLogic.isNight(t("23:30"), t("22:00"), t("07:00")))
        assertTrue(DeskLogic.isNight(t("03:00"), t("22:00"), t("07:00")))
        assertFalse(DeskLogic.isNight(t("12:00"), t("22:00"), t("07:00")))
        assertFalse(DeskLogic.isNight(t("07:00"), t("22:00"), t("07:00"))) // koniec wyłączny
        assertTrue(DeskLogic.isNight(t("22:00"), t("22:00"), t("07:00")))  // początek włączny
        assertTrue(DeskLogic.isNight(t("13:00"), t("12:00"), t("14:00")))  // okno w obrębie doby
        assertFalse(DeskLogic.isNight(t("10:00"), t("10:00"), t("10:00"))) // równe godziny = brak okna
    }

    @Test
    fun brightnessFollowsNightDimAndDay() {
        val d = DeskSettings(dayBrightness = 0.8f, dimLevel = 0.25f, nightEnabled = true, nightBrightness = 0.05f, autoDim = true)
        assertEquals(0.8f, DeskLogic.brightness(d, t("12:00"), dimmed = false), 0f)
        assertEquals(0.25f, DeskLogic.brightness(d, t("12:00"), dimmed = true), 0f)
        assertEquals(0.05f, DeskLogic.brightness(d, t("23:00"), dimmed = false), 0f)
        assertEquals(0.05f, DeskLogic.brightness(d, t("23:00"), dimmed = true), 0f)
        assertEquals(0.8f, DeskLogic.brightness(d.copy(autoDim = false), t("12:00"), dimmed = true), 0f)
        assertEquals(0.8f, DeskLogic.brightness(d.copy(nightEnabled = false), t("23:00"), dimmed = false), 0f)
    }

    @Test
    fun burnInOffsetIsDeterministicBoundedAndVaries() {
        val offsets = (0L..200L).map { DeskLogic.burnInOffset(it, 12) }
        assertEquals(DeskLogic.burnInOffset(5, 12), DeskLogic.burnInOffset(5, 12))
        assertTrue(offsets.all { it.first in -12..12 && it.second in -12..12 })
        assertTrue(offsets.toSet().size > 50)
    }
}

class TimekeepingTest {
    private class FakeRinger : Ringer {
        var starts = 0
        var stops = 0
        override fun start() { starts++ }
        override fun stop() { stops++ }
    }

    private var nowMs = 0L
    private var date = LocalDateTime.of(2026, 12, 7, 6, 59, 30) // poniedziałek

    private fun engine(r: FakeRinger = FakeRinger(), persisted: MutableList<List<AlarmItem>> = mutableListOf()) =
        TimeEngine({ nowMs }, { date }, r) { persisted += it }

    @Test
    fun stopwatchAccumulatesAcrossStops_andLaps() {
        val s = Stopwatch { nowMs }
        s.start(); nowMs += 1500; s.lap(); nowMs += 500; s.stop()
        assertEquals(2000, s.elapsedMs())
        nowMs += 10_000 // zatrzymany – nie liczy
        assertEquals(2000, s.elapsedMs())
        s.start(); nowMs += 1000
        assertEquals(3000, s.elapsedMs())
        assertEquals(listOf(1500L), s.laps)
        s.reset()
        assertEquals(0, s.elapsedMs())
        assertTrue(s.laps.isEmpty())
    }

    @Test
    fun timerCountsDownPausesAndFinishesOnce() {
        val t = CountdownTimer { nowMs }
        t.set(10_000)
        t.start(); nowMs += 4000
        assertEquals(6000, t.remainingMs())
        t.pause(); nowMs += 50_000
        assertEquals(6000, t.remainingMs())
        t.start(); nowMs += 5999
        assertFalse(t.tick())
        nowMs += 2
        assertTrue(t.tick())        // koniec raz
        assertFalse(t.tick())
        assertEquals(0, t.remainingMs())
        t.reset()
        assertEquals(10_000, t.remainingMs())
    }

    @Test
    fun alarmRingsOnceInItsMinute_andOneShotDisables() {
        val ringer = FakeRinger()
        val saved = mutableListOf<List<AlarmItem>>()
        val e = engine(ringer, saved)
        e.upsert(AlarmItem(id = "a", hour = 7, minute = 0, label = "Pobudka"))
        date = LocalDateTime.of(2026, 12, 7, 6, 59, 59); e.tick()
        assertNull(e.ringing)
        date = LocalDateTime.of(2026, 12, 7, 7, 0, 1); e.tick()
        assertEquals("Pobudka", e.ringing?.label)
        assertEquals(1, ringer.starts)
        e.stopRinging()
        date = LocalDateTime.of(2026, 12, 7, 7, 0, 40); e.tick() // ta sama minuta – nie dzwoni ponownie
        assertNull(e.ringing)
        assertFalse(e.alarms.first().enabled) // jednorazowy wyłączony
        assertEquals(1, ringer.stops)
    }

    @Test
    fun repeatingAlarmHonoursWeekdays() {
        val e = engine()
        val mondayOnly = AlarmItem(id = "m", hour = 7, minute = 0, days = 1) // poniedziałek
        e.upsert(mondayOnly)
        date = LocalDateTime.of(2026, 12, 8, 7, 0, 0); e.tick() // wtorek
        assertNull(e.ringing)
        date = LocalDateTime.of(2026, 12, 14, 7, 0, 0); e.tick() // poniedziałek
        assertNotNull(e.ringing)
        e.stopRinging()
        assertTrue(e.alarms.first().enabled) // cykliczny pozostaje włączony
    }

    @Test
    fun snoozeRingsAgainLater_andTimerRings() {
        val ringer = FakeRinger()
        val e = engine(ringer)
        e.upsert(AlarmItem(id = "a", hour = 7, minute = 0))
        date = LocalDateTime.of(2026, 12, 7, 7, 0, 0); e.tick()
        e.snooze(5)
        assertNull(e.ringing)
        date = LocalDateTime.of(2026, 12, 7, 7, 4, 59); e.tick()
        assertNull(e.ringing)
        date = LocalDateTime.of(2026, 12, 7, 7, 5, 0); e.tick()
        assertNotNull(e.ringing)
        e.stopRinging()

        e.timer.set(3000); e.timer.start(); nowMs += 3001
        e.tick()
        assertEquals("timer", e.ringing?.kind)
    }

    @Test
    fun nextOccurrenceIsComputed() {
        val a = AlarmItem(hour = 7, minute = 30)
        assertEquals(LocalDateTime.of(2026, 12, 8, 7, 30), AlarmMath.next(a, LocalDateTime.of(2026, 12, 7, 8, 0)))
        assertEquals(LocalDateTime.of(2026, 12, 7, 7, 30), AlarmMath.next(a, LocalDateTime.of(2026, 12, 7, 7, 0)))
        assertNull(AlarmMath.next(a.copy(enabled = false), LocalDateTime.of(2026, 12, 7, 7, 0)))
        val sat = AlarmItem(hour = 9, minute = 0, days = 1 shl 5)
        assertEquals(LocalDate.of(2026, 12, 12), AlarmMath.next(sat, LocalDateTime.of(2026, 12, 7, 10, 0))!!.toLocalDate())
        assertEquals(1L to 30L, AlarmMath.untilText(a, LocalDateTime.of(2026, 12, 7, 6, 0)))
    }
}

class WeatherParsingTest {
    @Test
    fun parsesGeocoding() {
        val json = """{"results":[{"name":"Warszawa","latitude":52.22977,"longitude":21.01178,"country":"Polska","admin1":"Mazowieckie"},
            {"name":"Zły","latitude":999,"longitude":0}, {"latitude":1,"longitude":1}]}"""
        val r = WeatherApi.parseGeocoding(json)
        assertEquals(1, r.size)
        assertEquals("Warszawa, Mazowieckie, Polska", r[0].name)
        assertTrue(WeatherApi.parseGeocoding("""{"generationtime_ms":1}""").isEmpty())
    }

    @Test
    fun parsesForecast_andRejectsBrokenData() {
        val json = """{"current":{"temperature_2m":3.4,"apparent_temperature":0.9,"relative_humidity_2m":81,"weather_code":61,"wind_speed_10m":14.2},
            "daily":{"temperature_2m_max":[5.1],"temperature_2m_min":[-1.0]}}"""
        val w = WeatherApi.parseForecast(json)!!
        assertEquals(3.4, w.temperature, 0.001)
        assertEquals(81, w.humidity)
        assertEquals(61, w.code)
        assertEquals(5.1, w.high!!, 0.001)
        assertEquals(-1.0, w.low!!, 0.001)
        assertNull(WeatherApi.parseForecast("""{"current":{}}"""))
        assertNull(WeatherApi.parseForecast("""{}"""))
    }

    @Test
    fun weatherCodesMapToCategories() {
        assertEquals("clear", WeatherCodes.category(0))
        assertEquals("partly", WeatherCodes.category(2))
        assertEquals("cloudy", WeatherCodes.category(3))
        assertEquals("fog", WeatherCodes.category(45))
        assertEquals("drizzle", WeatherCodes.category(53))
        assertEquals("rain", WeatherCodes.category(63))
        assertEquals("rain", WeatherCodes.category(81))
        assertEquals("snow", WeatherCodes.category(73))
        assertEquals("thunder", WeatherCodes.category(95))
        assertEquals("unknown", WeatherCodes.category(1234))
    }
}

class UiPolishTest {
    @Test
    fun widgetFieldsDefaultToVisible() {
        assertTrue(WidgetFields.shown(emptyMap(), "show_temp"))
        assertFalse(WidgetFields.shown(mapOf("show_temp" to "false"), "show_temp"))
        assertTrue(WidgetFields.hasFields("cpu"))
        assertFalse(WidgetFields.hasFields("alarm"))
    }

    @Test
    fun gridScaleDoublesAndHalvesWithoutLosingWidgets() {
        val src = listOf(WidgetInstance("a", "cpu", 0, 0, 4, 3), WidgetInstance("b", "ram", 0, 3, 4, 2))
        val fine = GridScale.scaleWidgets(src, toFine = true)
        assertEquals(listOf(0, 0), fine.map { it.col })
        assertEquals(listOf(8, 8), fine.map { it.w })
        assertEquals(listOf(6, 4), fine.map { it.h })
        val back = GridScale.scaleWidgets(fine, toFine = false)
        assertEquals(src.map { it.w to it.h }, back.map { it.w to it.h })
    }

    @Test
    fun fineGridAddUsesScaledDefaultSize() {
        val added = GridEngine.add(emptyList(), "cpu", GridEngine.PORTRAIT_FINE, fine = true)!!
        assertEquals(8, added[0].w)
        assertEquals(6, added[0].h)
    }

    @Test
    fun themePresetsHaveDistinctLooks() {
        val all = ThemePresets.all()
        assertEquals(3, all.size)
        assertEquals(setOf("minimal", "monitor", "desk"), all.map { it.first }.toSet())
        assertTrue(ThemePresets.minimal().panelStyle == "flat")
        assertTrue(ThemePresets.monitor().font == "mono")
        assertTrue(ThemePresets.desk().hideTopBar == "always")
    }

    @Test
    fun sanitizerAcceptsNewThemeFields() {
        val cfg = DashProfiles.defaultConfig().copy(
            theme = ThemeSettings(density = "large", panelStyle = "soft", hideTopBar = "scroll", connectionStyle = "indicator", grid = "fine"),
        )
        val s = ConfigSanitizer.sanitize(cfg)
        assertEquals("large", s.theme.density)
        assertEquals("soft", s.theme.panelStyle)
        assertEquals("scroll", s.theme.hideTopBar)
        assertEquals("fine", s.theme.grid)
        assertEquals(GridEngine.PORTRAIT_FINE, GridEngine.columns(false, true))
    }
}
