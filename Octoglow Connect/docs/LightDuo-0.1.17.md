# Light Duo 0.1.17

- Now Playing folosește starea reală de redare, fără opțiunea Clock de păstrare la pauză. Citirea titlului este separată de verificarea redării. Erorile temporare nu șterg configurația și nu mai impun o pauză fixă de 2,5 s; setările sunt citite într-o singură cerere cu timp limitat. O oprire explicită a sursei este trimisă și la pauză.
- Pentru Redare curentă, Comenzi tastatură/controller și Notificări există „Aceleași setări pentru ambele ieșiri”. Oprit: poți selecta A sau B și regla separat aspectul, culorile și reacția. Profilurile sunt pe placă și sunt incluse în backup. Sincronizarea globală a benzilor continuă să le trateze ca o singură bandă; dezactiveaz-o pentru profiluri complet independente.
- Telecomanda generică permite schimbarea acțiunilor și parametrilor, păstrând identitatea și codurile butoanelor. Protecția există și în firmware. „Ambele ieșiri” este o opțiune explicită, distinctă de selecția curentă a telecomenzii.
- Web: identitate IR fără container suplimentar, înregistrare ca intrare simplă, opțiuni grupate cu separatoare și colțuri adaptive, apariție/retragere animată, confirmări cu tipografie comună. Connect păstrează Fluent și folosește animația de dezvăluire din Clock pentru opțiunile IR.
- Comutatorul „Fade până la stingere” își păstrează elementele, evitând reconstruirea care întrerupea animația. Intrarea Benzi LED are o pictogramă locală nouă și descrierea Ieșirea A · Ieșirea B.
- Indicatorul stea este definit la începutul paginii, iar bufferul de setări este primul conținut al paginii. Afișarea lui nu mai așteaptă construirea întregii interfețe.

Firmware pentru ESP32-C3, USB CDC activ, partiții No FS 4MB (2MB APP x2), fără Erase All Flash. Pentru actualizare OTA se folosește Octoglow.ino.bin, nu merged.bin. Sursele anterioare sunt păstrate într-un backup în folder separat. Nu s-a rescris placa și nu s-a folosit controlul calculatorului.

La cerere, verificarea acestei versiuni este limitată la revizuirea codului și compilarea ESP32-C3 / Connect Native AOT. Verificarea vizuală și comportamentul pe benzi sunt lăsate utilizatorului; nu sunt declarate teste de funcționare pe hardware.
