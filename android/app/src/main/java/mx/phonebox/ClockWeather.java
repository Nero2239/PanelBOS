package mx.phonebox;

import android.app.Activity;
import android.location.Location;
import android.location.LocationListener;
import android.location.LocationManager;
import android.os.Bundle;
import android.os.SystemClock;
import android.webkit.WebView;
import org.json.JSONObject;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.util.concurrent.Executors;
import static android.Manifest.permission.*;
import static android.content.pm.PackageManager.PERMISSION_GRANTED;

/** Una ubicación en primer plano por actualización. No persiste coordenadas. */
final class ClockWeather implements LocationListener {
    static final int PERMISSION = 75;
    private final Activity activity;
    private final WebView panel;
    private final LocationManager manager;
    private final java.util.concurrent.ExecutorService worker = Executors.newSingleThreadExecutor();
    private final Runnable timeout = () -> finish("location");
    private int generation;
    private boolean waiting, closed;
    private volatile HttpURLConnection pending;

    ClockWeather(Activity activity, WebView panel) {
        this.activity = activity;
        this.panel = panel;
        manager = activity.getSystemService(LocationManager.class);
    }

    void start(boolean ask) {
        if (closed) return;
        cancel();
        if (activity.checkSelfPermission(ACCESS_COARSE_LOCATION) != PERMISSION_GRANTED) {
            if (ask) activity.requestPermissions(new String[]{ACCESS_COARSE_LOCATION, ACCESS_FINE_LOCATION}, PERMISSION);
            else finish("permission");
            return;
        }
        try {
            boolean fine = activity.checkSelfPermission(ACCESS_FINE_LOCATION) == PERMISSION_GRANTED;
            boolean available = false;
            for (String provider : new String[]{"network", "gps"}) {
                if ((!fine && provider.equals("gps")) || !manager.isProviderEnabled(provider)) continue;
                Location last = manager.getLastKnownLocation(provider);
                if (last != null && SystemClock.elapsedRealtimeNanos() - last.getElapsedRealtimeNanos() < 900_000_000_000L) {
                    fetch(last);
                    return;
                }
                manager.requestLocationUpdates(provider, 1000, 0, this);
                available = waiting = true;
            }
            if (available) panel.postDelayed(timeout, 30000);
            else finish("location");
        } catch (SecurityException | IllegalArgumentException e) { finish("location"); }
    }

    void permissionResult() {
        if (!closed) panel.evaluateJavascript("window.clockPermissionResult()", null);
    }

    private void stopLocation() {
        panel.removeCallbacks(timeout);
        if (waiting) manager.removeUpdates(this);
        waiting = false;
    }

    void cancel() {
        generation++;
        stopLocation();
        HttpURLConnection request = pending;
        if (request != null) request.disconnect();
    }
    void close() { closed = true; cancel(); worker.shutdownNow(); }

    @Override public void onLocationChanged(Location location) { if (waiting) fetch(location); }
    @Override public void onStatusChanged(String provider, int status, Bundle extras) {}
    @Override public void onProviderEnabled(String provider) {}
    @Override public void onProviderDisabled(String provider) {}

    private void finish(String value) {
        stopLocation();
        if (!closed) panel.evaluateJavascript("window.clockWeatherResult(" + JSONObject.quote(value) + ")", null);
    }

    private void fetch(Location location) {
        stopLocation();
        int ticket = generation;
        double lat = Math.round(location.getLatitude() * 100) / 100.0;
        double lon = Math.round(location.getLongitude() * 100) / 100.0;
        worker.execute(() -> {
            String result = "network";
            try {
                URL url = new URL("https://api.open-meteo.com/v1/forecast?current=temperature_2m,weather_code&latitude="
                    + lat + "&longitude=" + lon);
                HttpURLConnection conn = (HttpURLConnection) url.openConnection();
                pending = conn;
                conn.setInstanceFollowRedirects(false);
                conn.setConnectTimeout(6000);
                conn.setReadTimeout(8000);
                int code = conn.getResponseCode();
                if (code != 200) result = "http " + code;
                try (InputStream stream = conn.getInputStream()) {
                    JSONObject current = new JSONObject(MainActivity.read(stream, 16384)).getJSONObject("current");
                    result = current.getDouble("temperature_2m") + "," + current.getInt("weather_code");
                }
            } catch (javax.net.ssl.SSLException ignored) {
                result = "ssl";
            } catch (org.json.JSONException ignored) {
                result = "format";
            } catch (Exception ignored) {
                // No registrar la URL ni la posición.
            } finally {
                if (pending != null) pending.disconnect();
                pending = null;
            }
            String value = result;
            activity.runOnUiThread(() -> { if (!closed && ticket == generation) finish(value); });
        });
    }
}
