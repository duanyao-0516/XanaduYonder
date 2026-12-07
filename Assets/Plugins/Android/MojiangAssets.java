package com.xanaduyonder.mojiang;

import android.content.res.AssetManager;
import android.webkit.WebResourceResponse;
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.Collections;
import java.util.HashMap;
import java.util.Map;
import java.util.Set;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

final class MojiangAssets {
    private static final int MAX_FILE_BYTES = 16 * 1024 * 1024;
    // NSH uses a blank iframe, a generated import map and Blob URLs for the module runtime.
    private static final Map<String, String> HEADERS;
    static {
        Map<String, String> headers = new HashMap<String, String>();
        headers.put("Cache-Control", "no-store");
        headers.put("X-Content-Type-Options", "nosniff");
        headers.put("Referrer-Policy", "no-referrer");
        headers.put("Content-Security-Policy", "default-src 'none'; script-src 'self' blob: 'unsafe-inline' 'wasm-unsafe-eval'; "
                + "style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self' data: blob:; "
                + "media-src 'self' blob: data:; connect-src 'self' blob:; frame-src 'self' about: blob:; "
                + "manifest-src 'self'; worker-src 'none'; base-uri 'self'; form-action 'none'");
        HEADERS = Collections.unmodifiableMap(headers);
    }
    private final AssetManager manager;
    private final Map<String, Entry> entries = new HashMap<>();

    private static final class Entry {
        final String mime;
        final int bytes;
        final byte[] hash;

        Entry(String mime, int bytes, String hash) {
            this.mime = mime;
            this.bytes = bytes;
            this.hash = new byte[32];
            for (int i = 0; i < this.hash.length; i++) {
                this.hash[i] = (byte) Integer.parseInt(hash.substring(i * 2, i * 2 + 2), 16);
            }
        }
    }

    MojiangAssets(AssetManager manager) throws IOException, JSONException {
        this.manager = manager;
        JSONArray files;
        try (InputStream input = manager.open(MojiangAssetPolicy.ROOT + "manifest.json", AssetManager.ACCESS_STREAMING)) {
            files = new JSONObject(readManifest(input)).getJSONArray("files");
        }
        if (files.length() == 0 || files.length() > 4096) throw new IOException("Invalid game file count");
        for (int i = 0; i < files.length(); i++) {
            JSONObject file = files.getJSONObject(i);
            String path = file.getString("path");
            String mime = file.getString("mime");
            String sha256 = file.getString("sha256");
            Object bytes = file.get("bytes");
            if (!MojiangAssetPolicy.validRelativePath(path) || !mime.equals(MojiangAssetPolicy.mimeFor(path))
                    || !sha256.matches("[a-f0-9]{64}") || entries.containsKey(path)
                    || !(bytes instanceof Integer) || (int) bytes <= 0 || (int) bytes > MAX_FILE_BYTES) {
                throw new IOException("Invalid game file entry");
            }
            entries.put(path, new Entry(mime, (int) bytes, sha256));
        }
        if (!entries.containsKey("index.html")) throw new IOException("Missing game entry page");
    }

    Set<String> paths() {
        return Collections.unmodifiableSet(entries.keySet());
    }

    WebResourceResponse load(String path) throws IOException {
        Entry entry = entries.get(path);
        if (entry == null) return denied();
        byte[] data = new byte[entry.bytes];
        try (InputStream input = manager.open(MojiangAssetPolicy.ROOT + path, AssetManager.ACCESS_STREAMING)) {
            int position = 0;
            while (position < data.length) {
                int count = input.read(data, position, data.length - position);
                if (count <= 0) throw new IOException("Game file shorter than declared: " + path);
                position += count;
            }
            if (input.read() != -1) throw new IOException("Game file longer than declared: " + path);
        }
        if (!MessageDigest.isEqual(entry.hash, digest(data))) throw new IOException("Game file changed: " + path);
        String charset = entry.mime.startsWith("text/") || entry.mime.endsWith("javascript")
                || entry.mime.endsWith("json") ? "UTF-8" : null;
        return new WebResourceResponse(entry.mime, charset, 200, "OK", HEADERS, new ByteArrayInputStream(data));
    }

    static WebResourceResponse denied() {
        return new WebResourceResponse("text/plain", "UTF-8", 403, "Forbidden",
                Collections.singletonMap("Cache-Control", "no-store"), new ByteArrayInputStream(new byte[0]));
    }

    private static String readManifest(InputStream input) throws IOException {
        final int limit = 1024 * 1024;
        ByteArrayOutputStream data = new ByteArrayOutputStream();
        byte[] buffer = new byte[8192];
        int count;
        while ((count = input.read(buffer)) != -1) {
            if (count > limit - data.size()) throw new IOException("Game asset manifest too large");
            data.write(buffer, 0, count);
        }
        return data.toString(StandardCharsets.UTF_8.name());
    }

    private static byte[] digest(byte[] data) throws IOException {
        try {
            return MessageDigest.getInstance("SHA-256").digest(data);
        } catch (NoSuchAlgorithmException error) {
            throw new IOException("SHA-256 not available", error);
        }
    }
}
