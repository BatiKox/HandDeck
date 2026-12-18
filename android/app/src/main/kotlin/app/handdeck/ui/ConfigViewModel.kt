package app.handdeck.ui

import android.net.Uri
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import app.handdeck.AppContainer
import app.handdeck.dash.AlarmItem
import app.handdeck.dash.AppConfig
import app.handdeck.dash.ConfigIO
import app.handdeck.dash.DashLayout
import app.handdeck.dash.DashPage
import app.handdeck.dash.DashProfile
import app.handdeck.dash.DashProfiles
import app.handdeck.dash.DeskSettings
import app.handdeck.dash.GridEngine
import app.handdeck.dash.GridScale
import app.handdeck.dash.ThemePresets
import app.handdeck.dash.ThemeSettings
import app.handdeck.dash.WeatherLocation
import app.handdeck.dash.WidgetInstance
import app.handdeck.dash.newId
import app.handdeck.dash.LayoutFile
import app.handdeck.dash.LayoutRequest
import app.handdeck.dash.activeFile
import app.handdeck.dash.receiveLayout
import app.handdeck.core.protocol.AppJson
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.launch

/** Edycja konfiguracji pulpitu: profile, strony, widgety, motyw, tryb biurkowy, import/eksport. */
class ConfigViewModel(private val c: AppContainer) : ViewModel() {
    val config: StateFlow<AppConfig> = c.configState
    val alarms = c.alarms

    fun update(transform: (AppConfig) -> AppConfig) {
        viewModelScope.launch { c.config.update(transform) }
    }

    private fun AppConfig.withProfile(id: String, f: (DashProfile) -> DashProfile) =
        copy(profiles = profiles.map { if (it.id == id) f(it) else it })

    private fun DashProfile.layout(landscape: Boolean) = if (landscape) this.landscape else this.portrait

    private fun DashProfile.withLayout(landscape: Boolean, layout: DashLayout) =
        if (landscape) copy(landscape = layout) else copy(portrait = layout)

    private fun DashLayout.withWidgets(pageId: String, f: (List<WidgetInstance>) -> List<WidgetInstance>) =
        copy(pages = pages.map { if (it.id == pageId) it.copy(widgets = f(it.widgets)) else it })

    // ------------------------------------------------------------------ widgety

    fun editWidgets(profileId: String, landscape: Boolean, pageId: String, f: (List<WidgetInstance>) -> List<WidgetInstance>) = update { cfg ->
        cfg.withProfile(profileId) { p -> p.withLayout(landscape, p.layout(landscape).withWidgets(pageId, f)) }
    }

    private fun fine(): Boolean = c.configState.value.theme.grid == "fine"

    fun moveWidget(profileId: String, landscape: Boolean, pageId: String, id: String, col: Int, row: Int) =
        editWidgets(profileId, landscape, pageId) { GridEngine.move(it, id, col, row, GridEngine.columns(landscape, fine()), fine()) }

    fun resizeWidget(profileId: String, landscape: Boolean, pageId: String, id: String, w: Int, h: Int) =
        editWidgets(profileId, landscape, pageId) { GridEngine.resize(it, id, w, h, GridEngine.columns(landscape, fine()), fine()) }

    fun removeWidget(profileId: String, landscape: Boolean, pageId: String, id: String) =
        editWidgets(profileId, landscape, pageId) { GridEngine.remove(it, id) }

    fun setWidgetOption(profileId: String, landscape: Boolean, pageId: String, id: String, key: String, value: String) =
        editWidgets(profileId, landscape, pageId) { list -> list.map { if (it.id == id) it.copy(options = it.options + (key to value)) else it } }

    /** Wiele przełączników pól naraz (bez utraty pozostałych opcji). */
    fun setWidgetOptions(profileId: String, landscape: Boolean, pageId: String, id: String, patch: Map<String, String>) =
        editWidgets(profileId, landscape, pageId) { list ->
            list.map { if (it.id == id) it.copy(options = it.options + patch) else it }
        }

