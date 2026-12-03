package net.xanadu.menureader;

import android.accessibilityservice.AccessibilityService;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.graphics.Rect;
import android.os.Handler;
import android.speech.tts.TextToSpeech;
import android.speech.tts.UtteranceProgressListener;
import java.util.Locale;
import android.os.SystemClock;
import android.util.Log;
import android.view.accessibility.AccessibilityEvent;
import android.view.accessibility.AccessibilityNodeInfo;
import java.util.ArrayList;

/** Observe only the game under test, and invoke controls through Android's screen-reader API. */
public final class Reader extends AccessibilityService {
    /** Reads one real game node aloud using the installed Android speech engine. */
    public static final class Observer extends AccessibilityService {
        private final Handler handler = new Handler();
        private TextToSpeech voice;
        private long timeout;
        private final String session = java.util.UUID.randomUUID().toString();

        @Override protected void onServiceConnected() {
            timeout = SystemClock.uptimeMillis() + 25000;
            handler.post(this::readLobby);
        }

        private void readLobby() {
            AccessibilityNodeInfo root = getRootInActiveWindow();
            if (root != null && "com.duanyao.xanaduyonder".contentEquals(root.getPackageName())) {
                ArrayList<AccessibilityNodeInfo> nodes = new ArrayList<>();
                collect(root, nodes);
                AccessibilityNodeInfo target = named(nodes, "大厅设置");
                if (target != null) {
                    String label = target.getContentDescription() == null
                        ? String.valueOf(target.getText()) : target.getContentDescription().toString();
                    Log.i("MenuVoiceQA", session + " node=" + label);
                    voice = new TextToSpeech(this, status -> handler.post(() -> say(label, status)));
                    return;
                }
            }
            if (SystemClock.uptimeMillis() < timeout) handler.postDelayed(this::readLobby, 200);
            else Log.e("MenuVoiceQA", session + " failed to find lobby settings");
        }

        private void say(String label, int status) {
            if (voice == null) return;
            if (status != TextToSpeech.SUCCESS || voice.setLanguage(Locale.SIMPLIFIED_CHINESE) < 0) {
                Log.e("MenuVoiceQA", session + " Chinese speech unavailable: " + status);
                return;
            }
            Log.i("MenuVoiceQA", session + " engine=" + voice.getDefaultEngine());
            voice.setOnUtteranceProgressListener(new UtteranceProgressListener() {
                public void onStart(String id) { Log.i("MenuVoiceQA", id + " start=" + SystemClock.elapsedRealtimeNanos()); }
                public void onDone(String id) { Log.i("MenuVoiceQA", id + " done=" + SystemClock.elapsedRealtimeNanos()); }
                public void onError(String id) { Log.e("MenuVoiceQA", id + " speech failed"); }
            });
            if (voice.speak(label, TextToSpeech.QUEUE_FLUSH, null, session) != TextToSpeech.SUCCESS)
                Log.e("MenuVoiceQA", session + " engine rejected utterance");
        }

        @Override public void onAccessibilityEvent(AccessibilityEvent event) {}
        @Override public void onInterrupt() { if (voice != null) voice.stop(); }
        @Override public void onDestroy() {
            handler.removeCallbacksAndMessages(null);
            if (voice != null) voice.shutdown();
            super.onDestroy();
        }
    }

    private final Handler handler = new Handler();
    private int step;
    private long started;
    private String original;
    private boolean originalChecked, announced, captured, recovering, recoveryChecked;
    private long nextRecoveryAction;
    private String session, captureId;
    private static final String ACK = "net.xanadu.menureader.CAPTURED", RESTORE = "net.xanadu.menureader.RESTORE";
    private final BroadcastReceiver commands = new BroadcastReceiver() {
        public void onReceive(Context context, Intent intent) {
            if (!session.equals(intent.getStringExtra("session"))) return;
            if (ACK.equals(intent.getAction())) {
                captureId = intent.getStringExtra("capture");
                captured = captureId != null && !captureId.isEmpty();
            }
            if (RESTORE.equals(intent.getAction())) {
                recovering = true;
                nextRecoveryAction = SystemClock.uptimeMillis() + 600;
                handler.removeCallbacks(poll);
                handler.postDelayed(poll, 600);
            }
        }
    };
    private String lastTree = "";
    private final Runnable poll = new Runnable() {
        public void run() {
            if (!recovering && SystemClock.uptimeMillis() - started > 75000) {
                Log.e("MenuReaderQA", "FAIL step=" + step + " tree=" + lastTree);
                return;
            }
            AccessibilityNodeInfo root = getRootInActiveWindow();
            if (root != null && String.valueOf(root.getPackageName()).startsWith("com.duanyao.xanaduyonder")) inspect(root);
            if (recovering || step < 5) handler.postDelayed(this, 400);
        }
    };

