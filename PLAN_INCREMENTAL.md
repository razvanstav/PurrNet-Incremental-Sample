# Analiză & Plan de Game Design Incremental — *Tocătorul Planetar*

Pentru stadiul jucabil, comenzile, timpii verificați și ordinea următoarelor livrări, citește [Planul jocului](PLANUL_JOCULUI.md). Acest document păstrează diagnosticul inițial, variantele de design și istoricul reglajelor. Secțiunile de diagnostic descriu versiunea de la începutul proiectului.

---

## Durata campaniei și deciziile deschise

**Ținta este prima victorie după 4–5 ore de joc activ cumulat**, pe o salvare nouă, cu posibilitatea de a continua în altă sesiune. Pentru primul prototip folosim 4 h 30 min ca reper. Timpul petrecut cu jocul închis poate aduce materiale sau credite. Explorarea, gardienii și ultima livrare cer intervenția jucătorului. Duratele propuse mai jos se vor verifica prin partide complete.

1. **Trecerea dintre Acte (Gardianul de la granița inelului):** Preferăm un **Colos recoltabil cu regenerare de HP** (*DPS Check* incremental pur, fără să omoare jucătorul) sau un **Boss activ** care aruncă și unde de șoc / pericole de evitat?
2. **Aliajele din Rafinărie:** Devin **resurse stocabile de crafting** (cerute împreună cu `Cr` pentru Drone avansate, Relee Laser și Portaluri Warp), sau păstrăm **o singură monedă (`Cr`)** pentru un ritm mai simplu și mai arcade?

---

## 1. Diagnosticul Sincer: De ce nu se simte încă „incremental”?

Am auditat formulele și sistemele actuale din `Assets/Scripts/Economy/ResourceCatalog.cs`, `Assets/Scripts/Upgrades/PlayerUpgrades.cs`, `Assets/Scripts/Economy/EconomyManager.cs` și `Assets/Scripts/Economy/PrestigeManager.cs`. Există **7 motive concrete** pentru care progresia nu are încă „dependența” specifică jocurilor incrementale (*Nodebuster*, *To The Core*, *Digseum*, *Keep on Mining!*):

### 1.1. Totul este aruncat în față din secunda 0 (*Zero Progressive Disclosure*)
În primul minut de joc, jucătorul vede deja:
- Toate cele **18 upgrade-uri** în 4 coloane din `Assets/Scripts/UI/UpgradeShopView.cs` (inclusiv Drone, Relee `[G]`, Penetrare, Contract `1M`).
- Tot meniul `[R] Laborator` cu cele 8 cercetări, Rafinăria de Aliaje, Franciza (`AC`) și Ascensiunea Miezului (`FM`).
- Bursa Galactică, Overclock `[F]`, Radarul `[M]` și Teleportul `[H]`.

Într-un joc incremental bun, **descoperirea treptată a mecanicilor este jumătate din plăcere**. Dacă vezi totul din start, nimic nu te mai surprinde după 15 sau 45 de minute.

### 1.2. Curba matematică este inversată (Inelele 3–6 devin din ce în ce mai ușoare!)
Cifrele reale din cod în acest moment:

| Inel | Resursă | Valoare bază / unitate | Multiplicator Yield Inel | Cost deblocare (`Penetrare`) | Cât durează real să plătești inelul următor? |
|---|---|---|---|---|---|
| 1 | Lemn | `2 Cr` | `1.0×` | Start | ~60–90 secunde pt. `250 Cr` |
| 2 | Cupru | `32 Cr` (`×16`) | `1.4×` | `250 Cr` | ~45 secunde pt. `3.5K Cr` |
| 3 | Aur | `650 Cr` (`×20`) | `1.85×` | `3.5K Cr` | **~3–4 noduri de Aur** plătesc Inelul 4 (`49K Cr`)! |
| 4 | Cristal | `15.000 Cr` (`×23`) | `2.4×` | `49K Cr` | **2 noduri de Cristal** plătesc Inelul 5 (`686K Cr`)! |
| 5 | Meteorit | `450.000 Cr` (`×30`) | `3.2×` | `686K Cr` | **1 singur Meteorit** plătește Inelul 6 (`9.6M Cr`)! |
| 6 | Miez Cuantic | `25.000.000 Cr` (`×55`) | `5.0×` | `9.6M Cr` | `WinGame` (`1M Cr`) e de 25× mai ieftin decât 1 unitate! |

> **Consecință critică:** Pentru că valoarea resurselor crește cu `×16 → ×55` per inel, iar costul de `Penetrare` crește doar cu `×14`, jocul **accelerează necontrolat** în loc să pună „ziduri” (*walls*). Pragul de Prestigiu (`100K Cr` în `PrestigeManager.cs`) valorează mai puțin decât **3 noduri din Inelul 4** — deci un jucător poate ajunge în Inelul 6 din primul run fără să aibă vreodată nevoie de Drone, Aliaje sau Prestigiu!

