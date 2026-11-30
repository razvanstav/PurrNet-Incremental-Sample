# Tocătorul Planetar — fișe vizuale pentru Unity

Începe cu **pilotul, prima dronă și tocătorul**. Pune-le împreună în poiana de start și privește-le prin camera de joc. Dacă distingi dintr-o privire fața dronei, gura tocătorului și direcția în care aspiră pilotul, ai stabilit limbajul vizual pentru restul jocului.

## Imagine-țintă pentru poiana de start

Atașează [referința originală a dronei și a tocătorului](<../Faza I - drona si tocatorul.png>) și copiază acest prompt pentru o singură imagine. Urmărește dacă poți vedea ce transportă drona, unde îl lasă și pe unde poate pleca pilotul mai departe.

```text
Create a single 16:9 in-game camera frame for a playable low-poly forest clearing. Use the attached drone and shredder image as the model reference. From an elevated three-quarter orthographic camera, place the small vacuum-equipped pilot at lower left, the charcoal twin-rotor drone in mid-flight at center carrying one horizontal log underneath, and the receiving shredder at right. Keep the log clearly silhouetted just above the open yellow octagonal rim so both toothed shafts remain visible. Show the drone's orange cap and cyan visor. Warm late-afternoon light catches the fresh end grain and hopper lip against cool blue-green forest shadows. Low ferns and two broad tree crowns frame a clear trail back toward the standing trees, with walkable lanes around the machine. Give the ground quiet, broad shapes and the pilot enough room to turn. Edge-to-edge gameplay frame, free of HUD, text, logos, arrows or borders.
```

## Cum folosești fișele

1. **Generează o singură fișă pe rând.** Copiază integral blocul în engleză de sub asset. Fiecare bloc precizează singur subiectul, vederile și lumina. Pentru primele trei asseturi, atașează și [imaginea proiectului cu drona și tocătorul](<../Faza I - drona si tocatorul.png>).
2. **Păstrează prima foaie aprobată.** Atașeaz-o la generațiile următoare din aceeași familie. Pentru variații, cere aceeași carcasă și schimbă partea care își schimbă funcția — roata de excavare, cleștele de încărcare sau lentila. O schiță bună îți arată unde este prinsă fiecare piesă și în ce direcție se poate mișca.
3. **În Unity, verifică întâi silueta.** Blochează volumele cu primitive la dimensiunea de joc, apoi compară-le cu foaia văzută de sus. Punctele de interacțiune și zonele de lovire se iau din prefabul sau scriptul existent. Dimensiunile artistice de mai jos sunt repere de compoziție.

În imaginea de referință, drona are **două** rotoare carenate, capac portocaliu și vizor frontal turcoaz. La bază, muchia galbenă descrie complet gura octogonală a tocătorului. În interior se disting două axe cu dinți intercalați. Folosește aceste trei detalii drept etalon la refacerea primelor modele.

## Ordinea în care merită făcute

| Lot | Ce construiești | Ce verifici în joc |
| --- | --- | --- |
| Prima poiană | Pilot, dronă reparată și epavă, tocător, copac, buștean, ciot, rădăcină cu rășină | Poți urmări cu ochii traseul unui buștean de la copac la tocător. |
| Atelierul din pădure | Gater cu stivă, dronă cu încărcătură, Arborele-Colos | Lama, lemnul aflat la tăiere și stiva pentru drone se disting între ele. |
| Cupru și aur | Noduri și produse, releu, forjă, presă de lingouri, excavator, Monolit, conductori și Obelisc | Un jucător poate arăta unde se descarcă, unde se produce și unde lovește. |
| Cristal | Sondă auriferă, presă de condensatori, turn cu filon și Hidra | Dintr-o singură imagine se văd punctul lovit de fascicul și capul vulnerabil. |
| Meteorit și Miez — concepte | Troliu, presă, Titan, Miez în trei segmente, fragment, transport și sămânță | Verifici proporțiile și traseul ultimei livrări înainte de modelarea finală. |

Personajul, utilajele și gardienii primelor patru acte au roluri jucabile în prototip. Fișele propun finisajul lor vizual. Dincolo de Hidră, zăcămintele de meteorit se pot deja sparge, iar prototipul include și terenul dinspre Miez. Utilajele, gardienii și finalul din ultimele două acte de mai jos sunt **propuneri de campanie**.

## Repere comune de artă și scară

