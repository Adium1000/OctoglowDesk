# Octoglow Light Duo 0.1.7

## Monitor Dominant Color

- Ecranul analizat se alege numai în Connect → Integrations → Monitor dominant color. Alegerea veche este migrată la prima conectare și rămâne o setare a calculatorului, separată pentru fiecare Light Duo.
- În Telemetry Manager, Live colors include Adaptare automată pentru bandă. Activată, păstrează nuanțele întunecate vizibile și adaptează intensitatea scenei. Oprită, transmite culoarea detectată și permite activarea/dezactivarea separată a intensității sursei.
- Modulația PC audio are sensibilitate, luminozitate de bază, maxim și smoothing independente de Now Playing. Baza se aplică în liniște. Valorile sunt raportate la luminozitatea benzii și păstrează limita Auto Dim; baza nu poate depăși maximul.
- Valorile detectată/adaptată și intensitatea rămân vizibile live.

## Notifications

Tile-ul afișează grupat Sistem, Social, Mesaje/e-mail, Media și Alte notificări. Fiecare tip deschide propriul editor, cu activare, culoare, fade in, hold, fade out și test. Modificările unui tip nu afectează celelalte tipuri. Efectele existente sunt preluate ca valori inițiale.

În Connect → Integrations → Notifications se păstrează accesul Windows și filtrele pe aplicații. Încadrarea inițială folosește identificatorul/numele aplicației; utilizatorul poate alege alt tip pentru fiecare aplicație apărută în listă. Clasificarea nu citește textul notificării.

Conținutul popup-ului web nu mai este mutat în altă pagină înaintea animației de închidere. Setările nesalvate sunt păstrate pentru reîncercare la o eroare de conexiune.

## IR sensor

- Receptor implementat pe GPIO6, conform conexiunii IR_D din PCB, cu Arduino-IRremote 4.7.1. Toggle-ul este în antetul paginii.
- Configured Remotes conține implicit telecomanda RGB generică și toate cele 24 de coduri originale. Sunt permise maximum 3 telecomenzi, câte 24 de butoane fiecare.
- Pentru telecomanda generică: apăsare scurtă Brightness +/− reglează luminozitatea; ține apăsat aproximativ 0,7 s pe + pentru A sau pe − pentru B. Dacă există deja o selecție, următoarea apăsare lungă pe oricare revine la ambele. Selecția începe de la ambele după repornire.
- Înregistrează un buton ascultă receptorul timp de 15 secunde. Configurează apoi numele, acțiunea și opțional ieșirea A/B. În lipsa unei ieșiri, telecomenzile personalizate controlează ambele; cea generică folosește selecția curentă.
- Acțiuni: aprinde, stinge, comută pornirea, mărește/scade luminozitatea, setează culoarea, schimbă efectul și viteza. Culoarea trece la Solid. Efectele folosesc paletele existente ale benzilor. Sincronizarea A/B, dacă este activată, rămâne respectată.
- Se pot învăța coduri recunoscute de bibliotecă, de cel mult 32 biți. Codurile duplicate sunt respinse. Înregistrarea nu execută acțiunea primită; ieșirea din editor oprește ascultarea.
- Telecomenzile și acțiunile sunt salvate pe dispozitiv. Ajustările repetate din IR sunt reunite înaintea salvării, pentru a evita scrierea în flash la fiecare cadru IR.

Noile setări participă la Backup and Restore, inclusiv recuperarea unei restaurări întrerupte. Backup-urile și jurnalele 0.1.6 și cele anterioare rămân acceptate. Structurile mari folosesc memorie alocată și verificată separat, pentru a evita suprasolicitarea stivei task-ului Arduino.

## Validare și fișiere

Au trecut 89 de verificări Connect, testele firmware pentru IR/profiluri/migrare/restaurare și testele web fără browser pentru controale, editări, salvări, închidere și consistența cu Clock. Au fost compilate aplicația Native AOT și firmware-ul ESP32-C3. Toate resursele vizuale sunt locale; Connect folosește Windows Fluent.

Nu s-a folosit computer-use. Compilarea include receptorul real, însă recepția telecomenzii și aspectul randat nu au fost validate fizic sau prin automatizarea interfeței în această etapă.

Firmware: folderul Releases/0.1.7, fără ZIP, cu binare și sursa completă în Octoglow. Pentru actualizarea aplicației folosește Octoglow.ino.bin. Setări Arduino: ESP32C3 Dev Module, USB CDC Enabled, No FS 4 MB (2 MB APP x2), fără Erase All Flash dacă dorești să păstrezi datele. Dependențe: ESP32 core 3.3.4, ArduinoJson 7.4.3, Arduino-IRremote 4.7.1.

Connect: bin/Publish/NativeAot-0.1.7/OctoglowConnect.exe împreună cu fișierele din același folder. Sursele anterioare sunt păstrate în folderele Backups.
