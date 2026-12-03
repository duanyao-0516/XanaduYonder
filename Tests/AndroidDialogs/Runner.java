package net.xanadu.validation;

import android.app.Activity;
import android.app.Dialog;
import android.app.Instrumentation;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.ActivityInfo;
import android.webkit.WebView;
import android.graphics.Bitmap;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.os.Bundle;
import android.os.SystemClock;
import android.util.TypedValue;
import android.text.Layout;
import android.view.InputDevice;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewGroup;
import android.widget.Button;
import android.widget.ScrollView;
import android.widget.TextView;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.lang.reflect.Field;
import java.lang.reflect.Method;
import java.nio.file.Files;
import java.util.Arrays;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.concurrent.atomic.AtomicReference;
import java.util.function.BooleanSupplier;

/** Inject a failure at the host boundary, then exercise the shipped views with touch events. */
public final class Runner extends Instrumentation {
    private Activity activity;
    private String game;
    private boolean onlyCut;

    private Object field(String name) {
        try {
            Field field = activity.getClass().getDeclaredField(name);
            field.setAccessible(true);
            return field.get(activity);
        } catch (ReflectiveOperationException error) {
            throw new IllegalStateException(name, error);
        }
    }

    private void invoke(String name, Class<?>[] types, Object... arguments) {
        try {
            Method method = activity.getClass().getDeclaredMethod(name, types);
            method.setAccessible(true);
            method.invoke(activity, arguments);
        } catch (ReflectiveOperationException error) {
            throw new IllegalStateException(name, error);
        }
    }

    private void check(boolean condition, String description) {
        if (!condition) throw new AssertionError(game + " " + description);
        Bundle progress = new Bundle();
        progress.putString("passed", game + " " + description);
        sendStatus(1, progress);
    }

    private boolean showing(String name) {
        Object dialog = field(name);
        return dialog instanceof Dialog && ((Dialog) dialog).isShowing();
    }

    private void touch(long down, int action, float x, float y) {
        MotionEvent event = MotionEvent.obtain(down, SystemClock.uptimeMillis(), action, x, y, 0);
        try {
            event.setSource(InputDevice.SOURCE_TOUCHSCREEN);
            sendPointerSync(event);
        } finally {
            event.recycle();
        }
    }

    private void tap(float x, float y) {
        long down = SystemClock.uptimeMillis();
        touch(down, MotionEvent.ACTION_DOWN, x, y);
        SystemClock.sleep(70);
        touch(down, MotionEvent.ACTION_UP, x, y);
        waitForIdleSync();
        SystemClock.sleep(400);
    }

    private void center(View view) {
        int[] position = new int[2];
        view.getLocationOnScreen(position);
        tap(position[0] + view.getWidth() * .5f, position[1] + view.getHeight() * .5f);
    }

    private void tapBackdrop() {
        View screen = activity.getWindow().getDecorView();
        int[] origin = new int[2];
        screen.getLocationOnScreen(origin);
        // In portrait the broad scrim is above the card. In landscape it is at the side.
        // Sample its interior so Android's edge gesture strip cannot consume this tap.
        boolean portrait = screen.getHeight() >= screen.getWidth();
        tap(origin[0] + screen.getWidth() * (portrait ? .5f : .12f),
            origin[1] + screen.getHeight() * (portrait ? .18f : .5f));
    }

    private void screenshot(String name) throws IOException {
        SystemClock.sleep(350);
        Bitmap image = getUiAutomation().takeScreenshot();
        File directory = getTargetContext().getExternalFilesDir("web-host-qa");
        if (image == null || directory == null) throw new IOException("Screenshot unavailable");
        try (FileOutputStream stream = new FileOutputStream(new File(directory, game + "-" + name + ".png"))) {
            if (!image.compress(Bitmap.CompressFormat.PNG, 100, stream)) throw new IOException("Screenshot encoding failed");
        } finally {
            image.recycle();
        }
    }

    private ScrollView paper(View view) {
        if (view instanceof ScrollView && view.getBackground() instanceof GradientDrawable) return (ScrollView) view;
        if (view instanceof ViewGroup) {
            ViewGroup parent = (ViewGroup) view;
            for (int i = 0; i < parent.getChildCount(); i++) {
                ScrollView result = paper(parent.getChildAt(i));
                if (result != null) return result;
            }
        }
        return null;
    }