| Element | Ce păstrăm |
| --- | --- |
| Formă | Una sau două mase mari pentru carcasă, o piesă secundară pentru funcție. Muchii teșite late, fețe plane, rosturi suficient de mari ca să se vadă cu camera de joc. |
| Material | Metal vopsit mat în antracit, suprafață deschisă pe oțelul frecat, lemn cu două-trei tonuri. Aurul are muchii late, iar sticla opacă a cristalului are fațete clare și lumină în interior. |
| Culoare | Galben-portocaliu pe piese industriale și margini de alimentare. Turcoaz pal pe senzori. Lemn brun cu tăietură crem, cupru arămiu cu patină verde, aur galben, cristal rece, meteorit aproape negru cu fisură chihlimbarie, materie cuantică violet. |
| Funcționare | Un material separat pe zona luminoasă. Când utilajul lucrează, se mișcă o piesă cu rol precis. La oprire, silueta, poziția piesei sau starea stivei îți explică ce s-a oprit. |
| Scară de probă | Convenție de lucru de 1 unitate Unity pe metru. Prefabul actual al jucătorului are un BoxCollider local de 1 × 1 × 1, centrat la Y = 0,5. Folosește-l ca gabarit în scena de probă și dimensionează vizualele pe rădăcinile existente. |
| Cameră | Testează cu un unghi de trei sferturi de sus și cu zoomul folosit în joc. Lasă culoarele de dash și punctele de încărcare libere. Separă capetele Hidrei și păstrează gura tocătorului deschisă spre cameră. |

## Prima poiană și exploatarea forestieră

### Pilotul cu aspirator

Propunere de costum pentru personajul controlat de jucător. La zoom mic trebuie să recunoști partea din față și locul din care pornește aspirația.

```text
Design the playable field mechanic for a forest salvage game. If the supplied orange drone and shredder reference is attached, echo their charcoal casing, amber top and small cyan light. Use a short broad silhouette, a square backpack with a round collection chamber, a cream helmet, sturdy boots and a wide bell-mouth vacuum held just forward of the waist. The hose hugs the body. Pose both feet on the ground, knees slightly bent, nozzle clear of the legs. Show the empty intake opening and the rear service hatch. Show the same object in aligned orthographic front, right and top views plus one elevated three-quarter gameplay view. Matte faceted low-poly diorama art, broad bevels, soft neutral light, plain mid-gray background. Keep the sheet free of lettering, labels, arrows, HUD and watermarks.
```

**În Unity**, așază tălpile pe planul Y = 0. Păstrează corpul vizual sub obiectul care primește deformarea la dash. Originea conului vizual se aliniază cu direcția reală de aspirare.

### Prima dronă, șasiu și încărcătură

O singură familie de drone servește reparația, zborul și cursele cu lemn. Silueta epavei trebuie să poată fi recunoscută după reparație.

```text
Model the first repairable forestry drone from the attached forest drone and shredder reference, when supplied. Match its two side-by-side ducted horizontal rotors, charcoal guards, vented orange top plate and single cyan front visor. Put two short grabber arms under the belly, clear of the rotor discs. Show the intact empty drone in the main views. Add two smaller silhouettes beside them, the exact same frame with one bent rotor guard and a dark visor, then the repaired drone carrying one horizontal log in its claw. Show the same object in aligned orthographic front, right and top views plus one elevated three-quarter gameplay view. Matte faceted low-poly diorama art, broad bevels, soft neutral light, plain mid-gray background. Keep the sheet free of lettering, labels, arrows, HUD and watermarks.
```

**În Unity**, pune câte un pivot în butucul fiecărui rotor. Ancorează bușteanul sub burtă și senzorul în față. Înlocuiești vizualul și comuți încărcătura pe aceeași dronă.

### Tocătorul central și silozul

Buncărul trebuie să arate clar în ce intră bușteanul și ce îl mărunțește. În joc se vede și cât material s-a strâns.

```text
Design the central industrial shredder using the attached forest drone and shredder reference when available. Preserve its squat charcoal octagonal base, wide yellow hopper lip and two intermeshing toothed shafts visible inside. A cyan status window sits low on the near side. Show an elevated open-hopper view that reveals both shafts, an empty hopper and a separate removable faceted wood-chip mound that fits inside. Include a small matching side vent for the overclock state and a clear side-on view of its hinge. Show the same object in aligned orthographic front, right and top views plus one elevated three-quarter gameplay view. Matte faceted low-poly diorama art, broad bevels, soft neutral light, plain mid-gray background. Keep the sheet free of lettering, labels, arrows, HUD and watermarks.
```

**În Unity**, așază câte un pivot pe axa longitudinală a fiecărui arbore de tăiere. Stiva din siloz urcă pe Y. Gura de alimentare rămâne liberă și se aliniază cu punctul de descărcare.