    /** Zwraca false, gdy brak miejsca na stronie albo typ jest nieznany. */
    fun addWidget(profileId: String, landscape: Boolean, pageId: String, type: String): Boolean {
        val cfg = c.configState.value
        val page = cfg.profiles.firstOrNull { it.id == profileId }?.layout(landscape)?.pages?.firstOrNull { it.id == pageId } ?: return false
        val cols = GridEngine.columns(landscape, fine())
        if (page.widgets.size >= 60 || GridEngine.add(page.widgets, type, cols, fine = fine()) == null) return false
        editWidgets(profileId, landscape, pageId) { GridEngine.add(it, type, cols, fine = fine()) ?: it }
        return true
    }

    // ------------------------------------------------------------------ strony

    fun addPage(profileId: String, landscape: Boolean) = update { cfg ->
        cfg.withProfile(profileId) { p ->
            val layout = p.layout(landscape)
            if (layout.pages.size >= 8) p else p.withLayout(landscape, layout.copy(pages = layout.pages + DashPage(newId())))
        }
    }

    fun deletePage(profileId: String, landscape: Boolean, pageId: String) = update { cfg ->
        cfg.withProfile(profileId) { p ->
            val layout = p.layout(landscape)
            if (layout.pages.size <= 1) p else p.withLayout(landscape, layout.copy(pages = layout.pages.filter { it.id != pageId }))
        }
    }

    fun renamePage(profileId: String, landscape: Boolean, pageId: String, name: String) = update { cfg ->
        cfg.withProfile(profileId) { p -> p.withLayout(landscape, p.layout(landscape).let { l -> l.copy(pages = l.pages.map { if (it.id == pageId) it.copy(name = name) else it }) }) }
    }

    // ------------------------------------------------------------------ profile

    fun setActiveProfile(id: String) = update { it.copy(activeProfileId = id) }

    fun addProfile(template: DashProfile?, name: String) = update { cfg ->
        if (cfg.profiles.size >= 12) cfg else {
            val base = template ?: DashProfiles.empty(name)
            // nowe identyfikatory – kopia nie może współdzielić id ze źródłem
            val copy = base.copy(id = newId(), name = name, portrait = reId(base.portrait), landscape = reId(base.landscape))
            cfg.copy(profiles = cfg.profiles + copy, activeProfileId = copy.id)
        }
    }

    fun duplicateProfile(id: String, name: String) = update { cfg ->
        val src = cfg.profiles.firstOrNull { it.id == id }
        if (src == null || cfg.profiles.size >= 12) cfg
        else {
            val copy = src.copy(id = newId(), name = name, portrait = reId(src.portrait), landscape = reId(src.landscape))
            cfg.copy(profiles = cfg.profiles + copy, activeProfileId = copy.id)
        }
    }

    fun renameProfile(id: String, name: String) = update { cfg -> cfg.withProfile(id) { it.copy(name = name) } }

    fun deleteProfile(id: String) = update { cfg ->
        if (cfg.profiles.size <= 1) cfg
        else {
            val rest = cfg.profiles.filter { it.id != id }
            cfg.copy(profiles = rest, activeProfileId = if (cfg.activeProfileId == id) rest.first().id else cfg.activeProfileId)
        }
    }

    /** Kopiuje układ z drugiej orientacji (np. po zaprojektowaniu pionu – wygeneruj poziom). */
    fun copyLayoutFromOther(profileId: String, toLandscape: Boolean) = update { cfg ->
        val f = cfg.theme.grid == "fine"
        cfg.withProfile(profileId) { p ->
            val from = p.layout(!toLandscape)
            val pages = from.pages.map { pg ->
                DashPage(newId(), pg.name, if (toLandscape) GridEngine.twoColumnPack(pg.widgets, f) else GridEngine.stackToPortrait(pg.widgets, f))
            }
            p.withLayout(toLandscape, DashLayout(pages))
        }
    }

    private fun reId(layout: DashLayout) = DashLayout(layout.pages.map { pg -> DashPage(newId(), pg.name, pg.widgets.map { it.copy(id = newId()) }) })

    // ------------------------------------------------------------------ ustawienia

