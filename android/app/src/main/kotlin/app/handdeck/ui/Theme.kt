package app.handdeck.ui

import android.app.Activity
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.core.view.WindowCompat
import app.handdeck.dash.ThemeSettings

/**
 * Metryki UI zależne od gęstości: odstępy, cele dotykowe (Large ≥ 48 dp – dostępność).
 * Compact: więcej treści; Large: większe cele i tekst.
 */
data class UiMetrics(
    val density: String,
    val pad: Dp,
    val padTight: Dp,
    val gap: Dp,
    val minTouch: Dp,
    val titleLines: Int,
    val showSecondaryText: Boolean,
) {
    companion object {
        fun of(density: String): UiMetrics = when (density) {
            "compact" -> UiMetrics("compact", 10.dp, 6.dp, 6.dp, 40.dp, 1, false)
            "large" -> UiMetrics("large", 20.dp, 14.dp, 12.dp, 52.dp, 3, true)
            else -> UiMetrics("comfortable", 16.dp, 10.dp, 8.dp, 48.dp, 2, true)
        }
    }
}

val LocalUiMetrics = staticCompositionLocalOf { UiMetrics.of("comfortable") }

/** Paleta wyliczana z ustawień wyglądu: tryb (ciemny/jasny/AMOLED), akcent, tło, przezroczystość, szkło. */
data class Palette(
    val background: Color,
    val surface: Color,
    val card: Color,
    val cardContainer: Color,
    val cardBorder: Color,
    val outline: Color,
    val accent: Color,
    val accent2: Color,
    val onAccent: Color,
    val text: Color,
    val subText: Color,
    val ok: Color,
    val warn: Color,
    val danger: Color,
    /** tło ekranów: przezroczyste, gdy użytkownik wybrał gradient lub zdjęcie */
    val screen: Color,
    val isLight: Boolean,
)

object ThemeColors {
    fun parse(hex: String, fallback: Color): Color = runCatching {
        require(Regex("^#[0-9A-Fa-f]{6}$").matches(hex))
        Color(0xFF000000 or hex.substring(1).toLong(16))
    }.getOrDefault(fallback)

    fun palette(t: ThemeSettings, accentOverride: Color? = null): Palette {
        val light = t.mode == "light"
        val amoled = t.mode == "amoled"
        val accent = accentOverride ?: parse(t.accent, Color(0xFF19D3C5))
        val onAccent = if (accent.luminance() > 0.45f) Color(0xFF04201E) else Color.White
        val bg = when { light -> Color(0xFFF2F4F8); amoled -> Color(0xFF000000); else -> Color(0xFF0B0F17) }
        val surface = when { light -> Color(0xFFFFFFFF); amoled -> Color(0xFF07090D); else -> Color(0xFF121826) }
        val card = when { light -> Color(0xFFFFFFFF); amoled -> Color(0xFF0C0F15); else -> Color(0xFF161D2E) }
        val outline = when { light -> Color(0xFFD9DFEA); amoled -> Color(0xFF1B2230); else -> Color(0xFF263049) }
        val opacity = t.widgetOpacity.coerceIn(0.2f, 1f)
        val container = if (t.glass) (if (light) Color.White else Color.White).copy(alpha = (if (light) 0.55f else 0.10f) * opacity.coerceAtLeast(0.5f))
        else card.copy(alpha = opacity)
        val border = if (t.glass) (if (light) Color.White else Color.White).copy(alpha = if (light) 0.8f else 0.22f) else outline
        return Palette(
            background = bg, surface = surface, card = card, cardContainer = container, cardBorder = border, outline = outline,
            accent = accent, accent2 = if (light) Color(0xFF2563EB) else Color(0xFF3884FF), onAccent = onAccent,
            // jasny motyw: wyższy kontrast tekstu (dostępność)
            text = if (light) Color(0xFF0D121C) else Color(0xFFE8EDF7),
            subText = if (light) Color(0xFF3D4658) else Color(0xFF8C97B0),
            ok = if (light) Color(0xFF0F7A4D) else Color(0xFF3DDC97),
            warn = if (light) Color(0xFF9A5F00) else Color(0xFFFFB84D),
            danger = if (light) Color(0xFFB01E34) else Color(0xFFFF5C6C),
            screen = if (t.background == "solid") bg else Color.Transparent,
            isLight = light,
        )
    }

    fun densityScale(density: String): Float = when (density) {
        "compact" -> 0.92f
        "large" -> 1.12f
        else -> 1f
    }

    fun fontFamily(key: String): FontFamily = when (key) {
        "sans" -> FontFamily.SansSerif
        "serif" -> FontFamily.Serif
        "mono" -> FontFamily.Monospace
        "cursive" -> FontFamily.Cursive
        else -> FontFamily.Default
    }

    fun shapes(key: String): Shapes = when (key) {
        "pill" -> Shapes(small = RoundedCornerShape(18.dp), medium = RoundedCornerShape(28.dp), large = RoundedCornerShape(36.dp))
        "square" -> Shapes(small = RoundedCornerShape(3.dp), medium = RoundedCornerShape(5.dp), large = RoundedCornerShape(6.dp))
        else -> Shapes(small = RoundedCornerShape(10.dp), medium = RoundedCornerShape(16.dp), large = RoundedCornerShape(22.dp))
    }

