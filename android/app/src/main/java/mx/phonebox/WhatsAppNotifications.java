package mx.phonebox;

import android.app.Notification;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Person;
import android.app.RemoteInput;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.drawable.Drawable;
import android.os.Build;
import android.os.Bundle;
import android.provider.Settings;
import android.service.notification.NotificationListenerService;
import android.service.notification.StatusBarNotification;
import android.util.Base64;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

import java.io.ByteArrayOutputStream;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.UUID;

public final class WhatsAppNotifications extends NotificationListenerService {
    static final String PACKAGE = "com.whatsapp";
    static final String REPLY_EXPIRED = "La respuesta ya no está disponible. Espera un nuevo mensaje.";
    private static final int MAX_CHATS = 24;
    private static final int MAX_MESSAGES = 24;
    private static final int MAX_SEEN = 120;
    private static final LinkedHashMap<String, Chat> chats = new LinkedHashMap<>(32, .75f, true);
    private static WhatsAppNotifications listener;
    private static Runnable changed;
    private static String call = "";

    // El listener y el puente ejecutan estas operaciones en el hilo principal.
    static void reconcile() {
        if (listener == null) return;
        try {
            var active = listener.getActiveNotifications();
            if (active == null) return;
            for (Chat chat : chats.values()) {
                chat.notification = null;
                chat.canReply = false;
            }
            call = "";
            java.util.Arrays.sort(active, Comparator.comparingLong(StatusBarNotification::getPostTime));
            for (var item : active) listener.merge(item);
        } catch (SecurityException | IllegalStateException ignored) {
            for (Chat chat : chats.values()) chat.canReply = false;
            call = "";
        }
    }

    static void attach(Runnable observer) {
        // La sesión pertenece al servicio, no a la actividad. Una notificación puede
        // llegar y retirarse mientras el editor Android está cerrado.
        changed = observer;
    }

    static void detach(Runnable observer) {
        if (changed != observer) return;
        changed = null;
    }

    static boolean hasAccess(Context context) {
        var component = new ComponentName(context, WhatsAppNotifications.class);
        if (Build.VERSION.SDK_INT >= 27) {
            return context.getSystemService(NotificationManager.class)
                .isNotificationListenerAccessGranted(component);
        }
        var enabled = Settings.Secure.getString(context.getContentResolver(), "enabled_notification_listeners");
        if (enabled != null)
            for (String item : enabled.split(":"))
                if (component.equals(ComponentName.unflattenFromString(item))) return true;
        return false;
    }

    static void checkAccess(Context context) {
        if (!hasAccess(context)) {
            chats.clear();
            call = "";
        } else if (listener == null) {
            requestRebind(new ComponentName(context, WhatsAppNotifications.class));
        }
    }

    @Override public void onListenerConnected() {
        listener = this;
        reconcile();
        signal();
    }

    @Override public void onListenerDisconnected() {
        if (listener != this) return;
        listener = null;
        call = "";
        for (Chat chat : chats.values()) chat.notification = null;
        if (!hasAccess(this)) chats.clear();
        signal();
    }

    @Override public void onNotificationPosted(StatusBarNotification notification) {
        if (listener != this || !PACKAGE.equals(notification.getPackageName())) return;
        if (!isWhatsAppMessage(notification) &&
            !Notification.CATEGORY_CALL.equals(notification.getNotification().category)) {
            // Un resumen o cambio de formato puede sustituir una acción anterior.
            reconcile();
        } else merge(notification);
        signal();
    }

