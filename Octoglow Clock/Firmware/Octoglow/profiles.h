// Profiles are bounded snapshots of presentation settings, never credentials.
// The format is versioned and checked before it can modify the running clock.
static constexpr int PROFILE_ICON_COUNT = 24;
static constexpr int PROFILE_MAX = 6; // One default and at most five additional profiles.
static constexpr uint32_t PROFILE_MAGIC = 0x4f435031;
struct ProfileItem { uint8_t id, enabled, order, pad; uint16_t duration; };
struct ClockProfile {
  uint32_t magic;
  char name[65];
  uint8_t icon, brightness, buzzer, buzzerVolume;
  uint8_t categoryVolume[4], priorityRecent, nowPlayingPriority, categoryMask, group;
  uint8_t categoryIcons[4];
  char categorySounds[4][16];
  char eventSounds[9][16];
  uint16_t hidden;
  uint32_t priorityHidden, priorityEnabled;
  uint8_t priorityOrder[NUM_PRIORITY_IDS];
  ProfileItem tiles[NUM_ITEMS];
  uint32_t checksum;
};

static uint32_t profileHash(const ClockProfile& p) {
  const uint8_t* bytes = reinterpret_cast<const uint8_t*>(&p);
  uint32_t h = 2166136261u;
  for (size_t i = 0; i < offsetof(ClockProfile, checksum); ++i) h = (h ^ bytes[i]) * 16777619u;
  return h;
}

static bool* profilePrioritySwitch(int id) {
  switch (id) {
    case PRIORITY_ID_NOTIF: return &notifEnabled;
    case PRIORITY_ID_ETS2: return &ets2Enabled;
    case PRIORITY_ID_WEB: return &webAccessEnabled;
    case PRIORITY_ID_VOICEMEETER: return &voicemeeterEnabled;
    case PRIORITY_ID_BROWSER_DOWNLOADS: return &browserDownloadsEnabled;
    case PRIORITY_ID_OBS: return &obsEnabled;
    case PRIORITY_ID_LOW_BATTERY: return &lowBatteryEnabled;
    case PRIORITY_ID_BEAMNG: return &beamngEnabled;
    case PRIORITY_ID_ASSETTO: return &assettoEnabled;
    case PRIORITY_ID_QBIT: return &qbitEnabled;
    case PRIORITY_ID_BAMBU: return &bambuEnabled;
    case PRIORITY_ID_GAMEFPS: return &gameFpsEnabled;
    case PRIORITY_ID_NFSU2: return &nfsu2Enabled;
    case PRIORITY_ID_NFSMW: return &nfsmwEnabled;
    case PRIORITY_ID_NFSC: return &nfscEnabled;
    case PRIORITY_ID_VOLUME: return &volumeEnabled;
    default: return nullptr;
  }
}

static char* profileEventSound(int index) {
  char* sounds[] = {eventSoundTile, eventSoundWifi, eventSoundNotif, eventSoundWeb,
                    eventSoundEts2, eventSoundTouch, eventSoundTimer,
                    eventSoundPomoBreak, eventSoundPomoWork};
  return sounds[index];
}

static void captureProfile(ClockProfile& p) {
  memset(&p, 0, sizeof(p));
  p.magic = PROFILE_MAGIC;
  p.brightness = curBrightness; p.buzzer = buzzerOn; p.buzzerVolume = buzzerVolume;
  p.categoryVolume[0] = buzzVolNotif; p.categoryVolume[1] = buzzVolAuto;
  p.categoryVolume[2] = buzzVolAlarm; p.categoryVolume[3] = buzzVolTouch;
  p.priorityRecent = priorityRecentMode; p.nowPlayingPriority = nowPlayingIsPriority;
  p.categoryMask = notifCategoryMask; p.group = notifGroupSources;
  memcpy(p.categoryIcons, notifCategoryIcon, sizeof(p.categoryIcons));
  memcpy(p.categorySounds, notifCategorySound, sizeof(p.categorySounds));
  for (int i = 0; i < 9; ++i) memcpy(p.eventSounds[i], profileEventSound(i), 16);
  p.hidden = tileHiddenMask; p.priorityHidden = prioHiddenMask;
  for (int i = 0; i < NUM_PRIORITY_IDS; ++i) {
    p.priorityOrder[i] = priorityOrder[i];
    bool* flag = profilePrioritySwitch(i);
    if (flag && *flag) p.priorityEnabled |= (1u << i);
  }
  for (int i = 0; i < NUM_ITEMS; ++i) {
    p.tiles[i] = {items[i].id, (uint8_t)items[i].enabled, items[i].order, 0, items[i].durationSec};
  }
}

