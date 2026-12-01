# Audit de campanie și de economie

Verificare în Unity 6000.6.8f1, în joc solo, cu salvări temporare. Am urmărit actele II și III (Cupru și Aur), frontierele, flota și bursa din fazele 2 și 3 ale roadmap-ului, apoi trecerea de la meteorit la victoria din poiană.

## Probleme reproduse și corectate

| Sistem | Ce se întâmpla | Comportament verificat |
|---|---|---|
| Pădure | Loviturile mecanice puteau distruge Colosul cu laserul descărcat. În proba rapidă, tocătorul procesase aproximativ 2.100 de unități. | Poți expune inima din timp și poți salva. Ultima lovitură deschide cariera când lemnul procesat și bonusul din rășină ating pragul laserului. Cu o unitate lipsă, cariera rămâne închisă. |
| Frontiere | Poziția exactă în care se oprea robotul putea aparține deja biomului închis. Lovirea unui nod imun putea crește combo-ul. | Deplasarea și dash-ul păstrează robotul în zona accesibilă. Bonusul de lovitură cere daune efective. |
| Carieră | Jurnalul încă trimitea jucătorul să mineze după ce avea destul cupru pentru ultimele bobine. | Misiunea recunoaște încărcătura din rucsac și stocul forjei. Îți spune când să descarci și când poți pleca spre Monolit în timpul procesării. |
| Drone și gater | Două drone puteau încasa marfă de pe același nod. Utilajele puteau distruge meteoritul auriu de eveniment înaintea jucătorului. | Un nod fizic acordă o singură încărcătură. Meteoritul de eveniment rămâne disponibil pentru lovitura și recompensa jucătorului. |
| Bursă | În carieră, bursa anunța BOOM la cupru deși forja îl transforma integral în bobine la un raport fix. | Piața și lista din F1 cotează doar materiile care pot fi vândute în acel moment. Lista se actualizează și la schimbarea destinației unui material în același inel. |
| Miez | Cu rucsacul plin cu alt material, jucătorul putea primi indicația de a extrage materie cuantică ori de a descărca la un receptor care nu accepta încărcătura. | Jurnalul indică descărcarea corectă și revine la extracție când există loc. |
| Victorie | O închidere între lovitura în sămânță și animația finală putea ascunde definitiv ecranul victoriei. După prestigiu, jurnalul putea indica acces la Miez cu perforare T5. | Ecranul de victorie se reia la încărcare până când alegi să continui. După prestigiu rămân victoria și livrarea de meteorit, iar jurnalul arată cum se recumpără T6. |

Condiția pentru lovitura finală și restaurarea fisurii se află în [ForestExpedition.cs](Assets/Scripts/World/ForestExpedition.cs). Livrările, stocul brut și bobinele care mai trebuie produse se întâlnesc în [CopperExpedition.cs](Assets/Scripts/World/CopperExpedition.cs).

Pentru automatizare, eligibilitatea și recoltarea unică a unui nod se verifică în [BaseMineable.cs](Assets/Scripts/World/BaseMineable.cs) și la încărcarea [dronei](Assets/Scripts/Automation/HarvestDrone.cs). Piața verifică traseul real al materialului înainte de a-i publica prețul. [MarketManager.cs](Assets/Scripts/Economy/MarketManager.cs) · [EconomyManager.cs](Assets/Scripts/Economy/EconomyManager.cs)

Transportul fragmentului, starea seminței și reluarea victoriei sunt verificate prin traseul complet al finalului. [CoreExpedition.cs](Assets/Scripts/World/CoreExpedition.cs) · [CoreFinaleCheck.cs](Tools/Playtests/CoreFinaleCheck.cs)

## Ce trebuie produs

| Act | Cerința verificată |
|---|---|
| Pădure | 21.000 de încărcare la Colos. Cu rezerva completă de 1.120 de rășină trebuie să procesezi 19.880 de lemn. Gaterul este opțional. |
| Cupru | 3.300 și 9.000 Cu livrate în galerii, apoi 1.700 de bobine pentru Monolit. Pornind de la zero, releul și Monolitul cer împreună 13.624 Cu, sau 15.224 Cu cu ambele module opționale. Minereul livrat în galerii intră în același total. |
| Aur | 270 și 1.600 de lingouri pentru conductori, plus 75 și 195 de bobine. Cu primul lingou pentru excavator, necesarul este de 11.226 Au din stoc zero. |
| Cristal | 135, 410 și 1.350 de condensatoare pentru turnuri, plus 42, 115 și 225 de lingouri. Cu primul condensator pentru sondă, necesarul este de 9.480 de cristale din stoc zero. |
| Meteorit | 15.000 de unități livrate cumulativ și 9.604.000 Cr pentru Perforare T6. Același transport intră la vânzare. O livrare deja terminată la vechiul prag de 12.000 rămâne valabilă. |
| Miez | 106.001 materie cuantică pentru regulator și trei rezonatoare, plus 1.230 de bobine, 345 de lingouri și 415 condensatoare. Urmează trei sigilii, transportul de 24 s și lovitura în sămânță. |