### Copacul, bușteanul și regenerarea

Copacul și bușteanul sunt necesare primului lot. Puietul și etapele de creștere propun o prezentare vizuală pentru regenerare.

```text
Design a harvestable broadleaf tree family for a low-poly forest ring. A crooked forked trunk carries two broad angular leaf masses with a clear lower trunk for the player's dash. On the same sheet give the standing tree, the cut stump with a pale concentric cut face, a single short transport log of matching diameter and bark, then a small two-leaf sapling on the same soil patch. Use rich bark, honey-colored heartwood and two muted greens. Make the log readable below a small industrial drone. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, folosește aceeași origine la sol pentru arbore și ciot. Centrează originea bușteanului și aliniază axa lungă cu prinderea dronei. Evită frunzișul care ascunde trunchiul la camera de joc.

### Gaterul și stiva pentru drone

Este utilajul care separă tăierea de transport. Două drone trebuie să poată fi văzute ridicând încărcături din același loc.

```text
Design a small field sawmill on two skids. A dark open steel bed feeds exactly one brown log along a straight track into a vertical circular steel blade with a visible axle and a partial amber guard. A side rack holds six removable logs in a low stack, open overhead for drone pickup. Show the feed carriage near and far, one separate transport log, and the same rack empty and full. A small geared motor drives the blade. Keep the feed track, blade and output rack readable from above. Show the same object in aligned orthographic front, right and top views plus one elevated three-quarter gameplay view. Matte faceted low-poly diorama art, broad bevels, soft neutral light, plain mid-gray background. Keep the sheet free of lettering, labels, arrows, HUD and watermarks.
```

**În Unity**, lama are pivotul în ax. Bușteanul de alimentare culisează pe o singură axă. Pregătește șase poziții pentru stivă. Aliniază marginea stivei cu punctul de ridicare folosit de drone.

### Arborele-Colos și cele două rădăcini

Primul gardian trebuie să poată fi citit drept arbore din aceeași pădure. Jucătorul pregătește rădăcinile și lovește inima din trunchi.

```text
Design an ancient stationary forest colossus, a massive living tree with a leaning trunk, five spreading buttress roots and a clustered faceted crown. Reveal an amber resin heart low on the near face of the bark. Beside the tree place two detached root landmarks for separate sites, each an arch with a resin seam reachable at walking height. Add the post-victory stump and a thumb-shaped amber seed with two green leaves. Repeat the same bark grain direction, footprint and heart position in the intact and split trunk views. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, rădăcinile sunt două repere independente în lume. Păstrează o piesă pentru scoarță, una pentru inimă și stări distincte pentru arbore și ciot. Sămânța are și o instanță la bază.

## Cariera și zona auriferă

### Materialele de producție

Zăcământul, bucata aspirată și piesa prelucrată au siluete diferite. Poți folosi decupajele aprobate ca referințe pentru iconuri.

```text
Design a physical material progression sheet for a small industrial game. Arrange three horizontal families. Copper is a pale limestone outcrop with burnt-orange rectangular inclusions, a squat rough ore chunk and a dense wire coil with a round hole. Gold is a stepped ochre outcrop, a heavy faceted yellow nugget and a trapezoidal bullion bar. Crystal is a three-spired cyan cluster on dark slate, a single bright shard and a palm-sized photonic capacitor with two graphite contacts around a faceted lens. Each processed piece must remain recognizable as a black silhouette. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, nodurile au origine la sol și volum de lovire simplu. Bucățile de loot au origine la centru. Bobina are un gol real, lingoul are profil trapezoidal, condensatorul are doi poli.

### Releul mobil de livrare

Aceeași familie de relee deservește cariera, aurul și cristalul. Un releu marchează locul de descărcare și poate fi mutat de jucător.

```text
Design a portable material drop-off beacon built for a salvage crew. Use a low three-foot base, a tall tapered charcoal pylon, one floating-looking collar mounted on three short struts and a single luminous tip. Show a circular receiving pad at ground level with an open approach for the pilot. Give three interchangeable cap inserts, a slotted copper ring, a chamfered gold block and a cyan two-pronged crystal. Keep the pylon silhouette identical across all three versions. Include open and folded support feet. Show the same object in aligned orthographic front, right and top views plus one elevated three-quarter gameplay view. Matte faceted low-poly diorama art, broad bevels, soft neutral light, plain mid-gray background. Keep the sheet free of lettering, labels, arrows, HUD and watermarks.
```

**În Unity**, centrează rădăcina la nivelul discului de descărcare. Vârful și inelul primesc iluminare separat. Releul se mută ca un singur ansamblu, utilajele de extracție rămân pe propriile amplasamente.

### Forja de cupru

Face bobine din cupru. Modulul de alimentare și tamburul oferă două indicii vizuale distincte.

```text
Design a compact copper coil forge. Crude limestone ore enters a short sided feed trough, a warm furnace feeds a narrow copper strip, and a broad open mandrel winds it into a removable coil. Show the three modules joined at bench height and also separated in their assembly order. Give the mandrel a clearly exposed shaft and keep the wound coil visible from above. Use dark iron framing, slate refractory stone, orange copper and a single pale-hot slit in the furnace. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, aliniază intrarea și ieșirea pe aceeași bancă. Pune pivoți separați pe mandrină și pe bobina de ieșire. Un modul suplimentar se fixează pe aceeași latură a forjei.

