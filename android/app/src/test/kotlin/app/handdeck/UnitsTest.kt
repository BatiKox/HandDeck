package app.handdeck

import app.handdeck.ui.Units
import org.junit.Assert.assertEquals
import org.junit.Test

class UnitsTest {
    @Test
    fun bytesAreFormatted() {
        assertEquals("0 B", Units.bytes(0))
        assertEquals("512 B", Units.bytes(512))
        assertEquals("1.0 KB", Units.bytes(1024))
        assertEquals("1.5 MB", Units.bytes(1_572_864))
        assertEquals("476 GB", Units.bytes(510_720_471_040)) // 475,7 GiB; >= 100 -> bez miejsc po przecinku
        assertEquals("39.9 GB", Units.bytes(42_867_000_000))
        assertEquals("1.0 TB", Units.bytes(1L shl 40))
    }

    @Test
    fun negativeValuesAreClamped() {
        assertEquals("0 B", Units.bytes(-5))
    }

    @Test
    fun ratesAndMinutesAreFormatted() {
        assertEquals("21.3 KB/s", Units.rate(21792.0))
        assertEquals("0 B/s", Units.rate(0.0))
        assertEquals("45 min", Units.minutes(45))
        assertEquals("2 h 5 min", Units.minutes(125))
    }
}