### 1.3. Nu există un eveniment real de „Sfârșit de Fază”
Trecerea din Inelul 1 în Inelul 2 este doar cumpărarea unui rând din shop (`PENETRARE`). Nu există un scut fizic la `160 m`, nu există un **Boss / Gardian al Inelului** pe care să îl dobori, și nu rămâne în urmă un **Portal Warp** ca să nu mai alergi pe jos `1.500 m` după fiecare reset.

### 1.4. Upgrade-urile sunt doar „aceeași acțiune cu cifre mai mari”
În `UpgradeDefinition.cs`, aproape toate upgrade-urile cresc liniar/polinomial o cifră (`+Damage`, `+Rază`, `+RPM`). Minutul 2 și minutul 60 se joacă mecanic aproape la fel (Dash + ține apăsat RMB + du la Siloz). Lipsesc **pragurile transformative** care schimbă *cum* funcționează personajul și fabrica.

### 1.5. O singură pâlnie monetară (`Cr`) anulează identitatea resurselor
Cuprul, Aurul, Cristalul și chiar Aliajele din `AlloyRefineryController.cs` se transformă toate automat în `Credite (Cr)`. Din cauza asta, Cuprul nu se simte ca *cupru industrial*, ci doar ca „lemn de 16 ori mai scump”.

### 1.6. Lipsa tensiunii vizibile de „Fabrică” (*Pipeline Bottlenecks*)
Ai deja o linie industrială excelentă în 4 pași (**Extracție → Transport → Măcinare → Vânzare**), dar jucătorul nu vede clar pe HUD unde îi este blocajul (*„Produc 45 res/s pe câmp, dar Tocătorul macină doar 12 res/s!”*).

### 1.7. Prestigiul actual (`+10% Cr` per `AC`) se simte ca o pedeapsă, nu ca un salt de putere
Dacă la `100K Cr` resetezi tot (pierzi viteza, rucsacul, dronele, aspiratorul) doar ca să primești `1–2 AC` (`+10%..+20%` bani), niciun jucător nu vrea să apese pe buton. Primul Prestigiu trebuie să ofere **perk-uri permanente care schimbă regulile** (începi direct cu Dronă, păstrezi Portalurile, deblochezi auto-aspirarea etc.) și să-ți crească viteza reală de `3×–5×`.

---

## 2. Arhitectura Nouă: Cele 4 Bucle Incrementale Suprapuse

Un joc incremental memorabil îți schimbă „rolul” pe măsură ce crești: începi ca **Muncitor Manual**, devii **Inginer de Automatizare**, apoi **Magnat de Franciză**, iar la final **Arhitect Planetar**.

```mermaid
flowchart LR
    subgraph B1["Bucla 1: Recoltare manuală"]
        M1["Dash în Copaci"] --> M2["Aspiră Loot (RMB)"]
        M2 --> M3["Toacă în Siloz -> Cr"]
        M3 --> M1
    end

    subgraph B2["Bucla 2: Producție industrială"]
        I1["Drone + Relee pe Câmp"] --> I2["Siloz: Tocător vs Cuptor Aliaje"]
        I2 --> I3["Aliaje Stocate -> Construcții & Evoluții"]
        I3 --> I4["Doborâre Gardian Inel + Portal Warp"]
    end

    subgraph B3["Bucla 3: Prestigiu Franciză (Run 2-5)"]
        P1["Reset Run pt Acțiuni (AC)"] --> P2["Arbore Vizual de Talente Permanente"]
        P2 --> P3["Păstrezi Portaluri + Start Rapid + Mutații"]
    end

    subgraph B4["Bucla 4: Endgame Planetar (Run 6+)"]
        E1["Ascensiune Miez (FM)"] --> E2["Piloni Laser Autonomi pe toată Harta"]
        E2 --> E3["Deschizi Miezul și aduci ultimul fragment acasă"]
    end

    B1 -->|"Sparge Bariera 160m"| B2
    B2 -->|"Zidul Inelului 3"| B3
    B3 -->|"50 AC & Inelul 5-6"| B4
```

---

## 3. Planul pe 6 Acte (Cum treci concret de la o fază la alta în joc)

În loc de treceri invizibile, împărțim jocul în **6 Acte (Ere)**. Fiecare Act are:
1. **Un Scut Energetic fizic** pe granița exterioară a inelului (`160m`, `380m`, `680m`, `1080m`, `1600m`, `2500m`).
2. **Un Gardian Recoltabil al Inelului (Boss Node)** ancorat la poarta de trecere, cu **regenerare pasivă de HP** — asta înseamnă că nu îl poți „ciuguli” timp de 10 minute cu `Damage 5`; trebuie să-ți crești economia și DPS-ul peste regenerarea lui (**DPS Check incremental clasic!**).
3. **O recompensă structurală la doborâre:** Scutul cade permanent în acel run, se activează **Portalul Warp `[1–6]`** lângă Bază și **se deblochează o mecanică nouă** pe HUD/Shop!

