# Light Duo 0.1.16

Spotify Playback și Help Manager au fost eliminate din Light Duo, din firmware, web și Connect. La actualizare sunt eliminate și vechile autorizări Spotify. Redarea curentă din Connect rămâne disponibilă, inclusiv pentru Spotify ca player obișnuit. Setările Clock nu sunt modificate.

- Pornirea și oprirea fiecărei benzi au o tranziție de aproximativ 440 ms, cu luminozitate progresivă și o ușoară nuanță albă. Funcționează din web, Connect și IR; o nouă comandă poate inversa tranziția în curs. Luminozitatea zero rămâne zero.
- Culoarea monitorului folosește o micșorare cu mediere, 96 × 54 de eșantioane și o actualizare comună la cel mult 33 ms. Zonele mari moderat saturate sunt favorizate față de accente mici; filtrarea urmărește continuu nuanța, saturația și intensitatea. Netezirea rămâne reglabilă. Detectarea albului aproape integral și previzualizarea culorilor rămân disponibile.
- Reconectarea automată Wi-Fi poate fi pornită/oprită din Cont și preferințe, cu interval 30–300 s, implicit 30 s. Clienții conectați la AP nu blochează încercările de reconectare. Modul AP ales manual este respectat.
- Editorul IR are categoriile Buton IR, Control și Setări acțiune. Înregistrarea codului este o intrare obișnuită. Sunt disponibile Modifică roșu/verde/albastru, direcție plus/minus, pas 1–100 și selectarea benzii. Valorile canalelor sunt limitate la 0–255. Noile acțiuni sunt păstrate la repornire și în export/import.
- Exportul telecomenzilor personalizate are colțurile de jos corect rotunjite. Au fost corectate denumiri și texte românești în web și Connect.

## Instalare și verificare

Firmware-ul este în acest folder, fără arhivă. ESP32-C3, USB CDC activ, partiții No FS 4MB (2MB APP x2), fără Erase All Flash. Pentru actualizare prin firmware se folosește Octoglow.ino.bin. Nu încărca imaginea merged printr-un actualizator OTA.

Actualizarea păstrează rețelele, contul, benzile, culorile și telecomenzile. Formatele de backup existente sunt compatibile. Sursele anterioare sunt salvate într-un folder de backup înainte de înlocuire.

Verificări automate: compilare ESP32-C3 și Connect Native AOT; teste ale comenzilor și persistenței IR, export/import, animațiilor, reconectării Wi-Fi, autentificării, surselor de telemetrie, navigării și popupurilor; scene sintetice pentru culoarea monitorului. Nu s-au folosit controlul calculatorului, capturi ale ecranului sau rescrierea plăcii.

Pe placa montată verifică: pornire/opriere A și B din IR/web; telecomandă cu R/G/B plus/minus și repornire; export/import; deconectarea și revenirea routerului; culori de monitor în scene cu nuanțe închise, accente mici, alb și negru. Comportamentul fizic al benzilor trebuie verificat de utilizator.