### Excavatorul de cupru

Primul lingou de aur pune în funcțiune excavatorul rămas în carieră. Roata dințată îl deosebește de sonda de aur din actul următor.

```text
Design a compact tracked copper-quarry excavator. A low steel undercarriage with two closed tread loops carries a blue-gray cabin and an amber two-link boom. A broad toothed digging wheel on a visible axle touches a reddish copper seam at ground level. Show the hinge pins at the turret, elbow and wheel hub, with the boom continuous all the way to the wheel. The broken rock can fall into a side chute. Include working and parked poses using identical proportions. Show the same object in aligned orthographic front, right and top views plus one elevated three-quarter gameplay view. Matte faceted low-poly diorama art, broad bevels, soft neutral light, plain mid-gray background. Keep the sheet free of lettering, labels, arrows, HUD and watermarks.
```

**În Unity**, pune pivoți la turelă, umăr, cot și butuc. Verifică din lateral că brațul ajunge fizic la axul roții. Rădăcina stă lângă releul de cupru.

### Monolitul de Cupru

Al doilea gardian dezvăluie aur după ruperea miezului. Trebuie să se simtă înrudit cu bobina din inventar.

```text
Design a stationary copper monolith on a low dark basalt plinth. Three wide copper windings embrace a vertical metal core at slightly different heights. The cold surface has green patina along recessed edges. Show the same landmark unpowered, with hot copper showing through the winding gaps, and broken with a short yellow gold vein emerging from the original base. The exposed front strikes sit close enough to ground level for a character to dash into them. Leave a clean margin around the silhouette in every state. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, înfășurările, miezul și filonul expus sunt piese independente. Centrează punctul de lovire de la nivelul jucătorului în același loc pentru toate stările.

### Stația conductoare și presa de lingouri

Prima stație auriferă pune în funcțiune a doua presă. Vizual, a doua matriță trebuie să poată fi montată pe aceeași bancă.

```text
Design a gold conductor station for an industrial diorama. Two stout brass contacts on a basalt bench cradle three upright copper winding loops on a shared horizontal axis. Beside the winding, a removable square casting press lowers a blunt head into a shallow trapezoidal mold. Include an empty matching socket for the second mold, the mold mounted, one finished ingot and a thick conductive cable connector at ground level. The same bronze frame and anchoring feet repeat in both press configurations. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, păstrează contactul, matrița, berbecul și lingoul turnat ca piese separate. Cablul se aliniază cu soclul conductorului. La activare trebuie să se vadă locul suplimentar de turnare.

### Obeliscul Aurifer

Al treilea gardian își expune miezul când sunt alimentate cele două conductoare. Lasă o geodă la ieșirea spre cristal.

