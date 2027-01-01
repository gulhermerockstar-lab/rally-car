package com.rallycar.web;

import android.app.Activity;
import android.app.Application;
import android.content.Context;
import android.content.Intent;
import android.graphics.Color;
import android.graphics.Rect;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.VibrationEffect;
import android.os.Vibrator;
import android.util.Log;
import android.view.KeyEvent;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowManager;
import android.webkit.ConsoleMessage;
import android.webkit.JavascriptInterface;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;
import com.unity3d.player.UnityPlayer;
import java.io.ByteArrayInputStream;
import java.io.IOException;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import org.json.JSONObject;

/**
 * Conta, salas, ligação entre jogadores e trilha no Android. Roda o mesmo online.js do navegador em uma página interna,
 * que vem dentro do aplicativo: por isso quem joga no celular e quem joga no navegador se encontra nas mesmas salas.
 * Com o painel fechado a página fica com um ponto de tamanho, mas continua trabalhando.
 * Chamado por Scripts/Jogo/WebBridge.cs.
 */
public final class RallyWeb {
    // Endereço reservado pelo Google para páginas dentro do aplicativo: nunca sai para a internet.
    private static final String HOST = "appassets.androidplatform.net", PAGE = "https://" + HOST + "/web/app.html";
    private static final String TAG = "RallyWeb";

    private static Activity activity;
    private static WebView web;
    private static boolean loaded, open, watching;
    private static final List<String> waiting = new ArrayList<>();

    private RallyWeb() {}

    public static void start() {
        activity = UnityPlayer.currentActivity;
        activity.runOnUiThread(RallyWeb::build);
    }

    private static void build() {
        if (web != null) return;
        loaded = false;
        try { web = new WebView(activity); }
        catch (Throwable e) { Log.w(TAG, "WebView indisponível: o jogo segue sem o modo online", e); return; }
        WebSettings s = web.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setMediaPlaybackRequiresUserGesture(false);
        s.setAllowFileAccess(false);
        s.setAllowContentAccess(false);
        s.setTextZoom(100);
        web.setBackgroundColor(Color.TRANSPARENT);
        web.addJavascriptInterface(new Bridge(), "RallyAndroid");
        web.setWebViewClient(new Client());
        web.setWebChromeClient(new WebChromeClient() {
            @Override public boolean onConsoleMessage(ConsoleMessage m) {
                Log.i(TAG, m.messageLevel() + " " + m.message() + " (" + m.sourceId() + ":" + m.lineNumber() + ")");
                return true;
            }
        });
        web.setOnKeyListener((v, code, e) -> {
            if (!open || code != KeyEvent.KEYCODE_BACK) return false;
            if (e.getAction() == KeyEvent.ACTION_UP) run("rallyFechar()");
            return true;
        });
        activity.addContentView(web, new FrameLayout.LayoutParams(1, 1));
        web.loadUrl(PAGE);
        if (watching) return;
        watching = true;
        // O teclado cobre metade da tela deitada: a página encolhe para o campo continuar à vista.
        View root = activity.getWindow().getDecorView();
        root.getViewTreeObserver().addOnGlobalLayoutListener(() -> {
            if (!open || web == null) return;
            Rect r = new Rect();
            root.getWindowVisibleDisplayFrame(r);
            int hidden = Math.max(0, root.getHeight() - r.bottom);
            if (Build.VERSION.SDK_INT >= 30 && root.getRootWindowInsets() != null)
                hidden = root.getRootWindowInsets().getInsets(android.view.WindowInsets.Type.ime()).bottom;
            FrameLayout.LayoutParams p = (FrameLayout.LayoutParams) web.getLayoutParams();
            if (hidden < root.getHeight() / 8) hidden = 0;
            if (p.bottomMargin != hidden) { p.bottomMargin = hidden; web.setLayoutParams(p); }
        });
        activity.getApplication().registerActivityLifecycleCallbacks(new Application.ActivityLifecycleCallbacks() {
            @Override public void onActivityPaused(Activity a) { if (a == activity && web != null) web.onPause(); }
            @Override public void onActivityResumed(Activity a) { if (a == activity && web != null) web.onResume(); }
            @Override public void onActivityDestroyed(Activity a) {
                if (a != activity || web == null) return;
                web.destroy(); web = null; open = false;
            }
            @Override public void onActivityCreated(Activity a, Bundle b) {}
            @Override public void onActivityStarted(Activity a) {}
            @Override public void onActivityStopped(Activity a) {}
            @Override public void onActivitySaveInstanceState(Activity a, Bundle b) {}
        });
    }

    private static void run(String code) {
        if (web == null) return;
        if (loaded) web.evaluateJavascript(code, null); else if (waiting.size() < 200) waiting.add(code);
    }