## Probe și limite

În configurația actuală, proba de contact verifică un dash prin trunchiuri și minereuri, inclusiv un obiect cu mai mulți colizori. Limita totală pe lovitură este de o resursă la început, două de la primul nivel de Undă de șoc și trei de la nivelul cinci. Contactele directe au prioritate. Proba manuală a pădurii a deschis cariera cu 21.000 de lemn procesat, fără gater și cu o singură dronă. A verificat și că fisura rămâne expusă după salvare și că ultima unitate de lemn contează.

Probele de industrie au trecut prin plata Monolitului, montarea conductorilor și a turnurilor, livrarea pentru T6 și instalarea celor trei rezonatoare. La reîncărcare, o comandă de meteorit deja terminată într-o salvare anterioară rămâne îndeplinită. [Probe Unity](Tools/Playtests)

În captura de la gater lucrează șase drone. Flota transportă 18 unități de lemn, dintre care 9 se află la un curier din cadru. Tocătorul a primit deja 54. O probă separată ține 13 unități într-o dronă blocată la un siloz plin și verifică înregistrarea lor o singură dată după descărcare. Harta, trackerul și radarul au fost verificate pe ținta fizică a misiunii. [Flota în joc](output/Interfata/Drone.png) · [Releul carierei](output/Interfata/Relee.png)

Timpii istorici de mai jos ajută la identificarea drumurilor repetitive și a așteptărilor la tocător. Campania avansează când jucătorul îndeplinește obiectivul de pe teren.

| Probă din pădure | Intrare în carieră | Reveniri la tocător numărate de pilot |
|---|---:|---:|
| Rucsacul vechi și vechea barieră | 23:20 | 264 |
| Rucsacul mărit și Colosul deschis doar prin lovituri | 11:53 | 84 |
| Rucsacul mărit și laserul de 20.000 | **27:28** | **289** |

În proba istorică de 27:28, prima dronă a zburat la **6:19**, gaterul a pornit la **9:19**, iar rucsacul ajunsese la **145 de locuri** la ultima trecere. Pilotul numără o revenire când a ieșit la cel puțin 8 m de bază și se întoarce sub 3,2 m cu marfă. Contează și drumurile scurte cu rucsacul parțial plin. În două probe anterioare de calibrare, pragurile de 11.000 și 14.000 au dat **22:49** și **22:14**. Amplasarea copacilor, traseul și succesiunea achizițiilor au variat.

Pentru actele următoare, fiecare probă pornește la intrarea în inel și se încheie când robotul extrage prima resursă din inelul următor. Timpii de mai jos provin din versiunile precedente și reprezintă durate pe act.

| Act cronometrat | Primele probe | Ultima probă înainte de scumpire | Reveniri la bază | Timp petrecut doar așteptând materiale |
|---|---:|---:|---:|---:|
| Cupru → primul aur | 30:03 și 31:33 | **52:58** | 1 | 57 s |
| Aur → primul cristal | 35:50 | **46:39** | 0 | 88 s |
| Cristal → primul meteorit | 46:09 | **1:09:20** | 0 | 52 s |

Testele de regresie au folosit cumpărarea, livrarea, dash-ul, salvarea și încărcarea din joc. Au inclus salvări vechi, depozit plin, plată din două materiale, revenire după prestigiu și închiderea jocului în timpul finalului. Pentru a parcurge toate stările finale în aceeași probă, testul Miezului pornește dintr-un checkpoint și pregătește materialele târzii. Durata unei partide complete până la victorie rămâne de măsurat.

Pilotul cronometrat trimite comenzi de deplasare, aspirare, cumpărare și lovire. Timpii sunt secunde simulate în joc. Distribuția nodurilor, prețurile pieței și alegerile unui jucător pot schimba durata. [Probe Unity](Tools/Playtests) · [Traseul celor șase acte](PLANUL_JOCULUI.md)