```text
Design a tall gold obelisk, narrow enough to read as a needle above a squat base. Two dark prismatic armor shells protect a suspended golden core and crown. Each shell catches power from its own ground-level cable socket. Provide intact, one-shell-open, both-shells-open and shattered views of the exact same monument. After the break a small violet crystal geode remains at its base. Use long vertical gold faces, restrained brass edges and dark armor, with the brightest reflection on the exposed core. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, pune câte un pivot pe fiecare blindaj și unul pe coroana mobilă. Geoda se suprapune pe vechiul soclu. Păstrează liberă zona de dash din față.

## Cavernele de cristal

### Sonda auriferă

Din primul condensator construiești sonda. Aceasta rămâne la aur, unde produce lingouri în timp ce jucătorul explorează cristalul.

```text
Design a gold extraction drill driven by its first photonic capacitor. Three yellow-ochre derrick legs lean inward over a dark circular wellhead. A vertical graphite shaft carries a violet helical cutting bit at its foot and a stout drive collar at the top. Leave the space between the legs open so the rotating bit is visible. Show the derrick, one detachable motor cap and a separate spindle with its lowered and raised positions. Give the frame a wide footprint on sandy gold-bearing ground. Show the same object in aligned orthographic front, right and top views plus one elevated three-quarter gameplay view. Matte faceted low-poly diorama art, broad bevels, soft neutral light, plain mid-gray background. Keep the sheet free of lettering, labels, arrows, HUD and watermarks.
```

**În Unity**, așază originea la centrul puțului. Axul burghiului este vertical, are rotație și cursă scurtă pe Y. Cele trei contravântuiri lasă burghiul vizibil. Păstrează loc pentru releul aurifer alături.

### Presa de condensatori

Transformă bucățile de cristal într-o piesă cu doi poli. Lentila alimentată de al doilea turn trebuie să fie vizibilă ca îmbunătățire.

```text
Design a portable photonic capacitor press. Two broad dark contacts hold a cyan shard between them, a sliding clamp closes around it, and a short cradle catches the finished block. On the top frame add a removable focusing lens in a wide brass yoke with two keyed feet. Show the same housing with the yoke socket empty and the focusing lens mounted. Include one loose shard and a finished compact double-contact capacitor. Preserve the open receiving tray as a clear destination for a player's delivery. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, separă locașul, lentila, fălcile și piesa la ieșire. Prinderea lentilei apare în același loc în ambele stări. Aliniază terminalul de intrare și punctul de descărcare.

### Turnul prismatic fix și filonul

Trei turnuri fixe extrag cristal. Fiecare își rotește capul între puncte de extracție și alimentează câte o legătură cu Hidra.

```text
Design a fixed laser-mining turret and its dedicated crystal vein. An octagonal graphite foot carries a ringed heat sink and a short flat rotating optical head with a single forward lens. Three knee-high cyan seams emerge from dark rocks around it. Show the bare socket, the installed turret and the same turret aiming one thin pale beam directly into a seam. The optical fiber leaves at ground level through a separate rear jack. Keep the rock, turret and beam distinct even from a high camera. Show the same object in aligned orthographic front, right and top views plus one elevated three-quarter gameplay view. Matte faceted low-poly diorama art, broad bevels, soft neutral light, plain mid-gray background. Keep the sheet free of lettering, labels, arrows, HUD and watermarks.
```

**În Unity**, pune pivotul în centrul capului rotativ și punctul de emisie la lentilă. Fasciculul se generează între două puncte. Rădăcina turnului rămâne pe soclu când jucătorul mută releul de livrare.

### Hidra Prismatică

Jucătorul urmărește capul aprins și intră cu dashul în locul marcat sub el. Trei gâturi distincte trebuie să încapă în aceeași imagine.

```text
Design a stationary three-headed crystalline hydra. A single slate body anchors three hinged amethyst necks, the center one tall, the flanking two wide and low. Give each head the same inset forehead facet, a split blunt jaw and small outward horns. In the main view only the left forehead is pale cyan-white, paired with a bright ring directly beneath that head, while the other two forehead facets remain violet. Include separated forehead inserts, a small diagram-free top view of the three target positions and a pile of broken facets on the same base. Show the same object in aligned orthographic front, right and top views plus one elevated three-quarter gameplay view. Matte faceted low-poly diorama art, broad bevels, soft neutral light, plain mid-gray background. Keep the sheet free of lettering, labels, arrows, HUD and watermarks.
```

**În Unity**, folosește câte o ancoră pentru fiecare cap, încă una la sol pentru zona de lovire și material separat pentru fațetă. Cele 12 lovituri ale întâlnirii folosesc aceleași trei ținte. O stare de cioburi înlocuiește corpul la final.

## Decor modular pentru cele șase inele

### Codrul de Biomasă

Poiana de început și cărările pe care se văd primele transporturi.

```text
Build an inviting circular forest clearing for a tiny industrial game. Arrange a handful of broadleaf trunks of two heights, one forked snag, low mossy boulders and two groups of ferns around a flat grassy delivery lane. The wood-chip trail runs between the trees and a small amber-rimmed shredder. Expose lower trunks and leave an overhead gap wide enough to follow a drone carrying a log. The foliage masses form a darker frame around the playable grass. Show the same reusable tree, moss and stone pieces grouped at the edge. Present one elevated orthographic gameplay diorama and a matching top-down inset of the same layout. Use matte low-poly planes, diffuse daylight and controlled highlights. Keep the pilot visible as a small scale reference. Leave the image free of lettering, labels, HUD, arrows and watermarks.
```

**În Unity**, păstrează solul plan în zona de deplasare. Separă trunchiul, coronamentul și ciotul. Poteca se citește și cu ceața activă.