    private void merge(StatusBarNotification notification) {
        if (!PACKAGE.equals(notification.getPackageName())) return;
        if (Notification.CATEGORY_CALL.equals(notification.getNotification().category)) {
            call = notification.getKey();
            return;
        }
        if (!isWhatsAppMessage(notification)) return;
        var source = notification.getNotification();
        String name = nameOf(source);
        if (name.isEmpty()) name = "WhatsApp";
        String identity = identityOf(notification, name);
        Chat chat = chats.get(identity);
        var fresh = incoming(notification);
        if (chat == null && fresh.isEmpty()) return;
        if (chat == null) {
            if (chats.size() >= MAX_CHATS) {
                var oldest = chats.keySet().iterator();
                oldest.next();
                oldest.remove();
            }
            chat = new Chat(identity, name);
            chats.put(identity, chat);
        }

        for (Chat stored : chats.values()) {
            if (stored != chat && notification.getKey().equals(stored.notification)) {
                stored.notification = null;
                stored.canReply = false;
            }
        }
        chat.name = name;
        boolean canReply = replyAction(source) != null;
        if (canReply || !chat.canReply || notification.getKey().equals(chat.notification)) {
            chat.notification = notification.getKey();
            chat.canReply = canReply;
        }
        if (chat.avatar == null) chat.avatar = picture(source);
        for (Message message : fresh) {
            if (!chat.seen.add(message)) continue;
            if (chat.seen.size() > MAX_SEEN) {
                var oldest = chat.seen.iterator();
                oldest.next();
                oldest.remove();
            }
            chat.add(message);
            chat.unread++;
        }
    }

    @Override public void onNotificationRemoved(StatusBarNotification notification) {
        if (listener != this || !PACKAGE.equals(notification.getPackageName())) return;
        if (notification.getKey().equals(call)) call = "";
        for (Chat chat : chats.values()) {
            if (notification.getKey().equals(chat.notification)) {
                chat.notification = null;
                chat.canReply = false;
            }
        }
        reconcile();
        signal();
    }

    static void read(String id) {
        var chat = find(id);
        if (chat == null || chat.unread == 0) return;
        chat.unread = 0;
        signal();
    }

    static String reply(String id, String text) {
        if (text == null || text.trim().isEmpty() || text.length() > 2000) return "Escribe un mensaje de hasta 2000 caracteres.";
        var chat = find(id);
        var service = listener;
        if (chat == null || service == null || !hasAccess(service) || chat.notification == null)
            return REPLY_EXPIRED;
        try {
            var current = service.getActiveNotifications(new String[] { chat.notification });
            if (current != null && current.length == 1 && isWhatsAppMessage(current[0])) {
                var notice = current[0].getNotification();
                var action = replyAction(notice);
                if (action != null && chat.identity.equals(identityOf(current[0], nameOf(notice)))) {
                    var input = new Intent();
                    var result = new Bundle();
                    result.putCharSequence(action.input.getResultKey(), text.trim());
                    RemoteInput.addResultsToIntent(new RemoteInput[] { action.input }, input, result);
                    if (Build.VERSION.SDK_INT >= 28) RemoteInput.setResultsSource(input, RemoteInput.SOURCE_FREE_FORM_INPUT);
                    action.target.send(service, 0, input);
                    chat.add(new Message(text.trim(), System.currentTimeMillis(), "", true));
                    chat.unread = 0;
                    signal();
                    return null;
                }
            }
        } catch (PendingIntent.CanceledException | SecurityException | IllegalStateException ignored) {
        }
        chat.notification = null;
        chat.canReply = false;
        signal();
        return REPLY_EXPIRED;
    }

    static String state(Context context, boolean includeChats, boolean privateView, String selected) {
        boolean access = hasAccess(context);
        if (!access) chats.clear();
        int unread = 0;
        var items = new JSONArray();
        var copy = new ArrayList<>(chats.values());
        copy.sort(Comparator.comparingLong(Chat::latest).reversed());
        for (Chat chat : copy) {
            unread += chat.unread;
            if (!includeChats) continue;
            var thread = new JSONArray();
            List<Message> threadMessages = chat.id.equals(selected) ? chat.messages : java.util.Collections.emptyList();
            for (Message message : threadMessages) {
                thread.put(json("text", privateView ? "" : message.text, "stamp", message.stamp,
                    "sender", privateView ? "" : message.sender, "own", message.own));
            }
            var preview = privateView || chat.messages.isEmpty() ? "" : plain(chat.messages.get(chat.messages.size() - 1).text, 180);
            items.put(json("id", chat.id, "name", chat.name, "stamp", chat.latest(), "unread", chat.unread, "preview", preview,
                "canReply", access && listener != null && chat.notification != null && chat.canReply,
                "replyHint", replyHint(chat),
                "avatar", privateView || chat.avatar == null ? "" : chat.avatar, "messages", thread));
        }
        return json("call", access && !call.isEmpty(), "access", access, "ready", listener != null, "installed",
            context.getPackageManager().getLaunchIntentForPackage(PACKAGE) != null, "unread", unread, "chats", items).toString();
    }

