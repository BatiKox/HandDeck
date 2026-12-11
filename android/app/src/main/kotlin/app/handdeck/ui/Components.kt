package app.handdeck.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.gestures.detectHorizontalDragGestures
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import kotlin.math.roundToInt

/** Gdy true, karta wypełnia całą komórkę widgetu (siatka pulpitu) i przewija zawartość, jeśli się nie mieści. */
val LocalCardFill = compositionLocalOf { false }

/** Styl paneli z motywu: card (ramka), soft (miękki), flat (prawie bez tła). */
val LocalPanelStyle = compositionLocalOf { "soft" }

@Composable
fun DockCard(modifier: Modifier = Modifier, title: String? = null, scroll: Boolean = true, content: @Composable ColumnScope.() -> Unit) {
    val fill = LocalCardFill.current
    val style = LocalPanelStyle.current
    val metrics = LocalUiMetrics.current
    val pad = if (fill) metrics.padTight else metrics.pad
    val shape = MaterialTheme.shapes.large
    val container = when (style) {
        "flat" -> Color.Transparent
        "soft" -> DockColors.Surface.copy(alpha = (DockColors.CardContainer.alpha * 0.55f).coerceIn(0.18f, 0.55f))
        else -> DockColors.CardContainer
    }
    val outer = if (fill) modifier.fillMaxSize() else modifier.fillMaxWidth()
    Box(
        outer
            .clip(shape)
            .background(container, shape)
            .then(
                if (style == "card") Modifier.background(
                    Brush.verticalGradient(
                        listOf(Color.White.copy(alpha = 0.04f), Color.Transparent),
                    ),
                    shape,
                ) else Modifier,
            ),
    ) {
        val inner = when {
            fill && scroll -> Modifier.verticalScroll(rememberScrollState()).padding(pad)
            fill -> Modifier.fillMaxSize().padding(pad)
            else -> Modifier.padding(pad)
        }
        Column(inner, verticalArrangement = Arrangement.spacedBy(metrics.gap)) {
            if (title != null) {
                Text(
                    title,
                    style = MaterialTheme.typography.titleSmall,
                    color = DockColors.SubText,
                    maxLines = metrics.titleLines,
                )
            }
            content()
        }
    }
}

/** Cienki suwak w stylu aplikacji muzycznych (nie gruby Material Slider). */
@Composable
fun DockSlider(
    value: Float,
    onValueChange: (Float) -> Unit,
    modifier: Modifier = Modifier,
    valueRange: ClosedFloatingPointRange<Float> = 0f..1f,
    enabled: Boolean = true,
    onValueChangeFinished: (() -> Unit)? = null,
    trackHeight: Dp = 3.dp,
    thumbSize: Dp = 12.dp,
) {
    val lo = valueRange.start
    val hi = valueRange.endInclusive
    val span = (hi - lo).takeIf { it > 0f } ?: 1f
    val fraction = ((value - lo) / span).coerceIn(0f, 1f)
    val density = LocalDensity.current
    BoxWithConstraints(
        modifier
            .fillMaxWidth()
            .height(28.dp)
            .then(
                if (enabled) Modifier
                    .pointerInput(lo, hi) {
                        detectTapGestures { pos ->
                            val w = size.width.coerceAtLeast(1)
                            val f = (pos.x / w).coerceIn(0f, 1f)
                            onValueChange(lo + f * span)
                            onValueChangeFinished?.invoke()
                        }
                    }
                    .pointerInput(lo, hi) {
                        detectHorizontalDragGestures(
                            onDragEnd = { onValueChangeFinished?.invoke() },
                            onDragCancel = { onValueChangeFinished?.invoke() },
                            onHorizontalDrag = { change, _ ->
                                change.consume()
                                val w = size.width.coerceAtLeast(1)
                                val f = (change.position.x / w).coerceIn(0f, 1f)
                                onValueChange(lo + f * span)
                            },
                        )
                    }
                else Modifier,
            ),
        contentAlignment = Alignment.CenterStart,
    ) {
        val wPx = with(density) { maxWidth.toPx() }
        val thumbPx = with(density) { thumbSize.toPx() }
        Box(
            Modifier
                .fillMaxWidth()
                .height(trackHeight)
                .clip(CircleShape)
                .background(DockColors.Outline.copy(alpha = 0.45f)),
        ) {
            Box(
                Modifier
                    .fillMaxWidth(fraction)
                    .fillMaxHeight()
                    .background(DockColors.Accent.copy(alpha = 0.92f), CircleShape),
            )
        }
        Box(
            Modifier
                .padding(start = with(density) { ((wPx - thumbPx) * fraction).toDp().coerceAtLeast(0.dp) })
                .size(thumbSize)
                .background(DockColors.Text, CircleShape),
        )
    }
}

@Composable
fun StatusChip(text: String, color: Color, modifier: Modifier = Modifier) {
    val metrics = LocalUiMetrics.current
    Row(
        modifier
            .background(color.copy(alpha = 0.14f), MaterialTheme.shapes.small)
            .padding(horizontal = 10.dp, vertical = if (metrics.density == "compact") 4.dp else 5.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(6.dp),
    ) {
        Box(Modifier.size(8.dp).background(color, CircleShape))
        Text(text, style = MaterialTheme.typography.labelMedium, color = color, maxLines = 1)
    }
}

@Composable
fun SubText(text: String, modifier: Modifier = Modifier) {
    if (!LocalUiMetrics.current.showSecondaryText && text.length > 48) return
    Text(text, modifier, style = MaterialTheme.typography.bodySmall, color = DockColors.SubText, maxLines = LocalUiMetrics.current.titleLines)
}

@Composable
fun ConnectionDot(color: Color, modifier: Modifier = Modifier) {
    Box(modifier.size(10.dp).background(color, CircleShape))
}

/** Cienki pasek postępu (metryki CPU/GPU/RAM). */
@Composable
fun DockMeter(progress: Float, color: Color = DockColors.Accent, modifier: Modifier = Modifier) {
    Box(
        modifier
            .fillMaxWidth()
            .height(4.dp)
            .clip(CircleShape)
            .background(DockColors.Outline.copy(alpha = 0.4f)),
    ) {
        Box(
            Modifier
                .fillMaxWidth(progress.coerceIn(0f, 1f))
                .fillMaxHeight()
                .background(color, CircleShape),
        )
    }
}

fun Float.asPercentLabel(): String = "${roundToInt()}%"