| Act | Zonă & Resursă | Ce este vizibil & activ | Gardianul de Frontieră (Cum se termină faza) | Ce deblochează trecerea în Actul următor |
|---|---|---|---|---|
| **Actul I**<br>*Tăietorul Solitar* | **Inel 1 (`0–160 m`)**<br>Lemn | Repari drona, extinzi flota și construiești un fierăstrău mecanizat cu 600 Cr. Două drone transportă încărcăturile la tocător. | **Arborele-Colos** la 159 m. Rădăcinile, laserul și exploatarea forestieră pregătesc ultima lovitură. | Prima carieră, forja de cupru și portalul `2`. |
| **Actul II**<br>*Epoca Forjei* | **Inel 2 (`160–380 m`)**<br>Cupru | Fierăstrăul și cele două drone rămân la lemn. Forjezi o bobină din 8 Cu, construiești releul carierei cu 3 bobine și îl muți între două zone de extracție. | **Monolitul de Cupru** la `378 m`. Montezi 1.050 de bobine, apoi spargi miezul de 8.500 PV. | Se deschide frontiera de la 380 m și poți extrage aur. |
| **Actul III**<br>*Zona auriferă* | **Inel 3 (`380–680 m`)**<br>Aur | Din primul lingou comanzi excavatorul de cupru. Livrezi la două stații lingourile tale și bobinele fabricate automat în carieră. | **Obeliscul Aurifer** la 678 m. Cei doi conductori alimentează descărcările care îi sparg miezul. | Se deschide frontiera de la 680 m și poți extrage cristal. |
| **Actul IV**<br>*Rețeaua Laser* | **Inel 4 (`680–1.080 m`)**<br>Cristal Neon | Primul condensator pornește sonda de aur. Construiești trei turnuri prismatice din condensatori și lingouri. Laserele lor alimentează presa și expun capetele Hidrei. | **Hidra Prismatică** la 1.075 m. Spargi 12 fațete urmărind capul luminat. | Poți extrage meteorit dincolo de 1.080 m. Tasta `5` te duce de la bază în Centura de Impact. |
| **Actul V**<br>*Impact Orbital* | **Inel 5 (`1.080–1.600 m`)**<br>Meteorit Obsidian | Topești **Plăci de Titan Orbital**, controlezi Ploi de Meteoriți, optimizezi multi-prestigiul (`AC` + Cercetări `JC` avansate) și deblochezi **Ascensiunea Miezului (`FM`)**. | **Titanul de Obsidian** la `1.600 m`<br>(`65M HP`, regen `2M HP/s`) | Cade ultima barieră spre Miezul Planetar, **Portal Warp `[6]`**! |
| **Actul VI**<br>*Singularitatea* | **Inel 6 (`1.600–2.500 m`)**<br>Miez Cuantic | Flota aprovizionează releele de lângă Miez. Jucătorul își reglează producția și deschide Miezul în trei etape. | **Miezul Planetar Cuantic** la 2.450 m. | Ultimul fragment ajunge la bază. Activarea seminței în poiana de start încheie campania și deblochează opțional planeta următoare. |

### Finalul propus — ultima livrare

În versiunea actuală, contractul de 1.000.000 Cr deschide panoul de victorie. În scena de joc, locul unui copac doborât redevine eligibil pentru regenerare după 35 s. Pentru campanie propunem ca arborii obișnuiți să crească din nou, cu cioate și puieți vizibili în poienile recoltate. Arborele-Colos lasă un reper permanent la frontieră. Sămânța lui rămâne vizibilă lângă tocător, inclusiv după prestigiu.

1. **Deschizi Miezul.** Releele consumă aliaje livrate de drone. Când au putere, luminează o fisură în înveliș. Intri cu dashul și desprinzi un segment. Dacă alimentarea cade, poți redirecționa o dronă sau regla rafinăria. Fiecare dintre cele trei segmente desprinse rămâne deschis și după reluarea salvării.
2. **Aduci ultimul fragment acasă.** Comanzi transportul către tocător. Urmărești lumina trecând de la releu la releu pe drumul pe care l-ai construit. Prima dronă face ultima livrare. În poiana de start, pornești tocătorul și folosești energia fragmentului pentru a trezi sămânța.
3. **Vezi ce ai schimbat.** Un Colos nou crește lângă bază, iar camera arată pădurea și rețeaua pe care ai construit-o în jurul ei. Victoria se salvează aici. Poți reveni pe aceeași planetă cu fabrica în funcțiune sau poți începe opțional o planetă mai grea. Ambele alegeri păstrează prima victorie în profil.

---

## 4. Cele 5 Mecanici care Adaugă Profunzime Incrementală Reală