### Cariera de Calcar și Cupru

Zăcămintele și bobinele trebuie să rămână ușor de găsit pe calcar.

```text
Build a traversable limestone quarry floor. Use broad cream strata, three low cut ledges, a sloping gravel ramp, a rusty copper seam and an empty pad for a tracked excavator. A few dark green oxide marks identify rich veins. Leave a continuous flat central path for a small pilot to dash and a side place for a drop-off pylon. Build the terraces from straight wall sections, an inside corner and one ramp that can be reused. Distinguish the foreground ore using chunky rectangular cuts. Present one elevated orthographic gameplay diorama and a matching top-down inset of the same layout. Use matte low-poly planes, diffuse daylight and controlled highlights. Keep the pilot visible as a small scale reference. Leave the image free of lettering, labels, HUD, arrows and watermarks.
```

**În Unity**, aliniază marginile pereților și ale rampelor. Varianta plată a solului trebuie să poată fi repetată sub zăcămintele generate procedural.

### Seifurile Aurifere

Un sol cald și liniștit scoate în evidență filonul, conductorul și lingourile.

```text
Build a gold-bearing sandstone basin, with worn ochre shelves, a low squared outcrop split by one rich yellow seam and sparse terraces that suggest excavated vaults. Give the conductor station its own flat recess, and run a dark cable along one edge of the route. Gold appears in broad metallic planes along selected cuts. The general ground stays muted wheat and clay. Compose the basin from a small set of repeatable shelves, a broken corner, a floor patch and loose nuggets. Present one elevated orthographic gameplay diorama and a matching top-down inset of the same layout. Use matte low-poly planes, diffuse daylight and controlled highlights. Keep the pilot visible as a small scale reference. Leave the image free of lettering, labels, HUD, arrows and watermarks.
```

**În Unity**, treptele de gresie servesc drept decor. Filonul recoltabil este un prefab separat, astfel încât golirea zăcământului să rămână vizibilă.

### Cavernele de Cristal Neon

Jucătorul trebuie să distingă fasciculul subțire de muchiile cristalelor și de fisurile solului.

```text
Design an open-topped slate cavern floor with modular low walls, a chipped arch at the distant rim and three cyan crystal clusters of different heights. Keep the traversable middle flat and dark blue-gray. Floor fissures have a faint cool tint. The strongest light belongs to one thin beam from a small mining lens meeting a single crystal and a pale active facet further down the route. Space the clusters so that a player approaching from below can see the three targeting lanes ahead. Present one elevated orthographic gameplay diorama and a matching top-down inset of the same layout. Use matte low-poly planes, diffuse daylight and controlled highlights. Keep the pilot visible as a small scale reference. Leave the image free of lettering, labels, HUD, arrows and watermarks.
```

**În Unity**, arcul și pereții rămân la marginea câmpului vizual. Verifică separat intensitatea fisurii din sol, a cristalului de recoltat și a țintei active.

### Centura de Impact

Meteoritul există deja ca resursă. Fișa propune finisajul carierei orbitale.

```text
Design an impact belt as a fieldwork site. A shallow asymmetrical crater lip, a partly embedded charcoal meteorite with a single amber fracture, two loose ejecta slabs and a flat winch pad form a reusable kit. Show a clear hauling corridor descending out of the crater. Basalt has broad, dry, dark purplish planes and the exposed metal has hard pale edges. Small pockets of warm light identify fresh fracture surfaces. Keep the rim low enough for a player above it to see the meteorite on the crater floor. Present one elevated orthographic gameplay diorama and a matching top-down inset of the same layout. Use matte low-poly planes, diffuse daylight and controlled highlights. Keep the pilot visible as a small scale reference. Leave the image free of lettering, labels, HUD, arrows and watermarks.
```

**În Unity**, separă fundația craterului de nodul care se poate sparge. Folosește margini joase pentru a păstra vizibil punctul pe care lovește jucătorul.

### Inelul Miezului Planetar

Propunere de decor pentru ruta finală și rețeaua de relee.

```text
Design the final open chamber at a planet's core. Repeat a few broad dark basalt ribs, violet mineral inlays and a shallow concentric stone terrace around an empty central socket. Three radial paths connect that socket to ground-level relay docking pads. From overhead, a small first-generation orange drone can be followed across any of the paths. Let the center and the relay sockets have the highest value contrast. Use interchangeable floor wedges, straight cable trenches, one broken edge and two low standing stones. Present one elevated orthographic gameplay diorama and a matching top-down inset of the same layout. Use matte low-poly planes, diffuse daylight and controlled highlights. Keep the pilot visible as a small scale reference. Leave the image free of lettering, labels, HUD, arrows and watermarks.
```

