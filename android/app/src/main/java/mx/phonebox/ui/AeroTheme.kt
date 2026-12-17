package mx.phonebox.ui

import androidx.compose.animation.core.*
import androidx.compose.foundation.Canvas
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.*
import androidx.compose.ui.graphics.*
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.unit.dp
import kotlin.math.PI
import kotlin.math.sin

internal val CyanGlow = Color(0xff66e0ff)
internal val MintGlow = Color(0xff7affd6)

private fun AeroChromeBorderBrush(size: Size, progress: Float): Brush {
    val span = size.width + size.height
    val x = span * (1.6f * progress - .3f)
    return Brush.linearGradient(
        listOf(Color.Transparent, CyanGlow.copy(alpha = .46f), Color.White,
            CyanGlow.copy(alpha = .46f), Color.Transparent),
        Offset(x - span * .24f, 0f), Offset(x, span * .24f)
    )
}

@Composable
internal fun AeroGlassPanel(modifier: Modifier, loop: InfiniteTransition) {
    val sweep by loop.animateFloat(0f, 1f, infiniteRepeatable(tween(4000, easing = LinearEasing)), label = "Cromo")
    Canvas(modifier) {
        val edge = 1.dp.toPx()
        drawRoundRect(AeroChromeBorderBrush(size, sweep), Offset(edge, edge),
            Size(size.width - 2 * edge, size.height - 2 * edge),
            CornerRadius(16.dp.toPx()), style = Stroke(1.7.dp.toPx()))
    }
}

@Composable
internal fun AeroGlossButton(modifier: Modifier, isActive: Boolean, loop: InfiniteTransition) {
    if (!isActive) return
    val glow by loop.animateFloat(.24f, .86f,
        infiniteRepeatable(tween(1350), RepeatMode.Reverse), label = "Selección")
    Canvas(modifier) {
        for (n in 1..4) {
            val d = n.dp.toPx()
            drawRoundRect(if (n == 1) MintGlow else CyanGlow, Offset(d,d),
                Size(size.width - d*2, size.height - d*2), CornerRadius(10.dp.toPx()),
                alpha = glow / n, style = Stroke(1.4.dp.toPx()))
        }
    }
}

@Composable
internal fun BaseRing(modifier: Modifier, talking: Boolean) {
    val loop = rememberInfiniteTransition(label = "Cápsula")
    val light by loop.animateFloat(.28f, 1f, infiniteRepeatable(
        tween(if (talking) 420 else 1800), RepeatMode.Reverse), label = "Micrófono")
    Canvas(modifier) {
        val color = if (talking) Color.Cyan else CyanGlow
        val origin = Offset(size.width * .06f, size.height * .914f)
        val ring = Size(size.width * .88f, size.height * .061f)
        drawOval(color, origin, ring, light * .28f, Stroke(6.dp.toPx()))
        drawOval(color, origin, ring, light, Stroke(2.dp.toPx()))
        drawOval(Color.White, origin, ring, light, Stroke(.7.dp.toPx()))
    }
}

@Composable
internal fun Gauge(modifier: Modifier, value: Float, fan: Boolean, loop: InfiniteTransition) {
    val amount by animateFloatAsState(value.coerceIn(0f,1f), tween(540), label = "Nivel")
    val angle = if (fan && value > 0f) loop.animateFloat(0f,360f,
        infiniteRepeatable(tween(1450,easing=LinearEasing)), label="Ventilador") else null
    Canvas(modifier) {
        val inset = 6.dp.toPx()
        val diameter = size.minDimension - inset * 2
        if (diameter <= 0) return@Canvas
        val origin = center - Offset(diameter/2, diameter/2)
        val arc = Size(diameter,diameter)
        val line = Stroke(2.6.dp.toPx(),cap=StrokeCap.Round)
        drawArc(Brush.sweepGradient(listOf(CyanGlow,MintGlow,Color.White,CyanGlow)),
            -90f, amount * 360f, false, origin, arc, style=line)
        angle?.let { for (i in 0..3) drawArc(Color.White,it.value + 90*i,32f,false,
            origin,arc,style=Stroke(1.dp.toPx())) }
    }
}

@Composable
internal fun MusicWave(modifier: Modifier, playing: Boolean, loop: InfiniteTransition) {
    val energy by animateFloatAsState(if (playing) 1f else 0f, tween(500),label="Reproducción")
    val running by remember { derivedStateOf { energy > 0f } }
    val phase = if (running || playing) loop.animateFloat(0f,1f,
        infiniteRepeatable(tween(2400,easing=LinearEasing)),label="Frecuencia") else null
    val path = remember { Path() }
    val envelope = remember { FloatArray(81) { sin(PI * it / 80).toFloat() } }
    Canvas(modifier) {
        if (energy == 0f) {
            drawLine(CyanGlow.copy(alpha=.6f),Offset(0f,center.y),Offset(size.width,center.y),1.dp.toPx())
            return@Canvas
        }
        for (i in 0..2) {
            path.rewind()
            for (j in 0..80) {
                val x = j/80f
                val y = center.y + size.height * .42f * energy * envelope[j] *
                    sin(2*PI*(x*(3+i*.5) + (phase?.value ?: 0f)*(i+1)) + i).toFloat()
                if (j == 0) path.moveTo(0f,y) else path.lineTo(x*size.width,y)
            }
            drawPath(path,if (i == 0) MintGlow else CyanGlow,alpha=1f/(i+1),style=Stroke(1.3.dp.toPx()))
        }
    }
}
