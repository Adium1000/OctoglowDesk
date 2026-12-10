# Light Duo 0.1.3

Connect folosește exclusiv pictogramele Windows Segoe Fluent Icons pentru Light Duo. Au fost eliminate helperul și activele Material Symbols din proiectul și pachetul activ Connect. Web-ul păstrează resursele locale și stilul Clock.

Corecții native:

- Configurations conține Connection, Peripherals și System; opțiunile Display și Web Interface au fost scoase din Connect.
- Configurations / Integrations / Activity Log sunt centrate. Adresa IP a fost scoasă din antet.
- Selectorul de pictograme are celule pătrate 88 × 88 și etichete încadrate la aceeași lățime.
- Schimbarea efectului actualizează numai controalele dependente de efect; nu reîncarcă pagina și nu resetează luminozitatea sau scroll-ul.
- Selectorul circular este centrat. Selected Color conține câmpul HEX și o mostră pătrată în dreapta; Done păstrează dialogul deschis dacă HEX este invalid.
- Ieșirile au carduri native separate. Listele de culori și Telemetry Manager folosesc aceiași constructori de rând, padding, grip, butoane și markeri de drag ca Tile Manager-ul Clock.

## Telemetry Manager

Este disponibil în LED Strips, în web și în Connect. Include Now Playing, Notifications, Keyboard/Controller Input și Spotify Playback, cu reordonare, activare, adăugare/eliminare cu confirmare și buton de setări.

Ordinea, activarea, prezența în listă și ieșirile alese se salvează pe Light Duo și sunt comune ambelor interfețe. Sunt incluse în backup și în restaurarea cu jurnal. Backup-urile și jurnalele 0.1.2 sunt migrate.

Aceasta este etapa de structură și configurare a managerului. Notificările păstrează efectele funcționale existente; dezactivarea sau eliminarea acțiunii oprește declanșarea lor. Now Playing, Keyboard/Controller Input și Spotify Playback sunt marcate În pregătire; conectarea noilor surse este rezervată etapei următoare. Integrarea Audio PC existentă rămâne funcțională separat.

Necesită firmware 0.1.3 pentru starea comună a managerului. Nu este necesar factory reset. ESP32-C3, USB CDC Enabled, No FS 4MB (2MB APP x2), fără Erase All Flash. Pentru actualizare cu păstrarea setărilor se folosește aplicația bin la 0x10000 sau upload normal din Arduino IDE; imaginea merged este destinată programării complete.

Verificări: compilare WinUI și Native AOT, 28 de teste de integrare, verificări de structură/layout și de existență a glyph-urilor în fontul Windows, teste JavaScript pentru manager (inclusiv salvarea la navigare), teste C++ pentru persistență, autorizare, notificări și migrarea backup-urilor. Cele 11 resurse web au fost verificate în imaginea compilată. Nu s-a folosit computer-use în această etapă; firmware-ul nu a fost încărcat pe placă.