### 4.1. Deblocare Progresivă (*Progressive Unlocks* + Carduri Teaser `[???]`)
- La începutul unui profil nou, HUD-ul și Magazinul arată doar esențialul (fără poluare vizuală).
- Următorul sistem apare mereu ca **un singur card misterios blocat** (ex. `[??? — Doborâți Arborele-Colos la 160m]` sau `[??? — Strânge 200 Cr]`), astfel încât jucătorul are **mereu un obiectiv pe termen scurt (2 min), mediu (10 min) și lung (30 min)**.
- Odată ce ai deblocat un sistem o dată în carieră (ex. Laboratorul `[R]` sau Radarul `[M]`), interfața lui rămâne cunoscută și după Prestigiu.

#### Măsurarea inițială, înainte de introducerea epavei

Am cronometrat patru partide de la apariția jucătorului în `GameScene`, pe profiluri cu progres zero, în Unity 6000.6.8f1. Jucătorul automat a folosit dash și aspiratorul pe copacii din apropiere și s-a întors pe jos cu rucsacul plin (6 sloturi). Bursa, loviturile critice și contractele au fost active. Până la 200 Cr nu a cumpărat upgrade-uri și nu a folosit teleportarea sau Overclock.

| Sold atins | Timp de joc în cele patru partide | Descărcări complete la bază |
|---|---:|---:|
| 120 Cr (prețul dronei în versiunea testată) | 23,4–27,8 s | 3–5 |
| 200 Cr (pragul ales pentru semnalul epavei) | 29,4–38,2 s | 4–6 |

În partida cronometrată în timp real, soldul a ajuns la 120 Cr după 25,4 s. La 33,0 s, contractul pentru 150 Cr câștigate a plătit încă 75 Cr, ducând soldul la 225,06 Cr. Celelalte trei partide au folosit pași de simulare de 1/30 s. Într-o a cincea partidă, cumpărarea imediată prin `B → 4 → 1` a activat prima dronă la 24,1 s. Traseul automat presupune că jucătorul cunoaște deja comenzile.

**Păstrăm prețul de 120 Cr.** Pe fiecare traseu, trecerea de la 120 la 200 Cr a durat între 6,0 și 10,4 s. Toate cele patru partide au trecut de 200 Cr prin recompensa contractului. În prototip, la 200 Cr câștigate în total se aude semnalul epavei. Îi vezi lumina sub un trunchi căzut la lizieră. Deschizi o crăpătură cu dash-ul și aduci șasiul acasă pentru reparație. Între timp poți investi în impact pentru a sparge trunchiul mai repede sau în rucsac pentru a face mai puține drumuri.

#### Prototip jucabil — de la epavă la cupru

În Unity, `Tools → Playtests → Forest to Copper (Fresh Save)` pornește scena de joc cu un slot nou în `Library/ForestPlaytest`. HUD-ul măsoară timpul de joc de la apariția personajului și afișează ambele rezultate când cade Colosul. Slotul obișnuit rămâne disponibil la următoarea pornire normală.

La 200 Cr câștigate apare semnalul epavei. Recuperezi șasiul prin dash, îl aduci la tocător și repari drona cu 120 Cr după ce tocătorul a procesat 470 de unități. Primul zbor și cele două rădăcini tăiate deschid niveluri de atelier. Laserul se încarcă pe măsură ce tocătorul lucrează. După repararea dronei, copacii tăiați de jucător la cel mult 28 m de ținta marcată dau și rășină direct în laser. Poți slăbi scoarța în timp ce se încarcă. Ultima lovitură asupra Colosului deschide frontiera fizică, acordă penetrarea necesară cuprului și lasă sămânța la bază.

Prima versiune cu atelierul disponibil integral a permis 122 de achiziții în 3 min 11 s, suficiente pentru a deschide cuprul. După introducerea nivelurilor de atelier, o partidă a ajuns la cupru în 17 min 52 s, dar a petrecut 10 min 34 s la bază cu marfă în rucsac și silozul ocupat în proporție de cel puțin 90%. Din acest motiv, descărcarea jucătorului are acum prioritate față de drone, iar rășina oferă o activitate la frontieră.

În reglajul testat, laserul cere cumulativ 1.150, 2.400 și 6.100 de unități. Rășina poate acoperi până la 150, 420 și respectiv 1.120 din aceste totaluri. HUD-ul arată cât mai încape la fiecare țintă. Între două drumuri la frontieră poți îmbunătăți tocătorul sau poți folosi [F] pentru Overclock.

Am măsurat timpul de joc de la prima comandă pe salvări noi în Unity 6000.6.8f1. Comenzile automate folosesc deplasarea, loviturile, aspirarea și tranzacțiile magazinului. Fiecare cadru de simulare avansează cu 1/15 s, cu fizica la 1/50 s. Fiecare strategie are o singură partidă pe o hartă generată pentru ea.

