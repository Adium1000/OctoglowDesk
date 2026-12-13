// Spotify user authorization and playback polling.
// The clock communicates with Spotify directly; Octoglow Connect is not needed.
#pragma once
#include "spotify_ca.h"
#include <mbedtls/base64.h>
#include <esp_system.h>

static constexpr char SP_REDIRECT[] = "http://127.0.0.1:8888/callback";
static constexpr uint32_t SP_POLL_MS = 5000;
static constexpr size_t SP_TOKEN_CAP = 1024;

struct SpotifyRequest {
  char client[65], secret[65], refresh[SP_TOKEN_CAP], access[SP_TOKEN_CAP], code[1024];
  char cachedUri[80];
  char likeUri[80];
  uint32_t cachedAt;
  uint32_t likedRetryAt;
  bool cachedLiked, checkLiked, libraryGranted, writeGranted;
  uint32_t accessUntil, revision;
  bool exchange;
};
struct SpotifyResult {
  char access[SP_TOKEN_CAP], refresh[SP_TOKEN_CAP], artist[128], title[160];
  char trackUri[80];
  uint32_t likedAt;
  uint32_t likedRetryMs;
  bool liked, likedChecked, libraryGranted, writeGranted, likeSaved;
  uint32_t revision, expiresIn, retryMs;
  uint8_t status; // 1=playing, 2=idle, 3=transient, 4=reauthorize, 5=bad credentials
  bool refreshed, exchange;
};

static char spClient[65] = {}, spSecret[65] = {}, spRefresh[SP_TOKEN_CAP] = {};
static char spDraftClient[65] = {}, spDraftSecret[65] = {}, spLikedUri[80] = {};
static char spAccess[SP_TOKEN_CAP] = {}, spNonce[33] = {};
static uint32_t spAccessUntil = 0, spNonceAt = 0, spNextPoll = 0, spRevision = 1;
static uint32_t spLikedAt = 0, spLikedRetryAt = 0;
static bool spLibraryGranted = false, spWriteGranted = false, spLiked = false;
static uint8_t spAttempt = 0; // 0=none, 1=exchanging, 2=saved, 3=failed.
static uint8_t spStatus = 0; // 0=not configured, 1=checking, 2=connected, 3=attention
static bool spNeedsAuth = false;
static char spCurrentUri[80] = {}, spPendingLike[80] = {};
static std::atomic<bool> spLikeQueued(false);
static portMUX_TYPE spLikeMux = portMUX_INITIALIZER_UNLOCKED;
static bool spotifyTouchLike() {
  if (!npTapLike || !spWriteGranted || npSelectedSource != 1 || !npSpotifySource.active) return false;
  portENTER_CRITICAL(&spLikeMux);
  bool available = spCurrentUri[0] != 0;
  if (available) { strlcpy(spPendingLike, spCurrentUri, sizeof(spPendingLike)); spLikeQueued.store(true); }
  portEXIT_CRITICAL(&spLikeMux);
  return available;
}
static std::atomic<bool> spBusy(false), spReady(false);
static SpotifyRequest spRequest;
static SpotifyResult spResult;

