# Analiză & Plan de Game Design Incremental — *Tocătorul Planetar*

Acest document păstrează în repository (sincronizat prin `git` între toate dispozitivele) analiza matematică și planul complet prin care transformăm *Tocătorul Planetar* într-un **joc incremental autentic, cu etape clare, surprize pe parcurs și bucle care se transformă radical**.

---

## Întrebări Deschise de Decizie (De ales înainte de implementarea Etapei 1)

1. **Trecerea dintre Acte (Gardianul de la granița inelului):** Preferăm un **Colos recoltabil cu regenerare de HP** (*DPS Check* incremental pur, fără să omoare jucătorul) sau un **Boss activ** care aruncă și unde de șoc / pericole de evitat?
2. **Aliajele din Rafinărie:** Devin **resurse stocabile de crafting** (cerute împreună cu `Cr` pentru Drone avansate, Relee Laser și Portaluri Warp), sau păstrăm **o singură monedă (`Cr`)** pentru un ritm mai simplu și mai arcade?
3. **Durata țintă a jocului complet (Actele I → VI):** Țintim o experiență intensă de tip *Nodebuster / To The Core* (**~2–4 ore** până la spargerea Miezului Planetar), sau un incremental de cursă lungă (**10+ ore** cu accent mai mare pe idle/offline)?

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
    subgraph B1["Bucla 1: Manuală (Min 0-8)"]
        M1["Dash în Copaci"] --> M2["Aspiră Loot (RMB)"]
        M2 --> M3["Toacă în Siloz -> Cr"]
        M3 --> M1
    end

    subgraph B2["Bucla 2: Industrială (Min 8-30)"]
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
        E2 --> E3["Spargerea Nucleului Planetar (Final)"]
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
| **Actul I**<br>*Tăietorul Solitar* | **Inel 1 (`0–160 m`)**<br>Biomasă (Lemn) | Doar **6 upgrade-uri de bază** (Impact, Viteză, Propulsie, Rucsac, Aspirator, RPM Tocător). UI super curat! La `80 Cr` apare Overclock `[F]`; la `200 Cr` apare prima **Dronă**. | **Arborele-Colos Străvechi** la `160 m`<br>(`600 HP`, regen `15 HP/s`) | Cade bariera spre Cupru, se activează **Portalul Warp `[2]`**, se deblochează **Cuptorul de Aliaje** și **Unda de Șoc Dash**! |
| **Actul II**<br>*Epoca Forjei* | **Inel 2 (`160–380 m`)**<br>Cupru | Cuptorul topește **Bobine de Cupru** (stocabile!). Cu ele construiești **Relee de Câmp `[G]`**, extinzi Flota de Drone și deblochezi **Radarul `[M]`**. | **Monolitul de Cupru** la `380 m`<br>(`8.500 HP`, regen `220 HP/s`) | Cade bariera spre Aur, se activează **Portalul Warp `[3]`**, se deblochează **Bursa Galactică** și **Tab-ul Franciză (`[R]`)**! |
| **Actul III**<br>*Corporația & Bursa* | **Inel 3 (`380–680 m`)**<br>Aur | Topești **Lingouri Imperiale**, speculezi valurile **BOOM** pe Bursă. Aici apare **primul mare Zid matematic** — e momentul ideal pentru **Franciza #1 (Prestigiu)**! | **Obeliscul Aurifer** la `680 m`<br>(`120K HP`, regen `3.500 HP/s`)<br>*(Cere practic Franciza #1 + Aliaje)* | Cade bariera spre Cristal, **Portal Warp `[4]`**, se deblochează **Abilitățile Active** și **Supra-încărcarea Releelor**! |
| **Actul IV**<br>*Rețeaua Laser* | **Inel 4 (`680–1.080 m`)**<br>Cristal Neon | Cu **Condensatori Fotonici**, Releele `[G]` devin **Turnuri Laser Auto-Minere** care sparg singure cristalele din jur și le transmit instant la Bază! | **Hidra Prismatică** la `1.080 m`<br>(`2.5M HP`, regen `75K HP/s`) | Cade bariera spre Meteorit, **Portal Warp `[5]`**, se deblochează **Dronele Grele Orbitale**! |
| **Actul V**<br>*Impact Orbital* | **Inel 5 (`1.080–1.600 m`)**<br>Meteorit Obsidian | Topești **Plăci de Titan Orbital**, controlezi Ploi de Meteoriți, optimizezi multi-prestigiul (`AC` + Cercetări `JC` avansate) și deblochezi **Ascensiunea Miezului (`FM`)**. | **Titanul de Obsidian** la `1.600 m`<br>(`65M HP`, regen `2M HP/s`) | Cade ultima barieră spre Miezul Planetar, **Portal Warp `[6]`**! |
| **Actul VI**<br>*Singularitatea* | **Inel 6 (`1.600–2.500 m`)**<br>Miez Cuantic | Toată planeta lucrează ca o megastructură automatizată (Drone + Turnuri Releu + Rafinărie Singularitate + Multiplicatori `FM`). | **Miezul Planetar Cuantic** la `2.450 m`<br>(`2.5B HP` — **Boss-ul Final al Jocului**) | **Victorie Planetară Reală** (cinematică/ecran de triumf cu statistici complete) + deblocare **Mod Infinit (Planeta Tier 2+)**! |

