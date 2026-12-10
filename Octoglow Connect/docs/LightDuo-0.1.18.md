# Light Duo 0.1.18

Pictograma Benzi LED din web folosește SVG-ul furnizat, inclus local.

Pentru setări separate și ambele ieșiri active, Redare curentă și Comenzi tastatură/controller afișează secțiunile pentru Ieșirea A și Ieșirea B în aceeași fereastră. Culorile spectrului A/B au propriile categorii. Selectorul „Configurează ieșirea” a fost eliminat. Comutatorul de setări comune și alegerea ieșirilor controlate rămân disponibile. La notificări, configurațiile A/B sunt în popupul de editare al fiecărui tip. Connect păstrează controalele Fluent și folosește aceeași grupare pe ieșiri.

Editările sunt legate explicit de ieșirea lor și salvate separat, inclusiv culorile. Setările existente sunt păstrate; nu s-au modificat formatul NVS, codurile IR sau protocolul de telemetrie.

Backupurile versiunii 0.1.17 sunt salvate înainte de modificare în folderele Backups, cu instrucțiuni REVENIRE.txt și backup.json. Firmware-ul și Connect 0.1.17 rămân în folderele lor versionate.

Validare: revizuire de cod, verificarea sintaxei JavaScript și compilări ESP32-C3 / Connect Native AOT. Fără teste de interfață, capturi ale ecranului sau rescrierea plăcii; verificarea vizuală rămâne pentru utilizator.

ESP32-C3, USB CDC activ, partiții No FS 4MB (2MB APP x2), fără Erase All Flash. Pentru OTA se folosește Octoglow.ino.bin, nu merged.bin. Pentru configurații diferite pe cele două ieșiri dezactivează Sync Strips.
