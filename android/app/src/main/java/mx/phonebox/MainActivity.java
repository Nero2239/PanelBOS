package mx.phonebox;

import android.app.Activity;
import android.os.Build;
import android.os.Bundle;
import android.view.View;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;
import android.webkit.JavascriptInterface;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebView;
import android.webkit.WebViewClient;

import org.json.JSONObject;

import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.Proxy;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.security.MessageDigest;
import java.security.cert.CertificateException;
import java.security.cert.X509Certificate;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.RejectedExecutionException;

import javax.net.ssl.HttpsURLConnection;
import javax.net.ssl.SSLContext;
import javax.net.ssl.TrustManager;
import javax.net.ssl.X509TrustManager;

public final class MainActivity extends Activity {
    private static final String APP_HOST = "phonebox.local";
    private final ExecutorService network = Executors.newSingleThreadExecutor();
    private WebView view;
    private volatile boolean destroyed;

    @Override public void onCreate(Bundle saved) {
        super.onCreate(saved);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        getWindow().setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        view = new WebView(this);
        view.setBackgroundColor(0xff071a30);
        var settings = view.getSettings();
        settings.setJavaScriptEnabled(true);
        settings.setDomStorageEnabled(true);
        settings.setAllowFileAccess(false);
        settings.setAllowContentAccess(false);
        view.addJavascriptInterface(new Bridge(), "PhoneBoxBridge");
        view.setWebViewClient(new WebViewClient() {
            @Override public boolean shouldOverrideUrlLoading(WebView source, WebResourceRequest request) {
                return true;
            }

            @Override public WebResourceResponse shouldInterceptRequest(WebView source, WebResourceRequest request) {
                var url = request.getUrl();
                if (!"https".equals(url.getScheme()) || !APP_HOST.equals(url.getHost()) || url.getPort() != -1)
                    return missing();
                var file = url.getPath();
                if (file == null) return missing();
                var mime = switch (file) {
                    case "/index.html" -> "text/html";
                    case "/panel.js", "/icons.js" -> "text/javascript";
                    case "/panel.css" -> "text/css";
                    case "/nozomi.png" -> "image/png";
                    default -> null;
                };
                if (mime == null) return missing();
                try {
                    return new WebResourceResponse(mime, mime.equals("image/png") ? null : "UTF-8",
                        getAssets().open(file.substring(1)));
                } catch (IOException e) {
                    return missing();
                }
            }
        });
        setContentView(view);
        view.loadUrl("https://" + APP_HOST + "/index.html");
        immersive();
    }

    private WebResourceResponse missing() {
        return new WebResourceResponse("text/plain", "UTF-8", 404, "Not Found",
            java.util.Collections.singletonMap("Cache-Control", "no-store"), new ByteArrayInputStream(new byte[0]));
    }