---

## 4. Cele 5 Mecanici care Adaugă Profunzime Incrementală Reală

### 4.1. Deblocare Progresivă (*Progressive Unlocks* + Carduri Teaser `[???]`)
- La începutul unui profil nou, HUD-ul și Magazinul arată doar esențialul (fără poluare vizuală).
- Următorul sistem apare mereu ca **un singur card misterios blocat** (ex. `[??? — Doborâți Arborele-Colos la 160m]` sau `[??? — Strânge 200 Cr]`), astfel încât jucătorul are **mereu un obiectiv pe termen scurt (2 min), mediu (10 min) și lung (30 min)**.
- Odată ce ai deblocat un sistem o dată în carieră (ex. Laboratorul `[R]` sau Radarul `[M]`), interfața lui rămâne cunoscută și după Prestigiu.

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

| Inel | Valoare Resursă (Acum → **Propus**) | HP Nod Normal (Acum → **Propus**) | HP Gardian Frontieră (**Nou**) | Timp țintă & Rol în Progresie |
|---|---|---|---|---|
| **1 · Lemn** | `2 Cr` → **`2 Cr`** | `10` → **`12`** | **`600 HP`** (`15/s` regen) | **Min 0–6 (Run 1):** înveți bucla de bază, iei prima Dronă, spargi poarta la `160 m`. |
| **2 · Cupru** | `32 Cr` → **`18 Cr`** (`×9`) | `45` → **`65`** | **`8.500 HP`** (`220/s` regen) | **Min 6–16 (Run 1):** pornești Forja, pui primul Releu `[G]`, spargi poarta la `380 m`. |
| **3 · Aur** | `650 Cr` → **`160 Cr`** (`×9`) | `180` → **`420`** | **`120K HP`** (`3.5K/s` regen) | **Min 16–25 (Run 1 → Zid #1):** ajungi la **`50K Cr`**, faci **Franciza #1**, revii de 4× mai puternic și spargi Obeliscul! |
| **4 · Cristal** | `15K Cr` → **`1.800 Cr`** (`×11`) | `650` → **`3.200`** | **`2.5M HP`** (`75K/s` regen) | **Run 2–3:** construiești Rețeaua de Turnuri Laser `[G]`, folosești Bursa & Aliajele, faci Francizele #2–#3. |
| **5 · Meteorit** | `450K Cr` → **`25.000 Cr`** (`×14`) | `2.400` → **`28.000`** | **`65M HP`** (`2M/s` regen) | **Run 4–5:** flotă completă 12 Drone + Relee pe toată harta + pregătire **Ascensiune Miez (`50 AC`)**. |
| **6 · Miez** | `25M Cr` → **`450.000 Cr`** (`×18`) | `9.500` → **`260.000`** | **`2.5B HP`** (Boss Final) | **Run 6+ (Post-Ascensiune `FM`):** cucerirea Miezului Planetar și deblocarea Modului Infinit. |

---

## 6. Ordinea de Execuție (În 4 Etape)

1. **Etapa 1 — Curba Matematică + Deblocarea Progresivă (*Progressive Disclosure*):**
   - Rebalansăm valorile resurselor, HP-ul nodurilor și pragul primei Francize (`50K Cr`).
   - Ascundem la început de save elementele avansate (Drone, Relee, Rafinărie, Bursă, Laborator) și le dezvăluim treptat cu notificări/bannere + carduri teaser `[???]`.
   - Adăugăm indicatorul live `Intrare/s vs. Ieșire/s` pe cardul Silozului.
2. **Etapa 2 — Cele 6 Bariere Fizice, Gardienii de Inel & Portalurile Warp `[1–6]`:**
   - Construim scutul energetic pe fiecare frontieră + câte un Gardian 3D uriaș (cu bară de HP & regenerare) la fiecare poartă.
   - La doborâre: explozie + banner de Act Nou + activare **Portal Warp** la Bază ca să te poți teleporta direct la începutul oricărui inel cucerit.
   - Înlocuim vechiul `WinGame (1M Cr)` din shop cu înfrângerea **Miezului Planetar Cuantic** în Actul VI.
3. **Etapa 3 — Evoluțiile Mecanice (Lvl 10 / 20) & Aliajele Stocabile pentru Crafting:**
   - Implementăm perk-urile care schimbă gameplay-ul (*Dash străpungător fără oprire*, *Magnet pasiv 360°*, *Auto-Overclock*, *Dronă Escortă*, *Relee cu Laser*).
   - Transformăm Aliajele în stoc real folosit la construcții avansate.
4. **Etapa 4 — Arborele Vizual de Prestigiu (`AC` / `FM`) & Ecranul de Victorie / Endless:**
   - Înlocuim lista simplă de Prestigiu din `[R]` cu **Arborele de Noduri Permanente** conectate vizual.
   - Adăugăm ecranul real de triumf la spargerea Miezului Planetar + opțiunea de continuare în **Planeta Nivel 2+ (Endless)**.
