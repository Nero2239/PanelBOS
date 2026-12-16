package mx.phonebox.ui

import androidx.compose.animation.core.*
import androidx.compose.foundation.Canvas
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.unit.dp
import kotlin.math.PI
import kotlin.math.sin
import kotlin.random.Random

private data class Bubble(val x: Float, val phase: Float, val radius: Float, val cycles: Int)

@Composable
internal fun AeroBubbleCanvas(count: Int, seed: Int, modifier: Modifier, opacity: Float) {
    val bubbles = remember(count, seed) {
        val rng = Random(seed)
        List(count) {
            Bubble(.12f + rng.nextFloat() * .76f, rng.nextFloat(),
                2f + rng.nextFloat() * (if (count == 18) 11f else 5f), rng.nextInt(3, 9))
        }
    }
    val loop = rememberInfiniteTransition(label = "Burbujas")
    val phase by loop.animateFloat(0f, 1f, infiniteRepeatable(tween(60000, easing = LinearEasing)), label = "Ascenso")
    Canvas(modifier) {
        val stroke = Stroke(.65.dp.toPx())
        for (bubble in bubbles) {
            val progress = (bubble.phase + phase * bubble.cycles) % 1f
            val r = bubble.radius.dp.toPx()
            val x = size.width * bubble.x + 7.dp.toPx() * sin((progress * 4 + bubble.phase) * PI).toFloat()
            val center = Offset(x, size.height * (1 - progress))
            val alpha = opacity * (minOf(progress, 1 - progress) * 10).coerceIn(0f, 1f)
            drawCircle(Color(0xff80efff).copy(alpha = .17f * alpha), r, center)
            drawCircle(Color(0xffdeffff).copy(alpha = .8f * alpha), r, center, style = stroke)
            drawCircle(Color.White.copy(alpha = alpha), r * .23f, center - Offset(r * .34f, r * .46f))
        }
    }
}