    fun setLocked(locked: Boolean) = update { it.copy(locked = locked) }

    fun setTheme(f: (ThemeSettings) -> ThemeSettings) = update { cfg ->
        val next = f(cfg.theme)
        applyThemeAndGrid(cfg, next)
    }

    /** Gotowy zestaw wyglądu; przy zmianie siatki skaluje wszystkie profile. */
    fun applyPreset(key: String) = update { cfg ->
        val preset = ThemePresets.all().firstOrNull { it.first == key }?.second ?: return@update cfg
        // zachowaj własne zdjęcie tła, jeśli użytkownik je ma
        val withBg = if (cfg.theme.backgroundImage != null && preset.background == "image") {
            preset.copy(background = "image", backgroundImage = cfg.theme.backgroundImage)
        } else if (preset.background == "image") preset.copy(background = "solid", backgroundImage = null)
        else preset.copy(backgroundImage = cfg.theme.backgroundImage)
        applyThemeAndGrid(cfg, withBg)
    }

    private fun applyThemeAndGrid(cfg: AppConfig, next: ThemeSettings): AppConfig {
        val wasFine = cfg.theme.grid == "fine"
        val nowFine = next.grid == "fine"
        val profiles = if (wasFine == nowFine) cfg.profiles
        else cfg.profiles.map { GridScale.scaleProfile(it, toFine = nowFine) }
        return cfg.copy(theme = next, profiles = profiles)
    }

    fun setDesk(f: (DeskSettings) -> DeskSettings) = update { it.copy(desk = f(it.desk)) }

    fun setWeather(loc: WeatherLocation?) = update { it.copy(weather = loc) }

    fun setStatsInterval(ms: Int) = update { it.copy(statsIntervalMs = ms) }

    /** Wybrane zdjęcie jest kopiowane do pamięci aplikacji; zwraca false dla pliku, który nie jest obrazem. */
    fun importBackground(uri: Uri, onDone: (Boolean) -> Unit) {
        viewModelScope.launch {
            val name = c.backgrounds.import(uri)
            if (name != null) update { it.copy(theme = it.theme.copy(background = "image", backgroundImage = name)) }
            onDone(name != null)
        }
    }

    fun clearBackground() {
        viewModelScope.launch {
            c.backgrounds.clear()
            update { it.copy(theme = it.theme.copy(background = "solid", backgroundImage = null)) }
        }
    }

    // ------------------------------------------------------------------ import / eksport

    fun exportJson(): String = ConfigIO.export(c.configState.value)

    fun importJson(text: String, onResult: (ConfigIO.ImportResult) -> Unit) {
        // A Windows export contains a single profile. Never use full-config replacement for it.
        val single = if (text.length <= ConfigIO.MAX_IMPORT_BYTES)
            runCatching { AppJson.decodeFromString<LayoutFile>(text) }.getOrNull() else null
        if (single != null) {
            viewModelScope.launch {
                val result = try {
                    var merged = config.value
                    c.config.update { current ->
                        merged = current.receiveLayout(LayoutRequest("local", "add", single), current.activeFile())
                        merged
                    }
                    ConfigIO.ImportResult.Ok(merged)
                } catch (e: CancellationException) {
                    throw e
                } catch (_: Exception) {
                    ConfigIO.ImportResult.Error("invalid_profile")
                }
                onResult(result)
            }
            return
        }
        val result = ConfigIO.parse(text)
        if (result is ConfigIO.ImportResult.Ok) {
            // zdjęcie tła jest lokalne dla urządzenia – po imporcie nie istnieje, więc wracamy do tła jednolitego
            val imported = result.config
            val theme = if (imported.theme.background == "image") imported.theme.copy(background = "solid", backgroundImage = null) else imported.theme
            update { imported.copy(theme = theme) }
        }
        onResult(result)
    }

    // ------------------------------------------------------------------ budziki

    fun upsertAlarm(a: AlarmItem) = c.time.upsert(a.copy(label = a.label.take(40)))

    fun removeAlarm(id: String) = c.time.remove(id)
}
