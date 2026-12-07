package com.xanaduyonder.mojiang;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.ComponentName;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.res.Configuration;
import android.graphics.Color;
import android.graphics.Insets;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.Message;
import android.os.SystemClock;
import android.util.Log;
import android.view.DisplayCutout;
import android.view.Gravity;
import android.view.View;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;
import android.webkit.CookieManager;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.WebBackForwardList;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceError;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.webkit.WebViewRenderProcess;
import android.webkit.WebViewRenderProcessClient;
import android.widget.FrameLayout;
import android.widget.TextView;
import android.widget.Toast;
import android.window.OnBackInvokedCallback;
import android.window.OnBackInvokedDispatcher;
import androidx.webkit.WebViewCompat;
import androidx.webkit.WebViewFeature;
import com.xanaduyonder.webgames.WebGameAlertDialog;
import java.io.IOException;
import org.json.JSONException;

public final class MojiangActivity extends Activity {
    private static final int MIN_GAME_WIDTH_DP = 800, MIN_GAME_HEIGHT_DP = 450;
    private static final long STARTUP_WAIT_MS = 20000;
    private static final String READINESS_CHECK = "(function(){var s=document.getElementById('status');"
            + "if(s && s.classList.contains('failed'))return 'failed';"
            + "if(s && s.hidden && document.querySelector('#app button,#app canvas'))return 'ready';"
            + "return 'pending';})()";

    private final Handler main = new Handler(Looper.getMainLooper());
    private final Runnable startupProbe = this::probeStartup;
    private final Runnable startupTimeout = this::startupTimedOut;
    private final Runnable popupTimeout = this::disposePopup;
    private FrameLayout viewport;
    private TextView loading;
    private WebView web, popup;
    private AlertDialog dialog;
    private OnBackInvokedCallback backCallback;
    private long session = -1;
    private boolean resumed, focused, webPaused, timersPaused, ready, leaving, destroyed, failureNeedsDialog, backPending;
    private boolean startupArmed, startupProbePending;
    private String failure;

    @Override protected void onCreate(Bundle savedState) {
        super.onCreate(savedState);
        session = MojiangBridge.attach(this, getIntent().getLongExtra(MojiangBridge.SESSION_EXTRA, -1));
        if (session < 0) {
            finish();
            return;
        }
        getIntent().putExtra(MojiangBridge.SESSION_EXTRA, session);
        trace("create", "restored=" + (savedState != null));
        configureWindow();
        viewport = new FrameLayout(this);
        viewport.setBackgroundColor(Color.BLACK);
        viewport.setOnApplyWindowInsetsListener(this::applySafeArea);
        viewport.addOnLayoutChangeListener((view, l, t, r, b, oldL, oldT, oldR, oldB) -> fitViewport());
        loading = new TextView(this);
        loading.setTextColor(Color.WHITE);
        loading.setBackgroundColor(Color.BLACK);
        loading.setGravity(Gravity.CENTER);
        loading.setTextSize(16);
        loading.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        viewport.addView(loading, new FrameLayout.LayoutParams(-1, -1));
        setContentView(viewport);
        viewport.requestApplyInsets();
        if (Build.VERSION.SDK_INT >= 33) {
            backCallback = this::handleBack;
            getOnBackInvokedDispatcher().registerOnBackInvokedCallback(OnBackInvokedDispatcher.PRIORITY_DEFAULT, backCallback);
        }
        openWeb();
    }

