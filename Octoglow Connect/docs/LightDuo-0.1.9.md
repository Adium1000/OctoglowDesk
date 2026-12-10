# Octoglow Light Duo 0.1.9

Firmware de test ESP32-C3 și Octoglow Connect nativ. Livrare în foldere, fără arhive.

## Telemetry Manager, web și Connect

- Setările Focus Mode conțin programarea, cu aceleași controale de interval ca Auto Dim. Comutatorul manual rămâne în pagina Telemetry Manager și poate fi acționat și prin IR.
- Spotify Client Credentials are o fereastră separată pentru Client ID, Client Secret, conectare/deconectare, starea contului, Redirect URI și ajutor. Ochiul citește secretul salvat numai la cererea utilizatorului. Secretul nu intră în loguri sau în actualizările periodice de stare.
- Now Playing și Spotify au luminozitate de bază și maximă. Spotify poate modula culoarea piesei după audio PC; două valori egale păstrează o intensitate constantă. Nivelurile se aplică peste luminozitatea benzii și Auto Dim.
- Spectrul audio are culori configurabile pentru Bass, Mid și High. Aceste culori se folosesc în modul Audio spectrum; modularea intensității monitorului păstrează nuanța monitorului.
- Keyboard/Controller Input poate folosi culoare fixă, alb peste culoarea curentă sau fade spre o culoare aleasă. Netezirea este reglabilă. Dacă altă telemetrie are prioritate sub input, tranziția pornește din culoarea ei; altfel din efectul benzii.
- Colțurile grupurilor se calculează după rândurile vizibile. Au fost eliminate indiciile cerute din popupurile Now Playing, input, Spotify și Notifications. Comportamentul notificărilor a rămas neschimbat.

## Telecomenzi IR

- Generic RGB Remote este un profil încorporat, cu cele 24 de coduri originale. Poate fi pornit/oprit și exportat. Nu poate fi redenumit, șters sau editat.
- Maximum trei telecomenzi în total, incluzând profilul generic. Fiecare profil personalizat permite 50 de apăsări scurte și 15 comenzi Hold, în liste separate.
- Același cod poate avea o acțiune pentru apăsare scurtă și alta pentru Hold. Hold se recunoaște după 700 ms de repetări; acțiunea scurtă așteaptă eliberarea când există și Hold. Codurile în conflict pot fi păstrate în profiluri dezactivate; activarea a două profiluri care ar acționa simultan același cod este refuzată.
- Ștergerea cere confirmare. Fiecare telecomandă poate fi exportată în JSON. Add a Remote permite creare sau import.
- Selecția ieșirilor este proprie fiecărei telecomenzi. Butoanele fără ieșire fixă folosesc selecția curentă, implicit ambele. Profilul generic păstrează selecția prin Hold pe Brightness +/−.
- Configurațiile vechi și backupurile sunt migrate. Dacă existau deja trei profiluri personalizate, sunt păstrate temporar împreună cu noul profil generic. Exportă și șterge unul personalizat pentru a reveni la limita de trei; nu se pierde automat niciun profil.
- Captura pentru înregistrare și citirea comutatorului folosesc răspunsuri scurte, fără retransmiterea întregii liste de coduri la fiecare verificare.

## Connect și consistență

- Account & Preferences folosește aceleași componente Clock pentru pornire și cont. Datele de autentificare sunt actualizate numai pentru Light Duo, păstrând contul Clock.
- Power Options și Automatic Sleep folosesc implementarea comună Clock, cu instrucțiuni adaptate hardware-ului Light Duo.
- About folosește structura Information/Software și componenta comună pentru hostname. Telecomenzile au buton explicit de setări, comutator și ștergere. Textele pictogramelor sunt centrate; Desk folosește pictograma Fluent PC1 în locul celei de document.
- Mesajele de succes/eroare comune sunt adaptate dispozitivului. Crearea/importul telecomenzilor nu afișează toast de succes.

## Date Spotify

Ajutorul inclus este local. Deschiderea Dashboard-ului sau a documentației externe se face numai la apăsarea linkului de către utilizator.

1. Intră în [Spotify Developer Dashboard](https://developer.spotify.com/dashboard).
2. Creează/deschide aplicația pentru Web API.
3. Adaugă în Settings exact `http://127.0.0.1:8897/callback` la Redirect URIs și salvează.
4. Copiază Client ID și Client Secret în fereastra dedicată.
5. Alege Connect Spotify și aprobă accesul în browserul PC-ului care rulează Connect.

Referințe: [Spotify Apps](https://developer.spotify.com/documentation/web-api/concepts/apps), [Redirect URIs](https://developer.spotify.com/documentation/web-api/concepts/redirect_uri). Pictograme native: [Segoe Fluent Icons](https://learn.microsoft.com/en-us/windows/apps/design/iconography/segoe-fluent-icons-font).

## Instalare și verificări

ESP32C3 Dev Module, USB CDC Enabled, No FS 4MB (2MB APP x2), core 3.3.4. Partițiile și pinii rămân cei existenți. Pentru actualizare se folosește `Octoglow.ino.bin` la 0x10000 sau fluxul de upload al sketchului. Nu este necesar Erase All Flash; acesta ar șterge setările și sesiunile salvate.

Fișierele din folderul NativeAot trebuie păstrate împreună, inclusiv OctoglowConnect.pri.

Verificări: teste locale ale handlerelor firmware, migrare și backup, 104 verificări Connect cu servicii Spotify/Light Duo simulate și imagini sintetice, teste DOM fără browser, comparații cu componentele Clock, compilare ESP32-C3 și Native AOT. Acestea verifică structura și comportamentul codului; nu reprezintă o inspecție vizuală pe ecran sau un test pe benzile/telecomanda fizică. Nu s-a folosit computer use și nu s-a încărcat firmware pe placă.