**În Unity**, o pană de platformă se repetă în jurul centrului. Păstrează cele trei culoare și punctele pentru capetele cablurilor ca repere separate.

## Propuneri pentru meteorit și finalul campaniei

### Troliul orbital și presa de plăci

Actul V propus. Troliul ridică bucățile locale de meteorit, iar presa le transformă în plăci de titan orbital.

```text
Design an orbital salvage winch that lifts a local fractured meteorite chunk into a nearby alloy press. Build a ground-anchored A-frame, a broad cable drum, one overhead sheave and a three-jaw magnetic grab. The open jaws fit the same angular chunk shown suspended beneath them. A separate low press has a wide rectangular die for a pale titanium plate. Present winch, grab, meteorite chunk, press and plate with clear spacing. Use graphite structure, hot amber fractures and cold titanium tooling so the material journey is legible. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, pune pivoții la tambur și scripete, ancora la cârlig și punctul de descărcare deasupra presei. Cablul se generează între puncte. Placa se poate arăta separat la ieșire.

### Titanul de Obsidian

Gardian propus pentru ieșirea din Centura de Impact. Cele patru acte jucabile se încheie momentan la Hidră.

```text
Design a monumental stationary obsidian titan embedded in an impact crater. Its asymmetrical silhouette resembles a basalt shoulder rising out of the ground, with layered stone armor plates and broad pale metal clamps. A warm fault line runs from a broken outer plate toward a reachable weak point on the lower torso. Show the same body sealed, one plate drawn aside by tension, and collapsed into the crater with a clear passage. Give each removable plate a distinct keyed edge. Reserve the strongest amber glow for the exposed fault. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, creează câte o piesă mobilă pentru fiecare placă și o stare finală de ruine. Confirmă locul și numărul zonelor de interacțiune când se stabilește întâlnirea.

### Miezul Planetar și fragmentul final

Actul VI propus. Cele trei segmente deschise rămân vizibile. Fragmentul trebuie identificat și în cleștele unei drone.

```text
Design a planetary core held inside three separate stone-and-metal shell segments. Each segment has a broad keyed seam and a dedicated external contact. Display the sealed core, one segment withdrawn, all three open and the released fist-sized inner fragment. The fragment is a bright faceted violet seed-shaped stone with a distinctive diagonal white band that stays readable when carried. The three shell paths leave an empty central approach at ground height. Use dark mineral plates, burnished collars and one controlled white-violet emission. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, pune câte un pivot pe fiecare dintre cele trei segmente. Fragmentul are origine la centru și un punct de prindere. Variantele de stare se aliniază la aceeași rădăcină.

### Transportul final și drona grea

Propunere pentru transport. O dronă grea poate muta un container voluminos între relee. Fragmentul mic revine la bază cu prima dronă.

```text
Design an optional heavy orbital hauler from the family of the original charcoal and amber twin-rotor drone. Give it a reinforced squared cargo frame, two pairs of short lift rotors in thick guards, a broad belly cradle and a detachable open carrier. Place a single pale orbital plate inside the carrier in one view. Alongside, show the smaller original two-rotor drone with the violet, diagonally banded core fragment gripped securely underneath. Preserve a clear size difference and make the cargo visible from above. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, separă suportul containerului de prinderea fragmentului. Prima dronă reutilizează corpul și punctul de transport din lotul de pădure.

### Sămânța și întoarcerea în poiană

Final propus. Jucătorul trebuie să recunoască sămânța rămasă după Arborele-Colos.

```text
Create a three-state asset sheet for the seed planted beside the original shredder in a low-poly forest clearing. In the first state a small amber seed with two green leaves rests in a broken bark cradle. In the second the player's violet-banded core fragment settles into the shallow socket and lights the resin veins. In the final state warm leaves and a young forked trunk emerge from the exact same base. Add a small elevated vignette of the orange twin-rotor drone arriving above the socket. Echo the fork of the ancient forest colossus. Arrange the pieces separately on one sheet, same scale, in a fixed elevated orthographic view, with a matching straight-on detail of the working pieces. Use matte faceted low-poly geometry, broad readable edges, soft neutral light and plain mid-gray. Keep all lettering, labels, arrows, HUD and watermarks off the sheet.
```

**În Unity**, păstrează punctul de plantare și direcția trunchiului între stări. Mufa fragmentului și mugurul sunt obiecte independente pentru animația ultimei livrări.

## De la referință la prefabul Unity