| Cum a jucat | Primul zbor | Prima rădăcină | A doua rădăcină | Colosul |
|---|---:|---:|---:|---:|
| Cumpărături la bază, scoarță slăbită din timp și rășină la fiecare țintă | 5:20 | 8:55 | 12:37 | 18:59 |
| Cumpărături dese, inclusiv din teren, producție la tocător | 4:42 | 9:07 | 12:28 | 20:05 |
| Cumpărături dese și Overclock manual timp de 3:22, producție la tocător | 5:03 | 7:51 | 9:50 | 16:17 |

Pe traseul cu rășină, prima bucată de cupru a căzut la 19:00. Din total, aproximativ 4 min 41 s au trecut la descărcare, cu marfă în rucsac și silozul ocupat în proporție de cel puțin 90%. Aceasta este porțiunea de urmărit într-o primă partidă cu un jucător nou. Scenariul automat se poate repeta prin `Tools/Playtests/ForestBench.cs` cu `ForestBench.StartResin`.

#### De la prima dronă la exploatarea forestieră

Prima dronă costă 120 Cr la reparație. Poate tăia copaci cu laserul și transporta lemn singură. După prima rădăcină, atelierul permite cumpărarea celei de-a doua drone prin `B → 4 → 1`. Cele două drone și 600 Cr sunt condițiile pentru a monta fierăstrăul cu `T` la șantierul marcat. Utilajul taie, așază buștenii în stivă și se oprește când stiva e plină. Cele două drone ridică încărcături și le duc la tocător.

Exploatarea intră în regim normal după 12 transporturi acceptate la bază. Poți lucra la rădăcini, rășină și scoarța Colosului în timp ce echipa face probele. Pădurea continuă să alimenteze tocătorul când jucătorul pleacă la cupru. A treia dronă devine disponibilă după a doua rădăcină. După pădure, flota poate crește până la 12. Primele două drone deservesc fierăstrăul construit, celelalte pot lucra în inelele la care ajung.

Laserul Colosului cere acum 10.000 de unități de biomasă procesată și rășină cumulate. După a doua rădăcină, exploatarea permite cumpărarea nivelului 2 de lame pentru tocător. În partida automată de pe o salvare nouă, prima dronă a zburat la 5:30, fierăstrăul a pornit la 9:16, al doisprezecelea transport a ajuns la 10:53, iar al doilea nivel de lame a fost cumpărat la 15:15. Colosul a căzut la **23:20** și prima bucată de cupru a căzut la **23:21**. Personajul a petrecut cumulat 5:22 la descărcare cu silozul ocupat în proporție de cel puțin 90%. Într-o partidă anterioară în care era disponibil un singur nivel de lame în pădure, Colosul a căzut la 27:09.

#### Prototip jucabil — de la primul zăcământ de cupru la aur

În Unity, `Tools → Playtests → Copper Quarry (Fresh Checkpoint)` pornește direct după Colos, cu utilajul forestier și două drone, forja goală și un slot de test separat. Apasă `2` la bază pentru a ajunge la intrarea în carieră. Dronele continuă să aducă lemn la tocător când te îndepărtezi de pădure. Cuprul are propriul stoc la forjă, inclusiv atunci când silozul de lemn este plin.

1. Sparge zăcămintele cu clic stânga și aspiră cu clic dreapta. Când ai 24 Cu, apasă `H` și apropie-te de tocător pentru prima descărcare. La capacitatea de bază, forja prelucrează automat câte 8 Cu în 4,8 secunde și păstrează bobinele.
2. Revino în carieră cu `2`. Apasă `G` lângă un zăcământ ca să construiești releul cu primele 3 bobine. Releul adună cuprul de pe sol și îți descarcă rucsacul când te apropii. Îl poți muta gratuit cu `G`, iar portalul bazei te aduce ulterior la noua lui poziție.
3. Urmărește marcajul și mută releul în prima galerie, între 235 și 315 m de bază. Trimite 1.800 Cu prin releu. Mută-l apoi dincolo de 315 m și livrează 5.000 Cu din galeria adâncă. Ambele livrări alimentează forja și contribuie la bobinele pentru Monolit. La intrare, un zăcământ obișnuit are 65 PV. Aproape de aur ajunge la 715 PV, iar filoanele mari dau mai mult minereu.
4. Lângă releu poți investi bobine în capacitatea forjei cu `J`. Primul nivel costă 40 de bobine și permite două bobine pe ciclu. Al doilea costă 160 și permite trei. Creditele produse de drona din pădure îți plătesc îmbunătățirile de impact și de randament din magazinul `B`.
5. Cu cele două livrări încheiate și 1.050 de bobine în stoc, lovește Monolitul cu un dash pentru a le monta. Următoarele lovituri desprind înfășurările și sparg miezul. Avaria persistă la salvare. Dincolo de Monolit poți sparge primul zăcământ de aur.

Prețurile în credite pentru impact, randament, rucsac și unda de șoc cresc după deschiderea cuprului, începând de la nivelurile deținute 8, 5, 5 și respectiv 3. Prima treaptă din noua grilă costă de trei ori prețul de bază al acelui nivel. Suplimentul de preț crește cu 18% pe nivel timp de zece niveluri. La impact, de exemplu, trecerea de la nivelul 8 la 9 costă 474 Cr, iar următoarea costă 772 Cr. Grila continuă după aur.