    /** Chama uma função da página com um texto. */
    public static void call(String function, String text) {
        if (activity == null) return;
        final String code = function + "(" + (text == null ? "" : JSONObject.quote(text)) + ")";
        activity.runOnUiThread(() -> run(code));
    }

    public static boolean ready() { return web != null; }

    public static void vibrate(int ms, int force) {
        if (activity == null) return;
        try {
            Vibrator v = (Vibrator) activity.getSystemService(Context.VIBRATOR_SERVICE);
            if (v == null || !v.hasVibrator()) return;
            if (Build.VERSION.SDK_INT >= 26) v.vibrate(VibrationEffect.createOneShot(ms, v.hasAmplitudeControl() ? Math.max(1, Math.min(255, force)) : VibrationEffect.DEFAULT_AMPLITUDE));
            else v.vibrate(ms);
        } catch (Throwable e) { Log.w(TAG, "Sem vibração", e); }
    }

    private static void show(boolean on) {
        if (web == null || open == on) return;
        open = on;
        activity.getWindow().setSoftInputMode(on ? WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE : WindowManager.LayoutParams.SOFT_INPUT_ADJUST_NOTHING);
        int size = on ? ViewGroup.LayoutParams.MATCH_PARENT : 1;
        web.setLayoutParams(new FrameLayout.LayoutParams(size, size));
        web.setFocusable(on);
        web.setFocusableInTouchMode(on);
        if (on) web.requestFocus();
        else {
            android.view.inputmethod.InputMethodManager k = (android.view.inputmethod.InputMethodManager) activity.getSystemService(Context.INPUT_METHOD_SERVICE);
            if (k != null) k.hideSoftInputFromWindow(web.getWindowToken(), 0);
            web.clearFocus();
        }
    }

    /** O que a página pode pedir ao aplicativo. */
    private static final class Bridge {
        @JavascriptInterface public void send(String method, String text) { UnityPlayer.UnitySendMessage("Jogo", method, text == null ? "" : text); }
        @JavascriptInterface public void show(boolean on) { activity.runOnUiThread(() -> RallyWeb.show(on)); }
    }

    private static final class Client extends WebViewClient {
        @Override public WebResourceResponse shouldInterceptRequest(WebView v, WebResourceRequest r) {
            Uri u = r.getUrl();
            if (!HOST.equals(u.getHost())) return null;
            String path = u.getPath() == null ? "" : u.getPath();
            Map<String, String> head = new HashMap<>();
            head.put("Cache-Control", "no-cache");
            try {
                if (path.startsWith("/web/") && !path.contains("..")) {
                    boolean text = !path.endsWith(".mp3") && !path.endsWith(".png");
                    return new WebResourceResponse(mime(path), text ? "utf-8" : null, 200, "OK", head, activity.getAssets().open(path.substring(1)));
                }
            } catch (IOException e) { Log.w(TAG, "Falta " + path); }
            return new WebResourceResponse("text/plain", "utf-8", 404, "Not Found", head, new ByteArrayInputStream(new byte[0]));
        }
        private static String mime(String p) {
            return p.endsWith(".html") ? "text/html" : p.endsWith(".js") ? "text/javascript" : p.endsWith(".css") ? "text/css" : p.endsWith(".mp3") ? "audio/mpeg" : p.endsWith(".png") ? "image/png" : "application/octet-stream";
        }
        // Endereço de fora abre no navegador: nesta página só roda o que veio com o aplicativo.
        @Override public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest r) {
            if (HOST.equals(r.getUrl().getHost())) return false;
            if ("https".equals(r.getUrl().getScheme())) try { activity.startActivity(new Intent(Intent.ACTION_VIEW, r.getUrl())); } catch (Throwable e) { Log.w(TAG, "Nenhum navegador", e); }
            return true;
        }
        @Override public void onPageFinished(WebView v, String url) {
            if (v != web || loaded) return;
            loaded = true;
            for (String c : waiting) v.evaluateJavascript(c, null);
            waiting.clear();
        }
        // O Android encerrou a página por falta de memória: abre outra em vez de fechar o jogo.
        @Override public boolean onRenderProcessGone(WebView v, RenderProcessGoneDetail d) {
            if (v != web) return true;
            boolean was = open;
            ((ViewGroup) v.getParent()).removeView(v);
            v.destroy();
            web = null; open = false;
            build();
            run("rallyPronto()");
            UnityPlayer.UnitySendMessage("Jogo", "OnlineEnd", "");
            if (was) UnityPlayer.UnitySendMessage("Jogo", "PanelClosed", "");
            return true;
        }
    }
}