    private int touchTargets(View view) {
        if (view instanceof Button) {
            int minimum = Math.round(48 * activity.getResources().getDisplayMetrics().density);
            if (view.getHeight() < minimum) throw new AssertionError("Undersized native action");
            return 1;
        }
        int count = 0;
        if (view instanceof ViewGroup) {
            ViewGroup parent = (ViewGroup) view;
            for (int i = 0; i < parent.getChildCount(); i++) count += touchTargets(parent.getChildAt(i));
        }
        return count;
    }

    private void collectButtons(View view, java.util.List<Button> buttons) {
        if (view instanceof Button) {
            buttons.add((Button)view);
        } else if (view instanceof ViewGroup) {
            ViewGroup parent = (ViewGroup)view;
            for (int i = 0; i < parent.getChildCount(); i++) collectButtons(parent.getChildAt(i), buttons);
        }
    }

    private void assertActionGeometry(View card) {
        java.util.ArrayList<Button> actions = new java.util.ArrayList<>();
        collectButtons(card, actions);
        Button first = actions.get(0);
        Button previous = null;
        int radiusAndGap = Math.round(8 * activity.getResources().getDisplayMetrics().density);
        for (Button button : actions) {
            if (Math.abs(button.getWidth() - first.getWidth()) > 1 || Math.abs(button.getHeight() - first.getHeight()) > 1 ||
                    (button.getGravity() & Gravity.HORIZONTAL_GRAVITY_MASK) != Gravity.CENTER_HORIZONTAL ||
                    (button.getGravity() & Gravity.VERTICAL_GRAVITY_MASK) != Gravity.CENTER_VERTICAL)
                throw new AssertionError(game + " mismatched recovery action bounds or alignment: " + button.getText());
            if (!(button.getBackground() instanceof RippleDrawable))
                throw new AssertionError(game + " recovery action has no ripple: " + button.getText());
            RippleDrawable ripple = (RippleDrawable) button.getBackground();
            if (!(ripple.getDrawable(0) instanceof GradientDrawable) ||
                    Math.abs(((GradientDrawable) ripple.getDrawable(0)).getCornerRadius() - radiusAndGap) > 1)
                throw new AssertionError(game + " expected 8dp action corners: " + button.getText());
            if (previous != null) {
                int dx = Math.max(button.getLeft() - previous.getRight(), previous.getLeft() - button.getRight());
                int dy = Math.max(button.getTop() - previous.getBottom(), previous.getTop() - button.getBottom());
                if (Math.abs(Math.max(dx, dy) - radiusAndGap) > 1)
                    throw new AssertionError(game + " expected 8dp between actions: " + button.getText());
            }
            previous = button;
        }
        check(true, "recovery actions have equal bounds, centered labels, an 8dp gap and rounded ripple surfaces");
    }