Înainte de adăugarea exploatării forestiere, testul pornea după Colos, cu o dronă, impact 8, randament 4, forjă fără cercetare și stoc gol. Pe traseul automat, în Unity, se folosesc comenzile de joc pentru săpat, aspirat, mutarea releului și cumpărături. Pe prima hartă, releul a intrat în funcțiune la 1:03, primul modul la 4:07, prima galerie la 8:22, al doilea modul la 9:35 și galeria adâncă la 20:50. Primul aur a căzut la **31:33**. A existat o singură întoarcere la bază, cu primul transport de 24 Cu. În carieră au fost cumpărate 11 niveluri din magazin. Forja a avut tot minereul necesar ultimelor bobine timp de 4:26, perioadă în care livrările suplimentare au continuat să îi accelereze ciclul.

Pe a doua hartă, releul a fost construit la 0:57, galeriile au fost finalizate la 8:12 și 21:48, iar primul aur a căzut la **31:58**. Cele două curse au cerut câte o revenire la bază și câte 11 niveluri cumpărate din teren. Aceste durate măsoară timpul de joc al unui traseu cunoscut. Pentru o primă partidă cu un jucător nou, timpul de descoperire a comenzilor și ritmul de cumpărare rămân de măsurat.

Traseul se poate repeta prin `Tools/Playtests/CopperBench.cs` cu `CopperBench.Start`. Verificările pentru alocarea dronelor, economia forjei și reluarea progresului se găsesc în `CopperFleetCheck.cs` și `CopperCraftCheck.cs` din același director.

Cu exploatarea forestieră și două drone la punctul de pornire, o nouă partidă de la Colos la primul aur a durat **30:03**. Jucătorul a revenit o singură dată la bază și a cumpărat 13 niveluri de upgrade din carieră. Fiecare act este cronometrat separat, pe un profil de test.

#### De la primul aur la cristal

După Monolit, treci frontiera de la 380 m. Dacă ești la bază, tasta `3` te duce la postul aurifer. Adu 6 Au la post pentru un lingou. În zona de aur, apasă `G` cu un lingou în stoc. Excavatorul pornește la releul din cariera de cupru, iar lângă tine apare releul aurifer. Îl muți gratuit cu aceeași tastă. Excavatorul fabrică o bobină la 8 secunde și lucrează și în absența jucătorului. Fierăstrăul și transportoarele forestiere își continuă cursele.

La 500 m instalezi primul conductor cu un dash după ce ai strâns 180 de lingouri și 60 de bobine. Conductorul alimentează a doua presă de turnare. Un lingou cere în continuare 6 Au, iar timpul de turnare scade de la 3 la 1,5 secunde. La 615 m, al doilea conductor consumă 1.040 de lingouri și 160 de bobine. Loviturile în miezul Obeliscului alimentat produc descărcări electrice. Distrugerea lui deschide zona de cristal și acordă nivelul de penetrare necesar. În editor, traseul începe prin `Tools → Playtests → Gold Frontier (Fresh Checkpoint)`.

În testul automat de la intrarea în zona de aur, primul conductor a intrat în funcțiune la 9:21 și al doilea la 35:21. Primul cristal a căzut la **35:50**. În acest timp, excavatorul a produs 267 de bobine, tocătorul a procesat 8.822 de unități de lemn și personajul a mutat releul de șapte ori, fără să revină la bază. Așteptarea materialelor a însumat 2:14.

#### De la primul cristal la meteorit

După Obelisc intri în cavernă pe jos sau apeși `4` de la bază. Spargi un zăcământ și duci 5 unități de cristal la terminalul de la 688 m. Presa formează primul condensator fotonic în 3 secunde. Cu `G` în cavernă îl folosești pentru a instala sonda la releul de aur și a primi propriul releu mobil de cristal. Sonda livrează un lingou la 8 secunde. Gaterul și excavatorul de cupru își continuă lucrul.

Pe drumul spre Hidra Prismatică montezi prin dash cele trei turnuri. Fiecare extrage câte două unități de cristal la 8 secunde și le trimite la presă. Poți continua să extragi manual cât timp utilajele lucrează.

| Amplasament | Condensatori | Lingouri de aur | Ce pune în funcțiune |
|---|---:|---:|---|
| 785 m | 90 | 35 | Primul laser începe să extragă din filon. |
| 910 m | 270 | 95 | Al doilea laser alimentează și lentila presei. Un condensator se formează în 1,8 secunde. |
| 1.035 m | 900 | 185 | Al treilea laser închide circuitul și expune capetele Hidrei. |

Cu toate turnurile pornite, un singur cap al Hidrei strălucește intens. Lovește-l prin dash și urmărește cum lumina trece la alt cap. După a douăsprezecea fațetă poți trece în Centura de Impact. În editor, traseul începe prin `Tools → Playtests → Crystal Caverns (Fresh Checkpoint)`.

