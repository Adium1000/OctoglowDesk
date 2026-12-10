# Light Duo 0.1.4 — Telemetry Manager

Sursele și setările interfeței web se află în folderul `Octoglow` al firmware-ului. Folosește firmware-ul și Connect din acest pachet împreună.

## Manager și interfață

- Lista folosește structura, spațierea, modul Edit, animațiile și dialogul de adăugare din Tile Manager de la Clock. Normal: rotiță și on/off; Edit: ștergere cu confirmare. Ștergerea oprește sursa. Adăugarea o pune la final și o activează.
- Ordinea decide prioritatea separat pentru ieșirile A/B; ieșirile sincronizate folosesc aceeași sursă. Notificările apar peste sursa activă. Când nu există o sursă activă sau conexiunea cade, revine efectul salvat. On/off, luminozitatea, Auto Dim și somnul benzilor rămân respectate.
- Toate setările reacțiilor sunt păstrate pe Light Duo și sunt comune interfeței web și Connect. Mostrele live nu scriu în memoria flash.
- În Connect, Now Playing și notificările folosesc numele și icoanele categoriilor echivalente de la Clock. Icoanele native sunt Windows Fluent. Web folosește SVG-urile locale, fără servicii de fonturi sau icoane la rulare.
- Selectorul de culoare din Connect folosește un cerc desenat o singură dată; deplasarea nu reconstruiește spectrul și nu trimite cereri către placă. Cardul de previzualizare are eticheta, HEX editabil și pătratul culorii în dreapta.

## Surse reale

**Now Playing:** citește redarea media din Windows și energia/spectrul ieșirii audio implicite. Rotița controlează ieșirile, filtrul muzică/video, culoarea/modul, sensibilitatea și netezirea. Clasificarea playerelor se configurează în **Connect > Integrations > Media Player** și este aceeași listă folosită de Clock. Setările Audio din versiunea anterioară se migrează automat.

**Notifications:** păstrează efectul Fade existent. Rotița oferă culoarea, ieșirile și duratele. Permisiunea Windows și filtrele pe aplicații sunt în Connect; accesul trebuie acordat de utilizator în Windows.

**Keyboard/Controller Input:** numără tastele/butoanele și citește intensitatea comenzilor analogice pentru controllere XInput. Reacții Flash la apăsare, cât timp este apăsat sau acumulare de intensitate; prag simultan, sensibilitate, stingere și culoare. **Connect > Integrations > Keyboard/Controller Input** poate limita trimiterea la aplicații/jocuri în prim-plan sau care rulează. O listă goală cu filtrul activ oprește inputul. Nu se stochează și nu se trimit taste individuale, text sau istoricul comenzilor.

**Monitor dominant color:** analizează local un eșantion redus din monitorul ales și trimite doar culoarea dominantă. Monitorul principal poate fi ales automat; lista include monitoarele detectate de Connect. Luminozitatea poate urma audio PC sau inputul filtrat. Opțiunea este indicată printr-o insignă verde pe icoană. Conținutul protejat și unele suprafețe exclusive pot apărea negre în captura Windows GDI.

**Spotify Playback:** Client ID și Client Secret sunt configurabile din rotiță. În aplicația ta Spotify Developer adaugă exact:

`http://127.0.0.1:8897/callback`

Apasă Salvează, apoi Conectează Spotify. Autorizarea se deschide pe calculatorul care rulează Connect; finalizează acordul în acel browser. ID-ul și secretul nu înlocuiesc acordul contului. Se folosește Authorization Code cu PKCE, verificarea `state`, reînnoirea tokenului și permisiunea `user-read-currently-playing`. Refresh tokenul este protejat pe PC prin Windows DPAPI. Playback citește piesa activă de pe cont și îi atribuie o culoare stabilă, inclusiv când redarea vine de pe alt dispozitiv. Lipsa autorizării, credențialele greșite și refuzul/limitarea API apar ca avertizare în listă. Accesul efectiv depinde de aplicația și contul permise de Spotify.

Documentație oficială: [autorizare](https://developer.spotify.com/documentation/web-api/tutorials/code-flow), [redirect URI](https://developer.spotify.com/documentation/web-api/concepts/redirect_uri), [redare curentă](https://developer.spotify.com/documentation/web-api/reference/get-the-users-currently-playing-track).

## Actualizare și verificare

ESP32C3 Dev Module, USB CDC Enabled, **No FS 4MB (2MB APP x2)**. Actualizarea obișnuită a aplicației păstrează setările; nu selecta Erase All Flash. Fișierul complet merged este destinat unei instalări complete și poate șterge datele existente. Nu a fost încărcat firmware pe placă în această sesiune.

Migrarea acceptă configurația și jurnalul de restaurare 0.1.3, precum și backup-urile mai vechi. Exportul doar de personalizare exclude secretul Spotify; restaurarea fără date secrete păstrează secretul existent.

Verificări efectuate fără browser sau controlul aplicației: compilare Native AOT Connect, compilare ESP32-C3, verificarea resurselor incluse în binar, teste pentru managerul web, 45 verificări de integrare Connect, captură audio WASAPI, teste pe funcțiile reale de firmware și backup/restaurare. Inputul și culoarea monitorului au teste cu date sintetice; nu au fost capturate taste sau imagini de ecran pentru verificare. Spotify a fost testat cu răspunsuri API simulate, fără un cont autorizat real.

Rămâne de confirmat manual aspectul, fluiditatea selectorului în aplicație, reacția fizică A/B, controlul cu tastatură/controller și autorizarea Spotify cu aplicația ta.