static bool profileValid(const ClockProfile& p) {
  if (p.magic != PROFILE_MAGIC || p.checksum != profileHash(p) ||
      !memchr(p.name, 0, sizeof(p.name)) || !p.name[0] || p.icon >= PROFILE_ICON_COUNT ||
      p.brightness > 16 || p.buzzer > 1 || p.buzzerVolume > 100 ||
      p.priorityRecent > 1 || p.nowPlayingPriority > 1 || p.categoryMask > 15 || p.group > 1) return false;
  for (int i = 0; i < 4; ++i) {
    if (p.categoryVolume[i] > 100 || p.categoryIcons[i] > ICON_CATALOG_COUNT ||
        !memchr(p.categorySounds[i], 0, 16) || !notifSoundValid(p.categorySounds[i])) return false;
  }
  for (int i = 0; i < 9; ++i)
    if (!memchr(p.eventSounds[i], 0, 16) || !notifSoundValid(p.eventSounds[i])) return false;
  uint32_t seenPriority = 0, seenTiles = 0, seenOrder = 0;
  for (int i = 0; i < NUM_PRIORITY_IDS; ++i) {
    int id = p.priorityOrder[i];
    if (id >= NUM_PRIORITY_IDS || (seenPriority & (1u << id))) return false;
    seenPriority |= (1u << id);
  }
  for (int i = 0; i < NUM_ITEMS; ++i) {
    const ProfileItem& tile = p.tiles[i];
    if (tile.id > ITEM_COUNTDOWN || tile.id == ITEM_NOTIF || tile.enabled > 1 ||
        tile.order >= NUM_ITEMS || tile.duration < 1 || tile.duration > 3600 ||
        (seenTiles & (1u << tile.id)) || (seenOrder & (1u << tile.order))) return false;
    seenTiles |= (1u << tile.id);
    seenOrder |= (1u << tile.order);
  }
  return true;
}

static void applyProfile(const ClockProfile& p) {
  curBrightness = p.brightness; buzzerOn = p.buzzer; buzzerVolume = p.buzzerVolume;
  buzzVolNotif = p.categoryVolume[0]; buzzVolAuto = p.categoryVolume[1];
  buzzVolAlarm = p.categoryVolume[2]; buzzVolTouch = p.categoryVolume[3];
  priorityRecentMode = p.priorityRecent; nowPlayingIsPriority = p.nowPlayingPriority;
  notifCategoryMask = p.categoryMask; notifGroupSources = p.group;
  memcpy(notifCategoryIcon, p.categoryIcons, sizeof(p.categoryIcons));
  memcpy(notifCategorySound, p.categorySounds, sizeof(p.categorySounds));
  for (int i = 0; i < 9; ++i) memcpy(profileEventSound(i), p.eventSounds[i], 16);
  tileHiddenMask = p.hidden; prioHiddenMask = p.priorityHidden;
  for (int i = 0; i < NUM_PRIORITY_IDS; ++i) {
    priorityOrder[i] = p.priorityOrder[i];
    bool* flag = profilePrioritySwitch(i);
    if (flag) *flag = (p.priorityEnabled & (1u << i)) != 0;
  }
  for (int i = 0; i < NUM_ITEMS; ++i)
    items[i] = {p.tiles[i].id, p.tiles[i].enabled != 0, p.tiles[i].duration, p.tiles[i].order};
  if (notifActive && ((!notifEnabled && !webAccessAlertActive) || (!webAccessEnabled && webAccessAlertActive))) {
    notifActive = false; notifIconOverride = nullptr; notifBuf[0] = '\0';
    webAccessAlertActive = false;
    requestDisplayOp(DISPLAY_OP_STOP_NOTIF);
  }
  sortItems(); applyTileHiddenMask(); ensureCircuitSlot();
  applyBrightness(); requestDisplayOp(DISPLAY_OP_REFRESH_VISIBLE);
}

// Count UTF-8 scalar values without accepting malformed or overlong sequences.
static bool profileNameValid(const String& name) {
  const uint8_t* p = reinterpret_cast<const uint8_t*>(name.c_str());
  size_t n = name.length(), count = 0;
  if (!n || n > 64) return false;
  for (size_t i = 0; i < n;) {
    uint8_t c = p[i++]; uint32_t cp; int extra;
    if (c < 0x80) { cp = c; extra = 0; }
    else if (c >= 0xc2 && c <= 0xdf) { cp = c & 31; extra = 1; }
    else if (c >= 0xe0 && c <= 0xef) { cp = c & 15; extra = 2; }
    else if (c >= 0xf0 && c <= 0xf4) { cp = c & 7; extra = 3; }
    else return false;
    if (i + extra > n) return false;
    for (int k = 0; k < extra; ++k) { uint8_t b = p[i++]; if ((b & 0xc0) != 0x80) return false; cp = (cp << 6) | (b & 63); }
    if ((extra == 2 && cp < 0x800) || (extra == 3 && cp < 0x10000) ||
        cp > 0x10ffff || (cp >= 0xd800 && cp <= 0xdfff) || cp < 0x20 || cp == 0x7f) return false;
    if (++count > 16) return false;
  }
  return count > 0;
}

