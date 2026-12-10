# Light Duo 0.1.15 - Spotify fara PC

Corectat cazul in care Spotify afisa piesa, dar benzile se stingeau cu Connect
inchis. Rendererul autonom folosea luminozitatea de baza a reactiei audio;
aceasta poate fi zero pentru a stinge benzile in pauzele audio de pe PC.

Fara un cadru PC recent, Spotify foloseste acum luminozitatea maxima
configurata. Luminozitatea fiecarei benzi si Auto Dim se aplica in continuare.
La revenirea cadrelor PC se pastreaza modularea audio si zero-ul intentionat
pentru liniste. La pierderea PC-ului, spectrul revine la accent/fix si limita
configurata. Maximul zero, oprirea benzii, Focus si pauza raman respectate.

Testele exercita acum chiar functia folosita de rendererul de productie,
inclusiv momentul exact al expirarii PC-ului, toate modurile si timestamp wrap.
Testul vechi verifica un provider simulat si nu acoperea aceasta alegere a
luminozitatii. Autorizarea Spotify si celelalte setari raman pastrate.

Firmware si Connect 0.1.15 in foldere, fara ZIP. Inchide aplicatia veche,
incarca firmware-ul fara Factory Reset si reincarca web cu Ctrl+F5.
Nu s-a folosit computer use si nu s-a incarcat automat firmware pe placa.
