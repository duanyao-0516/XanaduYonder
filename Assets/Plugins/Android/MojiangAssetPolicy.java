package com.xanaduyonder.mojiang;

import java.net.URI;
import java.net.URISyntaxException;
import java.util.Set;

final class MojiangAssetPolicy {
    static final String ROOT = "mojiang/";
    static final String ORIGIN = "https://mojiang.xanaduyonder.invalid";
    static final String PREFIX = "/assets/" + ROOT;
    static final String ENTRY = ORIGIN + PREFIX + "index.html";
    private static final String UPSTREAM = "https://github.com/huacnlee/mahjong";

    private MojiangAssetPolicy() { }

    static boolean validRelativePath(String path) {
        if (path == null || path.length() > 256 || !path.matches("[A-Za-z0-9][A-Za-z0-9._/-]*")) return false;
        for (String part : path.split("/", -1)) {
            if (part.isEmpty() || part.equals(".") || part.equals("..")) return false;
        }
        return true;
    }

    static String pathFor(String url, String method, Set<String> files) {
        String path = localPath(url, false);
        if (!"GET".equals(method) || path == null || !files.contains(path)) return null;
        return path;
    }

    static boolean allowsPageNavigation(String url, boolean mainFrame, String method) {
        if (!"GET".equals(method) || url == null) return false;
        if (mainFrame) return "index.html".equals(localPath(url, true));
        // The browser runtime mounts its import map and ES modules in a same-origin blank iframe.
        return "about:blank".equals(url);
    }

    static boolean isLocalAddress(String url) {
        return localPath(url, true) != null;
    }

    private static String localPath(String url, boolean allowFragment) {
        if (url == null || !url.startsWith(ORIGIN + PREFIX) || url.length() > 1024) return null;
        try {
            URI uri = new URI(url);
            if (uri.getRawQuery() != null || (!allowFragment && uri.getRawFragment() != null)) return null;
            String path = uri.getRawPath().substring(PREFIX.length());
            return validRelativePath(path) ? path : null;
        } catch (URISyntaxException error) {
            return null;
        }
    }

    static boolean upstreamLink(String url) {
        return UPSTREAM.equals(url) || (UPSTREAM + "/releases").equals(url)
                || (UPSTREAM + "/releases/latest").equals(url);
    }

    static String mimeFor(String path) {
        switch (path.substring(path.lastIndexOf('.') + 1)) {
            case "html": return "text/html";
            case "js": return "application/javascript";
            case "css": return "text/css";
            case "json": return "application/json";
            case "webmanifest": return "application/manifest+json";
            case "wasm": return "application/wasm";
            case "m4a": return "audio/mp4";
            case "png": return "image/png";
            case "bin": return "application/octet-stream";
            case "txt": return "text/plain";
            default: return null;
        }
    }
}
