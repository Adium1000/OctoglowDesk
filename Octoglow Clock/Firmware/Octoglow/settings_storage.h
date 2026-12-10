// Optional extended settings storage. The ordinary NVS is left untouched:
// Wi-Fi and access credentials always remain in their original partition.
#pragma once
#include <nvs.h>
#include <nvs_flash.h>
#include <esp_partition.h>
#include <stdlib.h>
#include <string.h>

static esp_partition_t settingsExtPartition;
static bool settingsExtReady = false;
static constexpr char SETTINGS_EXT_LABEL[] = "octosave";
static constexpr char SETTINGS_EXT_MAGIC[] = "OCTOGLOW_SETTINGS_EXT_1";

static const char* settingsPartitionFor(const char* space) {
  return settingsExtReady && (!strcmp(space, "settings") || !strcmp(space, "profiles"))
       ? SETTINGS_EXT_LABEL : nullptr;
}
static esp_err_t settingsNvsOpen(const char* space, nvs_open_mode_t mode, nvs_handle_t* out) {
  const char* partition = settingsPartitionFor(space);
  return partition ? nvs_open_from_partition(partition, space, mode, out) : nvs_open(space, mode, out);
}

// Copy a typed entry and verify the copy without exposing its value in logs.
static bool settingsCopyEntry(nvs_handle_t src, nvs_handle_t dst, const nvs_entry_info_t& entry) {
  esp_err_t r = ESP_FAIL;
  switch (entry.type) {
    // API function names are lower-case; the explicit cases avoid casts that
    // could change a signed value or its original NVS type.
#define COPY_NUM(TYPE, suffix, type) case NVS_TYPE_##TYPE: { type a = 0, b = 0; \
    r = nvs_get_##suffix(src, entry.key, &a); \
    if (r == ESP_OK) r = nvs_set_##suffix(dst, entry.key, a); \
    if (r == ESP_OK) r = nvs_get_##suffix(dst, entry.key, &b); \
    if (r == ESP_OK && a != b) r = ESP_FAIL; break; }
    COPY_NUM(U8,u8,uint8_t) COPY_NUM(I8,i8,int8_t)
    COPY_NUM(U16,u16,uint16_t) COPY_NUM(I16,i16,int16_t)
    COPY_NUM(U32,u32,uint32_t) COPY_NUM(I32,i32,int32_t)
    COPY_NUM(U64,u64,uint64_t) COPY_NUM(I64,i64,int64_t)
#undef COPY_NUM
    case NVS_TYPE_STR:
    case NVS_TYPE_BLOB: {
      size_t len = 0, verifyLen = 0;
      r = entry.type == NVS_TYPE_STR ? nvs_get_str(src, entry.key, nullptr, &len)
                                     : nvs_get_blob(src, entry.key, nullptr, &len);
      if (r != ESP_OK || len > 65536) break;
      uint8_t* data = (uint8_t*)malloc(len ? len : 1);
      uint8_t* verify = (uint8_t*)malloc(len ? len : 1);
      if (!data || !verify) { free(data); free(verify); return false; }
      r = entry.type == NVS_TYPE_STR ? nvs_get_str(src, entry.key, (char*)data, &len)
                                     : nvs_get_blob(src, entry.key, data, &len);
      if (r == ESP_OK) r = entry.type == NVS_TYPE_STR ? nvs_set_str(dst, entry.key, (const char*)data)
                                                      : nvs_set_blob(dst, entry.key, data, len);
      verifyLen = len;
      if (r == ESP_OK) r = entry.type == NVS_TYPE_STR ? nvs_get_str(dst, entry.key, (char*)verify, &verifyLen)
                                                      : nvs_get_blob(dst, entry.key, verify, &verifyLen);
      if (r == ESP_OK && (len != verifyLen || memcmp(data, verify, len))) r = ESP_FAIL;
      free(data); free(verify); break;
    }
    default: return false;
  }
  return r == ESP_OK;
}

