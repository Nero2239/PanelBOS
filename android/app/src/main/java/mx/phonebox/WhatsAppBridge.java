package mx.phonebox;

import android.webkit.JavascriptInterface;

// Solo se registra en el WebView local. El sitio remoto no recibe este puente.
final class WhatsAppBridge {
    private final MainActivity activity;
    WhatsAppBridge(MainActivity activity) { this.activity = activity; }

    @JavascriptInterface public void prepare(int left, boolean site) {
        activity.runOnUiThread(() -> activity.configureWeb(left, site));
    }

    @JavascriptInterface public void web(int top, int left) {
        activity.runOnUiThread(() -> activity.showWeb(top, left));
    }
}