Imaginea generată servește drept desen de lucru. Pentru un model nou, predă artistului 3D sau generatorului de modele foaia aprobată și blocul de mai jos. Completează cele trei câmpuri pentru assetul ales.

```text
Build the game-ready 3D asset shown on the attached approved model sheet. Asset name [asset]. Gameplay action [the motion or interaction]. Keep these pieces independently transformable [parts and pivots from the Romanian note]. Match all four silhouettes, the shape of the functional opening and the thickness of the colored rim. Use clean low-poly faceted geometry, consistent scale, outward normals, a small shared palette of opaque materials and a separate emissive material for the working indicator. Place all hinges, axles, lens sockets and attachment points on their actual mechanical centers. Deliver the colored model, a neutral-light turntable and the hierarchy of moving parts. Supply FBX or the editable source when the tool supports 3D export. Document the measured dimensions and local axes.
```

**Probă cu primele trei asseturi în Unity**

1. Fă o scenă de probă cu o suprafață plană, camera jocului și o copie a personajului. Păstrează rădăcina de deplasare și colizorul existent. Așază modelul pilotului sub `Visuals`, cu tălpile pe sol și partea frontală în direcția locală +Z.
2. Pune drona lângă personaj. Așază pivoții rotoarelor la butuci, pornește rotația și prinde un buștean sub corp. Verifică fața dronei din față, lateral și la întoarcerea spre tocător. Baliza de pe epavă trebuie să poată fi aprinsă separat.
3. Așază tocătorul la marginea poienii. Rotește cele două axe în sensuri opuse, coboară un buștean până la gura buncărului și ridică grămada din siloz. Uită-te din camera de joc la buncărul gol, pe jumătate plin și plin.
4. Adaugă gaterul lângă o grupă de copaci. Urmărește un ciclu complet — bușteanul intră pe șină, lama îl intersectează, stiva crește, drona preia încărcătura. Suprapune modelul pe pozițiile folosite de automatizare înainte să ajustezi mărimea decorului.
5. Înlocuiește doar reprezentarea vizuală la prima integrare. La import verifică axele, scara, materialele partajate și pivoții pe obiectele animabile. Leagă stările de evenimentele existente din joc, inclusiv după încărcarea unei salvări.

**Repere în proiect pentru integrare**

| Prefab sau script | Ce aliniază artistul și programatorul |
| --- | --- |
| [Player.prefab](Assets/Prefabs/Player.prefab) | Corpul pilotului sub `Visuals`, orientarea și gabaritul personajului. |
| [HarvestDrone.cs](Assets/Scripts/Automation/HarvestDrone.cs) și [ForestLoggingCamp.cs](Assets/Scripts/Automation/ForestLoggingCamp.cs) | Rotoarele, poziția lemnului, stiva de șase încărcături și punctul de preluare. |
| [MegaShredderController.cs](Assets/Scripts/Economy/MegaShredderController.cs) | Gura buncărului, axele dințate, nivelul silozului și ventilarea la supraturare. |
| [FieldRelayManager.cs](Assets/Scripts/Automation/FieldRelayManager.cs) și [GoldDrillVisual.cs](Assets/Scripts/Automation/GoldDrillVisual.cs) | Discul de livrare, excavatorul fix, suporturile sondei și axul de foraj. |
| [ForestLandmarks.cs](Assets/Scripts/World/ForestLandmarks.cs), [CopperMonolith.cs](Assets/Scripts/World/CopperMonolith.cs) și [GoldObelisk.cs](Assets/Scripts/World/GoldObelisk.cs) | Soclurile, declanșatoarele de dash, scoarța, înfășurările și blindajele. |
| [CrystalCavern.cs](Assets/Scripts/World/CrystalCavern.cs) și [CrystalExpedition.cs](Assets/Scripts/World/CrystalExpedition.cs) | Capetele turelelor, punctele de extracție, cele trei capete ale Hidrei și cercul loviturii active. |

**Capturi din prototip**

Folosește-le pentru pozițiile de prindere, scara relativă a utilajelor și locul exact al țintei. Cea mai instructivă comparație pentru cristal este între turnul aflat în funcțiune și inelul de sub capul vulnerabil al Hidrei.

- [Gaterul și cele două drone forestiere](Library/ForestPlaytest/gater-alternativ.png)
- [Excavatorul pe șenile](Library/ForestPlaytest/excavator-cupru.png)
- [Sonda la releul de aur](Library/ForestPlaytest/sonda-aurifera-ansamblu.png)
- [Turnul cu fasciculul pe filon](Library/ForestPlaytest/laser-extractie-cristal.png)
- [Hidra cu primul cap expus](Library/ForestPlaytest/hidra-in-lupta.png)
