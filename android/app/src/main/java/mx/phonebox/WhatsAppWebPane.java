package mx.phonebox;

import android.app.Activity;
import android.content.Intent;
import android.graphics.Color;
import android.net.Uri;
import android.widget.Button;
import org.mozilla.geckoview.*;
import org.mozilla.geckoview.GeckoSession.PromptDelegate;
import org.mozilla.geckoview.GeckoSession.PromptDelegate.FilePrompt;
import org.mozilla.geckoview.GeckoSession.PromptDelegate.PromptResponse;

// El sitio oficial vive en su propio motor. Sin puentes nativos. La política de teclado solo distingue campos editables.
final class WhatsAppWebPane {
    private final Activity host;
    final android.widget.FrameLayout layout;
    private static final String URL = "https://web.whatsapp.com/";
    static final int CAMERA_REQUEST = 204;
    private static final String CAMERA = android.Manifest.permission.CAMERA;
    private GeckoSession.PermissionDelegate.Callback cameraRequest;
    private android.app.AlertDialog cameraDialog;
    private boolean cameraUsed;
    private String selectedCamera;

    private boolean cameraAllowed() {
        return host.checkSelfPermission(CAMERA) == android.content.pm.PackageManager.PERMISSION_GRANTED;
    }

    void cameraResult() {
        var request = cameraRequest;
        cameraRequest = null;
        if (request == null) return;
        if (cameraAllowed()) request.grant();
        else request.reject();
    }

    private final GeckoSession.PermissionDelegate permissions = new GeckoSession.PermissionDelegate() {
        @Override public void onAndroidPermissionsRequest(GeckoSession current, String[] names, Callback result) {
            if (names.length != 1 || !CAMERA.equals(names[0]) || cameraRequest != null || !host.hasWindowFocus()) {
                result.reject();
            } else if (cameraAllowed()) {
                result.grant();
            } else {
                cameraRequest = result;
                host.requestPermissions(new String[]{CAMERA}, CAMERA_REQUEST);
            }
        }

        @Override public void onMediaPermissionRequest(GeckoSession current, String uri, MediaSource[] video,
                MediaSource[] audio, MediaCallback result) {
            if (!"https://web.whatsapp.com".equals(Uri.parse(uri).buildUpon().path("").clearQuery().fragment(null).build().toString())
                    || !cameraAllowed() || !host.hasWindowFocus() || cameraDialog != null
                    || video == null || (audio != null && audio.length > 0)) {
                result.reject();
                return;
            }
            MediaSource rear = null;
            for (var camera : video) {
                if (camera.source != MediaSource.SOURCE_CAMERA || camera.name == null) continue;
                String key = camera.name.toLowerCase(java.util.Locale.ROOT);
                if (key.contains("back") || key.contains("rear") || key.contains("environment") || key.contains("trasera")) {
                    rear = camera;
                    break;
                }
            }
            if (rear == null) {
                result.reject();
                android.widget.Toast.makeText(host, "Cámara trasera no disponible",
                    android.widget.Toast.LENGTH_LONG).show();
                return;
            }
            if (cameraUsed && rear.id != null && rear.id.equals(selectedCamera)) {
                result.grant(rear, null);
                return;
            }
            final MediaSource camera = rear;
            cameraDialog = new android.app.AlertDialog.Builder(host, android.R.style.Theme_Material_Dialog_Alert)
                .setTitle("Cámara de WhatsApp Web")
                .setMessage("web.whatsapp.com podrá usar la cámara trasera mientras esta vista siga abierta.")
                .setPositiveButton("Permitir cámara", (d, which) -> allowCamera(result, camera))
                .setNegativeButton("Cancelar", (d, which) -> result.reject())
                .setOnCancelListener(d -> result.reject())
                .setOnDismissListener(d -> cameraDialog = null)
                .show();
        }
    };

    private void allowCamera(GeckoSession.PermissionDelegate.MediaCallback result,
                             GeckoSession.PermissionDelegate.MediaSource camera) {
        selectedCamera = camera.id;
        cameraUsed = true;
        result.grant(camera, null);
    }

    private static final int PICK = 203;
    private static GeckoRuntime runtime;
    // Solo en el proceso web. No retener la Activity ni sus controles al volver.
    private static final android.os.Handler timer = new android.os.Handler(android.os.Looper.getMainLooper());
    private static GeckoResult<WebExtension> inputPolicy;
    private static GeckoSession warm;
    private static final Runnable expire = () -> {
        if (warm != null && warm.isOpen()) warm.close();
        warm = null;
    };
    private static final GeckoSession.NavigationDelegate navigation = new GeckoSession.NavigationDelegate() {
            @Override public GeckoResult<AllowOrDeny> onLoadRequest(GeckoSession current, LoadRequest request) {
                Uri uri = Uri.parse(request.uri);
                boolean allowed = "https".equals(uri.getScheme()) && "web.whatsapp.com".equals(uri.getHost())
                    && uri.getUserInfo() == null && (uri.getPort() == -1 || uri.getPort() == 443);
                return GeckoResult.fromValue(allowed ? AllowOrDeny.ALLOW : AllowOrDeny.DENY);
            }
    };
    private GeckoSession session;
    private GeckoView surface;
    private FilePrompt prompt;
    private GeckoResult<PromptResponse> pending;

