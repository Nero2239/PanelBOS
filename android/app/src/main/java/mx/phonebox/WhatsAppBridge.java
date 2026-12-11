package mx.phonebox;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.net.Uri;
import android.provider.Settings;
import android.util.Base64;
import android.webkit.JavascriptInterface;
import android.webkit.WebView;

import org.json.JSONException;
import org.json.JSONObject;

import java.nio.charset.StandardCharsets;

final class WhatsAppBridge {
    private final Activity activity;
    private final WebView view;
    private final Runnable observer = this::publish;
    private boolean closed, foreground, mounted, open, privateView;
    private String thread = "";

    WhatsAppBridge(Activity activity, WebView view) {
        this.activity = activity;
        this.view = view;
        WhatsAppNotifications.attach(observer);
    }

    void resume() {
        foreground = true;
        WhatsAppNotifications.checkAccess(activity);
        publish();
    }

    void pause() {
        foreground = false;
    }

    void destroy() {
        closed = true;
        WhatsAppNotifications.detach(observer);
    }

    @JavascriptInterface public void refresh(boolean shown, boolean hidePreviews, String selected) {
        activity.runOnUiThread(() -> {
            if (closed) return;
            mounted = true;
            open = shown;
            privateView = hidePreviews;
            thread = shown && selected != null && selected.length() == 36 ? selected : "";
            publish();
        });
    }

    @JavascriptInterface public void allowNotifications() {
        activity.runOnUiThread(() -> {
            if (closed || !foreground) return;
            try { activity.startActivity(new Intent(Settings.ACTION_NOTIFICATION_LISTENER_SETTINGS)); }
            catch (ActivityNotFoundException | SecurityException e) {
                result("permission", false, "Abre el acceso a notificaciones en Ajustes de Android.");
            }
        });
    }

    @JavascriptInterface public void readChat(String id) {
        activity.runOnUiThread(() -> {
            if (available()) WhatsAppNotifications.read(id);
        });
    }

    @JavascriptInterface public void reply(String id, String text) {
        activity.runOnUiThread(() -> {
            if (!available()) return;
            var error = WhatsAppNotifications.reply(id, text);
            result("reply", error == null, error == null ? "Respuesta entregada a WhatsApp." : error);
        });
    }

    @JavascriptInterface public void openWhatsApp(String id) {
        activity.runOnUiThread(() -> {
            if (!available() || WhatsAppNotifications.openChat(activity, id)) return;
            var intent = activity.getPackageManager().getLaunchIntentForPackage(WhatsAppNotifications.PACKAGE);
            launch(intent, "open", "WhatsApp oficial no está disponible en este teléfono.");
        });
    }

    @JavascriptInterface public void newMessage(String number, String text) {
        activity.runOnUiThread(() -> {
            if (!available()) return;
            if (number == null || !number.matches("[1-9][0-9]{6,14}") || text == null || text.length() > 2000) {
                result("new", false, "Escribe un teléfono con código de país, sin espacios ni símbolos.");
                return;
            }
            var url = new Uri.Builder().scheme("https").authority("wa.me").appendPath(number);
            if (!text.trim().isEmpty()) url.appendQueryParameter("text", text.trim());
            var intent = new Intent(Intent.ACTION_VIEW, url.build()).setPackage(WhatsAppNotifications.PACKAGE);
            launch(intent, "new", "WhatsApp oficial no pudo abrir el mensaje nuevo.");
        });
    }

    private boolean available() { return !closed && foreground && open; }

    private void launch(Intent intent, String type, String error) {
        try {
            if (intent == null) throw new ActivityNotFoundException();
            activity.startActivity(intent);
            result(type, true, "");
        } catch (ActivityNotFoundException | SecurityException e) { result(type, false, error); }
    }

    private void publish() {
        if (!closed && mounted && foreground)
            deliver("phoneBoxWhatsAppState", WhatsAppNotifications.state(activity, open, privateView, thread));
    }

    private void result(String type, boolean ok, String message) {
        try {
            deliver("phoneBoxWhatsAppResult", new JSONObject().put("type", type).put("ok", ok).put("message", message).toString());
        } catch (JSONException e) { throw new IllegalStateException("No se pudo preparar el resultado de WhatsApp."); }
    }

    private void deliver(String function, String data) {
        var encoded = Base64.encodeToString(data.getBytes(StandardCharsets.UTF_8), Base64.NO_WRAP);
        view.evaluateJavascript("window." + function + "('" + encoded + "')", null);
    }
}