    @Override public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) immersive();
    }

    private void immersive() {
        if (Build.VERSION.SDK_INT >= 30) {
            var controller = getWindow().getInsetsController();
            if (controller != null) {
                controller.hide(WindowInsets.Type.systemBars());
                controller.setSystemBarsBehavior(WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
            }
        } else {
            getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_FULLSCREEN
                | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY);
        }
    }

    @Override public void onBackPressed() {
        view.evaluateJavascript("(() => { const dialog = document.querySelector('dialog[open]'); " +
            "if (!dialog) return false; dialog.close(); return true; })()",
            result -> { if ("false".equals(result)) finish(); });
    }

    @Override protected void onDestroy() {
        destroyed = true;
        network.shutdownNow();
        view.removeJavascriptInterface("PhoneBoxBridge");
        view.destroy();
        super.onDestroy();
    }

    private final class Bridge {
        @JavascriptInterface public void request(String id, String mode, String host, String pin,
                                                  String token, String path, String payload) {
            try {
                network.execute(() -> transmit(id, mode, host, pin, token, path, payload));
            } catch (RejectedExecutionException ignored) {
                // La actividad ya se cerró.
            }
        }
    }

    private void transmit(String id, String mode, String host, String pin, String token, String path, String payload) {
        HttpURLConnection connection = null;
        try {
            if (!path.equals("/api/pair") && !path.equals("/api/action") && !path.equals("/api/state"))
                throw new IOException("Ruta no disponible");
            boolean wifi = mode.equals("wifi");
            if (!(wifi && isPrivateAddress(host) && pin.matches("[A-F0-9]{20}")) && !mode.equals("usb"))
                throw new IOException("Dirección no disponible");
            var origin = wifi ? "https://" + host + ":43172" : "http://127.0.0.1:43170";
            connection = (HttpURLConnection) new URL(origin + path).openConnection(Proxy.NO_PROXY);
            if (wifi) {
                var secure = (HttpsURLConnection) connection;
                var context = SSLContext.getInstance("TLS");
                context.init(null, new TrustManager[]{new PinnedCertificate(pin)}, null);
                secure.setSSLSocketFactory(context.getSocketFactory());
                // La identidad de la PC se valida con la huella transmitida por el editor.
                secure.setHostnameVerifier((name, session) -> host.equals(name));
            }
            connection.setInstanceFollowRedirects(false);
            connection.setUseCaches(false);
            connection.setConnectTimeout(2500);
            connection.setReadTimeout(5400);
            connection.setRequestProperty("Accept", "application/json");
            if (token.matches("[A-F0-9]{64}")) connection.setRequestProperty("Authorization", "Bearer " + token);
            if (!path.equals("/api/state")) {
                byte[] bytes = payload.getBytes(StandardCharsets.UTF_8);
                if (bytes.length > 4096) throw new IOException("Solicitud demasiado grande");
                connection.setRequestMethod("POST");
                connection.setDoOutput(true);
                connection.setFixedLengthStreamingMode(bytes.length);
                connection.setRequestProperty("Content-Type", "application/json; charset=utf-8");
                try (OutputStream output = connection.getOutputStream()) { output.write(bytes); }
            }
            int status = connection.getResponseCode();
            try (InputStream input = status < 400 ? connection.getInputStream() : connection.getErrorStream()) {
                deliver(id, status, input == null ? "" : read(input));
            }
        } catch (IOException | GeneralSecurityException | IllegalArgumentException exception) {
            deliver(id, 0, "");
        } finally {
            if (connection != null) connection.disconnect();
        }
    }

    private void deliver(String id, int status, String body) {
        runOnUiThread(() -> {
            if (!destroyed) view.evaluateJavascript("window.phoneBoxResponse(" + JSONObject.quote(id) + ","
                + status + "," + JSONObject.quote(body) + ")", null);
        });
    }

    private static String read(InputStream input) throws IOException {
        var output = new ByteArrayOutputStream();
        var buffer = new byte[4096];
        int length;
        while ((length = input.read(buffer)) != -1) {
            if (output.size() + length > 131072) throw new IOException("Respuesta demasiado grande");
            output.write(buffer, 0, length);
        }
        return new String(output.toByteArray(), StandardCharsets.UTF_8);
    }

    private static boolean isPrivateAddress(String host) {
        if (!host.matches("[0-9]{1,3}(\\.[0-9]{1,3}){3}")) return false;
        var pieces = host.split("\\.");
        var octets = new int[4];
        for (int i = 0; i < pieces.length; i++) {
            octets[i] = Integer.parseInt(pieces[i]);
            if (octets[i] > 255 || !Integer.toString(octets[i]).equals(pieces[i])) return false;
        }
        return octets[0] == 10 || octets[0] == 192 && octets[1] == 168
            || octets[0] == 172 && octets[1] >= 16 && octets[1] <= 31;
    }

    private static final class PinnedCertificate implements X509TrustManager {
        private final byte[] fingerprint;

        PinnedCertificate(String hex) {
            fingerprint = new byte[10];
            for (int i = 0; i < fingerprint.length; i++)
                fingerprint[i] = (byte) Integer.parseInt(hex.substring(i * 2, i * 2 + 2), 16);
        }

        @Override public void checkServerTrusted(X509Certificate[] chain, String authType) throws CertificateException {
            if (chain == null || chain.length == 0) throw new CertificateException("Sin certificado");
            chain[0].checkValidity();
            try {
                var hash = MessageDigest.getInstance("SHA-256").digest(chain[0].getEncoded());
                if (!MessageDigest.isEqual(fingerprint, java.util.Arrays.copyOf(hash, fingerprint.length)))
                    throw new CertificateException("Huella de PhoneBox distinta");
            } catch (GeneralSecurityException e) {
                throw new CertificateException(e);
            }
        }

        @Override public void checkClientTrusted(X509Certificate[] chain, String authType) throws CertificateException {
            throw new CertificateException("Solo se valida el servidor");
        }

        @Override public X509Certificate[] getAcceptedIssuers() { return new X509Certificate[0]; }
    }
}