    fun typography(key: String): Typography {
        val f = fontFamily(key)
        val t = Typography()
        return t.copy(
            displayLarge = t.displayLarge.copy(fontFamily = f), displayMedium = t.displayMedium.copy(fontFamily = f), displaySmall = t.displaySmall.copy(fontFamily = f),
            headlineLarge = t.headlineLarge.copy(fontFamily = f), headlineMedium = t.headlineMedium.copy(fontFamily = f), headlineSmall = t.headlineSmall.copy(fontFamily = f),
            titleLarge = t.titleLarge.copy(fontFamily = f), titleMedium = t.titleMedium.copy(fontFamily = f), titleSmall = t.titleSmall.copy(fontFamily = f),
            bodyLarge = t.bodyLarge.copy(fontFamily = f), bodyMedium = t.bodyMedium.copy(fontFamily = f), bodySmall = t.bodySmall.copy(fontFamily = f),
            labelLarge = t.labelLarge.copy(fontFamily = f), labelMedium = t.labelMedium.copy(fontFamily = f), labelSmall = t.labelSmall.copy(fontFamily = f),
        )
    }
}

val LocalPalette = staticCompositionLocalOf { ThemeColors.palette(ThemeSettings()) }

/** Kolory aplikacji – dynamiczne (zależą od ustawień wyglądu), dostępne w kodzie @Composable. */
object DockColors {
    val Background: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.background
    val Screen: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.screen
    val Surface: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.surface
    val Card: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.card
    val CardContainer: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.cardContainer
    val CardBorder: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.cardBorder
    val Outline: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.outline
    val Accent: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.accent
    val Accent2: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.accent2
    val OnAccent: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.onAccent
    val Text: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.text
    val SubText: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.subText
    val Ok: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.ok
    val Warn: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.warn
    val Danger: Color @Composable @ReadOnlyComposable get() = LocalPalette.current.danger
}

/**
 * Motyw aplikacji: ciemny / jasny / AMOLED, własny akcent (lub kolor z okładki albumu), czcionka, kształt elementów,
 * skala interfejsu. Tło (gradient/zdjęcie) rysuje [DockBackground].
 */
@Composable
fun HandDeckTheme(theme: ThemeSettings = ThemeSettings(), accentOverride: Color? = null, content: @Composable () -> Unit) {
    val palette = ThemeColors.palette(theme, accentOverride)
    val scheme = if (palette.isLight) {
        lightColorScheme(
            primary = palette.accent, onPrimary = palette.onAccent, secondary = palette.accent2, background = palette.background,
            onBackground = palette.text, surface = palette.surface, onSurface = palette.text, surfaceVariant = palette.card,
            onSurfaceVariant = palette.subText, outline = palette.outline, outlineVariant = palette.outline, error = palette.danger,
        )
    } else {
        darkColorScheme(
            primary = palette.accent, onPrimary = palette.onAccent, secondary = palette.accent2, background = palette.background,
            onBackground = palette.text, surface = palette.surface, onSurface = palette.text, surfaceVariant = palette.card,
            onSurfaceVariant = palette.subText, outline = palette.outline, outlineVariant = palette.outline, error = palette.danger,
        )
    }
    val base = LocalDensity.current
    val scale = theme.uiScale.coerceIn(0.8f, 1.4f) * ThemeColors.densityScale(theme.density)
    val metrics = UiMetrics.of(theme.density)
    val view = LocalView.current
    if (!view.isInEditMode) {
        SideEffect {
            val window = (view.context as? Activity)?.window ?: return@SideEffect
            WindowCompat.getInsetsController(window, view).apply {
                isAppearanceLightStatusBars = palette.isLight
                isAppearanceLightNavigationBars = palette.isLight
            }
        }
    }
    CompositionLocalProvider(
        LocalPalette provides palette,
        LocalUiMetrics provides metrics,
        LocalPanelStyle provides theme.panelStyle,
        LocalDensity provides Density(base.density * scale, base.fontScale * scale),
    ) {
        MaterialTheme(colorScheme = scheme, shapes = ThemeColors.shapes(theme.shape), typography = ThemeColors.typography(theme.font), content = content)
    }
}

/** Tło aplikacji: jednolite, gradient albo zdjęcie użytkownika (z przyciemnieniem dla czytelności). Opcjonalny ambient z okładki. */
@Composable
fun DockBackground(
    theme: ThemeSettings,
    image: ImageBitmap?,
    albumArt: ImageBitmap? = null,
    ambientAccent: Color? = null,
    content: @Composable () -> Unit,
) {
    val p = LocalPalette.current
    Box(Modifier.fillMaxSize().background(p.background)) {
        when {
            theme.background == "gradient" -> Box(
                Modifier.fillMaxSize().background(
                    Brush.verticalGradient(listOf(ThemeColors.parse(theme.gradientStart, p.background), ThemeColors.parse(theme.gradientEnd, p.background))),
                ),
            )
            theme.background == "image" && image != null -> {
                androidx.compose.foundation.Image(image, null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
            }
        }
        if (theme.albumAmbient && (albumArt != null || ambientAccent != null)) {
            if (albumArt != null) {
                androidx.compose.foundation.Image(
                    albumArt,
                    null,
                    Modifier.fillMaxSize(),
                    contentScale = ContentScale.Crop,
                    alpha = if (p.isLight) 0.22f else 0.34f,
                )
            }
            val wash = ambientAccent ?: p.accent
            Box(
                Modifier.fillMaxSize().background(
                    Brush.radialGradient(
                        colors = listOf(wash.copy(alpha = if (p.isLight) 0.28f else 0.40f), Color.Transparent),
                        radius = 1200f,
                    ),
                ),
            )
        }
        if (theme.background != "solid" || (theme.albumAmbient && albumArt != null)) {
            // przyciemnienie (lub rozjaśnienie w trybie jasnym) – zapewnia czytelność tekstu na dowolnym tle
            Box(Modifier.fillMaxSize().background(if (p.isLight) Color.White.copy(alpha = 0.55f) else Color.Black.copy(alpha = 0.42f)))
        }
        content()
    }
}
