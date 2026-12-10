# Octoglow Light Duo 0.1.6 — Telemetry Manager

Lista web folosește regulile expresive din Tile Manager de la Clock: fundal individual, separare de 2 px, colțuri la capetele listei, hover și stări de reordonare. Butonul de setări folosește exact SVG-ul din Clock.

Insignele de avertizare și de modulare audio/input se păstrează la actualizările live. Nu se recreează la fiecare 500 ms, astfel că animația apare numai când insigna devine vizibilă. Erorile Spotify și ale surselor au descriere roșie; la revenire reapare descrierea normală. Același comportament există în Connect, cu insigna și textul critic folosite efectiv de Clock.

Popup-urile folosesc grupurile de setări, icoanele locale, câmpurile de text și butonul Gata din Clock. Toate opțiunile au icoane; inclusiv ieșirile pentru notificări și datele live ale monitorului. Icoanele Connect rămân Windows Fluent. Nicio resursă vizuală nu este încărcată de pe internet.

Cele două ieșiri, listele separate Fade/Flash, Auto Dim, conturile, Wi-Fi, setările salvate și adaptarea culorii monitorului din 0.1.5 sunt păstrate.

## Verificări

- 80 de verificări ale codului Connect: statusuri RO/EN, protocol, Spotify cu API simulat, izolare între dispozitive și algoritmul pentru culoarea monitorului.
- Teste web fără browser: identitatea insignelor pe actualizări repetate, mesaje roșii și revenirea din eroare, editări nesalvate, icoane în popup-uri și structura listei.
- Comparație automată cu CSS-ul și SVG-ul din sursa Clock; aceeași componentă nativă pentru avertizări.
- Testele locale ale firmware-ului pentru LED A/B, telemetrie, restaurare, conturi, buzzer și IR.
- Compilare Connect Native AOT și firmware ESP32-C3; verificarea resurselor incluse în binar.

Nu s-a folosit computer-use. Aspectul randat nu a fost verificat prin automatizarea interfeței, iar firmware-ul nu a fost încărcat sau testat fizic pe placă în această etapă.

## Fișiere pentru test

Firmware-ul este livrat în folderul `Firmware/Releases/0.1.6`, fără arhivă. `Octoglow.ino.bin` este aplicația pentru actualizare. Folderul `Octoglow` de lângă binare conține sursa completă; sursa curentă este și în `Firmware/Octoglow`.

Connect: `bin/Publish/NativeAot-0.1.6/OctoglowConnect.exe`, împreună cu toate fișierele din același folder.

Setări placă: ESP32C3 Dev Module, USB CDC Enabled, No FS 4 MB (2 MB APP x2). Actualizarea normală a aplicației păstrează setările; nu selecta Erase All Flash dacă dorești să le păstrezi.
