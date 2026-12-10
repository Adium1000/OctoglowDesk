// Streams the current in-memory settings in the same typed format as NVS.
// The caller owns the fixed-size pack and may first run without an output to
// check capacity before starting an HTTP response.
#pragma once
class LiveSettingsBackup {
  ChunkedResponse* out;
  uint8_t* pack;
  size_t count = 0;
  bool valid = true;
  bool first = true;

  void prefix(const char* key, const char* type) {
    if (!out) return;
    if (!first) *out += ",";
    first = false;
    *out += "\""; out->escaped(key); *out += "\":[\"";
    *out += type; *out += "\",";
  }
  void hexBytes(const uint8_t* bytes, size_t len) {
    if (!out) return;
    static const char HEX_DIGITS[] = "0123456789abcdef";
    char pair[3] = {0, 0, 0};
    for (size_t i=0;i<len;i++) {
      pair[0] = HEX_DIGITS[bytes[i] >> 4]; pair[1] = HEX_DIGITS[bytes[i] & 15];
      *out += pair;
    }
  }
public:
  LiveSettingsBackup(ChunkedResponse* response, uint8_t* storage): out(response), pack(storage) {}
  bool isValid() const { return valid && pack; }
  void putUChar(const char* key, uint8_t value) {
    if (!pack) { valid = false; return; }
    uint32_t hash = cfgKeyHash(key);
    for (size_t i=0;i<count;i++) if (cfgPackHashAt(pack,i)==hash) { pack[i*CFG_PACK_REC+4]=value; return; }
    if (count >= CFG_PACK_MAX) { valid = false; return; }
    uint8_t* p=pack+count++*CFG_PACK_REC;
    p[0]=(uint8_t)hash; p[1]=(uint8_t)(hash>>8); p[2]=(uint8_t)(hash>>16); p[3]=(uint8_t)(hash>>24); p[4]=value;
  }
  void putBool(const char* key, bool value) { putUChar(key, value ? 1 : 0); }
  void putUShort(const char* key, uint16_t value) { prefix(key,"u16"); if(out){ *out += (unsigned int)value; *out += "]"; } }
  void putUInt(const char* key, uint32_t value) { prefix(key,"u32"); if(out){ *out += (unsigned long)value; *out += "]"; } }
  void putString(const char* key, const char* value) {
    prefix(key,"str"); if(out){ *out += "\""; out->escaped(value); *out += "\"]"; }
  }
  void putBytes(const char* key, const void* value, size_t length) {
    prefix(key,"blob"); if(out){ *out += "\""; hexBytes((const uint8_t*)value,length); *out += "\"]"; }
  }
  void putFloat(const char* key, float value) { putBytes(key,&value,sizeof(value)); }
  void finish() {
    if (!isValid()) return;
    uint8_t record[CFG_PACK_REC];
    for (size_t i=1;i<count;i++) {
      memcpy(record,pack+i*CFG_PACK_REC,CFG_PACK_REC);
      uint32_t hash=cfgPackHashAt(pack,i);size_t j=i;
      for (;j>0 && cfgPackHashAt(pack,j-1)>hash;j--) memcpy(pack+j*CFG_PACK_REC,pack+(j-1)*CFG_PACK_REC,CFG_PACK_REC);
      memcpy(pack+j*CFG_PACK_REC,record,CFG_PACK_REC);
    }
    prefix(CFG_PACK_KEY,"blob");
    if(out){ *out += "\""; hexBytes(pack,count*CFG_PACK_REC); *out += "\"]"; }
  }
};
