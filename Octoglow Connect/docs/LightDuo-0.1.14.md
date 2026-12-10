# Octoglow Light Duo 0.1.14 - Spotify autonom

Spotify API ruleaza acum pe ESP32-C3. Light Duo interogheaza direct contul,
citeste piesa/artistul, extrage local accentul unei coperti JPEG, pastreaza
autorizarea dupa repornire si reinnoieste accesul. PC-ul si Octoglow Connect
pot fi complet oprite. Redarea poate proveni de pe alt dispozitiv Spotify,
pe acelasi cont autorizat, cat timp API-ul raporteaza redarea.

## Conectare de pe telefon

Light Duo trebuie sa fie conectat la WiFi cu internet. Deschide interfata web
de pe telefon, apoi LED strips > Telemetry Manager > Spotify Playback >
Spotify Client Credentials. Introdu Client ID si, daca il folosesti, Secret.
Redirect URI din aplicatia Spotify Developer trebuie sa fie exact:

http://127.0.0.1:8897/callback

Apasa Conectare, apoi Deschide Spotify din ghidul afisat. Dupa autorizare,
browserul incearca sa deschida 127.0.0.1:8897. Este normal sa arate o eroare:
pe telefon nu exista un server local pe acel port. Atinge bara de adrese,
copiaza adresa completa, revino in Light Duo, lipeste-o in campul Adresa de
intoarcere Spotify si apasa Finalizeaza conectarea. Nu copia doar domeniul.

Acesta este un flux manual fara server extern sau aplicatie PC. Nu este o
autorizare mobila cu revenire automata. Pentru o revenire automata ar trebui
un callback HTTPS gazduit sau o aplicatie mobila dedicata. Verificarea cu
un telefon si un cont Spotify real ramane de facut; testele automate verifica
formularul, protocolul PKCE si rezultatele simulate, fara cont real.

Ghidurile din Help Manager web si Connect explica acelasi flux si contin
linkuri catre documentatia oficiala. Verificatorul PKCE ramane pe placa; sesiunea de autorizare expira dupa trei
minute, iar adresa intoarsa este verificata strict.
Codurile repetate, state duplicat/incorect si alte adrese sunt respinse.

## Connect este optional

Connect poate face automat autorizarea initiala in browser pe PC, preluand
revenirea pe portul local 8897 si trimitand numai codul catre placa. Schimbul
codului cu tokenuri este efectuat de Light Duo, prin HTTPS verificat.

Daca versiunea anterioara avea deja autorizare salvata in Connect, noua
aplicatie o transfera o singura data catre dispozitivul autentificat potrivit.
Copia PC este eliminata numai dupa confirmarea salvarii pe placa. Un marcaj
durabil de deconectare impiedica refolosirea automata a unui token vechi.
Cadrele PC nu suprascriu starea sau oprirea sursei Spotify autonome.

## Iluminare si limite audio

Culoarea fixa, accentul copertei si Rainbow functioneaza fara Connect.
Copertile JPEG sunt decodate local, cu memorie limitata; pentru coperti
neutre, indisponibile sau nesuportate se foloseste culoarea fixa salvata.
Activarea/dezactivarea accentului pastreaza culoarea deja extrasa in cache.

Spotify Web API ofera metadate si stare, nu un flux audio pentru spectru.
Spectrul si modularea dupa note pot primi optional audio de la PC prin
Connect. Fara acel semnal se foloseste luminozitatea de baza; la spectru,
culoarea revine la accent/fix. Pentru lumina constanta pune baza=maxim.
Focus, Auto Dim, sincronizarea benzilor, tintele A/B si prioritatile existente
sunt respectate in continuare de rendererul comun.

## Persistenta si executie

Cereri HTTPS verificate cu pachetul CA ESP-IDF, numai dupa sincronizarea
orei. Worker separat de serverul web si rendererul RGB, limite pentru corpul
raspunsurilor, verificarea memoriei libere si tratarea alocarilor nereusite.
Coperta se publica separat de metadatele piesei. API 401 reincearca refresh
o data; 429 respecta Retry-After; erorile temporare nu reinnoiesc artificial
ultima proba valida, care expira dupa 30s. Pauza si refuzul de acces opresc
sursa. Un raspuns gol este tolerat scurt pentru schimbarea piesei.

Autorizarea este salvata separat in NVS, cu checksum si recitire verificata.
La o eroare de stocare, aceeasi scriere este reincercata cel mult o data
la zece secunde, pentru a proteja memoria flash. Nu este returnata de API-ul de stare si nu intra in backupurile de setari.
Factory Reset o sterge. Layouturile si backupurile existente sunt pastrate.
Biblioteca TJpgDec si licenta ei sunt incluse local; nu se incarca fonturi
sau icoane de pe internet.

## Verificare si instalare

142 verificari de integrare Connect, teste ale clientului Spotify real cu
transport simulat, codec JPEG local, stocare/reboot/esecuri, provideri de
telemetrie fara PC si teste DOM ale fluxului pentru telefon. Compilari finale
ESP32-C3 si Native AOT, verificarea imaginilor si a fisierelor livrate.

Inchide Connect-ul vechi. Foloseste NativeAot-0.1.14 si firmware 0.1.14;
dupa incarcare fa Ctrl+F5 in web. Nu este necesar Factory Reset. Sursele si
binarele sunt livrate in foldere, fara ZIP. Nu s-a folosit computer use si
nu s-a incarcat automat firmware pe placa.

Documentatie: [Current playback](https://developer.spotify.com/documentation/web-api/reference/get-the-users-currently-playing-track),
[Redirect URI](https://developer.spotify.com/documentation/web-api/concepts/redirect_uri),
[PKCE](https://developer.spotify.com/documentation/web-api/tutorials/code-pkce-flow),
[Token refresh](https://developer.spotify.com/documentation/web-api/tutorials/refreshing-tokens).