    WhatsAppWebPane(Activity host, int top, int left) {
        this.host = host;
        if (runtime == null) {
            // Dimensionar el escritorio web en función del ancho físico y la densidad.
            var display = host.getResources().getDisplayMetrics();
            float widthDp = (display.widthPixels - left) / display.density;
            float target = Math.max(1000f, Math.min(1440f, widthDp * 1.65f));
            float density = Math.max(1f, (display.widthPixels - left) / target);
            var settings = new GeckoRuntimeSettings.Builder().remoteDebuggingEnabled(false)
                .preferredColorScheme(GeckoRuntimeSettings.COLOR_SCHEME_DARK)
                .displayDensityOverride(density).inputAutoZoomEnabled(false).debugLogging(false).build();
            runtime = GeckoRuntime.create(host.getApplicationContext(), settings);
            inputPolicy = runtime.getWebExtensionController().ensureBuiltIn(
                "resource://android/assets/keyboard/", "keyboard@streamdeck.local");
        }
        layout = new android.widget.FrameLayout(host);

        surface = new GeckoView(host) {
            @Override public android.view.inputmethod.InputConnection onCreateInputConnection(
                    android.view.inputmethod.EditorInfo info) {
                var connection = super.onCreateInputConnection(info);
                info.imeOptions |= android.view.inputmethod.EditorInfo.IME_FLAG_NO_EXTRACT_UI
                    | android.view.inputmethod.EditorInfo.IME_FLAG_NO_FULLSCREEN;
                return connection;
            }
        };
        layout.addView(surface, -1, -1);
        var status = new Button(host);
        status.setText("Cargando WhatsApp Web…");
        status.setEnabled(false);
        layout.addView(status, new android.widget.FrameLayout.LayoutParams(-2,-2,android.view.Gravity.CENTER));
        layout.setPadding(left,top,0,0);
        layout.setBackgroundColor(Color.TRANSPARENT);
        layout.setOnApplyWindowInsetsListener((v, insets) -> {
            int bottom = insets.getSystemWindowInsetBottom();
            boolean typing = bottom > top * 2;
            layout.setPadding(typing ? 0 : left,typing ? 0 : top,0,0);
            return insets;
        });
        host.addContentView(layout, new android.widget.FrameLayout.LayoutParams(-1,-1));
        timer.removeCallbacks(expire);
        boolean reuse = warm != null && warm.isOpen();
        session = reuse ? warm : new GeckoSession(new GeckoSessionSettings.Builder()
            .userAgentMode(GeckoSessionSettings.USER_AGENT_MODE_DESKTOP)
            .viewportMode(GeckoSessionSettings.VIEWPORT_MODE_DESKTOP).build());
        status.setOnClickListener(v -> session.loadUri(URL));
        session.setNavigationDelegate(navigation);
        session.setPermissionDelegate(permissions);
        session.setProgressDelegate(new GeckoSession.ProgressDelegate() {
            @Override public void onPageStop(GeckoSession current, boolean success) {
                status.setVisibility(success ? android.view.View.GONE : android.view.View.VISIBLE);
                status.setEnabled(!success);
                status.setText("Reintentar WhatsApp Web");
            }
        });
        session.setPromptDelegate(new PromptDelegate() {
            @Override public GeckoResult<PromptResponse> onFilePrompt(GeckoSession current, FilePrompt request) {
                if (pending != null) return GeckoResult.fromValue(request.dismiss());
                host.getSystemService(android.view.inputmethod.InputMethodManager.class)
                    .hideSoftInputFromWindow(surface.getWindowToken(), 0);
                Intent intent = new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE)
                    .setType("*/*").putExtra(Intent.EXTRA_MIME_TYPES, new String[]{"image/*", "video/*"});
                prompt = request;
                pending = new GeckoResult<>();
                try { host.startActivityForResult(intent, PICK); }
                catch (android.content.ActivityNotFoundException ex) {
                    pending = null;
                    prompt = null;
                    return GeckoResult.fromValue(request.dismiss());
                }
                return pending;
            }
        });
        warm = null;
        if (!reuse) session.open(runtime);
        surface.setSession(session);
        if (reuse) {
            status.setVisibility(android.view.View.GONE);
            session.setActive(true);
        } else {
            inputPolicy.accept(extension -> loadIfOpen(), error -> loadIfOpen());
        }
    }

    private void loadIfOpen() {
        if (layout.isAttachedToWindow() && !host.isFinishing() && !host.isDestroyed() && session.isOpen()) session.loadUri(URL);
    }

    void onActivityResult(int request, int result, Intent data) {

        if (request != PICK || pending == null) return;
        Uri uri = result == Activity.RESULT_OK && data != null ? data.getData() : null;
        try {
            String type = uri != null && "content".equals(uri.getScheme()) ? host.getContentResolver().getType(uri) : null;
            if (type == null || !(type.startsWith("image/") || type.startsWith("video/")))
                pending.complete(prompt.dismiss());
            else pending.complete(prompt.type == FilePrompt.Type.MULTIPLE
                ? prompt.confirm(host, new Uri[]{uri}) : prompt.confirm(host, uri));
        } catch (SecurityException | IllegalArgumentException error) {
            pending.complete(prompt.dismiss());
        } finally { pending = null; prompt = null; }
    }

    void close() {
        if (cameraRequest != null) cameraRequest.reject();
        cameraRequest = null;
        if (cameraDialog != null) cameraDialog.cancel();
        if (pending != null) pending.complete(prompt.dismiss());
        if (surface != null) surface.releaseSession();
        if (session != null && session.isOpen()) {
            session.setActive(false);
            session.setPermissionDelegate(null);
            session.setPromptDelegate(null);
            session.setProgressDelegate(null);
            // La restricción de origen también se mantiene durante la pausa.
            timer.removeCallbacks(expire);
            expire.run();
            if (cameraUsed) session.close();
            else {
                warm = session;
                timer.postDelayed(expire, 120_000);
            }
        }
        ((android.view.ViewGroup)layout.getParent()).removeView(layout);
    }
}
