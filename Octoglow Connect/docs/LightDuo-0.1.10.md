# Octoglow Light Duo 0.1.10

Firmware de test ESP32-C3 și Octoglow Connect nativ. Livrare în foldere, fără arhive.

## Telecomenzi

- Comenzile de apăsare se aplică imediat. Hold și selecția benzilor prin Hold pe luminozitate au fost eliminate. Repetările IR pentru luminozitate sunt limitate la 100 ms; repetările celorlalte comenzi nu declanșează acțiuni suplimentare.
- Generic RGB Remote păstrează cele 24 de taste, care pot fi editate. Numele telecomenzii, numărul de taste și existența profilului rămân fixe. Reset & Export include resetarea cu confirmare și exportul. Resetarea păstrează comutatorul de activare.
- Telecomenzile personalizate păstrează limita de 50 de taste și pot fi redenumite, oprite sau șterse. Categoria lor finală este Export. Limita totală rămâne trei telecomenzi, inclusiv cea generică; Add a Remote devine estompat la limită.
- Codurile și acțiunile normale din versiunile precedente sunt migrate. Vechile intrări Hold sunt omise, conform eliminării funcției. Backupurile și jurnalul exact din 0.1.9 rămân citibile. Formatul compact nou include și tastele generice modificate.
- Crearea unei telecomenzi este verificată prin meniul efectiv Create, inclusiv salvarea în handlerul real și persistența. Erorile de salvare apar în formular. Selecția benzilor este prezentată într-o intrare cu pictogramă; explicația generală este în cadrul Did you know? al Clock.
- Acțiunile au pictograme pentru pornire/oprire, luminozitate, culoare și efect. În Connect, intrarea telecomenzii se deschide prin click și respectă preferința Clock pentru pagini sau popupuri; comutatorul și ștergerea sunt separate.

## Interfața web

- Dialogul Loading: User Settings folosește structura Clock. Pagina parțial încărcată rămâne ascunsă până se aplică primul răspuns valid. La eroare rămâne disponibilă reîncărcarea, fără afișarea valorilor implicite ca și cum ar fi setările reale.
- Intervalul Focus deschide efectiv grupul pliat și folosește câmpuri de oră dimensionate pentru dialog. Hintul de sub programare a fost eliminat.
- LED Strips are accentul de iluminare. Textele vizibile despre dispozitiv folosesc Light Duo.
- Spațiul de deasupra butonului Done din adăugarea telecomenzilor a fost aliniat cu dialogurile existente.

## Sunete

Pe lângă Startup sound sunt disponibile New Notification, IR Signal Received și o intrare Alerts. În Alerts se configurează New Login, Web Interface Accessed, WiFi Connection Lost și Login Blocked. Fiecare folosește aceleași preseturi locale. Modificarea unui sunet îl poate reda automat pentru alegere; Connect nu mai are buton separat Preview.

Evenimentele sunt conectate la firmware, respectă volumul, mute și somnul. Notificările respectă Focus și activarea telemetriei. Semnalele IR repetate nu umplu coada audio. Sunetele noi sunt implicit None, pentru păstrarea comportamentului existent până sunt configurate. Sunt incluse în backup.

## Telemetrie și culoare

- Citirea planului de telemetrie rulează separat de generarea cadrelor; planul valid anterior rămâne activ până se termină citirea celui nou.
- Colectarea inputului are interval de 8 ms; bucla live verifică sursele interactive la 20 ms, inclusiv când nu era încă un efect activ. Apăsările scurte păstrează numai numărul de butoane într-o fereastră scurtă, pentru a putea fi observate de cadrul următor. Nu se trimit identități de taste sau text.
- Metadatele Now Playing sunt verificate la 150 ms în loc de 750 ms. Răspunsurile JSON ale firmware-ului dezactivează întârzierea TCP pentru pachetele mici. Aceste intervale sunt parametrii procesării; latența fizică totală trebuie verificată pe montajul real.
- Monitor dominant color are Color smoothing, pe dispozitiv, în web și Connect. Zero aplică imediat noua nuanță. Politica existentă de detectare a albului și adaptare RGB rămâne activă.
- Pickerul nativ folosește o imagine de 840 × 840 pentru un control de 280 × 280. Imaginea este calculată în fundal și păstrată în cache. Culoarea aleasă se actualizează în timpul mișcării, iar editarea culorilor benzilor folosește actualizări RAM și o salvare persistentă amânată, fără scrieri în flash la fiecare pas al roții.
- În Connect, descrierea Focus se află în intrare; popupul are pictograma și descrierea Focus, ore lizibile și nu mai conține hintul eliminat. Coșurile acțiunilor sunt permanente lângă setări și comutator; Edit a fost eliminat doar din lista nativă.

## Autentificare Connect

- Connected deschide confirmarea de deconectare. Deconectarea oprește sursele Light Duo și șterge parola/sesiunea locală pentru acel dispozitiv; nu schimbă contul Clock.
- Forget golește și sesiunile din memorie. Un dispozitiv redescoperit cere autentificare, în dialog cu aspect Clock și texte Light Duo. Sesiunile valide ale dispozitivelor deja conectate continuă să funcționeze după repornire.
- About are Sign-in details pentru adresa, portul și contul Light Duo. Identitatea dispozitivului este verificată înainte de trimiterea credențialelor, inclusiv când se schimbă adresa.
- Configurarea inițială nativă poate distinge contul creat de finalizarea OOBE.

## Livrare și verificare

ESP32C3 Dev Module, USB CDC Enabled, No FS 4MB (2MB APP x2), core 3.3.4. Partițiile și pinii existenți sunt păstrați. Pentru actualizare: Octoglow.ino.bin la 0x10000 sau upload sketch; fără Erase All Flash.

Testele rulează handlerii firmware reali cu adaptoare locale, migrarea și backupurile, DOM-ul fără browser și 108 verificări Connect cu servicii simulate și imagini sintetice. Se verifică separat cazul de uitare/deconectare, bufferul de încărcare și ierarhia reală HTML. Compilările ESP32-C3 și Native AOT și fișierele finale sunt verificate. Nu s-a folosit computer use, nu s-a inspectat vizual aplicația și nu s-a încărcat firmware pe placă în această sesiune.