static bool readProfile(Preferences& store, int slot, ClockProfile& p) {
  if (slot < 0 || slot >= PROFILE_MAX) return false;
  char key[] = {'p', (char)('0' + slot), 0};
  return store.getBytesLength(key) == sizeof(p) && store.getBytes(key, &p, sizeof(p)) == sizeof(p) && profileValid(p);
}

static bool writeProfile(Preferences& store, int slot, ClockProfile& p) {
  char key[] = {'p', (char)('0' + slot), 0};
  p.checksum = profileHash(p);
  return profileValid(p) && store.putBytes(key, &p, sizeof(p)) == sizeof(p);
}

static bool saveActiveProfile(Preferences& store, int slot, ClockProfile& snapshot) {
  ClockProfile old{};
  if (!readProfile(store, slot, old)) return false;
  captureProfile(snapshot);
  memcpy(snapshot.name, old.name, sizeof(snapshot.name)); snapshot.icon = old.icon;
  return writeProfile(store, slot, snapshot);
}

// Compare the selected presentation settings, excluding the profile's label.
static uint32_t profileSettingsHash(ClockProfile p) {
  memset(p.name, 0, sizeof(p.name)); p.icon = 0; p.checksum = 0;
  return profileHash(p);
}

static bool initializeProfiles(Preferences& store, int& active, int& defaultSlot) {
  ClockProfile check{};
  defaultSlot = store.getUChar("default", 255);
  if (!readProfile(store, defaultSlot, check)) {
    defaultSlot = -1;
    for (int i = 0; i < PROFILE_MAX; ++i) {
      char key[] = {'p', (char)('0' + i), 0};
      if (!store.isKey(key)) { defaultSlot = i; break; }
    }
    if (defaultSlot < 0) return false; // Keep every old/damaged profile intact.
    ClockProfile first{}; captureProfile(first); strcpy(first.name, "Default"); first.icon = 0;
    if (!writeProfile(store, defaultSlot, first) || store.putUChar("default", defaultSlot) != 1) return false;
  }
  active = store.getUChar("active", 255);
  if (!readProfile(store, active, check)) {
    active = defaultSlot;
    if (store.putUChar("active", active) != 1) return false;
  }
  // A power interruption during a switch may leave the saved settings and
  // active marker out of step. Compare the live settings to the requested
  // profile instead of silently claiming a switch that didn't happen.
  int pending = store.getUChar("pending", 255);
  ClockProfile target{}, current{};
  if (readProfile(store, pending, target)) {
    captureProfile(current);
    if (profileSettingsHash(current) == profileSettingsHash(target)) {
      active = pending;
      if (store.putUChar("active", active) != 1) return false;
    }
  }
  if (store.isKey("pending") && !store.remove("pending")) return false;
  return true;
}

#if !defined(OCTOGLOW_PROFILE_UNIT_TEST) || defined(OCTOGLOW_PROFILE_SWITCH_TEST)
static bool switchProfile(Preferences& store, int& active, int slot, const ClockProfile& target) {
  if (slot == active) return true;
  saveSettingsFlush();
  if (settingsDirty) return false;
  ClockProfile previous{};
  if (!saveActiveProfile(store, active, previous) || store.putUChar("pending", slot) != 1) return false;
  applyProfile(target); saveSettingsDeferred(); saveSettingsFlush();
  if (settingsDirty) {
    applyProfile(previous); saveSettingsDeferred(); saveSettingsFlush();
    // Keep the recovery marker if even the rollback could not be persisted.
    if (!settingsDirty) store.remove("pending");
    return false;
  }
  // If this marker cannot be written, keep "pending" for the existing
  // startup recovery instead of claiming the switch succeeded.
  if (store.putUChar("active", slot) != 1) return false;
  active = slot; store.remove("pending");
  return true;
}

