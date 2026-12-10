# Octoglow Light Duo 0.1.11

Remediere pentru regresiile din 0.1.10. Livrare in foldere, fara arhive.

## Meniuri web

La rescrierea sectiunilor IR au lipsit inchiderile a doua containere: ecranul
telecomenzii devenea copilul ecranului IR, iar popupurile comune deveneau copii
ai telecomenzii. Cand navigarea ascundea ecranul parinte, ascundea si ecranul
nou sau popupul, chiar daca acesta primea clasa open.

Ecranele sunt acum independente. Grupul selectiei curente este inchis inainte
de lista butoanelor. Popupurile comune, inclusiv bufferul Loading User Settings,
sunt in afara ecranelor. A fost mutat la acelasi nivel si dialogul Wi-Fi.

Sunt verificate structura HTML efectiv livrata, toate cele 20 de pagini si 48
de popupuri/scrimuri, apoi handlers reali de navigare, valorile/editorul IR,
crearea telecomenzilor, limita, setarile telemetriei, intervalul Focus,
sunetele si Alerts, Backup/Restore si dialogurile comune. Nu se foloseste un
browser sau computer use pentru aceste teste.

## Conectare

Raspunsul public /authstate din 0.1.10 continea de doua ori completed. Cititorul
JsonNode din Connect respingea raspunsul la accesarea proprietatilor, desi
discovery il putea detecta. Cauza a fost confirmata pe raspunsul public real
al placii, care raporta cont configurat si neblocat. Nu s-au trimis credentiale
si nu s-au modificat setari pentru acest diagnostic.

Firmware-ul are un singur producator al raspunsului, fara campuri duplicate.
Connect foloseste acelasi cititor tipizat pentru verificarea identitatii,
pagina dispozitivului si dialogul de autentificare. Cititorul accepta strict
cazul legacy din 0.1.10 cu completed repetat identic; identitatile duplicate
sau valorile contradictorii raman respinse. Astfel noul Connect poate functiona
cu 0.1.10 inainte de actualizarea placii.

## Verificare si instalare

117 verificari Connect, teste ale handlerilor firmware, producatorului JSON
real si interfetei web fara browser. Noul cititor Connect a fost verificat si
cu endpointul public al placii existente. Compilari finale ESP32-C3 si Native
AOT; verificare a resurselor incorporate si a fisierelor copiate.

Nu se schimba formatul setarilor sau partitiile. Nu este necesar Factory Reset.
Inchide complet Connect-ul vechi, porneste executabilul din NativeAot-0.1.11,
actualizeaza firmware-ul si reincarca pagina web cu Ctrl+F5.

Firmware-ul nu a fost incarcat automat. Nu s-a testat vizual aplicatia si nu
s-a executat o autentificare pe placa reala; fluxul complet de autentificare
a fost verificat cu dispozitive locale simulate si forma exacta a raspunsului.
