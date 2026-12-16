package mx.phonebox.ui

import android.graphics.Color as AndroidColor
import android.webkit.JavascriptInterface
import android.webkit.WebView
import androidx.activity.ComponentActivity
import android.widget.FrameLayout
import androidx.compose.animation.*
import androidx.compose.animation.core.*
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material.Icon
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.graphics.*
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.unit.*
import androidx.compose.ui.platform.ComposeView
import org.json.JSONObject
import kotlin.math.roundToInt

private data class Layout(
    val page: String, val motion: Boolean, val playing: Boolean, val talking: Boolean,
    val boxes: Map<String,Rect>, val levels: Map<String,Float>
)

private fun readLayout(json: JSONObject): Layout {
    val boxes = json.getJSONObject("boxes")
    val levels = json.getJSONObject("levels")
    return Layout(json.getString("page"), json.getBoolean("motion"), json.getBoolean("playing"),
        json.getBoolean("talking"), boxes.keys().asSequence().associateWith { key ->
            val a = boxes.getJSONArray(key)
            Rect(a.getInt(0).toFloat(), a.getInt(1).toFloat(), a.getInt(2).toFloat(), a.getInt(3).toFloat())
        }.filterValues { it.width > 0 && it.height > 0 },
        levels.keys().asSequence().associateWith { levels.getDouble(it).toFloat() })
}

// Solo geometría y estados visuales del documento local. Nunca se registra en GeckoView.
class AeroPanel(private val host: ComponentActivity, private val panel: WebView) {
    private var layout by mutableStateOf<Layout?>(null)

    @JavascriptInterface fun update(raw: String) {
        if (raw.length > 16384) return
        val next = runCatching { readLayout(JSONObject(raw)) }.getOrNull() ?: return
        host.runOnUiThread { if (!host.isDestroyed) layout = next }
    }

    fun install() {
        panel.setBackgroundColor(AndroidColor.TRANSPARENT)
        panel.addJavascriptInterface(this, "AeroDisplay")
        val root = FrameLayout(host)
        val backdrop = ComposeView(host)
        val foreground = ComposeView(host)
        root.addView(backdrop)
        root.addView(panel)
        root.addView(foreground)
        host.setContentView(root)
        backdrop.setContent {
            val scene = layout
            val active = scene?.motion == true
            Box(Modifier.fillMaxSize().background(Brush.linearGradient(
                listOf(Color(0xff0a254c), Color(0xff1b658b), Color(0xff12546b))))) {
                if (active) {
                    AeroBubbleCanvas(18, 42, Modifier.fillMaxSize(), .47f)
                    scene.boxes["capsule"]?.let { AeroBubbleCanvas(9, 61, at(it).clipToBounds(), .94f) }
                }
            }
        }
        foreground.setContent {
            val scene = layout
            val active = scene?.motion == true
            // Conservar la instancia y las dimensiones del WebView durante cada transición.
            LaunchedEffect(scene?.page, active) {
                if (active) {
                    animate(0f, 1f, animationSpec = spring(.8f, Spring.StiffnessLow)) { value, _ ->
                        panel.scaleX = .96f + .04f * value
                        panel.scaleY = panel.scaleX
                        panel.alpha = .58f + .42f * value.coerceIn(0f,1f)
                    }
                }
                panel.alpha = 1f
                panel.scaleX = 1f
                panel.scaleY = 1f
            }
            Box(Modifier.fillMaxSize()) {
                if (active) {
                    AnimatedContent(targetState = scene, contentKey = { it.page },
                        transitionSpec = {
                            (fadeIn(tween(240)) + scaleIn(initialScale = .96f,
                                animationSpec = spring(.8f, Spring.StiffnessLow))) togetherWith fadeOut(tween(80))
                        }, label = "Cambio de perfil") { screenLayout ->
                        Decorations(screenLayout)
                    }
                }
            }
        }
    }
}

@Composable
private fun at(rect: Rect): Modifier = with(LocalDensity.current) {
    Modifier.offset { IntOffset(rect.left.roundToInt(),rect.top.roundToInt()) }
        .size(rect.width.toDp(),rect.height.toDp())
}

@Composable
private fun Decorations(scene: Layout) {
    val loop = rememberInfiniteTransition(label = "Cristal")
    Box(Modifier.fillMaxSize()) {
        for ((key, rect) in scene.boxes) key(key) {
            val area = at(rect)
            when {
                key == "capsule" -> {
                    BaseRing(area,scene.talking)
                    AeroBubbleCanvas(6, 81, area.clipToBounds(), .56f)
                }
                key == "seated" -> AeroClockScreen(area,loop)
                key == "wave" -> MusicWave(area,scene.playing,loop)
                key.startsWith("panel") -> AeroGlassPanel(area,loop)
                key.startsWith("glow") -> AeroGlossButton(area, true, loop)
                key in scene.levels -> Gauge(area, scene.levels.getValue(key), key == "fan", loop)
                key.startsWith("icon") -> {
                    val glyph = when {
                        key.endsWith("previous") -> Icons.Rounded.SkipPrevious
                        key.endsWith("next") -> Icons.Rounded.SkipNext
                        scene.playing -> Icons.Rounded.Pause
                        else -> Icons.Rounded.PlayArrow
                    }
                    Box(area,contentAlignment=Alignment.Center) {
                        Icon(glyph, null, Modifier.fillMaxSize(.58f).offset(y=1.dp),Color(0xff104065))
                        Icon(glyph, null, Modifier.fillMaxSize(.58f),Color(0xffeeffff))
                    }
                }
            }
        }
    }
}
