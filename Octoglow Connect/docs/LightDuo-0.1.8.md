# Octoglow Light Duo 0.1.8

## Focus Mode

În LED strips → Telemetry Manager există acum Focus Mode, atât în web, cât și în Connect. Activat, ignoră toate sursele de telemetrie, inclusiv notificările și fluxurile audio vechi. Efectele configurate ale benzilor și lista de tile-uri rămân păstrate. Comenzile normale pentru benzi și setările sistemului rămân disponibile.

Rotița Focus Mode deschide programarea zilnică, cu început și sfârșit. Intervalul poate trece peste miezul nopții și folosește ora locală a dispozitivului, ca Auto Dim. În lipsa unei ore valide, programarea așteaptă sincronizarea; activarea manuală funcționează în continuare.

Comenzile manuale sau IR au efect imediat. Dacă programarea este activă, comanda manuală ține până la următoarea limită a intervalului, apoi revine programarea. Fără programare, starea manuală este păstrată la repornire. Intervalul și modul de activare sunt incluse în Backup and Restore.

Suspendarea se aplică în firmware: un client care continuă să trimită date nu poate ocoli Focus Mode. Connect oprește colectarea surselor pentru dispozitivul aflat în Focus, păstrând celelalte dispozitive independente. Ieșirea din Focus reia configurația existentă.

## Telecomenzi IR

- Butoanele de ștergere sunt în dreapta fiecărei telecomenzi și fiecărui buton configurat. Ștergerea cere confirmare, în web și în Connect.
- Pornește/Oprește stinge toate benzile vizate dacă oricare dintre ele este aprinsă; dacă toate sunt stinse, le aprinde. Selectarea unei singure benzi afectează numai banda respectivă.
- Selectează banda permite alegerea numelui personalizat al ieșirii A, B sau Ambele. Schimbă banda în buclă parcurge A → B → Ambele. Comenzile următoare cu Selecția curentă folosesc această alegere, inclusiv pe telecomenzile personalizate. O bandă aleasă explicit la o acțiune are prioritate față de selecția telecomenzii.
- Sunt disponibile Pornește Focus Mode, Oprește Focus Mode și Pornește/Oprește Focus Mode.
- Selecția curentă se actualizează live în pagina telecomenzii. O telecomandă nouă începe de la Ambele, inclusiv dacă refolosește locul uneia șterse.

Cele 24 de coduri generice existente, înregistrarea de coduri, limita de 3 telecomenzi și apăsările lungi Brightness +/− sunt păstrate. Sync strips rămâne respectat.

## Spotify Playback în Connect

Formularul urmează structura din web: Ieșiri, Cont Spotify cu Client ID și Client Secret grupate, afișarea secretului prin controlul Windows, Salvare, Redirect URI și stare, apoi Deconectează/Conectează pe același rând. Erorile păstrează descrierea roșie. Conectarea salvează întâi câmpurile completate; o editare nouă a secretului nu este ștearsă de răspunsul întârziat al unei salvări precedente. Sunt folosite numai controale și icoane Windows Fluent.

## Validare și livrare

Au trecut 94 de verificări Connect și testele firmware pentru Focus, intervale de zi/noapte, comenzi IR, selecție, persistență, eșecuri de salvare și migrarea jurnalelelor 0.1.7. Testele web fără browser verifică și confirmarea ștergerii, numele benzilor, controalele Focus și păstrarea conținutului la închiderea popup-urilor. Sursele Clock folosite pentru stilurile comune rămân referința verificată.

Nu s-a folosit computer-use. Aspectul randat și funcționarea pe placa fizică rămân de verificat manual; placa nu a fost programată în această etapă.

Firmware-ul complet este în Releases/0.1.8, fără arhivă: binare și sursa completă în subfolderul Octoglow. Sursa curentă este și în Firmware/Octoglow. Pentru actualizarea aplicației folosește Octoglow.ino.bin. Setări Arduino: ESP32C3 Dev Module, USB CDC Enabled, No FS 4 MB (2 MB APP x2), fără Erase All Flash dacă dorești să păstrezi datele. Dependențe: ESP32 core 3.3.4, ArduinoJson 7.4.3, Arduino-IRremote 4.7.1.

Connect: bin/Publish/NativeAot-0.1.8/OctoglowConnect.exe împreună cu resursele din același folder. Sursele și versiunea anterioară sunt păstrate; backup-urile sunt foldere normale.