static bool settingsCopyNamespace(const char* space, const char* destination = nullptr) {
  nvs_handle_t source = 0, target = 0;
  esp_err_t opened = nvs_open(space, NVS_READONLY, &source);
  if (opened != ESP_OK && opened != ESP_ERR_NVS_NOT_FOUND) return false;
  if (nvs_open_from_partition(SETTINGS_EXT_LABEL, destination ? destination : space, NVS_READWRITE, &target) != ESP_OK) {
    if (source) nvs_close(source); return false;
  }
  // The source remains intact on every failure. Callers only overwrite a
  // staging namespace before recording the corresponding completion marker.
  bool ok = nvs_erase_all(target) == ESP_OK;
  if (ok && source) {
    nvs_iterator_t it = nullptr;
    esp_err_t next = nvs_entry_find_in_handle(source, NVS_TYPE_ANY, &it);
    while (next == ESP_OK && ok) {
      nvs_entry_info_t entry; nvs_entry_info(it, &entry);
      ok = settingsCopyEntry(source, target, entry);
      if (ok) next = nvs_entry_next(&it);
    }
    if (ok && next != ESP_ERR_NVS_NOT_FOUND) ok = false;
    nvs_release_iterator(it);
  }
  if (ok) ok = nvs_commit(target) == ESP_OK;
  nvs_close(target); if (source) nvs_close(source);
  return ok;
}

// Use the unused SPIFFS region only if it is completely erased or carries our
// ownership header. No partition table or existing filesystem is modified.
enum class SettingsStorageInit { Legacy, Ready, RecoveryRequired };
static SettingsStorageInit initializeExtendedSettings() {
  // Once switched, failure to mount must never silently use stale legacy data.
  nvs_handle_t legacy = 0; uint8_t required = 0;
  esp_err_t legacyOpen = nvs_open("settings", NVS_READONLY, &legacy);
  if (legacyOpen == ESP_OK) {
    nvs_get_u8(legacy, "_extRequired", &required);
    nvs_close(legacy);
  } else if (legacyOpen != ESP_ERR_NVS_NOT_FOUND) return SettingsStorageInit::RecoveryRequired;
  auto failure = [required]() { return required == 1 ? SettingsStorageInit::RecoveryRequired : SettingsStorageInit::Legacy; };
  const esp_partition_t* part = esp_partition_find_first(ESP_PARTITION_TYPE_DATA,
      ESP_PARTITION_SUBTYPE_DATA_SPIFFS, "spiffs");
  if (!part || part->encrypted || part->readonly || part->size < 32768 || part->size % 4096) return failure();
  uint8_t header[sizeof(SETTINGS_EXT_MAGIC)] = {};
  if (esp_partition_read(part, 0, header, sizeof(header)) != ESP_OK) return failure();
  if (memcmp(header, SETTINGS_EXT_MAGIC, sizeof(header)) != 0) {
    if (required == 1) return SettingsStorageInit::RecoveryRequired;
    uint8_t buf[256];
    for (size_t offset = 0; offset < part->size; offset += sizeof(buf)) {
      const size_t count = min(sizeof(buf), (size_t)part->size - offset);
      if (esp_partition_read(part, offset, buf, count) != ESP_OK) return failure();
      for (size_t i = 0; i < count; ++i) if (buf[i] != 0xff) return failure();
    }
    if (esp_partition_write(part, 0, SETTINGS_EXT_MAGIC, sizeof(SETTINGS_EXT_MAGIC)) != ESP_OK) return failure();
  }
  // Leave one sector for the ownership header and pass a stable custom
  // descriptor to NVS. Never format or erase the original partition.
  settingsExtPartition = *part;
  settingsExtPartition.address += 4096; settingsExtPartition.size -= 4096;
  strncpy(settingsExtPartition.label, SETTINGS_EXT_LABEL, sizeof(settingsExtPartition.label));
  if (nvs_flash_init_partition_ptr(&settingsExtPartition) != ESP_OK) return failure();
  nvs_handle_t meta = 0;
  if (nvs_open_from_partition(SETTINGS_EXT_LABEL, "octometa", NVS_READWRITE, &meta) != ESP_OK) return failure();
  uint8_t complete = 0;
  bool ready = nvs_get_u8(meta, "migrated", &complete) == ESP_OK && complete == 1;
  if (required != 1) {
    // The legacy copy can still have changed if a previous switch failed.
    // Refresh the entire staged copy before every new switch attempt.
    ready = settingsCopyNamespace("settings") && settingsCopyNamespace("profiles");
    if (ready) ready = nvs_set_u8(meta, "migrated", 1) == ESP_OK && nvs_commit(meta) == ESP_OK;
  } else if (!ready) {
    nvs_close(meta); return SettingsStorageInit::RecoveryRequired;
  }
  nvs_close(meta);
  if (ready && required != 1) {
    // Write the one-way switch only after all old entries have been copied and
    // checked. If this fails, the original settings remain authoritative.
    if (nvs_open("settings", NVS_READWRITE, &legacy) != ESP_OK) return failure();
    ready = nvs_set_u8(legacy, "_extRequired", 1) == ESP_OK && nvs_commit(legacy) == ESP_OK;
    nvs_close(legacy);
    // A failed write or commit can leave an indeterminate marker on flash.
    // Do not resume writes to the legacy copy until a fresh boot rechecks it.
    if (!ready) return SettingsStorageInit::RecoveryRequired;
  }
  settingsExtReady = ready;
  return ready ? SettingsStorageInit::Ready : failure();
}