În testul de la Obelisc la primul meteorit, sonda a pornit la 0:08, iar turnurile la 5:11, 18:40 și 45:39. Hidra a căzut la **46:00**, iar primul meteorit la **46:09**. În acest timp, sonda a livrat 345 de lingouri, excavatorul a produs 345 de bobine și tocătorul a procesat 11.367 de unități de lemn. Jucătorul a mutat releul de 25 de ori și a așteptat cumulat 3:44, fără să se întoarcă la bază. O probă separată a verificat întoarcerea cu `H` și plecarea cu `5` la intrarea în centură, la 1.088 m.

### 4.2. Evoluții Mecanice la Nivelul 10 și 20 (*Paradigm Perks*)
În loc de un simplu `+35%` ascuns la fiecare 10 niveluri, fiecare upgrade primește la **Nivelul 10** și **Nivelul 20** o **mutație mecanică vizibilă pe card**:
- **Impact Dash:**
  - *Lvl 10 — Străpungere (Cleave):* dacă un Dash omoară dintr-o lovitură un nod, jucătorul **nu se mai oprește**, ci trece direct prin el în următorul copac/minereu!
  - *Lvl 20 — Dâră de Plasmă:* lasă în urmă o urmă incandescentă timp de `2s` care arde nodurile atinse.
- **Rază Aspirator:**
  - *Lvl 10 — Magnet Permanent 360°:* aspiri automat tot loot-ul pe o rază de `7 m` în jurul tău **fără să mai apeși Click Dreapta** (`RMB` rămâne un turbo-con pe distanță dublă!).
  - *Lvl 20 — Compresor Graviton:* bucățile aspirate fuzionează în zbor și valorează `+35%` mai mult în Siloz.
- **Turație Tocător (RPM):**
  - *Lvl 10 — Regulator Termic:* Overclock-ul `[F]` poate fi lăsat pe **Mod Automat** (pulsează singur până la `90%` căldură fără să intre în blocaj de supraîncălzire!).
  - *Lvl 20 — Dublă Măcinare:* `25%` șansă ca o unitate măcinată să fie procesată de două ori fără a consuma resursa.
- **Flotă Drone:**
  - *Lvl 4 — Dronă Escortă:* una dintre drone zboară permanent lângă jucător și aspiră în locul tău pe teren!
  - *Lvl 8 — Recoltare în Roi:* dronele primesc lasere duble și `+100%` capacitate.
  - *Lvl 12 — Comandament Autonom:* dronele pot depune direct la cel mai apropiat **Releu `[G]`**, scurtând drumul de 5 ori pe harta de 5 km!