    private static String replyHint(Chat chat) {
        if (listener == null) return "Esperando el servicio de notificaciones de Android.";
        if (chat.notification == null) return "WhatsApp retiró esta notificación. Espera un mensaje nuevo para responder aquí.";
        if (!chat.canReply) return "WhatsApp no incluyó la acción Responder en esta notificación.";
        return "";
    }

    private static boolean isWhatsAppMessage(StatusBarNotification notice) {
        if (!PACKAGE.equals(notice.getPackageName())) return false;
        var notification = notice.getNotification();
        // El resumen agrupa avisos: no identifica un destinatario para responder.
        if ((notification.flags & Notification.FLAG_GROUP_SUMMARY) != 0 ||
            Notification.CATEGORY_CALL.equals(notification.category)) return false;
        return Notification.CATEGORY_MESSAGE.equals(notification.category) ||
            (notification.extras != null && notification.extras.containsKey(Notification.EXTRA_MESSAGES));
    }

    private static List<Message> incoming(StatusBarNotification notice) {
        var messages = new ArrayList<Message>();
        var source = notice.getNotification();
        var data = source.extras;
        if (data == null) return java.util.Collections.singletonList(new Message("", notice.getPostTime(), "", false));
        // Oreo todavía no expone el lector público de los Bundle de MessagingStyle.
        var entries = data.getParcelableArray(Notification.EXTRA_MESSAGES);
        if (entries != null) {
            for (var entry : entries) {
                if (!(entry instanceof Bundle)) continue;
                var message = (Bundle) entry;
                long stamp = message.getLong("time", 0);
                if (stamp <= 0) stamp = notice.getPostTime();
                CharSequence sender = message.getCharSequence("sender");
                if (Build.VERSION.SDK_INT >= 28 && message.getParcelable("sender_person") instanceof Person)
                    sender = ((Person) message.getParcelable("sender_person")).getName();
                // En avisos de Android 9 el remitente puede faltar. Conservar el
                // texto disponible sin inferir otra conversación por su nombre.
                var text = plain(message.getCharSequence("text"), 2000);
                if (!text.isEmpty()) messages.add(new Message(text, stamp, plain(sender, 120), false));
            }
        }
        if (messages.isEmpty()) {
            var text = plain(data.getCharSequence(Notification.EXTRA_BIG_TEXT), 2000);
            if (text.isEmpty()) text = plain(data.getCharSequence(Notification.EXTRA_TEXT), 2000);
            var lines = data.getCharSequenceArray(Notification.EXTRA_TEXT_LINES);
            if (text.isEmpty() && lines != null && lines.length > 0) text = plain(lines[lines.length - 1], 2000);
            long when = source.when > 0 && source.when <= notice.getPostTime() ? source.when : notice.getPostTime();
            messages.add(new Message(text, when, "", false));
        }
        return messages;
    }

    private static String nameOf(Notification notice) {
        if (notice.extras == null) return "";
        var title = plain(notice.extras.getCharSequence(Notification.EXTRA_CONVERSATION_TITLE), 120);
        return title.isEmpty() ? plain(notice.extras.getCharSequence(Notification.EXTRA_TITLE), 120) : title;
    }

    private static String identityOf(StatusBarNotification notice, String name) {
        var shortcut = notice.getNotification().getShortcutId();
        return shortcut != null && !shortcut.isEmpty()
            ? notice.getUser().hashCode() + ":" + shortcut
            : notice.getKey() + ":" + name.replaceFirst("\\s*\\(\\d+ [^()]+\\)$", "");
    }

