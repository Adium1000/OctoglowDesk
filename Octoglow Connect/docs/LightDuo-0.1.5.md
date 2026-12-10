# Light Duo 0.1.5 — culoarea monitorului pentru benzi RGB

Actualizarea urmărește o nuanță recognoscibilă pe benzile RGB analogice de 5 V, inclusiv în scene întunecate. Nu folosește o listă fixă de culori: nuanța rămâne continuă.

- Detecția caută zonele colorate. Albul, griurile, benzile negre ale filmelor și punctele izolate nu mai câștigă automat selecția culorii.
- Culoarea aleasă este separată de intensitate: un portocaliu închis produce un portocaliu adaptat pentru RGB, iar întunecimea scenei controlează intensitatea separat. Culorile palide primesc mai multă saturație pentru a rămâne recognoscibile.
- Tranzițiile urmăresc nuanța; două culori complementare nu sunt amestecate prin alb.
- Albul este permis numai după cel puțin **400 ms** în care minimum **97% din eșantionul ecranului este aproape alb**, fără o culoare clară în imagine. Un flash alb scurt nu declanșează alb imediat.
- În scene gri se păstrează ultima nuanță colorată. Dacă nu există încă o nuanță, lumina acestei surse rămâne oprită. Scenele negre produc intensitate zero.
- RGB folosește acum PWM pe **12 biți la 5 kHz**, față de 8 biți. Sunt 4096 niveluri în loc de 256, utile pentru păstrarea raportului dintre canale la luminozități mici. On/off, luminozitatea manuală, Auto Dim și modul somn rămân respectate; nu se introduce un prag minim care să forțeze aprinderea.

## Previzualizare

În **LED Strips > Telemetry Manager > Monitor dominant color > Setări**, atât în Connect, cât și în web, apar:

- **Detectată pe monitor** — culoarea selectată din imagine, cu HEX și mostră.
- **Adaptată pentru bandă** — nuanța pregătită pentru RGB, cu HEX și mostră.
- **Intensitatea sursei** — intensitatea scenei, inclusiv modularea audio/input dacă este activată.
- Starea detecției: culoare, scenă neutră, confirmarea albului, scenă neagră sau monitor indisponibil.

Acestea sunt valorile sursei monitorului. Prioritatea celorlalte telemetrii, luminozitatea ieșirilor și Auto Dim se aplică ulterior. Mostrele video nu sunt transmise pe rețea și nu sunt salvate.

## Testare

Au trecut 62 de verificări Connect, inclusiv 17 scenarii noi: portocaliu închis, gri, alb cu accente colorate, benzi negre, flash-uri albe, tranziții complementare, zgomot izolat, nuanțe continue și modulare audio/input. Testele firmware verifică rezoluția PWM, raportul canalelor la intensitate mică, off exact, previzualizarea fără scrieri în flash, autentificarea și backup/restaurarea. Testele web verifică ambele mostre și tratarea datelor indisponibile.

Testele de imagine folosesc pixeli sintetici; nu a fost capturat monitorul real pentru verificare și nu s-a folosit computer-use. Aspectul fizic exact depinde de benzi și de driver; nu este o calibrare măsurată a culorilor. Firmware-ul nu a fost încărcat pe placă în această sesiune.

## Instalare

Firmware-ul este livrat **în folder, fără ZIP**, cu sursele în subfolderul `Octoglow` și fișierele compilate direct lângă el. Folosește Connect 0.1.5 împreună cu firmware 0.1.5 pentru previzualizarea web și precizia RGB nouă. Setările sunt compatibile cu 0.1.4.

ESP32C3 Dev Module, USB CDC Enabled, **No FS 4MB (2MB APP x2)**. Actualizarea obișnuită a aplicației păstrează setările; nu selecta Erase All Flash. Fișierul merged este pentru instalarea completă și poate șterge datele existente.

Detalii tehnice pentru PWM: [documentația Arduino ESP32](https://docs.espressif.com/projects/arduino-esp32/en/latest/api/ledc.html), [controlerul ESP32-C3](https://docs.espressif.com/projects/esp-idf/en/latest/esp32c3/api-reference/peripherals/ledc.html).
