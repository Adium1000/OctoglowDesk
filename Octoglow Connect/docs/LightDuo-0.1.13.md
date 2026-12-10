# Octoglow Light Duo 0.1.13

Firmware de test si Octoglow Connect nativ, in foldere, fara arhive.

## Spotify: iluminare si stare

Spotify Playback are categoriile Aspect, Reactie, Luminozitate audio si
Culorile spectrului, ca Now Playing. Exista Solid color, Rainbow, Audio
spectrum, sensibilitate, smoothing, baza/maxim si culori Bass/Mid/High.
Paleta spectrului este comuna surselor audio, asa cum era si anterior.

Optiunea Album accent color analizeaza local coperta oferita de Spotify,
alege o nuanta cromatica vizibila si o normalizeaza pentru benzile RGB.
Nu mai genereaza o culoare din identificatorul piesei. Daca nu exista o
coperta colorata accesibila, revine la culoarea fixa salvata. Coperta este
procesata separat de interogarea redarii, cu cache si limita de descarcare;
nu blocheaza trimiterea telemetriei si nu primeste tokenul API in cerere.

API-ul furnizeaza piesa, artistul si coperta. Spectrul si reactia audio
folosesc sunetul PC-ului cu Connect; nu analizeaza audio de pe alt dispozitiv
Spotify. Pentru o culoare constanta seteaza baza egala cu maximul.

Tile-ul arata piesa si artistul cat timp primeste redare valida.
Limita metadatelor pastreaza caracterele UTF-8 complete, inclusiv diacritice
si emoji, pentru a nu produce JSON invalid la titluri lungi. Intrarea
Spotify Client Credentials are badge verde cu bifa si descrierea conectarii
prin API; nu mai exista un rand separat pentru stare.

## Stabilitate API

Interogarea API era la doua secunde, dar vechiul renderer accepta o proba
doar sase secunde. Un timeout sau o eroare temporara putea astfel produce
revenirea la efectele statice. Ultima redare valida este acum pastrata pana
la 30 de secunde in timpul erorilor temporare, fara a reinnoi artificial
timestampul. Un raspuns gol este tolerat patru secunde pentru tranzitia
intre piese. Pauza explicita, deconectarea si refuzul de acces opresc imediat.
401 incearca refresh si reinterogare o singura data; 429 respecta Retry-After.
Nu se pastreaza redare veche la nesfarsit daca API-ul ramane indisponibil.

## Credentiale si Help Manager

Popupul contine numai categoria Credentiale cu Client ID si Client Secret,
campuri dimensionate egal si butoanele Connect / Disconnect. Secretul salvat
se incarca mascat, poate fi dezvaluit cu ochiul si este sters din camp la
inchidere. Citirile intarziate nu suprascriu editarea sau un popup inchis.

Help este in stanga setarilor Spotify din lista de telemetrie si in General
Management > Help Manager. Ambele folosesc acelasi catalog de ajutor. Connect
reutilizeaza cardurile de ghid si linkurile din Help Manager Clock, cu icoane
Fluent; web reutilizeaza dialogul si SVG-ul local de ajutor Clock.

Ghidul are pasii pentru Dashboard, aplicatie Web API, Redirect URI exact,
credentiale, autorizarea pe PC si verificarea rezultatului. Linkuri oficiale:

- [Spotify Developer Dashboard](https://developer.spotify.com/dashboard)
- [Aplicatii Spotify](https://developer.spotify.com/documentation/web-api/concepts/apps)
- [Redirect URI](https://developer.spotify.com/documentation/web-api/concepts/redirect_uri)
- [Current playback API](https://developer.spotify.com/documentation/web-api/reference/get-the-users-currently-playing-track)

Redirect URI folosit de Connect: http://127.0.0.1:8897/callback

## Compatibilitate, teste si instalare

Layouturile binare de 240 si 32 bytes ale setarilor raman neschimbate;
noile optiuni folosesc spatiul rezervat. Evidentierea tile-ului activ,
telecomenzile, conturile si backupurile existente sunt pastrate.

133 verificari de integrare Connect cu API simulat si imagine sintetica
decodata de Windows, teste firmware de persistenta/migrare si validare,
teste DOM pentru credentiale/Help/iluminare si navigarea tuturor paginilor.
Compilari finale ESP32-C3 si Native AOT, verificarea resurselor incorporate
si a fisierelor livrate. Nu s-a folosit computer use, nu s-a conectat un
cont Spotify real in teste si nu s-a incarcat automat firmware pe placa.

Inchide complet Connect-ul vechi si porneste NativeAot-0.1.13. Dupa firmware,
reincarca pagina web cu Ctrl+F5. Nu este necesar Factory Reset.
