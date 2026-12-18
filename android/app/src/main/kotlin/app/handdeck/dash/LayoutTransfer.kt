package app.handdeck.dash

import kotlinx.serialization.Serializable

@Serializable
data class LayoutFile(val version: Int = 1, val fine: Boolean, val profile: DashProfile)

@Serializable
data class LayoutRequest(val id: String, val action: String, val file: LayoutFile? = null)

@Serializable
data class LayoutReply(val id: String, val status: String, val file: LayoutFile? = null)

fun AppConfig.activeFile() = LayoutFile(fine = theme.grid == "fine", profile = activeProfile)

/** Only the chosen profile crosses the network. A copy must not share widget IDs with its source. */
fun AppConfig.receiveLayout(request: LayoutRequest, expected: LayoutFile): AppConfig {
    require(!locked && activeFile() == expected)
    val replacing = request.action == "replace"
    require(replacing || (request.action == "add" && profiles.size < ConfigSanitizer.MAX_PROFILES))
    val file = requireNotNull(request.file)
    require(file.version == 1)
    val checked = ConfigSanitizer.sanitize(
        AppConfig(profiles = listOf(file.profile), theme = ThemeSettings(grid = if (file.fine) "fine" else "normal"))
    ).activeProfile
    require(checked == file.profile)
    val scaled = if (expected.fine == file.fine) checked else GridScale.scaleProfile(checked, expected.fine)
    fun fresh(layout: DashLayout) = DashLayout(layout.pages.map { page ->
        page.copy(id = newId(), widgets = page.widgets.map { it.copy(id = newId()) })
    })
    val target = scaled.copy(
        id = if (replacing) activeProfile.id else newId(),
        portrait = fresh(scaled.portrait), landscape = fresh(scaled.landscape)
    )
    val updated = if (replacing) profiles.map { if (it.id == target.id) target else it } else profiles + target
    return copy(profiles = updated, activeProfileId = target.id)
}