### 4.3. Aliajele devin Materiale Industriale Stocabile (Economie cu 2 Viteze)
- Adăugăm un comutator simplu pe Rafinărie: **Cotă Topire (`OFF` / `25%` / `50%`)** + modul **Stocare vs. Auto-Vânzare**.
- Fiecare inel are propriul **Lingou / Aliaj Stocabil** (*Brichete*, *Bobine Cupru*, *Lingouri Aur*, *Condensatori Cristal*, *Plăci Titan*, *Nuclee Cuantice*).
- Upgrade-urile de **Automatizare grea** (Drone de la #3 în sus, Releele `[G]`, transformarea Releelor în Turnuri Laser, activarea permanentă a Portalurilor Warp) cer **Credite + Aliaje**!

### 4.4. Arbore Vizual de Prestigiu stil *Nodebuster* (în Tab-ul `[R]`)
Transformăm Franciza (`AC`) dintr-un bonus plat de `+10%` într-un **Arbore Ramificat de ~16–20 Noduri Permanente** cumpărate cu `AC` și `JC`:
- **Ramura Viteză & Start Rapid:** *„Începi fiecare run cu 500 Cr + 1 Dronă”*, *„Păstrezi Portalurile Warp cucerite anterior”*, *„+60% Viteză de bază permanentă”*.
- **Ramura Devorator (Activ):** *„Combo-ul de Dash urcă până la ×5.0”*, *„Unda de Șoc trage automat loot-ul spre tine”*, *„Criticele la Dash dau direct Credite instant”*.
- **Ramura Megafabrică (Idle/Automatizare):** *„Releele trag cu laser în nodurile din jur”*, *„Rafinăria produce dublu fără consum suplimentar”*, *„Bursa vinde automat stocul de rezervă la vârful BOOM”*.

### 4.5. Indicator Live de „Echilibru Industrial” (*Pipeline Meter* pe HUD)
În cardul Tocătorului (stânga-sus) adăugăm o linie de diagnoză în timp real:
- `INTRARE: +38.4/s` (Jucător + Drone + Relee) vs. `IEȘIRE: -22.0/s` (Tocător + Cuptor)
- Dacă **Intrarea > Ieșirea**, bara Silozului pulsează portocaliu: *„SILOZ ÎN UMPLE — Crește RPM / Lame!”*.
- Dacă **Ieșirea > Intrarea**, Tocătorul afișează *„SUB CAPACITATE — Trimite mai multe Drone / Recoltează!”*.

---

## 5. Rebalansarea Matematică (Cum reparăm curba de progresie)

Reperele de mai jos sunt minute de joc activ cumulate pe aceeași salvare, inclusiv după Franciză sau Ascensiune. În primul prototip testăm pădurea până la cupru. În partide cu jucători noi cronometrăm primul upgrade, zborul dronei și doborârea Colosului. Urmărim și porțiunile în care jucătorii repetă același drum fără să mai aibă o decizie de luat.

| Inel | Valoare Resursă (Acum → **Propus**) | HP Nod Normal (Acum → **Propus**) | HP Gardian Frontieră (**Nou**) | Timp țintă & Rol în Progresie |
|---|---|---|---|---|
| **1 · Lemn** | `2 Cr` → **`2 Cr`** | `10` la lizieră | Două rădăcini cu 230 și 420 PV. Colosul are 1.400 PV și regenerează 15 PV/s după încărcare, până la scoarța deja deschisă. | **0–20 min.** Repari drona, dobori Colosul, păstrezi sămânța și deschizi drumul spre cupru. |
| **2 · Cupru** | Minereul alimentează forja în timpul actului. Preț propus pentru vânzarea după Monolit de **18 Cr**. | **65–715 PV**, după adâncime | **8.500 PV**. Daunele se acumulează după montarea bobinelor. | **20–55 min.** Interval țintă pentru campanie. Construiești releul și extinzi exploatarea spre Monolit. |
| **3 · Aur** | 6 Au pentru un lingou | **420–2.520 PV** pentru un zăcământ obișnuit | **120.000 PV**, cu descărcări generate de conductori | Ținta de durată a actului este de 35–45 min. Pornești extracția automată a cuprului și alimentezi Obeliscul. |
| **4 · Cristal** | 5 unități pentru un condensator fotonic | **650–3.250 PV**, în funcție de adâncime | 3 capete și 12 fațete | Ținta pentru acest act este de 40–55 min. Cele trei turnuri asigură extracția și deschid drumul spre meteorit. |
| **5 · Meteorit** | `450K Cr` → **`25.000 Cr`** (`×14`) | `2.400` → **`28.000`** | **`65M HP`** (`2M/s` regen) | **155–220 min.** Pregătești ascensiunea și asiguri aprovizionarea până la marginea planetei. |
| **6 · Miez** | `25M Cr` → **`450.000 Cr`** (`×18`) | `9.500` → **`260.000`** | Trei segmente alimentate de fabrică. Pragurile se calibrează în prototip. | **220–270 min.** Deschizi cele trei segmente ale Miezului, trimiți fragmentul acasă și trezești sămânța. |

---

## 6. Ordinea de Execuție (În 4 Etape)

1. **Etapa 1 — Curba Matematică + Deblocarea Progresivă (*Progressive Disclosure*):**
   - Rebalansăm valorile resurselor, HP-ul nodurilor și pragul primei Francize (`50K Cr`).
   - Ascundem la început de save elementele avansate (Drone, Relee, Rafinărie, Bursă, Laborator) și le dezvăluim treptat cu notificări/bannere + carduri teaser `[???]`.
   - Adăugăm indicatorul live `Intrare/s vs. Ieșire/s` pe cardul Silozului.
2. **Etapa 2 — Cele 6 Bariere Fizice, Gardienii de Inel & Portalurile Warp `[1–6]`:**
   - Construim scutul energetic pe fiecare frontieră + câte un Gardian 3D uriaș (cu bară de HP & regenerare) la fiecare poartă.
   - La doborâre: explozie + banner de Act Nou + activare **Portal Warp** la Bază ca să te poți teleporta direct la începutul oricărui inel cucerit.
   - Retragem contractul `WinGame (1M Cr)` din shop. Victoria se înregistrează când trezești sămânța cu fragmentul livrat în Actul VI.
3. **Etapa 3 — Evoluțiile Mecanice (Lvl 10 / 20) & Aliajele Stocabile pentru Crafting:**
   - Implementăm perk-urile care schimbă gameplay-ul (*Dash străpungător fără oprire*, *Magnet pasiv 360°*, *Auto-Overclock*, *Dronă Escortă*, *Relee cu Laser*).
   - Transformăm Aliajele în stoc real folosit la construcții avansate.
4. **Etapa 4 — Arborele Vizual de Prestigiu (`AC` / `FM`) & Ecranul de Victorie / Endless:**
   - Înlocuim lista simplă de Prestigiu din `[R]` cu **Arborele de Noduri Permanente** conectate vizual.
   - După ultima livrare și trezirea arborelui, afișăm victoria. Poți continua pe planeta actuală sau poți porni explicit o planetă de nivel superior.