    @SuppressWarnings("deprecation")
    private void configureWindow() {
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        getWindow().setStatusBarColor(Color.TRANSPARENT);
        getWindow().setNavigationBarColor(Color.TRANSPARENT);
        if (Build.VERSION.SDK_INT >= 28) {
            WindowManager.LayoutParams layout = getWindow().getAttributes();
            layout.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
            getWindow().setAttributes(layout);
        }
        if (Build.VERSION.SDK_INT >= 30) getWindow().setDecorFitsSystemWindows(false);
        else getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_FULLSCREEN
                | View.SYSTEM_UI_FLAG_LAYOUT_STABLE | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN
                | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
                | View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY);
    }

    @SuppressWarnings("deprecation")
    private WindowInsets applySafeArea(View view, WindowInsets windowInsets) {
        int left = windowInsets.getSystemWindowInsetLeft(), top = windowInsets.getSystemWindowInsetTop();
        int right = windowInsets.getSystemWindowInsetRight(), bottom = windowInsets.getSystemWindowInsetBottom();
        if (Build.VERSION.SDK_INT >= 30) {
            Insets insets = windowInsets.getInsets(WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout());
            left = insets.left; top = insets.top; right = insets.right; bottom = insets.bottom;
        } else if (Build.VERSION.SDK_INT >= 28) {
            DisplayCutout cutout = windowInsets.getDisplayCutout();
            if (cutout != null) {
                left = Math.max(left, cutout.getSafeInsetLeft());
                top = Math.max(top, cutout.getSafeInsetTop());
                right = Math.max(right, cutout.getSafeInsetRight());
                bottom = Math.max(bottom, cutout.getSafeInsetBottom());
            }
        }
        view.setPadding(left, top, right, bottom);
        fitViewport();
        return windowInsets;
    }

    private void fitViewport() {
        if (web == null || viewport == null) return;
        int width = viewport.getWidth() - viewport.getPaddingLeft() - viewport.getPaddingRight();
        int height = viewport.getHeight() - viewport.getPaddingTop() - viewport.getPaddingBottom();
        if (width <= 0 || height <= 0) return;
        float density = getResources().getDisplayMetrics().density;
        float scale = Math.min(1f, Math.min(width / (MIN_GAME_WIDTH_DP * density), height / (MIN_GAME_HEIGHT_DP * density)));
        int pageWidth = Math.round(width / scale), pageHeight = Math.round(height / scale);
        FrameLayout.LayoutParams layout = (FrameLayout.LayoutParams) web.getLayoutParams();
        if (layout.width == pageWidth && layout.height == pageHeight && web.getScaleX() == scale) return;
        // The view transform applies to drawing and touch dispatch, including multi-touch.
        web.setPivotX(0);
        web.setPivotY(0);
        web.setScaleX(scale);
        web.setScaleY(scale);
        layout.width = pageWidth;
        layout.height = pageHeight;
        web.setLayoutParams(layout);
        trace("viewport", "visible=" + width + "x" + height + " page=" + pageWidth + "x" + pageHeight + " scale=" + scale);
    }

    @SuppressWarnings("deprecation")
    private void openWeb() {
        failure = null;
        failureNeedsDialog = false;
        ready = false;
        loading.setText("正在打开麻将…");
        loading.setVisibility(View.VISIBLE);
        try {
            MojiangAssets assets = new MojiangAssets(getAssets());
            trace("manifest_loaded", "files=" + assets.paths().size());
            web = new WebView(this);
            web.setBackgroundColor(Color.BLACK);
            web.setHorizontalScrollBarEnabled(false);
            web.setVerticalScrollBarEnabled(false);
            web.setOverScrollMode(View.OVER_SCROLL_NEVER);
            WebSettings settings = web.getSettings();
            settings.setJavaScriptEnabled(true);
            settings.setDomStorageEnabled(true);
            settings.setBlockNetworkLoads(true);
            settings.setAllowFileAccess(false);
            settings.setAllowContentAccess(false);
            settings.setAllowFileAccessFromFileURLs(false);
            settings.setAllowUniversalAccessFromFileURLs(false);
            settings.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
            settings.setSupportMultipleWindows(true);
            settings.setJavaScriptCanOpenWindowsAutomatically(false);
            settings.setSupportZoom(false);
            settings.setMediaPlaybackRequiresUserGesture(true);
            CookieManager.getInstance().setAcceptThirdPartyCookies(web, false);
            web.setWebViewClient(new LocalPage(assets));
            web.setWebChromeClient(new WebChromeClient() {
                @Override public boolean onCreateWindow(WebView view, boolean dialog, boolean userGesture, Message result) {
                    return userGesture && createPopup(view, result);
                }
            });
            if (Build.VERSION.SDK_INT >= 29) web.setWebViewRenderProcessClient(new WebViewRenderProcessClient() {
                @Override public void onRenderProcessUnresponsive(WebView view, WebViewRenderProcess process) {
                    if (view == web) trace("renderer_unresponsive", "");
                }
                @Override public void onRenderProcessResponsive(WebView view, WebViewRenderProcess process) {
                    if (view == web) trace("renderer_responsive", "");
                }
            });
            viewport.addView(web, 0, new FrameLayout.LayoutParams(-1, -1, Gravity.TOP | Gravity.LEFT));
            fitViewport();
            web.loadUrl(MojiangAssetPolicy.ENTRY);
            trace("navigation_requested", "");
            updateExecutionState();
        } catch (RuntimeException | LinkageError | IOException | JSONException error) {
            fail("launch_failed", "麻将资源未能加载，可以重新打开。", error, false);
        }
    }

    private final class LocalPage extends WebViewClient {
        private final MojiangAssets assets;

        LocalPage(MojiangAssets assets) { this.assets = assets; }

        @Override public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest request) {
            String url = request.getUrl().toString();
            if (!request.isForMainFrame() && "about:blank".equals(url)) return null;
            String path = MojiangAssetPolicy.pathFor(url, request.getMethod(), assets.paths());
            if (path == null) return MojiangAssets.denied();
            try {
                return assets.load(path);
            } catch (IOException error) {
                main.post(() -> {
                    if (view == web) fail("asset_failed", "麻将资源读取失败，可以重新打开。", error, false);
                });
                return MojiangAssets.denied();
            }
        }

        @Override public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
            String url = request.getUrl().toString();
            if (MojiangAssetPolicy.allowsPageNavigation(url, request.isForMainFrame(), request.getMethod())) return false;
            if (view == web && request.isForMainFrame() && request.hasGesture() && MojiangAssetPolicy.upstreamLink(url)) {
                openUpstream(url);
            }
            return true;
        }

        @Override public void onPageCommitVisible(WebView view, String url) {
            if (view == web && MojiangAssetPolicy.isLocalAddress(url)) trace("page_committed", "");
        }

        @Override public void onReceivedError(WebView view, WebResourceRequest request, WebResourceError error) {
            if (view == web && request.isForMainFrame())
                fail("navigation_failed", "麻将页面未能打开，可以重新加载。", null, false);
        }

        @Override public void onReceivedHttpError(WebView view, WebResourceRequest request, WebResourceResponse response) {
            if (view == web && request.isForMainFrame())
                fail("navigation_failed", "麻将页面未能打开，可以重新加载。", null, false);
        }

        @Override public boolean onRenderProcessGone(WebView view, RenderProcessGoneDetail detail) {
            if (view == web) fail("renderer_gone", "麻将画面已停止，可以重新加载。",
                    new IllegalStateException("crashed=" + detail.didCrash()), true);
            return true;
        }
    }

    private void beginStartupWait() {
        if (startupArmed) return;
        startupArmed = true;
        main.postDelayed(startupTimeout, STARTUP_WAIT_MS);
        main.post(startupProbe);
    }

    private void stopStartupWait() {
        startupArmed = false;
        main.removeCallbacks(startupTimeout);
        main.removeCallbacks(startupProbe);
    }

    private void startupTimedOut() {
        if (startupArmed && !ready && web != null && isForeground())
            fail("ready_timeout", "麻将长时间未完成加载，可以重新打开。", null, false);
    }

    private void probeStartup() {
        if (!startupArmed || startupProbePending || ready || web == null || !isForeground()) return;
        WebView owner = web;
        startupProbePending = true;
        try {
            owner.evaluateJavascript(READINESS_CHECK, value -> {
                if (owner != web) return;
                startupProbePending = false;
                if (ready || !startupArmed || !isForeground()) return;
                if ("\"ready\"".equals(value)) {
                    ready = true;
                    stopStartupWait();
                    loading.setVisibility(View.GONE);
                    trace("ready", "");
                } else if ("\"failed\"".equals(value)) {
                    fail("page_failed", "麻将未能正常启动，可以重新打开。", null, false);
                } else {
                    main.postDelayed(startupProbe, 200);
                }
            });
        } catch (RuntimeException error) {
            startupProbePending = false;
            fail("startup_probe_failed", "麻将页面没有响应，可以重新打开。", error, false);
        }
    }

    private boolean createPopup(WebView owner, Message result) {
        if (owner != web || !ready || !isForeground() || !MojiangAssetPolicy.isLocalAddress(owner.getUrl())
                || !(result.obj instanceof WebView.WebViewTransport)) return false;
        disposePopup();
        // NSH's upstream link calls window.open. Inspect the user-initiated navigation
        // in a throwaway local-only view, then delegate the exact public link to Android.
        popup = new WebView(this);
        popup.getSettings().setBlockNetworkLoads(true);
        popup.getSettings().setAllowFileAccess(false);
        popup.getSettings().setAllowContentAccess(false);
        popup.setWebViewClient(new WebViewClient() {
            @Override public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest request) {
                return MojiangAssets.denied();
            }
            @Override public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
                return routePopup(view, request.getUrl().toString());
            }
            @Override public boolean onRenderProcessGone(WebView view, RenderProcessGoneDetail detail) {
                if (view == popup) disposePopup();
                return true;
            }
        });
        ((WebView.WebViewTransport) result.obj).setWebView(popup);
        result.sendToTarget();
        main.postDelayed(popupTimeout, 5000);
        return true;
    }

    private boolean routePopup(WebView view, String url) {
        if (view != popup) return true;
        if (isForeground() && MojiangAssetPolicy.upstreamLink(url)) openUpstream(url);
        main.post(() -> { if (view == popup) disposePopup(); });
        return true;
    }

    private void openUpstream(String url) {
        try {
            Intent browser = new Intent(Intent.ACTION_VIEW, Uri.parse(url)).addCategory(Intent.CATEGORY_BROWSABLE);
            startActivity(browser);
            trace("upstream_dispatched", "");
        } catch (RuntimeException error) {
            Log.w(MojiangBridge.TAG, "event=upstream_unavailable", error);
            Toast.makeText(this, "无法打开浏览器。", Toast.LENGTH_SHORT).show();
        }
    }

    private void disposePopup() {
        main.removeCallbacks(popupTimeout);
        WebView previous = popup;
        popup = null;
        if (previous != null) {
            previous.setWebViewClient(null);
            previous.destroy();
        }
    }

    private boolean isForeground() {
        return resumed && focused && dialog == null && !leaving && !destroyed;
    }

    private void updateExecutionState() {
        if (web == null) return;
        boolean run = isForeground();
        if (webPaused == run) {
            webPaused = !run;
            if (run) {
                releaseTimers(web);
                web.onResume();
            } else {
                web.cancelPendingInputEvents();
                web.onPause();
                // The raw game uses JavaScript timers for opponents. The Unity hall
                // grants this lease to only one external game at a time.
                web.pauseTimers();
                timersPaused = true;
            }
            if (WebViewFeature.isFeatureSupported(WebViewFeature.MUTE_AUDIO)) WebViewCompat.setAudioMuted(web, !run);
            trace(run ? "web_resumed" : "web_paused", "");
        }
        if (!ready && run) beginStartupWait();
        else stopStartupWait();
    }

    @Override protected void onResume() {
        super.onResume();
        resumed = true;
        trace("resume", "");
        refreshBars();
        updateExecutionState();
    }

    @Override protected void onPause() {
        resumed = false;
        backPending = false;
        trace("pause", "");
        updateExecutionState();
        super.onPause();
    }

    @Override public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        focused = hasFocus;
        if (focused) refreshBars();
        updateExecutionState();
        if (isForeground() && failureNeedsDialog) showFailureDialog();
    }

    private void refreshBars() {
        if (Build.VERSION.SDK_INT < 30 || viewport == null || !viewport.isAttachedToWindow()) return;
        WindowInsetsController bars = viewport.getWindowInsetsController();
        if (bars != null) {
            bars.setSystemBarsBehavior(WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
            bars.hide(WindowInsets.Type.systemBars());
        }
    }

    @Override public void onConfigurationChanged(Configuration configuration) {
        super.onConfigurationChanged(configuration);
        if (viewport != null) viewport.requestApplyInsets();
        fitViewport();
    }

    @Override @SuppressWarnings("deprecation") public void onBackPressed() {
        handleBack();
    }

    private void handleBack() {
        if (!isForeground() || backPending) return;
        if (failure != null) {
            showFailureDialog();
            return;
        }
        if (ready && web != null && web.canGoBack()) {
            WebBackForwardList history = web.copyBackForwardList();
            int index = history.getCurrentIndex();
            if (index > 0 && MojiangAssetPolicy.isLocalAddress(history.getItemAtIndex(index - 1).getUrl())) {
                backPending = true;
                web.goBack();
                main.postDelayed(() -> backPending = false, 220);
                trace("history_back", "");
                return;
            }
        }
        showDialog("返回大厅？", "返回后会结束当前牌桌。", "返回大厅", this::finishToLobby, "继续游戏", () -> { });
        trace("back_dialog_opened", "");
    }

    private void fail(String event, String message, Throwable error, boolean rendererGone) {
        if (failure != null || destroyed || leaving) return;
        failure = message;
        failureNeedsDialog = true;
        if (error != null) Log.e(MojiangBridge.TAG, "session=" + session + " event=" + event, error);
        else trace(event, "");
        disposeWeb(rendererGone);
        loading.setText(message);
        loading.setVisibility(View.VISIBLE);
        if (isForeground()) showFailureDialog();
    }

    private void showFailureDialog() {
        if (!isForeground() || failure == null) return;
        failureNeedsDialog = false;
        showDialog("麻将暂时无法继续", failure, "重新打开", this::openWeb, "返回大厅", this::finishToLobby);
    }

    private void showDialog(String title, String text, String primary, Runnable confirm, String secondary, Runnable cancel) {
        dialog = WebGameAlertDialog.create(this, title, text, primary, confirm, secondary, cancel, cancel);
        dialog.setOnDismissListener(ignored -> {
            dialog = null;
            main.post(() -> {
                if (isForeground() && failureNeedsDialog) showFailureDialog();
                updateExecutionState();
            });
        });
        updateExecutionState();
        dialog.show();
    }

    private void finishToLobby() {
        if (leaving) return;
        leaving = true;
        trace("return_to_lobby", "");
        updateExecutionState();
        if (isTaskRoot()) {
            try {
                ComponentName launcher = new ComponentName(this, "com.duanyao.xanaduyonder.XanaduLauncherActivity");
                Bundle metadata = getPackageManager().getActivityInfo(launcher, PackageManager.GET_META_DATA).metaData;
                String unity = metadata == null ? null : metadata.getString("xanadu.unity_activity");
                if (unity == null) unity = "com.unity3d.player.UnityPlayerActivity";
                startActivity(new Intent().setClassName(this, unity)
                        .addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP | Intent.FLAG_ACTIVITY_SINGLE_TOP));
            } catch (PackageManager.NameNotFoundException | RuntimeException error) {
                Log.e(MojiangBridge.TAG, "event=lobby_restore_failed", error);
            }
        }
        finish();
    }

    private void releaseTimers(WebView owner) {
        if (!timersPaused) return;
        timersPaused = false;
        try {
            owner.resumeTimers();
        } catch (RuntimeException error) {
            Log.w(MojiangBridge.TAG, "event=timer_resume_failed", error);
        }
    }

    private void disposeWeb(boolean rendererGone) {
        stopStartupWait();
        startupProbePending = false;
        WebView previous = web;
        web = null;
        if (previous == null) return;
        // The pause belongs to the browser process. Balance it before removing
        // this view even if its separate renderer process has just been reclaimed.
        releaseTimers(previous);
        try {
            if (!rendererGone) previous.stopLoading();
            viewport.removeView(previous);
            if (!rendererGone) {
                previous.setWebViewClient(null);
                previous.setWebChromeClient(null);
            }
            previous.destroy();
        } catch (RuntimeException error) {
            Log.w(MojiangBridge.TAG, "event=webview_dispose_failed", error);
        } finally {
            webPaused = false;
            trace("webview_disposed", "");
        }
    }

    @Override protected void onDestroy() {
        destroyed = true;
        main.removeCallbacksAndMessages(null);
        try {
            try {
                if (Build.VERSION.SDK_INT >= 33 && backCallback != null)
                    getOnBackInvokedDispatcher().unregisterOnBackInvokedCallback(backCallback);
                if (dialog != null) dialog.dismiss();
                disposePopup();
            } finally {
                disposeWeb(false);
            }
        } finally {
            MojiangBridge.stopped(this, session);
            trace("destroy", "");
            super.onDestroy();
        }
    }

    private void trace(String event, String details) {
        Log.i(MojiangBridge.TAG, "session=" + session + " event=" + event
                + " elapsed=" + SystemClock.elapsedRealtime() + (details.isEmpty() ? "" : " " + details));
    }
}