    private static Reply replyAction(Notification notice) {
        Reply fallback = null;
        boolean ambiguous = false;
        if (notice.actions != null) {
            for (var action : notice.actions) {
                if (action.actionIntent == null || !PACKAGE.equals(action.actionIntent.getCreatorPackage())) continue;
                if (Build.VERSION.SDK_INT >= 31 && action.actionIntent.isActivity()) continue;
                var inputs = action.getRemoteInputs();
                if (inputs == null) continue;
                int semantic = Build.VERSION.SDK_INT >= 28 ? action.getSemanticAction() : Notification.Action.SEMANTIC_ACTION_NONE;
                for (var input : inputs) {
                    if (!input.getAllowFreeFormInput()) continue;
                    var reply = new Reply(action.actionIntent, input);
                    if (semantic == Notification.Action.SEMANTIC_ACTION_REPLY) return reply;
                    if (semantic != Notification.Action.SEMANTIC_ACTION_NONE) continue;
                    ambiguous |= fallback != null;
                    fallback = reply;
                }
            }
        }
        return ambiguous ? null : fallback;
    }

    private String picture(Notification source) {
        var icon = source.getLargeIcon();
        if (icon == null) return null;
        try {
            Drawable drawable = icon.loadDrawable(this);
            if (drawable == null) return null;
            var bitmap = Bitmap.createBitmap(48, 48, Bitmap.Config.ARGB_8888);
            try {
                drawable.setBounds(0, 0, 48, 48);
                drawable.draw(new Canvas(bitmap));
                var bytes = new ByteArrayOutputStream();
                bitmap.compress(Bitmap.CompressFormat.PNG, 100, bytes);
                return "data:image/png;base64," + Base64.encodeToString(bytes.toByteArray(), Base64.NO_WRAP);
            } finally { bitmap.recycle(); }
        } catch (RuntimeException ignored) { return null; }
    }

    private static Chat find(String id) {
        for (Chat chat : chats.values())
            if (chat.id.equals(id)) return chat;
        return null;
    }

    private static String plain(CharSequence raw, int max) {
        if (raw == null) return "";
        var value = raw.toString().trim();
        return value.substring(0, Math.min(max, value.length()));
    }

    private static void signal() {
        if (changed != null) changed.run();
    }

    private static JSONObject json(Object... pairs) {
        var data = new JSONObject();
        try {
            for (int i = 0; i < pairs.length; i += 2) data.put((String) pairs[i], pairs[i + 1]);
            return data;
        } catch (JSONException e) { throw new IllegalStateException("No se pudo preparar la vista de WhatsApp."); }
    }

    private static final class Reply {
        final PendingIntent target;
        final RemoteInput input;
        Reply(PendingIntent target, RemoteInput input) {
            this.target = target;
            this.input = input;
        }
    }

    private static final class Message {
        final String text, sender;
        final long stamp;
        final boolean own;
        Message(String text, long stamp, String sender, boolean own) {
            this.text = text;
            this.stamp = stamp;
            this.sender = sender;
            this.own = own;
        }

        @Override public boolean equals(Object other) {
            if (!(other instanceof Message)) return false;
            var item = (Message) other;
            return stamp == item.stamp && own == item.own && text.equals(item.text) && sender.equals(item.sender);
        }

        @Override public int hashCode() { return java.util.Objects.hash(text, stamp, sender, own); }
    }

    private static final class Chat {
        final String id = UUID.randomUUID().toString();
        final String identity;
        String name;
        final LinkedHashSet<Message> seen = new LinkedHashSet<>();
        final ArrayList<Message> messages = new ArrayList<>();
        String avatar, notification;
        boolean canReply;
        int unread;

        Chat(String identity, String name) {
            this.identity = identity;
            this.name = name;
        }

        void add(Message message) {
            messages.add(message);
            messages.sort(Comparator.comparingLong(item -> item.stamp));
            if (messages.size() > MAX_MESSAGES) messages.remove(0);
        }

        long latest() { return messages.isEmpty() ? 0 : messages.get(messages.size() - 1).stamp; }
    }
}