// Preserve the original migration source once, before reclaiming its entries.
// The legacy settings namespace retains the switch marker, so an interrupted
// cleanup can never cause the clock to fall back to an incomplete copy.
static bool settingsReclaimLegacyCopies() {
  if (!settingsExtReady) return false;
  nvs_handle_t meta = 0;
  if (nvs_open_from_partition(SETTINGS_EXT_LABEL, "octometa", NVS_READWRITE, &meta) != ESP_OK) return false;
  uint8_t backedUp = 0;
  bool safe = nvs_get_u8(meta, "legacySaved", &backedUp) == ESP_OK && backedUp == 1;
  if (!safe) {
    safe = settingsCopyNamespace("settings", "legacybak") &&
           settingsCopyNamespace("profiles", "legacyprof");
    if (safe) safe = nvs_set_u8(meta, "legacySaved", 1) == ESP_OK && nvs_commit(meta) == ESP_OK;
  }
  nvs_close(meta);
  if (!safe) return false;

  nvs_handle_t oldSettings = 0;
  esp_err_t opened = nvs_open("settings", NVS_READWRITE, &oldSettings);
  if (opened != ESP_OK) return false;
  uint8_t marker = 0;
  if (nvs_get_u8(oldSettings, "_extRequired", &marker) != ESP_OK || marker != 1) {
    nvs_close(oldSettings); return false;
  }
  // Snapshot names before erasing: modifying NVS while iterating invalidates it.
  constexpr size_t MAX_KEYS = 1024;
  char (*keys)[NVS_KEY_NAME_MAX_SIZE] = (char (*)[NVS_KEY_NAME_MAX_SIZE])malloc(MAX_KEYS * NVS_KEY_NAME_MAX_SIZE);
  if (!keys) { nvs_close(oldSettings); return false; }
  size_t count = 0; bool ok = true; nvs_iterator_t it = nullptr;
  esp_err_t next = nvs_entry_find_in_handle(oldSettings, NVS_TYPE_ANY, &it);
  while (next == ESP_OK) {
    nvs_entry_info_t entry; nvs_entry_info(it, &entry);
    if (strcmp(entry.key, "_extRequired")) {
      if (count == MAX_KEYS) { ok = false; break; }
      strncpy(keys[count], entry.key, NVS_KEY_NAME_MAX_SIZE - 1);
      keys[count++][NVS_KEY_NAME_MAX_SIZE - 1] = '\0';
    }
    next = nvs_entry_next(&it);
  }
  if (next != ESP_ERR_NVS_NOT_FOUND && ok) ok = false;
  nvs_release_iterator(it);
  for (size_t i = 0; ok && i < count; ++i) ok = nvs_erase_key(oldSettings, keys[i]) == ESP_OK;
  if (ok) ok = nvs_commit(oldSettings) == ESP_OK;
  free(keys); nvs_close(oldSettings);
  if (!ok) return false;
  nvs_handle_t oldProfiles = 0;
  opened = nvs_open("profiles", NVS_READONLY, &oldProfiles);
  if (opened == ESP_ERR_NVS_NOT_FOUND) return true;
  if (opened != ESP_OK) return false;
  nvs_close(oldProfiles);
  if (nvs_open("profiles", NVS_READWRITE, &oldProfiles) != ESP_OK) return false;
  ok = nvs_erase_all(oldProfiles) == ESP_OK && nvs_commit(oldProfiles) == ESP_OK;
  nvs_close(oldProfiles);
  return ok;
}