static bool spSavePrivate(const char* client, const char* secret, const char* refresh, bool libraryGranted, bool writeGranted) {
  if (spResetting.load() || !spStorageMutex || xSemaphoreTake(spStorageMutex, pdMS_TO_TICKS(10000)) != pdTRUE) return false;
  if (spResetting.load()) { xSemaphoreGive(spStorageMutex); return false; }
  nvs_handle_t nvs = 0;
  if (nvs_open("spotify", NVS_READWRITE, &nvs) != ESP_OK) { xSemaphoreGive(spStorageMutex); return false; }
  esp_err_t e = nvs_set_str(nvs, "client", client);
  if (e == ESP_OK) e = nvs_set_str(nvs, "secret", secret);
  if (e == ESP_OK) e = nvs_set_str(nvs, "refresh", refresh);
  if (e == ESP_OK) e = nvs_set_u8(nvs, "library", libraryGranted ? 1 : 0);
  if (e == ESP_OK) e = nvs_set_u8(nvs, "libwrite", writeGranted ? 1 : 0);
  if (e == ESP_OK) e = nvs_commit(nvs);
  nvs_close(nvs);
  xSemaphoreGive(spStorageMutex);
  return e == ESP_OK;
}
static void spLoadPrivate() {
  spStorageMutex = xSemaphoreCreateMutex();
  if (!spStorageMutex) { spStatus = 3; return; }
  Preferences p;
  if (!p.begin("spotify", true)) return;
  p.getString("client", spClient, sizeof(spClient));
  p.getString("secret", spSecret, sizeof(spSecret));
  p.getString("refresh", spRefresh, sizeof(spRefresh));
  spLibraryGranted = p.getBool("library", false);
  spWriteGranted = p.getBool("libwrite", false);
  p.end();
  spStatus = *spRefresh ? 1 : 0;
}
static bool spCredentialValid(const String& v) {
  if (v.length() != 32) return false;
  for (size_t i = 0; i < v.length(); ++i)
    if (!isxdigit((unsigned char)v[i])) return false;
  return true;
}
static String spBasic(const char* client, const char* secret) {
  String raw = String(client) + ":" + secret;
  unsigned char out[192]; size_t written = 0;
  if (mbedtls_base64_encode(out, sizeof(out), &written, (const unsigned char*)raw.c_str(), raw.length()) != 0) return String();
  out[written] = 0;
  return String((const char*)out);
}
static int spTokenRequest(const SpotifyRequest& req, SpotifyResult& result) {
  WiFiClientSecure tls; tls.setCACert(SPOTIFY_CA_PEM);
  HTTPClient http; if (!http.begin(tls, "https://accounts.spotify.com/api/token")) return -1;
  http.setConnectTimeout(5000);
  http.setTimeout(8000);
  const char* responseHeaders[] = {"Retry-After"}; http.collectHeaders(responseHeaders, 1);
  http.addHeader("Content-Type", "application/x-www-form-urlencoded");
  http.addHeader("Authorization", "Basic " + spBasic(req.client, req.secret));
  String form = req.exchange ? "grant_type=authorization_code&code=" + urlEncode(String(req.code)) + "&redirect_uri=" + urlEncode(String(SP_REDIRECT))
                             : "grant_type=refresh_token&refresh_token=" + urlEncode(String(req.refresh));
  int status = http.POST(form);
  String body = status > 0 ? http.getString() : String();
  if (status == 429) {
    long retry = http.header("Retry-After").toInt();
    result.retryMs = (uint32_t)constrain(retry > 0 ? retry : 30L, 5L, 86400L) * 1000UL;
  }
  http.end();
  if (status != 200) {
    if (status == 400 && body.indexOf("invalid_grant") >= 0) return -2;
    if (status == 401 || (status == 400 && body.indexOf("invalid_client") >= 0)) return -3;
    return -1;
  }
  DynamicJsonDocument doc(4096);
  if (deserializeJson(doc, body)) return -1;
  const char* access = doc["access_token"] | "";
  const char* refresh = doc["refresh_token"] | "";
  unsigned expires = doc["expires_in"] | 0;
  if (!*access || strlen(access) >= sizeof(result.access) || expires < 60 ||
      (req.exchange && !*refresh) || strlen(refresh) >= sizeof(result.refresh)) return -1;
  strlcpy(result.access, access, sizeof(result.access));
  if (*refresh) strlcpy(result.refresh, refresh, sizeof(result.refresh));
  result.expiresIn = min(expires, 86400u);
  if (req.exchange) {
    String scopes = doc["scope"] | "";
    result.libraryGranted = (" " + scopes + " ").indexOf(" user-library-read ") >= 0;
    result.writeGranted = (" " + scopes + " ").indexOf(" user-library-modify ") >= 0;
  } else { result.libraryGranted = req.libraryGranted; result.writeGranted = req.writeGranted; }
  result.refreshed = true;
  return 0;
}
static uint8_t spReadPlayback(SpotifyResult& result) {
  WiFiClientSecure tls; tls.setCACert(SPOTIFY_CA_PEM);
  HTTPClient http;
  if (!http.begin(tls, "https://api.spotify.com/v1/me/player/currently-playing")) return 3;
  http.setConnectTimeout(5000);
  http.setTimeout(8000);
  const char* headers[] = {"Retry-After"}; http.collectHeaders(headers, 1);
  http.addHeader("Authorization", String("Bearer ") + result.access);
  int status = http.GET();
  uint8_t outcome = 3;
  if (status == 204) outcome = 2;
  else if (status == 200) {
    String body = http.getString();
    DynamicJsonDocument filter(512); filter["is_playing"] = true; filter["item"]["name"] = true; filter["item"]["uri"] = true; filter["item"]["artists"][0]["name"] = true;
    DynamicJsonDocument doc(3072);
    if (!deserializeJson(doc, body, DeserializationOption::Filter(filter))) {
      bool playing = doc["is_playing"] | false;
      const char* title = doc["item"]["name"] | "";
      const char* artist = doc["item"]["artists"][0]["name"] | "";
      if (playing && *title) {
        strlcpy(result.title, title, sizeof(result.title));
        strlcpy(result.artist, artist, sizeof(result.artist));
        strlcpy(result.trackUri, doc["item"]["uri"] | "", sizeof(result.trackUri));
        outcome = 1;
      } else outcome = 2;
    }
  } else if (status == 401) outcome = 4;
  else if (status == 403) outcome = 5;
  else if (status == 429) {
    long retry = http.header("Retry-After").toInt();
    result.retryMs = (uint32_t)constrain(retry > 0 ? retry : 30L, 5L, 86400L) * 1000UL;
  }
  http.end();
  return outcome;
}
// Reuse a recent answer; a failed check never interrupts playback and is
// retried after the same short cache period rather than on every poll.
static void spReadLiked(const SpotifyRequest& req, SpotifyResult& result) {
  if (!req.checkLiked || !result.libraryGranted || strncmp(result.trackUri, "spotify:track:", 14) != 0) return;
  const char* id = result.trackUri + 14;
  if (!*id) return;
  for (const char* p = id; *p; ++p) if (!isalnum((unsigned char)*p)) return;
  if (!strcmp(req.cachedUri, result.trackUri) && (uint32_t)(millis() - req.cachedAt) < 30000UL) {
    result.liked = req.cachedLiked; result.likedAt = req.cachedAt; result.likedChecked = true; return;
  }
  if (req.likedRetryAt && (int32_t)(millis() - req.likedRetryAt) < 0) {
    if (!strcmp(req.cachedUri, result.trackUri) && req.cachedAt) { result.liked = req.cachedLiked; result.likedAt = req.cachedAt; result.likedChecked = true; }
    return;
  }
  result.likedAt = millis(); result.likedChecked = true; result.liked = false;
  WiFiClientSecure tls; tls.setCACert(SPOTIFY_CA_PEM);
  HTTPClient http; if (!http.begin(tls, "https://api.spotify.com/v1/me/library/contains?uris=" + urlEncode(String(result.trackUri)))) return;
  // Liked status is optional; do not hold a track update for a slow library API.
  http.setConnectTimeout(2000); http.setTimeout(2500);
  const char* headers[] = {"Retry-After"}; http.collectHeaders(headers, 1);
  http.addHeader("Authorization", String("Bearer ") + result.access);
  int status = http.GET();
  if (status == 200) { DynamicJsonDocument doc(128); if (!deserializeJson(doc, http.getString()) && doc[0].is<bool>()) result.liked = doc[0].as<bool>(); }
  else if (status == 429) { long retry = http.header("Retry-After").toInt(); result.likedRetryMs = (uint32_t)constrain(retry > 0 ? retry : 30L, 5L, 86400L) * 1000UL; }
  http.end();
}
static void spWorker(void*) {
  const SpotifyRequest& req = spRequest;
  SpotifyResult& result = spResult;
  result.revision = req.revision;
  result.exchange = req.exchange;
  result.libraryGranted = req.libraryGranted;
  result.writeGranted = req.writeGranted;
  result.status = 3; result.retryMs = 12000;
  if (WiFi.status() != WL_CONNECTED || !TIME_LOOKS_VALID(time(nullptr))) goto done;
  if (req.exchange || !req.access[0] || (int32_t)(millis() - req.accessUntil) >= 0) {
    int tokenStatus = spTokenRequest(req, result);
    if (tokenStatus != 0) { result.status = tokenStatus == -2 ? 4 : tokenStatus == -3 ? 5 : 3; goto done; }
  } else strlcpy(result.access, req.access, sizeof(result.access));
  result.status = spReadPlayback(result);
  // Spotify may revoke an access token before its advertised expiry. Refresh
  // once and retry, instead of asking the user to sign in unnecessarily.
  if (result.status == 4 && !result.refreshed && req.refresh[0]) {
    int tokenStatus = spTokenRequest(req, result);
    result.status = tokenStatus == 0 ? spReadPlayback(result) : tokenStatus == -2 ? 4 : tokenStatus == -3 ? 5 : 3;
  }
  if (result.status == 1 && req.likeUri[0] && !strcmp(req.likeUri, result.trackUri) && strncmp(req.likeUri, "spotify:track:", 14) == 0) {
    WiFiClientSecure tls; tls.setCACert(SPOTIFY_CA_PEM);
    HTTPClient http;
    if (http.begin(tls, "https://api.spotify.com/v1/me/library?uris=" + urlEncode(String(req.likeUri)))) {
      http.setConnectTimeout(2000); http.setTimeout(2500);
      http.addHeader("Authorization", String("Bearer ") + result.access);
      int status = http.PUT("");
      result.likeSaved = status == 200;
      http.end();
    }
  }
  if (result.status == 1) {
    if (result.likeSaved && !strcmp(req.likeUri, result.trackUri)) { result.liked = true; result.likedChecked = true; result.likedAt = millis(); }
    else spReadLiked(req, result);
  }
done:
  spReady.store(true); spBusy.store(false); vTaskDelete(nullptr);
}
static bool spLaunch(bool exchange, const String& code = String()) {
  if (spBusy.load() || spReady.load() || backgroundFetchInFlight || weatherSearchNetworkBusy.load()) return false;
  memset(&spRequest, 0, sizeof(spRequest)); memset(&spResult, 0, sizeof(spResult));
  strlcpy(spRequest.client, exchange ? spDraftClient : spClient, sizeof(spRequest.client));
  strlcpy(spRequest.secret, exchange ? spDraftSecret : spSecret, sizeof(spRequest.secret));
  strlcpy(spRequest.refresh, spRefresh, sizeof(spRequest.refresh)); strlcpy(spRequest.access, spAccess, sizeof(spRequest.access));
  strlcpy(spRequest.cachedUri, spLikedUri, sizeof(spRequest.cachedUri)); spRequest.cachedAt = spLikedAt;
  portENTER_CRITICAL(&spLikeMux);
  if (!exchange) { strlcpy(spRequest.likeUri, spPendingLike, sizeof(spRequest.likeUri)); spPendingLike[0] = 0; spLikeQueued.store(false); }
  portEXIT_CRITICAL(&spLikeMux);
  spRequest.likedRetryAt = spLikedRetryAt;
  spRequest.cachedLiked = spLiked; spRequest.checkLiked = npShowLiked; spRequest.libraryGranted = spLibraryGranted;
  spRequest.writeGranted = spWriteGranted;
  if (exchange) { spRequest.cachedUri[0] = 0; spRequest.cachedAt = 0; spRequest.cachedLiked = false; spRequest.likedRetryAt = 0; }
  code.toCharArray(spRequest.code, sizeof(spRequest.code));
  spRequest.exchange = exchange; spRequest.revision = spRevision; spRequest.accessUntil = spAccessUntil;
  backgroundFetchInFlight = true; spBusy.store(true); spStatus = 1;
  if (xTaskCreatePinnedToCore(spWorker, "spotify", 16384, nullptr, 1, nullptr, 0) != pdPASS) {
    portENTER_CRITICAL(&spLikeMux);
    if (spRequest.likeUri[0] && !spPendingLike[0]) { strlcpy(spPendingLike, spRequest.likeUri, sizeof(spPendingLike)); spLikeQueued.store(true); }
    portEXIT_CRITICAL(&spLikeMux);
    spBusy.store(false); backgroundFetchInFlight = false; spStatus = 3; return false;
  }
  return true;
}
static void spotifyTick() {
  if (spResetting.load()) return;
  if (spReady.load() && !spBusy.load()) {
    spReady.store(false); backgroundFetchInFlight = false;
    // New credentials are committed only after a successful exchange. A
    // cancelled or superseded attempt cannot replace the existing account.
    if (spResult.refreshed && spResult.revision == spRevision) {
      bool saved = true;
      if (spResult.exchange) {
        saved = spSavePrivate(spRequest.client, spRequest.secret, spResult.refresh, spResult.libraryGranted, spResult.writeGranted);
        if (saved) {
          strlcpy(spClient, spRequest.client, sizeof(spClient)); strlcpy(spSecret, spRequest.secret, sizeof(spSecret));
          strlcpy(spRefresh, spResult.refresh, sizeof(spRefresh)); spLibraryGranted = spResult.libraryGranted; spWriteGranted = spResult.writeGranted;
          spLikedUri[0] = 0; spLikedAt = 0; spLikedRetryAt = 0; spAttempt = 2;
        }
      } else if (spResult.refresh[0] && strcmp(spRefresh, spResult.refresh)) {
        saved = spSavePrivate(spClient, spSecret, spResult.refresh, spLibraryGranted, spWriteGranted);
        if (saved) strlcpy(spRefresh, spResult.refresh, sizeof(spRefresh));
      }
      if (saved) { strlcpy(spAccess, spResult.access, sizeof(spAccess)); spAccessUntil = millis() + (spResult.expiresIn - 45) * 1000UL; }
      else { spResult.status = 3; if (spResult.exchange) spAttempt = 3; }
    } else if (spResult.exchange && spResult.revision == spRevision) spAttempt = 3;
    if (spResult.revision != spRevision) {
      spStatus = *spRefresh && !spNeedsAuth ? 1 : 0;
      spNextPoll = millis();
    } else {
      if (spResult.status == 1 || spResult.status == 2) {
        spStatus = 2; spNeedsAuth = false; spNextPoll = millis() + SP_POLL_MS;
        npSpotifySource.active = spResult.status == 1;
        portENTER_CRITICAL(&spLikeMux);
        strlcpy(spCurrentUri, npSpotifySource.active ? spResult.trackUri : "", sizeof(spCurrentUri));
        portEXIT_CRITICAL(&spLikeMux);
        if (npSpotifySource.active) {
          strlcpy(npSpotifySource.artist, spResult.artist, sizeof(npSpotifySource.artist));
          strlcpy(npSpotifySource.title, spResult.title, sizeof(npSpotifySource.title));
          npSpotifySource.updated = millis(); npSpotifySource.video = false; npSpotifySource.paused = false;
          if (spResult.likedRetryMs) spLikedRetryAt = millis() + spResult.likedRetryMs;
          if (spResult.likedChecked) { strlcpy(spLikedUri, spResult.trackUri, sizeof(spLikedUri)); spLikedAt = spResult.likedAt; spLiked = spResult.liked; }
          npSpotifySource.liked = spResult.likedChecked && spResult.liked;
          noteActivity();
        }
        reconcileNowPlayingSources();
      } else {
        spStatus = 3; spNextPoll = millis() + (spResult.status == 5 ? 300000UL : spResult.retryMs);
        if (spResult.status == 4) {
          if (!spResult.exchange) {
            spNeedsAuth = true; spAccess[0] = 0;
            npSpotifySource.active = false;
            reconcileNowPlayingSources();
            // A revoked or expired refresh token is no longer useful.
            if (spSavePrivate(spClient, spSecret, "", false, false)) { spRefresh[0] = 0; spLibraryGranted = false; spWriteGranted = false; }
          } else if (!spRefresh[0]) spNeedsAuth = true;
        }
      }
    }
    // The request is no longer needed; do not retain authorization codes or
    // another copy of the user's secret in the background task's buffer.
    if (spResult.exchange && spResult.revision == spRevision) { memset(spDraftClient, 0, sizeof(spDraftClient)); memset(spDraftSecret, 0, sizeof(spDraftSecret)); }
    memset(&spRequest, 0, sizeof(spRequest));
    memset(&spResult, 0, sizeof(spResult));
  }
  reconcileNowPlayingSources();
  if (*spRefresh && !spNeedsAuth && !spBusy.load() && !spReady.load() &&
      ((int32_t)(millis() - spNextPoll) >= 0 || spLikeQueued.load()) && WiFi.status() == WL_CONNECTED) {
    if (!spLaunch(false)) spNextPoll = millis() + 500;
  }
}
static void handleSpotifyState() {
  if (!checkAuth()) return;
  String j = "{\"mode\":" + String(npSourceMode) + ",\"clientId\":\"" + jsonEscape(String(spClient)) +
    "\",\"hasSecret\":" + String(*spSecret ? "true" : "false") + ",\"authorized\":" + String(*spRefresh && !spNeedsAuth ? "true" : "false") +
    ",\"status\":" + String(WiFi.status() != WL_CONNECTED && spStatus == 2 ? 3 : spStatus) + ",\"busy\":" + String(spBusy.load() ? "true" : "false") +
    ",\"showLiked\":" + String(npShowLiked ? "true" : "false") + ",\"tapLike\":" + String(npTapLike ? "true" : "false") + ",\"tapLikeAuthorized\":" + String(spWriteGranted ? "true" : "false") + ",\"likedAuthorized\":" + String(spLibraryGranted ? "true" : "false") + ",\"attempt\":" + String(spAttempt) + "}";
  server.send(200, "application/json", j);
}
static void handleSpotifySettings() {
  if (!checkAuth()) return;
  if (server.hasArg("mode")) {
    String value = server.arg("mode");
    if (value != "0" && value != "1") { server.send(400, "text/plain", "Invalid source"); return; }
    int mode = value.toInt();
    if (npSourceMode != mode) {
      npSourceMode = mode; reconcileNowPlayingSources();
      saveSettingsDeferred();
    }
  }
  if (server.hasArg("showLiked")) {
    String value = server.arg("showLiked"); if (value != "0" && value != "1") { server.send(400, "text/plain", "Invalid setting"); return; }
    npShowLiked = value == "1"; spLikedAt = 0; spNextPoll = millis(); saveSettingsDeferred(); requestDisplayOp(DISPLAY_OP_REFRESH_VISIBLE);
  }
  if (server.hasArg("tapLike")) {
    String v = server.arg("tapLike"); if (v != "0" && v != "1") { server.send(400, "text/plain", "Invalid setting"); return; }
    npTapLike = v == "1"; saveSettingsDeferred();
  }
  if (server.hasArg("client")) {
    if (spBusy.load() || spReady.load()) { server.send(409, "text/plain", "Busy"); return; }
    String client = server.arg("client"), secret = server.arg("secret"); client.trim(); secret.trim();
    if (!spCredentialValid(client) || (secret.length() && !spCredentialValid(secret)) || (!secret.length() && (client != spClient || !*spSecret))) {
      server.send(400, "text/plain", "Invalid client credentials"); return;
    }
    if (!secret.length()) secret = spSecret;
    bool changed = client != spClient || secret != spSecret;
    if (!spSavePrivate(client.c_str(), secret.c_str(), changed ? "" : spRefresh, changed ? false : spLibraryGranted, changed ? false : spWriteGranted)) { server.send(500, "text/plain", "Could not save credentials"); return; }
    client.toCharArray(spClient, sizeof(spClient)); secret.toCharArray(spSecret, sizeof(spSecret));
    if (changed) { spRefresh[0] = spAccess[0] = 0; spNeedsAuth = false; spLibraryGranted = false; spWriteGranted = false; spStatus = 0; ++spRevision; npSpotifySource.active = false; reconcileNowPlayingSources(); }
  }
  server.send(200, "application/json", "{\"ok\":true}");
}
// Credentials are only returned to an authenticated session and never as part
// of state, backups or a URL. The user can explicitly reveal the saved secret.
static void handleSpotifyCredentials() {
  if (!checkAuth()) return;
  server.sendHeader("Cache-Control", "no-store");
  server.send(200, "application/json", "{\"clientId\":\"" + jsonEscape(String(spClient)) + "\",\"secret\":\"" + jsonEscape(String(spSecret)) + "\"}");
}
static void handleSpotifyAuthorize() {
  if (!checkAuth()) return;
  if ((spBusy.load() || spReady.load()) && spRequest.exchange) { server.send(409, "text/plain", "Busy"); return; }
  String client = server.hasArg("client") ? server.arg("client") : String(spClient);
  String secret = server.hasArg("secret") ? server.arg("secret") : String(spSecret);
  client.trim(); secret.trim();
  if (!spCredentialValid(client) || !spCredentialValid(secret)) { server.send(400, "text/plain", "Credentials required"); return; }
  client.toCharArray(spDraftClient, sizeof(spDraftClient)); secret.toCharArray(spDraftSecret, sizeof(spDraftSecret)); spAttempt = 0;
  static const char hex[] = "0123456789abcdef";
  for (int i = 0; i < 16; ++i) { uint8_t r = (uint8_t)esp_random(); spNonce[2*i] = hex[r >> 4]; spNonce[2*i+1] = hex[r & 15]; }
  spNonce[32] = 0; spNonceAt = millis();
  String url = "https://accounts.spotify.com/authorize?response_type=code&client_id=" + String(spDraftClient) +
    "&scope=user-read-currently-playing%20user-library-read%20user-library-modify&redirect_uri=" + urlEncode(String(SP_REDIRECT)) + "&state=" + spNonce;
  server.send(200, "application/json", "{\"url\":\"" + jsonEscape(url) + "\"}");
}
static void handleSpotifyCallback() {
  if (!checkAuth()) return;
  String state = server.arg("state"), code = server.arg("code");
  if (!spNonce[0] || (uint32_t)(millis() - spNonceAt) > 600000 || state != spNonce || code.length() == 0 || code.length() >= sizeof(spRequest.code)) {
    server.send(400, "text/plain", "Authorization expired or invalid"); return;
  }
  if (!spLaunch(true, code)) { server.send(503, "text/plain", "Busy"); return; }
  spNonce[0] = 0; spAttempt = 1;
  server.send(202, "application/json", "{\"ok\":true}");
}
static void handleSpotifyCancel() {
  if (!checkAuth()) return;
  if ((spBusy.load() || spReady.load()) && spRequest.exchange) ++spRevision;
  spAttempt = 0; spNonce[0] = 0; memset(spDraftClient, 0, sizeof(spDraftClient)); memset(spDraftSecret, 0, sizeof(spDraftSecret));
  server.send(200, "application/json", "{\"ok\":true}");
}
