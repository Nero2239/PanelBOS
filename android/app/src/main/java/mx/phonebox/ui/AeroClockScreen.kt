package mx.phonebox.ui

import android.graphics.BitmapFactory
import androidx.compose.animation.core.*
import androidx.compose.foundation.Image
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp

// La fecha y los dígitos siguen en el panel local. Solo se mueve el sprite.
@Composable
internal fun AeroClockScreen(modifier: Modifier, loop: InfiniteTransition) {
    val context = LocalContext.current
    val sprite = remember(context) {
        context.assets.open("nozomi-clock.png").use {
            BitmapFactory.decodeStream(it, null, BitmapFactory.Options().apply { inSampleSize = 2 })!!.asImageBitmap()
        }
    }
    val tilt by loop.animateFloat(-1.5f, 1.5f,
        infiniteRepeatable(tween(3200, easing = FastOutSlowInEasing), RepeatMode.Reverse), label = "Balanceo")
    Image(sprite, contentDescription = null, modifier = modifier.graphicsLayer {
        rotationZ = tilt
        translationY = tilt * .6.dp.toPx()
    })
}
