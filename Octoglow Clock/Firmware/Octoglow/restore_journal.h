// A restore transaction keeps verified copies until every namespace is written.
// If power is lost, setup rolls those copies back before loading any settings.
#pragma once

static const char* const RESTORE_SPACES[] = {"settings", "profiles", "wifi", "apcfg", "auth", "oobe"};
static const char* const RESTORE_JOURNALS[] = {"ogrestore0", "ogrestore1", "ogrestore2", "ogrestore3", "ogrestore4", "ogrestore5"};
static constexpr uint32_t RESTORE_ALL_MASK = (1u << 6) - 1;

static esp_err_t restoreJournalOpen(const char* space, nvs_open_mode_t mode, nvs_handle_t* out) {
  return settingsExtReady ? nvs_open_from_partition(SETTINGS_EXT_LABEL, space, mode, out)
                          : nvs_open(space, mode, out);
}
static const char* restoreJournalMeta() { return settingsExtReady ? "octometa" : "ogrestmeta"; }

static bool restoreJournalCopy(uint8_t index, bool rollback) {
  if (index >= 6) return false;
  nvs_handle_t src = 0, dst = 0;
  esp_err_t opened = rollback
      ? restoreJournalOpen(RESTORE_JOURNALS[index], NVS_READONLY, &src)
      : settingsNvsOpen(RESTORE_SPACES[index], NVS_READONLY, &src);
  if (opened != ESP_OK && (!rollback && opened != ESP_ERR_NVS_NOT_FOUND)) return false;
  if (rollback && opened != ESP_OK) return false;
  esp_err_t dest = rollback
      ? settingsNvsOpen(RESTORE_SPACES[index], NVS_READWRITE, &dst)
      : restoreJournalOpen(RESTORE_JOURNALS[index], NVS_READWRITE, &dst);
  if (dest != ESP_OK) { if (src) nvs_close(src); return false; }
  bool ok = nvs_erase_all(dst) == ESP_OK;
  if (ok && src) {
    nvs_iterator_t it = nullptr;
    esp_err_t next = nvs_entry_find_in_handle(src, NVS_TYPE_ANY, &it);
    while (next == ESP_OK && ok) {
      nvs_entry_info_t entry; nvs_entry_info(it, &entry);
      ok = settingsCopyEntry(src, dst, entry);
      if (ok) next = nvs_entry_next(&it);
    }
    if (ok && next != ESP_ERR_NVS_NOT_FOUND) ok = false;
    nvs_release_iterator(it);
  }
  if (ok) ok = nvs_commit(dst) == ESP_OK;
  nvs_close(dst); if (src) nvs_close(src);
  return ok;
}

static bool restoreJournalReadMask(uint32_t& mask) {
  mask = 0;
  nvs_handle_t meta = 0;
  esp_err_t opened = restoreJournalOpen(restoreJournalMeta(), NVS_READONLY, &meta);
  if (opened == ESP_ERR_NVS_NOT_FOUND) return true;
  if (opened != ESP_OK) return false;
  esp_err_t result = nvs_get_u32(meta, "restoreMask", &mask);
  nvs_close(meta);
  return (result == ESP_OK && !(mask & ~RESTORE_ALL_MASK)) || result == ESP_ERR_NVS_NOT_FOUND;
}

static bool restoreJournalSetMask(uint32_t mask) {
  if (mask & ~RESTORE_ALL_MASK) return false;
  nvs_handle_t meta = 0;
  if (restoreJournalOpen(restoreJournalMeta(), NVS_READWRITE, &meta) != ESP_OK) return false;
  bool ok = nvs_set_u32(meta, "restoreMask", mask) == ESP_OK && nvs_commit(meta) == ESP_OK;
  nvs_close(meta);
  return ok;
}

static void restoreJournalCleanup() {
  for (int i = 0; i < 6; ++i) {
    nvs_handle_t h = 0;
    // Avoid creating empty journal namespaces on every normal boot.
    if (restoreJournalOpen(RESTORE_JOURNALS[i], NVS_READONLY, &h) != ESP_OK) continue;
    nvs_close(h); h = 0;
    if (restoreJournalOpen(RESTORE_JOURNALS[i], NVS_READWRITE, &h) == ESP_OK) {
      if (nvs_erase_all(h) == ESP_OK) nvs_commit(h);
      nvs_close(h);
    }
  }
}

static bool restoreJournalPrepare(uint32_t mask) {
  uint32_t previous = 0;
  if (!mask || (mask & ~RESTORE_ALL_MASK) || !restoreJournalReadMask(previous) || previous) return false;
  restoreJournalCleanup();
  for (uint8_t i = 0; i < 6; ++i) {
    if ((mask & (1u << i)) && !restoreJournalCopy(i, false)) { restoreJournalCleanup(); return false; }
  }
  // The durable marker must exist before any live namespace can be changed.
  return restoreJournalSetMask(mask);
}

static bool restoreJournalRecover() {
  uint32_t mask = 0;
  if (!restoreJournalReadMask(mask)) return false;
  if (!mask) { restoreJournalCleanup(); return true; }
  for (uint8_t i = 0; i < 6; ++i)
    if ((mask & (1u << i)) && !restoreJournalCopy(i, true)) return false;
  if (!restoreJournalSetMask(0)) return false;
  restoreJournalCleanup();
  return true;
}

static bool restoreJournalFinish() {
  if (!restoreJournalSetMask(0)) return false;
  restoreJournalCleanup();
  return true;
}
