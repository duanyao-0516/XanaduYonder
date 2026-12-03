package net.xanadu.menureader;

import android.accessibilityservice.AccessibilityService;
import android.graphics.Rect;
import android.os.Handler;
import android.os.SystemClock;
import android.util.Log;
import android.view.accessibility.AccessibilityEvent;
import android.view.accessibility.AccessibilityNodeInfo;
import static net.xanadu.menureader.Reader.click;
import static net.xanadu.menureader.Reader.collect;
import static net.xanadu.menureader.Reader.named;
import java.util.ArrayList;

/** Starts on Sudoku's selector. Measures OS nodes, then exercises their actual actions. */
public final class ToolbarReader extends AccessibilityService {
    private final Handler handler = new Handler();
    private int step;
    private long since;
    private static final String TAG = "ToolbarReaderQA";

    @Override protected void onServiceConnected() {
        since = SystemClock.uptimeMillis();
        handler.post(probe);
    }

    @Override public void onAccessibilityEvent(AccessibilityEvent event) {}
    @Override public void onInterrupt() {}
    @Override public void onDestroy() { handler.removeCallbacks(probe); super.onDestroy(); }

    private final Runnable probe = new Runnable() {
        public void run() {
            if (SystemClock.uptimeMillis() - since > 30000) {
                Log.e(TAG, "FAIL waiting at step " + step);
                return;
            }
            ArrayList<AccessibilityNodeInfo> nodes = new ArrayList<>();
            AccessibilityNodeInfo root = getRootInActiveWindow();
            if (root != null && "com.duanyao.xanaduyonder".equals(String.valueOf(root.getPackageName()))) collect(root, nodes);
            AccessibilityNodeInfo home = named(nodes, "返回大厅"), rules = named(nodes, "玩法说明"), settings = named(nodes, "设置");
            boolean toolbar = home != null && rules != null && settings != null && rules.isClickable() && settings.isClickable();
            boolean next = false;
            if ((step == 0 || step == 2 || step == 4) && toolbar) {
                float density = getResources().getDisplayMetrics().density;
                ArrayList<Rect> bounds = new ArrayList<>();
                for (AccessibilityNodeInfo node : new AccessibilityNodeInfo[] { home, rules, settings }) {
                    Rect rect = new Rect();
                    node.getBoundsInScreen(rect);
                    if (!node.isEnabled() || !node.isClickable() || Math.min(rect.width(), rect.height()) + 1 < 48 * density) {
                        Log.e(TAG, "FAIL size or state " + rect + " density=" + density);
                        return;
                    }
                    for (Rect previous : bounds) {
                        if (Rect.intersects(rect, previous)) { Log.e(TAG, "FAIL overlapping " + bounds + " and " + rect); return; }
                    }
                    bounds.add(rect);
                }
                Log.i(TAG, "toolbar step=" + step + " density=" + density + " bounds=" + bounds);
                if (step == 4) { Log.i(TAG, "ALL_PASS"); return; }
                next = click(step == 0 ? rules : settings);
            } else if (step == 1 && home == null && named(nodes, "数独玩法") != null) {
                Log.i(TAG, "reading sheet owns foreground");
                next = performGlobalAction(GLOBAL_ACTION_BACK);
            } else if (step == 3 && home == null && named(nodes, "声音") != null) {
                Log.i(TAG, "settings owns foreground");
                next = performGlobalAction(GLOBAL_ACTION_BACK);
            }
            if (next) { step++; since = SystemClock.uptimeMillis(); }
            handler.postDelayed(this, next ? 1000 : 300);
        }
    };
}
