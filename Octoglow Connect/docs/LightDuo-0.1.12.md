# Octoglow Light Duo 0.1.12

Firmware de test si Octoglow Connect nativ, in foldere, fara arhive.

## Telecomenzi

Blocul de stocare anterior ocupa 4.704 octeti chiar si cand cele doua
telecomenzi personalizate aveau foarte putine taste. Rescrierea atomica a
acelui bloc putea esua in NVS. Diagnosticul numai de citire pe placa existenta
a confirmat RAM disponibil, 275 intrari NVS libere si blocul IR de 4.704 octeti.

Noua salvare comprima fara pierderi zonele zero, verifica integral recitirea
si adopta setarile numai dupa confirmare. Nu sterge datele vechi inainte de
salvare. Formatele anterioare sunt citite in continuare. Formatul backupurilor
si jurnalelor ramane neschimbat, iar exportul pastreaza numele si fiecare cod.

Un test cu doua taste personalizate si a treia telecomanda noua salveaza 421
octeti in loc de 4.704. Sunt verificate recitirea, esecul scrierii, toate cele
100 de taste personalizate si fluxuri corupte/trunchiate. Testul de memorie
limitata reproduce limita de scriere; confirmarea pe montaj ramane necesara.
O versiune firmware mai veche nu citeste formatul comprimat nou; pentru
revenire foloseste exportul/backupul, care pastreaza formatul vechi complet.

Did you know are SVG cu atribute numerice corect citite de HTML si aliniere
verticala pentru titlu si descriere. Sunt pastrate limita de trei telecomenzi,
codurile existente, selectia iesirilor si editarea telecomenzii generice.

## Alerts

Web foloseste exact SVG-urile locale din Clock pentru acces web, login,
login blocat si pierderea WiFi, inclusiv iconita de titlu. Connect foloseste
aceeasi functie de mapare Fluent ca meniul Clock. Alerts se deschide prin
ContentDialog chiar daca navigarea celorlalte configurari este pe pagini.
Selectiile sunetelor se salveaza si sunt retinute la redeschiderea popupului.

## Evidentierea telemetriei

Firmware-ul raporteaza separat sursele primite si sursele folosite efectiv
de renderer. Calculul respecta prioritatile, iesirile A/B/sincronizate,
suprapunerea notificarilor, blending-ul inputului, Auto Dim, Focus,
somnul, pornirea/oprirea iesirilor si expirarea datelor. Pot fi evidentiate
mai multe surse cand iesirile sau straturile sunt controlate diferit.

Web foloseste acelasi tile-live ca Tile Manager Clock. Connect foloseste
acelasi marker de accent animat. Pierderea conexiunii elimina marcajele vechi.
In Account & Preferences > Interface exista Highlight the Active Tile, in
acelasi loc ca la Clock. Preferinta este comuna web/Connect, persistenta si
inclusa in backup; layoutul binar al setarilor existente nu se schimba.

## Verificare si instalare

120 verificari Connect, teste ale handlerilor firmware, migrarii, stocarii
limitate, sursei efective si DOM-ului complet livrat. Compilari finale ESP32-C3
si Native AOT, verificare a resurselor incorporate si a fisierelor copiate.
Nu s-a folosit computer use si nu s-a incarcat automat firmware pe placa.

Inchide complet Connect-ul vechi si porneste NativeAot-0.1.12. Dupa firmware,
reincarca pagina web cu Ctrl+F5. Nu este necesar Factory Reset.