    private float readingEdge;
    private int checkTextSizes(View view, int seen) {
        if (view instanceof TextView) {
            int sp = seen == 0 ? 16 : 14;
            float expected = TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_SP, sp,
                    activity.getResources().getDisplayMetrics());
            if (Math.abs(((TextView) view).getTextSize() - expected) > 1)
                throw new AssertionError(game + " incorrect font size for " + ((TextView) view).getText());
            if (seen < 2) {
                TextView text = (TextView) view;
                Layout layout = text.getLayout();
                if (layout == null || layout.getLineCount() == 0)
                    throw new AssertionError(game + " reading text has no layout");
                int[] location = new int[2];
                text.getLocationOnScreen(location);
                float x = location[0] + text.getCompoundPaddingLeft() + layout.getLineLeft(0);
                if (seen == 0) readingEdge = x;
                else if (Math.abs(x - readingEdge) > 1)
                    throw new AssertionError(game + " title and detail do not share their reading edge");
            }
            return seen + 1;
        }
        if (view instanceof ViewGroup) {
            ViewGroup group = (ViewGroup) view;
            for (int i = 0; i < group.getChildCount(); i++) seen = checkTextSizes(group.getChildAt(i), seen);
        }
        return seen;
    }

    private void assertSurface(String name, int actionCount) {
        Dialog dialog = (Dialog) field(name);
        long deadline = SystemClock.elapsedRealtime() + 10000;
        while ((!dialog.getWindow().getDecorView().hasWindowFocus() || !dialog.getWindow().getDecorView().isLaidOut()) &&
                SystemClock.elapsedRealtime() < deadline) SystemClock.sleep(50);
        waitForIdleSync();
        ScrollView card = paper(dialog.getWindow().getDecorView());
        GradientDrawable background = card == null ? null : (GradientDrawable) card.getBackground();
        check(card != null && checkTextSizes(card, 0) == 2 + actionCount, name + " uses 16sp title and 14sp copy and actions");
        assertActionGeometry(card);
        int radius = Math.round(16 * activity.getResources().getDisplayMetrics().density);
        int color = background == null ? 0 : background.getColor().getDefaultColor();
        float corners = background == null ? 0 : background.getCornerRadius();
        float dim = dialog.getWindow().getAttributes().dimAmount;
        int targets = touchTargets(card);
        if (color != 0xfff8f7f1 || Math.abs(corners-radius) >= 1 || Math.abs(dim-.4f) >= .01f || targets != actionCount)
            throw new AssertionError(name + " paper=" + Integer.toHexString(color) + " corners=" + corners +
                    "/" + radius + " dim=" + dim + " targets=" + targets + "/" + actionCount);
        check(true, name + " uses paper, 16dp corners, a 40% backdrop and 48dp actions");
    }

    private void assertSaveAndLaunchFailures() throws IOException {
        runOnMainSync(() -> invoke("showExitFailure", new Class<?>[0]));
        SystemClock.sleep(700);
        check(showing("exitDialog"), "save failure is shown");
        assertSurface("exitDialog", 2);
        screenshot("exit-failure");
        tapBackdrop();
        check(!showing("exitDialog") && !activity.isFinishing() && Boolean.FALSE.equals(field("exitFailurePending")),
                "scrim stays in activity and cancels failed exit");

        runOnMainSync(() -> invoke("fail", new Class<?>[]{Throwable.class}, new IOException("离线资源读取失败")));
        SystemClock.sleep(500);
        check(showing("errorDialog"), "startup error is shown");
        assertSurface("errorDialog", 1);
        screenshot("fatal");
        tapBackdrop();
        check(!showing("errorDialog") && !activity.isFinishing(), "dismissing fatal leaves recovery reachable");
        screenshot("fatal-collapsed");
        center((View) field("loading"));
        check(showing("errorDialog"), "tap error summary reopens details");
    }

    private void assertPausedSaveFailure() throws IOException {
        AtomicInteger retries = new AtomicInteger();
        Class<?>[] types = {String.class, String.class, Runnable.class, boolean.class, boolean.class};
        runOnMainSync(() -> invoke("showFailure", types, "尚未确认保存", "暂时无法确认最新进度已保存。",
                (Runnable) retries::incrementAndGet, true, true));
        SystemClock.sleep(500);
        check(field("failurePanel") != null, "save failure is shown");
        check(checkTextSizes((View) field("failurePanel"), 0) >= 4, "recovery uses 16sp title and 14sp copy and actions");
        assertActionGeometry((View)field("failurePanel"));
        screenshot("save-failure");
        tapBackdrop();
        check(field("failureSummary") != null && !activity.isFinishing() && retries.get() == 0,
                "scrim retains paused activity and never retries or discards");
        screenshot("save-collapsed");
        center((View) field("failureSummary"));
        check(field("failureSummary") == null && ((View) field("failurePanel")).getVisibility() == View.VISIBLE,
                "recovery actions visible again");
    }

    private String evaluate(String script) {
        CountDownLatch done = new CountDownLatch(1);
        AtomicReference<String> result = new AtomicReference<>();
        runOnMainSync(() -> ((WebView) field("web")).evaluateJavascript(script, value -> {
            result.set(value); done.countDown();
        }));
        try {
            if (!done.await(5, TimeUnit.SECONDS)) throw new AssertionError("WebView evaluation timed out");
        } catch (InterruptedException interruption) { throw new AssertionError(interruption); }
        return result.get();
    }

    private void waitUntil(BooleanSupplier condition, String description) {
        long deadline = SystemClock.elapsedRealtime() + 60000;
        while (!condition.getAsBoolean() && SystemClock.elapsedRealtime() < deadline) SystemClock.sleep(100);
        check(condition.getAsBoolean(), description);
    }

    private TextView findAction(View view) {
        if (view instanceof Button && ((Button)view).getText().toString().startsWith("重试保存")) return (Button)view;
        if (view instanceof ViewGroup) {
            ViewGroup parent = (ViewGroup)view;
            for (int i = 0; i < parent.getChildCount(); i++) {
                TextView match = findAction(parent.getChildAt(i));
                if (match != null) return match;
            }
        }
        return null;
    }

    private void tapCutRetry() {
        int previous = (Integer)field("saveAttempt");
        long deadline = SystemClock.elapsedRealtime() + 10000;
        while ((Integer)field("saveAttempt") == previous && SystemClock.elapsedRealtime() < deadline) {
            Dialog dialog = (Dialog)field("saveDialog");
            if (dialog != null && dialog.isShowing() && dialog.getWindow().getDecorView().hasWindowFocus()) {
                TextView action = findAction(dialog.getWindow().getDecorView());
                if (action != null && action.isLaidOut() && action.isShown()) center(action);
            }
            if ((Integer)field("saveAttempt") == previous) SystemClock.sleep(100);
        }
        if ((Integer)field("saveAttempt") == previous) throw new AssertionError("No retry tap reached the focused recovery dialog");
    }

    private void verifyCutSaveRecovery(boolean exit) throws IOException {
        SharedPreferences prefs = activity.getSharedPreferences("cut-the-rope-offline-v1", Activity.MODE_PRIVATE);
        String original = prefs.getString("CTR", null);
        check(original != null && prefs.edit().putString("CTR", original + " ").commit(),
                "primed durable progress before the write failure");
        File directory = new File(activity.getApplicationInfo().dataDir, "shared_prefs");
        File parked = new File(directory.getParentFile(), "qa-parked-prefs");
        File oldFile = new File(parked, "cut-the-rope-offline-v1.xml");
        if (!directory.renameTo(parked)) throw new IOException("Could not isolate the disposable test preferences");
        byte[] existing = Files.readAllBytes(oldFile.toPath());
        try {
            // A regular file at the parent path makes the real SharedPreferences XML write fail.
            if (!directory.createNewFile()) throw new IOException("Could not inject a disk write failure");
            if (exit) {
                runOnMainSync(() -> { activity.onBackPressed(); activity.onBackPressed(); });
            } else {
                runOnMainSync(() -> callActivityOnPause(activity));
                waitUntil(() -> field("saveError") != null, "backgrounded WebView reports a failed durable write");
                runOnMainSync(() -> callActivityOnResume(activity));
            }
            waitUntil(() -> showing("saveDialog"), "failed write opens the recovery dialog");
            check(!activity.isFinishing() && "true".equals(evaluate("GameInterface.isPaused()")),
                    "current page remains paused during recovery");
            assertSurface("saveDialog", 2);
            screenshot(exit ? "exit-save" : "background-save");
            tapBackdrop();
            check(!showing("saveDialog") && ((View)field("recoverySummary")).isShown()
                    && !activity.isFinishing(), "outside touch preserves the page and recovery entry");
            if (!exit) screenshot("save-collapsed");
            center((View)field("recoverySummary"));
            waitUntil(() -> showing("saveDialog"), "reopens failed write details");
            Dialog previousDialog = (Dialog)field("saveDialog");
            tapCutRetry();
            waitUntil(() -> field("saveDialog") != previousDialog && showing("saveDialog"), "a still-failed retry remains recoverable");
            check(Arrays.equals(existing, Files.readAllBytes(oldFile.toPath())), "last disk save remains intact");
        } finally {
            if (directory.isFile() && !directory.delete()) throw new IOException("Could not remove fault injection");
            if (!parked.renameTo(directory)) throw new IOException("Could not restore test preferences");
        }
        tapCutRetry();
        if (exit) {
            waitUntil(() -> activity.isFinishing() || activity.isDestroyed(), "confirmed exit finishes after durable retry");
        } else {
            waitUntil(() -> field("saveError") == null && !showing("saveDialog"), "retry clears recovery state");
            waitUntil(() -> "true".equals(evaluate("window.__xyRecoveryPage===1 && CutTheRopeOffline.status().scene==='FamobiLevelScene' && !GameInterface.isPaused()")),
                    "same game document resumes without reloading");
        }
        check(!prefs.getString("CTR", "").endsWith(" ") &&
                !Arrays.equals(existing, Files.readAllBytes(new File(directory, oldFile.getName()).toPath())),
                "successful retry changes the durable XML");
    }

    private void assertUnreadableCutSave() {
        SharedPreferences prefs = getTargetContext().getSharedPreferences("cut-the-rope-offline-v1", Activity.MODE_PRIVATE);
        if (!prefs.edit().putInt("CTR", 17).commit()) throw new AssertionError("Could not seed unreadable native save");
        Intent intent = new Intent().setClassName(getTargetContext().getPackageName(),
                "com.xanaduyonder.cuttherope.CutTheRopeActivity").addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
        activity = startActivitySync(intent);
        try {
            waitUntil(() -> activity.isDestroyed() || activity.isFinishing(), "unreadable native type reaches original fatal path");
            check(prefs.getInt("CTR", -1) == 17, "read failure never writes a fallback over the old value");
        } finally { runOnMainSync(() -> activity.finish()); }
    }

    private void assertCutSaveRecovery() throws IOException {
        waitUntil(() -> Boolean.TRUE.equals(field("ready")), "real offline page became ready");
        check("true".equals(evaluate("window.__xyRecoveryPage=1;CutTheRopeOffline.flush()")),
                "original game serializer and Android storage are ready");
        waitUntil(() -> "true".equals(evaluate("CutTheRopeOffline.status().scene==='FamobiMenuScene' && !GameInterface.isPaused()")),
                "original menu is interactive");
        SystemClock.sleep(500);
        WebView gameView = (WebView)field("web");
        tap(gameView.getWidth() * .5f, gameView.getHeight() * .5735f);
        waitUntil(() -> "true".equals(evaluate("CutTheRopeOffline.status().scene==='FamobiLevelScene'")),
                "tap on Play enters the first original level");
        screenshot("level-one");
        verifyCutSaveRecovery(false);
        runOnMainSync(() -> activity.setRequestedOrientation(ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE));
        waitUntil(() -> activity.getResources().getConfiguration().orientation ==
                android.content.res.Configuration.ORIENTATION_LANDSCAPE, "same activity rotates to landscape");
        verifyCutSaveRecovery(true);
    }

    private void verify(String gameName, String activityClass) throws IOException {
        game = gameName;
        Intent intent = new Intent().setClassName(getTargetContext().getPackageName(), activityClass)
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
        activity = startActivitySync(intent);
        try {
            waitForIdleSync();
            for (int n = 0; n < 100 && !activity.hasWindowFocus(); n++) SystemClock.sleep(100);
            check(activity.hasWindowFocus(), "main activity has focus");
            if (game.equals("cut")) assertCutSaveRecovery();
            else if (game.equals("zhao")) assertPausedSaveFailure();
            else assertSaveAndLaunchFailures();
        } finally {
            runOnMainSync(() -> activity.finish());
            SystemClock.sleep(500);
        }
    }

    @Override public void onCreate(Bundle arguments) {
        super.onCreate(arguments);
        onlyCut = arguments != null && "true".equals(arguments.getString("cutOnly"));
        start();
    }

    @Override public void onStart() {
        Bundle result = new Bundle();
        try {
            if (!onlyCut) {
                verify("bomb", "com.xanaduyonder.bombit.BombItActivity");
                verify("level", "com.xanaduyonder.leveldevil.LevelDevilActivity");
                verify("zhao", "com.xanaduyonder.zhaoyunadou.ZhaoyunAdouActivity");
            }
            verify("cut", "com.xanaduyonder.cuttherope.CutTheRopeActivity");
            assertUnreadableCutSave();
            result.putString("result", "PASS");
            finish(Activity.RESULT_OK, result);
        } catch (Throwable error) {
            result.putString("error", android.util.Log.getStackTraceString(error));
            finish(Activity.RESULT_CANCELED, result);
        }
    }
}
