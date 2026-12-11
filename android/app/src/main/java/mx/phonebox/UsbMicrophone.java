package mx.phonebox;

import android.media.AudioFormat;
import android.media.AudioRecord;
import android.media.MediaRecorder;
import android.os.Process;
import android.os.SystemClock;

import java.io.BufferedInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.InetSocketAddress;
import java.net.Socket;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.charset.StandardCharsets;
import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.TimeUnit;

final class UsbMicrophone {
    interface Listener { void status(boolean running, String detail); }

    private static final int RATE = 16000;
    private static final int PCM = 640;
    private final Listener listener;
    private Session active;

    UsbMicrophone(Listener listener) { this.listener = listener; }

    // Métodos de sesión llamados en el hilo de la actividad.
    boolean isActive() { return active != null; }

    void start(String token) {
        if (active != null || !token.matches("[A-F0-9]{64}")) return;
        active = new Session(token);
        active.transport.start();
        listener.status(true, "Conectando…");
    }

    void stop() { finish(active, ""); }

    private void finish(Session session, String detail) {
        if (session == null || session != active) return;
        // Deja ocupada la sesión hasta que AudioRecord se haya liberado.
        session.detail = detail;
        session.close();
    }

    private final class Session {
        final String token;
        final ArrayBlockingQueue<byte[]> frames = new ArrayBlockingQueue<>(3);
        final Thread transport = new Thread(this::send, "USB microphone transport");
        final Socket socket = new Socket();
        volatile AudioRecord recorder;
        volatile boolean stopping;
        volatile String detail;
        Thread capture;

        Session(String token) { this.token = token; }

        void close() {
            stopping = true;
            try { socket.close(); } catch (IOException ignored) { }
            AudioRecord source = recorder;
            if (source != null) {
                try { source.stop(); } catch (IllegalStateException ignored) { }
            }
        }

        void send() {
            try {
                socket.connect(new InetSocketAddress("127.0.0.1", 43170), 900);
                socket.setSoTimeout(900);
                socket.setTcpNoDelay(true);
                var input = new BufferedInputStream(socket.getInputStream());
                var output = socket.getOutputStream();
                output.write(("GET /api/microphone HTTP/1.1\r\nHost: 127.0.0.1:43170\r\n"
                    + "Connection: Upgrade\r\nUpgrade: phonebox-pcm\r\nAuthorization: Bearer "
                    + token + "\r\n\r\n").getBytes(StandardCharsets.US_ASCII));
                if (!line(input).startsWith("HTTP/1.1 101 ")) throw new IOException();
                int headers = 0;
                while (!line(input).isEmpty()) if (++headers > 24) throw new IOException();
                if (stopping) return;
                capture = new Thread(this::capture, "USB microphone capture");
                capture.start();
                while (!stopping) {
                    byte[] frame = frames.poll(800, TimeUnit.MILLISECONDS);
                    if (frame == null) {
                        if (detail == null) failureMessage = "No se pudo obtener audio del micrófono.";
                        break;
                    }
                    long sentAt = SystemClock.elapsedRealtime();
                    output.write(frame, 0, PCM + 4);
                    if (input.read() != 1) throw new IOException();
                    if (!stopping && sentAt - lastReport >= 1000) {
                        long capturedAt = ByteBuffer.wrap(frame).order(ByteOrder.LITTLE_ENDIAN).getLong(PCM + 4);
                        long confirmedAt = SystemClock.elapsedRealtime();
                        listener.status(true, "Transmitiendo · " + (confirmedAt - capturedAt)
                            + " ms hasta confirmación (USB " + (confirmedAt - sentAt) + " ms)");
                        lastReport = sentAt;
                    }
                }
            } catch (IOException | InterruptedException ignored) {
                // Una desconexión finaliza la sesión. El usuario inicia otra manualmente.
            } finally {
                close();
                if (capture != null) {
                    try { capture.join(); } catch (InterruptedException ignored) { }
                }
                frames.clear();
                new android.os.Handler(android.os.Looper.getMainLooper()).post(() -> {
                    if (active != this) return;
                    active = null;
                    listener.status(false, detail == null ? failureMessage : detail);
                });
            }
        }

        private long lastReport = -1000;
        volatile String failureMessage = "Se perdió el enlace de audio. Vuelve a pulsar Iniciar.";

        void capture() {
            Process.setThreadPriority(Process.THREAD_PRIORITY_AUDIO);
            AudioRecord source = null;
            try {
                int minimum = AudioRecord.getMinBufferSize(RATE, AudioFormat.CHANNEL_IN_MONO,
                    AudioFormat.ENCODING_PCM_16BIT);
                if (minimum <= 0) throw new IllegalStateException();
                source = new AudioRecord(MediaRecorder.AudioSource.MIC, RATE, AudioFormat.CHANNEL_IN_MONO,
                    AudioFormat.ENCODING_PCM_16BIT, Math.max(minimum, PCM * 3));
                if (source.getState() != AudioRecord.STATE_INITIALIZED) throw new IllegalStateException();
                recorder = source;
                if (stopping) return;
                source.startRecording();
                if (source.getRecordingState() != AudioRecord.RECORDSTATE_RECORDING) {
                    failureMessage = "Android no pudo iniciar el micrófono. Cierra otras apps que lo estén usando.";
                    close();
                    return;
                }
                short[] samples = new short[PCM / 2];
                int sequence = 0;
                while (!stopping) {
                    byte[] frame = new byte[PCM + 4 + 8];
                    int offset = 0;
                    while (offset < samples.length && !stopping) {
                        int count = source.read(samples, offset, samples.length - offset, AudioRecord.READ_BLOCKING);
                        if (count <= 0) throw new IllegalStateException();
                        offset += count;
                    }
                    if (stopping) break;
                    ByteBuffer bytes = ByteBuffer.wrap(frame).order(ByteOrder.LITTLE_ENDIAN);
                    bytes.putInt(sequence++);
                    for (short sample : samples) bytes.putShort(sample);
                    bytes.putLong(SystemClock.elapsedRealtime());
                    if (!frames.offer(frame)) {
                        frames.poll();
                        frames.offer(frame);
                    }
                }
            } catch (IllegalStateException | IllegalArgumentException | SecurityException ignored) {
                if (!stopping) failureMessage = "No se pudo capturar audio. Comprueba el permiso y vuelve a pulsar Iniciar.";
                close();
            } finally {
                recorder = null;
                if (source != null) source.release();
            }
        }
    }

    private static String line(InputStream source) throws IOException {
        var result = new StringBuilder();
        for (int ch; (ch = source.read()) >= 0 && result.length() < 1024;) {
            if (ch == '\n') return result.toString();
            if (ch != '\r') result.append((char) ch);
        }
        throw new IOException("Respuesta de audio inválida");
    }
}
