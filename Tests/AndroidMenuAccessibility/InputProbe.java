package net.xanadu.menureader;

import android.app.Activity;
import android.app.Instrumentation;
import android.app.UiAutomation;
import android.graphics.Bitmap;
import android.graphics.Color;
import android.os.Bundle;
import android.os.ParcelFileDescriptor;
import android.os.SystemClock;
import android.view.InputDevice;
import android.view.MotionEvent;
import android.view.accessibility.AccessibilityNodeInfo;

import java.io.BufferedReader;
import java.io.InputStreamReader;

/** Invoked by adb on a test device while the signed game is in the foreground. */
public final class InputProbe extends Instrumentation {
    private static final String GAME = "com.duanyao.xanaduyonder";
    private Bundle options;

    @Override public void onCreate(Bundle arguments) {
        super.onCreate(arguments);
        options = arguments;
        start();
    }

    @Override public void onStart() {
        Bundle result = new Bundle();
        try {
            UiAutomation ui = getUiAutomation(UiAutomation.FLAG_DONT_SUPPRESS_ACCESSIBILITY_SERVICES);
            if (!gameInForeground(ui))
                throw new IllegalStateException("The foreground window must be the game");
            measureTouch(ui, result);
            finish(Activity.RESULT_OK, result);
        } catch (Exception e) {
            result.putString("error", e.toString());
            finish(Activity.RESULT_CANCELED, result);
        }
    }

    private static boolean gameInForeground(UiAutomation ui) throws Exception {
        try (ParcelFileDescriptor fd = ui.executeShellCommand("dumpsys window");
             BufferedReader lines = new BufferedReader(new InputStreamReader(
                 new ParcelFileDescriptor.AutoCloseInputStream(fd)))) {
            String line;
            while ((line = lines.readLine()) != null) {
                if (line.contains("mCurrentFocus=") && line.contains(GAME + "/")) return true;
            }
        }
        AccessibilityNodeInfo root = ui.getRootInActiveWindow();
        return root != null && GAME.contentEquals(root.getPackageName());
    }

    private static final int GRID = 16;

    // Sample the exact same on-screen patch throughout the gesture. The caller chooses a
    // visible control or tile, avoiding timers, backgrounds and other moving objects.
    private static int[] capture(UiAutomation ui, int cx, int cy, int half) {
        Bitmap frame = ui.takeScreenshot();
        if (frame == null) throw new IllegalStateException("Display capture unavailable");
        try {
            if (cx-half < 0 || cy-half < 0 || cx+half >= frame.getWidth() || cy+half >= frame.getHeight())
                throw new IllegalArgumentException("Probe region outside display");
            int[] grid = new int[GRID*GRID];
            for (int y=0; y<GRID; y++)
                for (int x=0; x<GRID; x++)
                    grid[y*GRID+x] = frame.getPixel(cx-half+x*2*half/(GRID-1), cy-half+y*2*half/(GRID-1));
            return grid;
        } finally {
            frame.recycle();
        }
    }

    private static int different(int[] before, int[] after) {
        int changed = 0;
        for (int i=0; i<before.length; i++) {
            int a=before[i], b=after[i];
            if (Math.abs(Color.red(a)-Color.red(b)) + Math.abs(Color.green(a)-Color.green(b)) +
                Math.abs(Color.blue(a)-Color.blue(b)) >= 20) changed++;
        }
        return changed;
    }

    private void measureTouch(UiAutomation ui, Bundle result) {
        int x = Integer.parseInt(options.getString("x")), y = Integer.parseInt(options.getString("y"));
        int cx = Integer.parseInt(options.getString("cx", String.valueOf(x)));
        int cy = Integer.parseInt(options.getString("cy", String.valueOf(y)));
        int half = Integer.parseInt(options.getString("radius", "18"));
        int hold = Integer.parseInt(options.getString("holdMs", "520"));
        if (half < 3 || hold < 20 || hold > 2000) throw new IllegalArgumentException("radius/holdMs");
        int[] baseline = capture(ui, cx, cy, half);
        int[] preflight = capture(ui, cx, cy, half);
        result.putInt("preflightChanged", different(baseline, preflight));
        StringBuilder samples = new StringBuilder();
        long start = SystemClock.uptimeMillis();
        event(ui, MotionEvent.ACTION_DOWN, start, x, y, result, "down");
        long down = result.getLong("downBeforeNs");
        boolean released = false;
        int[] lastHeld = preflight;
        try {
            while (SystemClock.elapsedRealtimeNanos() < down+(hold+400)*1000000L) {
                long from = SystemClock.elapsedRealtimeNanos();
                if (!released && from-down >= hold*1000000L) {
                    event(ui, MotionEvent.ACTION_UP, start, x, y, result, "up");
                    released = true;
                    from = SystemClock.elapsedRealtimeNanos();
                }
                int[] patch = capture(ui, cx, cy, half);
                samples.append(from).append(',').append(SystemClock.elapsedRealtimeNanos()).append(',')
                    .append(different(preflight, patch)).append(',').append(released ? 1 : 0).append(',')
                    .append(different(lastHeld, patch)).append('|');
                if (!released) lastHeld = patch;
            }
        } finally {
            if (!released) event(ui, MotionEvent.ACTION_UP, start, x, y, result, "up");
        }
        result.putString("frameSamples", samples.toString());
    }

    private static void event(UiAutomation ui, int action, long start, float x, float y,
                              Bundle result, String name) {
        MotionEvent event = MotionEvent.obtain(start, SystemClock.uptimeMillis(), action, x, y, 0);
        try {
            event.setSource(InputDevice.SOURCE_TOUCHSCREEN);
            result.putLong(name + "MonotonicNs", System.nanoTime());
            result.putLong(name + "BeforeNs", SystemClock.elapsedRealtimeNanos());
            if (!ui.injectInputEvent(event, false)) throw new IllegalStateException("Input dispatch failed");
            result.putLong(name + "AfterNs", SystemClock.elapsedRealtimeNanos());
        } finally {
            event.recycle();
        }
    }

}
