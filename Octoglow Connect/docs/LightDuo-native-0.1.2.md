# Light Duo în Octoglow Connect

Light Duo folosește pagini WinUI native, cu aceleași carduri, panouri, controale și animații ca Octoglow Clock.

- **Configurations**: Connection (WiFi / AP), Display (Language Manager), Peripherals (LED Strips / Buzzer / IR), System (General Management / About).
- **LED Strips**: A/B, nume și SVG-uri locale, sincronizare din Output Settings, Solid / Rainbow / Fade / Flash, luminozitate live, Auto Dim și liste separate de maximum zece culori pentru Fade și Flash.
- **General Management**: Hardware Monitor, Power & Sleep, Account & Preferences, Backup and Restore. Exportul păstrează formatul și identificatorul `light-duo`; restaurarea unui backup Clock este respinsă.
- **Integrations**: Notifications și Audio. Setările sunt salvate pe PC separat pentru fiecare Light Duo.
- **Activity Log**: colecție separată pentru fiecare Light Duo, fără intrări Clock.

## Audio și notificări

Audio capturează prin WASAPI sunetul ieșirii implicite a PC-ului. Schimbarea dispozitivului de redare este urmărită automat. Modurile disponibile sunt Spectrum (bas / medii / înalte), Rainbow și Fixed color, cu sensibilitate, netezire și alegerea ieșirii A / B / ambele.

Audio necesită firmware Light Duo **0.1.2 sau mai nou**. Cadrele RGB și nivelul se trimit la `/led/audio`; sunt păstrate numai în RAM. În maximum 650 ms de la ultimul cadru, efectul salvat revine. Oprirea integrării trimite și un cadru explicit de stop. Luminozitatea, Auto Dim, pornirea/opririle A/B, Sync și modul somn rămân respectate.

Notificările Windows declanșează `/led/notify`, cu fade-ul configurat pe dispozitiv. Se pot opri aplicații individuale. Sunt procesate notificările noi, fără reluarea celor vechi la pornirea Connect. Windows trebuie să permită accesul la notificări; butonul din integrare cere acest acces. Notificările au prioritate față de audio.

Parolele și sesiunile Light Duo sunt criptate prin Windows DPAPI, separat de contul Clock. Identitatea dispozitivului este verificată înainte de a trimite contul. O parolă salvată respinsă nu este reîncercată automat în buclă.

## Instalare și verificare

Închide instanța veche Connect, apoi pornește `bin/Publish/NativeAot/OctoglowConnect.exe`. Nu este folosit un WebView în paginile Light Duo.

Firmware-ul se găsește în folderul Desktop `Octoglow Light Duo/Firmware/Releases/0.1.2`. Setările 0.1.1 sunt compatibile. Actualizarea nu cere factory reset.

Au trecut compilarea WinUI, publicarea Native AOT, 26 de verificări ale API-ului și integrărilor cu servere locale independente, capturarea WASAPI reală și testele C++ de firmware. Testele includ izolarea conturilor/jurnalelor, filtrele de notificări, sesiunile și expirarea audio fără scrieri în flash. Randarea nativă a categoriilor, panourilor, editorului și SVG-urilor a fost verificată vizual; ultima corecție a reordonării a fost verificată prin compilare. Firmware-ul nu a fost încă încărcat sau verificat pe placa fizică.

Receptorul IR rămâne în etapa existentă: toggle persistent și tabelul celor 24 de comenzi, fără decodare fizică implementată.