enum class ProfileDeleteResult { Ok, NotFound, Last, SwitchFailed, DefaultFailed, RemoveFailed };
static ProfileDeleteResult deleteProfile(Preferences& store, int& active, int& defaultSlot, int slot) {
  if (slot < 0 || slot >= PROFILE_MAX) return ProfileDeleteResult::NotFound;
  char key[] = {'p', (char)('0' + slot), 0};
  if (!store.isKey(key)) return ProfileDeleteResult::NotFound;
  int fallback = -1; ClockProfile next{};
  for (int i = 0; i < PROFILE_MAX; ++i) {
    if (i == slot) continue;
    ClockProfile candidate{};
    if (readProfile(store, i, candidate)) {
      fallback = i; next = candidate;
      if (i == active || i == defaultSlot) break;
    }
  }
  if (fallback < 0) return ProfileDeleteResult::Last;
  if (slot == active && !switchProfile(store, active, fallback, next)) return ProfileDeleteResult::SwitchFailed;
  if (slot == defaultSlot) {
    if (store.putUChar("default", active) != 1) return ProfileDeleteResult::DefaultFailed;
    defaultSlot = active;
  }
  return store.remove(key) ? ProfileDeleteResult::Ok : ProfileDeleteResult::RemoveFailed;
}
#endif

#ifndef OCTOGLOW_PROFILE_UNIT_TEST
static void handleProfiles() {
  if (!checkAuth()) return;
  Preferences store;
  if (!store.begin("profiles", false, settingsPartitionFor("profiles"))) { server.send(503, "text/plain", "Profile storage unavailable"); return; }
  int active = -1, defaultSlot = -1;
  if (!initializeProfiles(store, active, defaultSlot)) {
    store.end(); server.send(503, "text/plain", "Default profile could not be initialized"); return;
  }
  String action = server.method() == HTTP_POST ? server.arg("action") : "list";
  if (action != "list") {
    String slotText = server.arg("slot");
    if (slotText.length() != 1 || slotText[0] < '0' || slotText[0] >= '0' + PROFILE_MAX) {
      store.end(); server.send(400, "text/plain", "Invalid slot"); return;
    }
    int slot = slotText[0] - '0';
    char key[] = {'p', slotText[0], 0};
    ClockProfile p{};
    bool occupied = store.isKey(key), exists = readProfile(store, slot, p);
    if (action == "save" || action == "rename") {
      String name = server.arg("name"); name.trim();
      String icon = server.arg("icon");
      char* iconEnd = nullptr; long iconId = strtol(icon.c_str(), &iconEnd, 10);
      if (!profileNameValid(name) || !icon.length() || !iconEnd || *iconEnd || iconId < 0 || iconId >= PROFILE_ICON_COUNT) {
        store.end(); server.send(400, "text/plain", "Invalid name or icon"); return;
      }
      if (action == "save" && occupied && server.arg("replace") != "1") {
        store.end(); server.send(409, "text/plain", "Profile already exists"); return;
      }
      if (action == "rename" && !exists) { store.end(); server.send(404, "text/plain", "Profile not found"); return; }
      if (action == "save") captureProfile(p);
      name.toCharArray(p.name, sizeof(p.name)); p.icon = (uint8_t)iconId;
      if (!writeProfile(store, slot, p)) { store.end(); server.send(503, "text/plain", "Profile could not be saved"); return; }
    } else if (action == "delete") {
      ProfileDeleteResult result = deleteProfile(store, active, defaultSlot, slot);
      if (result != ProfileDeleteResult::Ok) {
        store.end();
        if (result == ProfileDeleteResult::NotFound) server.send(404, "text/plain", "Profile not found");
        else if (result == ProfileDeleteResult::Last) server.send(409, "text/plain", "At least one profile is required");
        else server.send(503, "text/plain", "Profile could not be deleted");
        return;
      }
    } else if (action == "apply") {
      if (!exists) { store.end(); server.send(404, "text/plain", "Profile not found or invalid"); return; }
      if (!switchProfile(store, active, slot, p)) { store.end(); server.send(503, "text/plain", "Profile could not be applied"); return; }
    } else { store.end(); server.send(400, "text/plain", "Invalid action"); return; }
  }
  StaticJsonDocument<1536> doc; JsonArray list = doc.createNestedArray("profiles");
  doc["active"] = active; doc["max"] = PROFILE_MAX;
  for (int i = 0; i < PROFILE_MAX; ++i) {
    char key[] = {'p', (char)('0' + i), 0}; ClockProfile p{};
    if (!store.isKey(key)) continue;
    if (!readProfile(store, i, p)) {
      JsonObject invalid = list.createNestedObject(); invalid["slot"] = i; invalid["invalid"] = true; continue;
    }
    JsonObject entry = list.createNestedObject(); entry["slot"] = i; entry["name"] = p.name;
    entry["icon"] = p.icon; entry["default"] = i == defaultSlot;
  }
  store.end(); String out; serializeJson(doc, out); server.send(200, "application/json", out);
}
#endif