    protected void onServiceConnected() {
        started = SystemClock.uptimeMillis();
        session = java.util.UUID.randomUUID().toString();
        IntentFilter filter = new IntentFilter(ACK);
        filter.addAction(RESTORE);
        if (android.os.Build.VERSION.SDK_INT >= 33) registerReceiver(commands, filter, Context.RECEIVER_EXPORTED);
        else registerReceiver(commands, filter);
        handler.post(poll);
    }
    public void onAccessibilityEvent(AccessibilityEvent ignored) {}
    public void onInterrupt() {}
    public void onDestroy() {
        handler.removeCallbacks(poll);
        if (session != null) unregisterReceiver(commands);
        super.onDestroy();
    }

    static void collect(AccessibilityNodeInfo node, ArrayList<AccessibilityNodeInfo> result) {
        if (node == null) return;
        if (node.isVisibleToUser()) result.add(node);
        for (int i=0; i<node.getChildCount(); i++) collect(node.getChild(i), result);
    }

    private static String name(AccessibilityNodeInfo n) {
        return (n.getText() == null ? "" : n.getText().toString()) + " " +
               (n.getContentDescription() == null ? "" : n.getContentDescription().toString());
    }

    static AccessibilityNodeInfo named(ArrayList<AccessibilityNodeInfo> nodes, String label) {
        for (AccessibilityNodeInfo n : nodes) {
            String text = name(n).trim();
            if (text.equals(label) || (n.isClickable() && text.startsWith(label))) return n;
        }
        return null;
    }

    static boolean click(AccessibilityNodeInfo n) {
        return n != null && n.isEnabled() && n.performAction(AccessibilityNodeInfo.ACTION_CLICK);
    }

    private void inspect(AccessibilityNodeInfo root) {
        ArrayList<AccessibilityNodeInfo> nodes = new ArrayList<>();
        collect(root, nodes);
        StringBuilder summary = new StringBuilder();
        for (AccessibilityNodeInfo n : nodes) {
            String name = name(n).trim();
            if (name.isEmpty()) continue;
            Rect frame = new Rect();
            n.getBoundsInScreen(frame);
            summary.append(name).append('[').append(frame.toShortString()).append("] ");
        }
        lastTree = summary.toString();
        AccessibilityNodeInfo lobby = named(nodes, "大厅设置"), sound = named(nodes, "声音");
        AccessibilityNodeInfo done = named(nodes, "完成");
        String value = sound == null ? "" : name(sound).trim() + " checked=" + sound.isChecked() +
            " selected=" + sound.isSelected() + (android.os.Build.VERSION.SDK_INT >= 30 ? " state=" + sound.getStateDescription() : "");
        if (recovering) {
            if (SystemClock.uptimeMillis() < nextRecoveryAction) return;
            if (sound != null) {
                if (sound.isChecked() == originalChecked) {
                    recoveryChecked = true;
                    if (click(done)) nextRecoveryAction = SystemClock.uptimeMillis() + 800;
                } else if (click(sound)) nextRecoveryAction = SystemClock.uptimeMillis() + 800;
            } else if (lobby != null && recoveryChecked) {
                Log.i("MenuReaderQA", "RESTORED " + session + " checked=" + originalChecked);
                recovering = false;
                step = 5;
            } else if (click(lobby)) nextRecoveryAction = SystemClock.uptimeMillis() + 800;
            return;
        }
        boolean ok = false;
        switch (step) {
            case 0: ok = click(lobby); break;
            case 1:
                if (lobby == null && sound != null && done != null && named(nodes, "设置") != null &&
                    named(nodes, "声音与触感说明") != null) {
                    if (!announced) {
                        original = value;
                        originalChecked = sound.isChecked();
                        Log.i("MenuReaderQA", "SCREEN_READY " + session + " checked=" + originalChecked + " checkable=" + sound.isCheckable());
                        announced = true;
                    }
                    if (captured) ok = click(sound);
                }
                break;
            case 2: ok = sound != null && sound.isChecked() != originalChecked && !value.equals(original) && click(sound); break;
            case 3: ok = sound != null && sound.isChecked() == originalChecked && value.equals(original) && click(done); break;
            case 4: ok = lobby != null && sound == null; break;
            default: return;
        }
        if (ok) {
            Log.i("MenuReaderQA", "PASS step=" + step + " sound=" + value + " tree=" + lastTree);
            step++;
            if (step == 5) Log.i("MenuReaderQA", "ALL_PASS " + session + " " + captureId + " checked=" + originalChecked);
        }
    }
}
