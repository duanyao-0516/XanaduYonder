package com.xanaduyonder.mojiang;

import android.app.Activity;
import android.content.Intent;
import android.os.Handler;
import android.os.Looper;
import android.util.Log;
import java.lang.ref.WeakReference;

/** Unity starts a session and observes its completion when the hall is active again. */
public final class MojiangBridge {
    static final String TAG = "MojiangHost";
    static final String SESSION_EXTRA = "mojiangSession";
    private static final Handler MAIN = new Handler(Looper.getMainLooper());
    private static volatile boolean running;
    private static volatile String lastError = "";
    private static long session;
    private static WeakReference<MojiangActivity> activity = new WeakReference<>(null);

    private MojiangBridge() { }

    public static synchronized boolean open(Activity host) {
        if (running || host == null || host.isFinishing() || host.isDestroyed()) return false;
        final long token = ++session;
        running = true;
        lastError = "";
        Log.i(TAG, "event=launch_queued session=" + token);
        boolean queued = MAIN.post(() -> {
            synchronized (MojiangBridge.class) {
                if (!running || token != session) return;
            }
            try {
                if (host.isFinishing() || host.isDestroyed()) throw new IllegalStateException("Hall unavailable");
                host.startActivity(new Intent(host, MojiangActivity.class).putExtra(SESSION_EXTRA, token));
                Log.i(TAG, "event=launch_dispatched session=" + token);
            } catch (RuntimeException | LinkageError error) {
                launchFailed(token, error);
            }
        });
        if (!queued) launchFailed(token, new IllegalStateException("Main looper rejected game launch"));
        return queued;
    }

    public static boolean isRunning() { return running; }
    public static String getLastError() { return lastError; }

    static synchronized long attach(MojiangActivity instance, long requested) {
        if (requested <= 0) return -1;
        if (running) {
            if (requested != session) return -1;
            MojiangActivity previous = activity.get();
            if (previous != null && previous != instance && !previous.isFinishing()
                    && !previous.isDestroyed() && !previous.isChangingConfigurations()) return -1;
        } else {
            // Android can restore this Activity as the task root after reclaiming the process.
            session = Math.max(session + 1, requested);
            running = true;
            lastError = "";
        }
        activity = new WeakReference<>(instance);
        return session;
    }

    static synchronized void stopped(MojiangActivity instance, long token) {
        if (session != token || activity.get() != instance) return;
        activity.clear();
        running = false;
    }

    private static synchronized void launchFailed(long token, Throwable error) {
        if (token != session) return;
        lastError = "麻将暂时无法打开，请稍后重试。";
        running = false;
        activity.clear();
        Log.e(TAG, "event=launch_failed session=" + token, error);
    }
}
