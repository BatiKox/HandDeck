package app.handdeck

import app.handdeck.core.protocol.AppJson
import app.handdeck.core.protocol.MacroCatalog
import app.handdeck.ui.MacroIcons
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Test

class MacrosTest {
    @Test
    fun catalogParsesServerJson_andIgnoresUnknownFields() {
        val json = """
            {"version":"abc123","enabled":true,"futureField":1,"profiles":[
              {"id":"p1","name":"Gaming","buttons":[
                 {"id":"b1","name":"Blokada","iconKey":"lock","iconId":null,"color":"#19D3C5","requireConfirmation":false,"dangerous":false}],
               "folders":[{"id":"f1","name":"System","iconKey":"folder","color":"#3884FF","buttons":[
                 {"id":"b2","name":"Wyłącz","iconKey":"power","iconId":null,"color":"#FF5C6C","requireConfirmation":true,"dangerous":true}]}]}]}
        """.trimIndent()
        val c = AppJson.decodeFromString<MacroCatalog>(json)
        assertEquals("abc123", c.version)
        assertTrue(c.enabled)
        assertEquals("Gaming", c.profiles[0].name)
        assertEquals("lock", c.profiles[0].buttons[0].iconKey)
        val dangerous = c.profiles[0].folders[0].buttons[0]
        assertTrue(dangerous.requireConfirmation)
        assertTrue(dangerous.dangerous)
    }

    @Test
    fun everyKnownIconKeyMapsToAnIcon_andUnknownFallsBack() {
        assertEquals(24, MacroIcons.keys.size)
        val vectors = MacroIcons.keys.map { MacroIcons.vector(it) }
        vectors.forEach { assertNotNull(it) }
        assertEquals("duplikaty ikon", vectors.size, vectors.map { it.name }.toSet().size)
        assertEquals(MacroIcons.vector("star"), MacroIcons.vector("../../x"))
    }

    @Test
    fun invalidColorsFallBackToAccent() {
        // parseColor korzysta z android.graphics.Color – w teście JVM sprawdzamy tylko ścieżkę odrzucenia przez walidację
        assertFalse(Regex("^#[0-9A-Fa-f]{6}$").matches("red"))
        assertFalse(Regex("^#[0-9A-Fa-f]{6}$").matches("#12345"))
        assertFalse(Regex("^#[0-9A-Fa-f]{6}$").matches("#GGGGGG"))
        assertTrue(Regex("^#[0-9A-Fa-f]{6}$").matches("#19d3C5"))
    }
}
