package mx.phonebox;

import androidx.activity.ComponentActivity;
import mx.phonebox.ui.AeroPanel;
import android.os.Build;
import android.os.Bundle;
import android.os.SystemClock;
import android.util.Log;
import android.view.View;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputConnection;
import android.view.inputmethod.InputMethodManager;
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
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.RejectedExecutionException;


public final class MainActivity extends ComponentActivity {
    private static final String APP_HOST = "phonebox.local";
    private ClockWeather weather;
    private final ExecutorService commands = Executors.newSingleThreadExecutor();
    private final ExecutorService status = Executors.newSingleThreadExecutor();
    private final ExecutorService spotify = Executors.newFixedThreadPool(2);
    private final ExecutorService spotifyArt = Executors.newSingleThreadExecutor();
    private static final int RECORD_PERMISSION = 74;
    private WebView view;
    private AeroPanel aeroPanel;
    private UsbMicrophone microphone;
    private String pendingMicrophoneToken;
    private boolean resumed;

    private volatile boolean destroyed;
    private boolean trace;

    @Override public void onCreate(Bundle saved) {
        super.onCreate(saved);
        trace = (getApplicationInfo().flags & android.content.pm.ApplicationInfo.FLAG_DEBUGGABLE) != 0
            && getIntent().getBooleanExtra("trace", false);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        getWindow().setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        view = new WebView(this) {
            @Override public InputConnection onCreateInputConnection(EditorInfo outAttrs) {
                var input = super.onCreateInputConnection(outAttrs);
                if (input != null)
                    outAttrs.imeOptions |= EditorInfo.IME_FLAG_NO_EXTRACT_UI | EditorInfo.IME_FLAG_NO_FULLSCREEN | EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING;
                return input;
            }
        };
        view.setBackgroundColor(0xff071a30);
        var settings = view.getSettings();
        settings.setJavaScriptEnabled(true);
        settings.setDomStorageEnabled(true);
        settings.setAllowFileAccess(false);
        settings.setAllowContentAccess(false);
        microphone = new UsbMicrophone(this::microphoneStatus);
        weather = new ClockWeather(this, view);
        view.addJavascriptInterface(new Bridge(), "PhoneBoxBridge");
        view.addJavascriptInterface(new WhatsAppBridge(this), "PhoneBoxWhatsApp");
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
                    case "/spotify-library.js", "/aero.js", "/clock.js", "/panel.js", "/icons.js", "/whatsapp.js" -> "text/javascript";
                    case "/aero.css", "/clock.css", "/panel.css", "/whatsapp.css" -> "text/css";
                    case "/Nozomi_Saludo.webp" -> "image/webp";
                    case "/nozomi-clock.png", "/nozomi.png", "/whatsapp.png" -> "image/png";
                    default -> null;
                };
                if (mime == null) return missing();
                try {
                    return new WebResourceResponse(mime, mime.startsWith("image/") ? null : "UTF-8",
                        getAssets().open(file.substring(1)));
                } catch (IOException e) {
                    return missing();
                }
            }
        });
        aeroPanel = new AeroPanel(this, view);
        aeroPanel.install();
        view.loadUrl("https://" + APP_HOST + "/index.html");
        immersive();
    }

    private WebResourceResponse missing() {
        return new WebResourceResponse("text/plain", "UTF-8", 404, "Not Found",
            java.util.Collections.singletonMap("Cache-Control", "no-store"), new ByteArrayInputStream(new byte[0]));
    }

    @Override protected void onResume() {
        super.onResume();
        resumed = true;
        view.evaluateJavascript("window.clockResume && window.clockResume()", null);
        aeroPanel.setForegroundActive(true);
        scheduleWhatsApp();
    }

    @Override protected void onPause() {
        resumed = false;
        weather.cancel();
        view.removeCallbacks(prepareWhatsApp);
        aeroPanel.setForegroundActive(false);
        microphone.stop();
        super.onPause();
    }

    @Override public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) immersive();
    }

    private WhatsAppWebPane pane;
    private boolean preloadSite, prepared;
    private int webLeft = -1;
    private final Runnable prepareWhatsApp = () -> {
        if (!resumed || destroyed || pane != null || prepared || webLeft < 0) return;
        prepared = true;
        WhatsAppWebPane.prepare(this, webLeft, preloadSite);
    };

    void configureWeb(int left, boolean site) {
        if (destroyed) return;
        if (site != preloadSite || left < 0) {
            WhatsAppWebPane.releaseIdle();
            prepared = false;
        }
        preloadSite = site;
        webLeft = left;
        scheduleWhatsApp();
    }

    private void scheduleWhatsApp() {
        view.removeCallbacks(prepareWhatsApp);
        if (trace && getIntent().getBooleanExtra("coldWeb", false)) return;
        if (resumed && !prepared && webLeft >= 0 && pane == null)
            view.postDelayed(prepareWhatsApp, 2500);
    }

    @Override public void onTrimMemory(int level) {
        super.onTrimMemory(level);
        if (level >= TRIM_MEMORY_RUNNING_LOW) {
            view.removeCallbacks(prepareWhatsApp);
            WhatsAppWebPane.releaseIdle();
        }
    }

    @Override public void onLowMemory() {
        super.onLowMemory();
        WhatsAppWebPane.releaseIdle();
    }

    void showWeb(int headerPx, int leftPx) {
        if (destroyed || (!resumed && headerPx > 0)) return;
        if (headerPx > 0 && pane == null) {
            getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
            microphone.stop();
            prepared = true;
            view.removeCallbacks(prepareWhatsApp);
            pane = new WhatsAppWebPane(this, Math.min(headerPx, view.getHeight()/3), Math.max(0, Math.min(leftPx, view.getWidth()/3)), trace);
        } else if (headerPx == 0 && pane != null) {
            pane.close();
            pane = null;
            view.requestFocus();
            getWindow().clearFlags(WindowManager.LayoutParams.FLAG_SECURE);
        }
        immersive();
    }

    @Override protected void onActivityResult(int request, int result, android.content.Intent data) {
        super.onActivityResult(request, result, data);
        if (pane != null) pane.onActivityResult(request, result, data);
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
        view.evaluateJavascript("(() => { const dialogs = document.querySelectorAll('dialog[open]'); " +
            "if (dialogs.length) { dialogs[dialogs.length - 1].close(); return true; } " +
            "return window.phoneBoxWhatsAppBack ? window.phoneBoxWhatsAppBack() : false; })()",
            result -> { if ("false".equals(result)) finish(); });
    }

    @Override protected void onDestroy() {
        if (pane != null) pane.close();
        destroyed = true;
        microphone.stop();
        weather.close();
        commands.shutdownNow();
        status.shutdownNow();
        spotify.shutdownNow();
        spotifyArt.shutdownNow();
        view.removeJavascriptInterface("PhoneBoxWhatsApp");
        view.removeJavascriptInterface("PhoneBoxBridge");
        view.removeJavascriptInterface("AeroDisplay");
        view.destroy();
        super.onDestroy();
    }

    private void microphoneStatus(boolean running, String detail) {
        runOnUiThread(() -> {
            if (!destroyed) view.evaluateJavascript("window.phoneBoxMicrophoneStatus(" + running
                + "," + JSONObject.quote(detail) + ")", null);
        });
    }

    private void startMicrophone(String token) {
        if (!resumed || !token.matches("[A-F0-9]{64}") || microphone.isActive()) return;
        if (checkSelfPermission(android.Manifest.permission.RECORD_AUDIO)
            == android.content.pm.PackageManager.PERMISSION_GRANTED) {
            microphone.start(token);
        } else {
            pendingMicrophoneToken = token;
            requestPermissions(new String[]{android.Manifest.permission.RECORD_AUDIO}, RECORD_PERMISSION);
        }
    }

    @Override public void onRequestPermissionsResult(int request, String[] permissions, int[] result) {
        super.onRequestPermissionsResult(request, permissions, result);
        if (request == ClockWeather.PERMISSION) { weather.permissionResult(); return; }
        if (request == WhatsAppWebPane.CAMERA_REQUEST) {
            if (pane != null) pane.cameraResult();
            return;
        }
        if (request != RECORD_PERMISSION) return;
        String token = pendingMicrophoneToken;
        pendingMicrophoneToken = null;
        if (token != null && result.length > 0 && result[0] == android.content.pm.PackageManager.PERMISSION_GRANTED) {
            // Android puede entregar el resultado antes de reanudar la actividad.
            view.post(() -> {
                if (resumed) startMicrophone(token);
                else microphoneStatus(false, "Permiso concedido. Pulsa Iniciar.");
            });
        } else microphoneStatus(false, "Activa el permiso de micrófono para transmitir.");
    }

    private final class Bridge {
        @JavascriptInterface public void clockWeather(boolean ask) {
            runOnUiThread(() -> { if (resumed && !destroyed && pane == null) weather.start(ask); });
        }
        @JavascriptInterface public void stopWeather() {
            runOnUiThread(() -> { if (!destroyed) weather.cancel(); });
        }

        @JavascriptInterface public boolean hasUsbMicrophone() { return true; }

        @JavascriptInterface public void hideKeyboard() {
            runOnUiThread(() -> {
                if (destroyed || !resumed) return;
                var input = getSystemService(InputMethodManager.class);
                if (input != null) input.hideSoftInputFromWindow(view.getWindowToken(), 0);
            });
        }

        @JavascriptInterface public void startUsbMicrophone(String token) {
            runOnUiThread(() -> startMicrophone(token));
        }

        @JavascriptInterface public void stopUsbMicrophone() {
            runOnUiThread(microphone::stop);
        }

        @JavascriptInterface public boolean isTracing() { return trace; }

        @JavascriptInterface public void timing(String message) {
            if (trace && message.length() < 360) Log.i("PhoneBoxTiming", message);
        }

        @JavascriptInterface public void request(String id, String token, String path, String payload) {
            long queued = SystemClock.elapsedRealtime();
            try {
                boolean reading = path.equals("/api/state") || path.startsWith("/api/spotify/cover/");
                var executor = path.startsWith("/api/spotify/library/art/") ? spotifyArt
                    : path.startsWith("/api/spotify/library/") ? spotify : reading ? status : commands;
                executor.execute(() -> {
                    long start = SystemClock.elapsedRealtime();
                    transmit(id, token, path, payload);
                    if (trace && path.equals("/api/action"))
                        Log.i("PhoneBoxTiming", "bridge=" + id + " queueMs=" + (start - queued)
                            + " roundtripMs=" + (SystemClock.elapsedRealtime() - start));
                });
            } catch (RejectedExecutionException ignored) {
                // La actividad ya se cerró.
            }
        }
    }

    private void transmit(String id, String token, String path, String payload) {
        HttpURLConnection connection = null;
        try {
            boolean reading = path.equals("/api/state") || path.matches("/api/spotify/cover/[a-f0-9]{32}")
                || path.equals("/api/spotify/library/status") || path.equals("/api/spotify/library/recent")
                || path.matches("/api/spotify/library/art/[a-f0-9]{64}");
            boolean spotifyRequest = path.equals("/api/spotify/library/search") || path.equals("/api/spotify/library/playlists")
                || path.equals("/api/spotify/library/play") || path.equals("/api/spotify/library/playlist-tracks")
                || path.equals("/api/spotify/library/open");
            if (!path.equals("/api/pair") && !path.equals("/api/action") && !reading && !spotifyRequest)
                throw new IOException("Ruta no disponible");
            connection = (HttpURLConnection) new URL("http://127.0.0.1:43170" + path).openConnection(Proxy.NO_PROXY);
            connection.setInstanceFollowRedirects(false);
            connection.setUseCaches(false);
            connection.setConnectTimeout(1200);
            boolean artRequest = path.startsWith("/api/spotify/library/art/");
            connection.setReadTimeout(spotifyRequest || path.equals("/api/spotify/library/recent") ? 22000
                : artRequest ? 9000 : reading ? 1800 : 5400);
            connection.setRequestProperty("Accept", "application/json");
            if (token.matches("[A-F0-9]{64}")) connection.setRequestProperty("Authorization", "Bearer " + token);
            if (!reading) {
                byte[] bytes = payload.getBytes(StandardCharsets.UTF_8);
                int limit = path.equals("/api/spotify/library/play") ? 262144 : 4096;
                if (bytes.length > limit) throw new IOException("Solicitud demasiado grande");
                connection.setRequestMethod("POST");
                connection.setDoOutput(true);
                connection.setFixedLengthStreamingMode(bytes.length);
                connection.setRequestProperty("Content-Type", "application/json; charset=utf-8");
                try (OutputStream output = connection.getOutputStream()) { output.write(bytes); }
            }
            int status = connection.getResponseCode();
            try (InputStream input = status < 400 ? connection.getInputStream() : connection.getErrorStream()) {
                deliver(id, status, input == null ? "" : read(input, artRequest ? 196608 : 131072));
            }
        } catch (IOException | IllegalArgumentException exception) {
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

    static String read(InputStream input, int limit) throws IOException {
        var output = new ByteArrayOutputStream();
        var buffer = new byte[4096];
        int length;
        while ((length = input.read(buffer)) != -1) {
            if (output.size() + length > limit) throw new IOException("Respuesta demasiado grande");
            output.write(buffer, 0, length);
        }
        return new String(output.toByteArray(), StandardCharsets.UTF_8);
    }

}
