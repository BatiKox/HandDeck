package app.handdeck

import app.handdeck.dash.*
import org.junit.Assert.*
import org.junit.Test

class LayoutTransferTest {
    private val start = ConfigSanitizer.sanitize(DashProfiles.defaultConfig())
    private val original = start.activeFile()
    private val request = LayoutRequest("test", "add", original)

    @Test fun copyKeepsSettingsAndExistingProfiles() {
        val added = start.receiveLayout(request, original)
        assertEquals(start.profiles, added.profiles.dropLast(1))
        assertEquals(start.theme, added.theme)
        assertNotEquals(start.activeProfile.id, added.activeProfile.id)
        assertEquals(added, ConfigSanitizer.sanitize(added))
    }

    @Test fun replacingKeepsProfileIdAndHonorsGrid() {
        val fine = start.copy(theme = start.theme.copy(grid = "fine"))
        val result = fine.receiveLayout(request.copy(action = "replace"), fine.activeFile())
        assertEquals(original.profile.id, result.activeProfile.id)
        assertEquals(original.profile.portrait.pages.first().widgets.first().w * 2,
            result.activeProfile.portrait.pages.first().widgets.first().w)
    }

    @Test fun lockedOrChangedProfilesAreNotOverwritten() {
        assertTrue(runCatching { start.copy(locked = true).receiveLayout(request, original) }.isFailure)
        assertTrue(runCatching { start.receiveLayout(request, original.copy(fine = true)) }.isFailure)
        assertTrue(runCatching { start.receiveLayout(request.copy(file = original.copy(version = 3)), original) }.isFailure)
    }
}
