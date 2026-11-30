# Roadmap — Tocătorul Planetar (Incremental Game)

Acest fișier păstrează planul complet pe faze direct în repository (sincronizat între dispozitive prin `git`).

---

## Faza 1 — Nucleul Incremental & Baza (Implementat + Finisat)
- [x] Economie `BigDouble` fără overflow (`Cr`, `Cr/s` live, compresie loot)
- [x] **Tocătorul Central 3D** la Bază cu lame contrarotative, Siloz vizual și Overclock `[F]`
- [x] **Salvare automată JSON atomică** (`F5` quick-save) + progres offline
- [x] **Game Feel & Realism:** particule 3D la lovire/spargere/măcinare (`WorldVfxManager`), con vizual animat la aspirator (`PlayerSuck`), camera shake, audio procedural sintetizat (`ProceduralAudioBank`), platformă industrială la Bază, defalcare resurse live în Siloz

## Faza 2 — Lumea Concentrică de 5 km & 6 Biomi (Implementat + Finisat)
- [x] **6 inele concentrice uriașe (`5 km` diametru, sol `6 × 6 km`):**
  1. `0 – 160 m`: Codrul de Biomasă (Lemn) + borne de adâncime `55 m` / `110 m`
  2. `160 – 380 m`: Cariera de Calcar & Cupru (T2)
  3. `380 – 680 m`: Seifurile Aurifere (T3)
  4. `680 – 1.080 m`: Cavernele de Cristal Neon (T4)
  5. `1.080 – 1.600 m`: Centura de Impact Obsidian (T5)
  6. `1.600 – 2.500 m`: Miezul Planetar Cuantic (T6)
- [x] Scalare pe adâncime în fiecare inel (`1.0× → 2.5×` loot) + **Mega-Copaci / Mega-Noduri** cu halou auriu (`+3×`)
- [x] **Texturi procedurale tileable per biom** (calcar, dune aurii, fisuri cristal, bazalt cu magmă, piatră cuantică) + **atmosferă dinamică** (ceață & lumină solară adaptată per biom)
- [x] Zoom cameră cu `Scroll` (`0.6× – 3.2×`) + Teleport acasă `[H]`

## Faza 3 — Automatizare Drone & Bursă (Implementat + Finisat)
- [x] **Flotă de până la 12 Drone 3D autonome** cu viteză hyper-cruise adaptată pe inel și AI de profitabilitate
- [x] **Interacțiune reală cu lumea:** dronele scot scântei la laser, lovesc și sparg vizual nodurile reale de pe hartă
- [x] **Bursă Galactică** cu valuri BOOM la 45s + tablă live cu multiplicatorii tuturor resurselor deblocate

## Faza 4 — Laborator Permanent, Rafinărie Aliaje & Prestigiu (Implementat + Finisat)
- [x] **Laborator permanent `[R]`** (8 cercetări cumpărate cu `JC`, păstrate la reset)
- [x] **Rafinărie Automată de Aliaje** cu cuptor 3D, scântei/sunet de forjă, billboard live cu rețeta activă și progres `[%]`
- [x] **Prestigiu Tier 1 — Franciză Corporativă (`AC`)** la `100K Cr`
- [x] **Prestigiu Tier 2 — Ascensiune Miez (`FM`)** la `50 AC` cu multiplicator exponențial `(1 + FM)^1.5`

## Faza 5 — Meniuri Tactice CS2, Evenimente & Misiuni (Implementat)
- [x] HUD & Meniuri unificate stil CS2 în 3 tab-uri (`[TAB]` Magazin | `[R]` Laborator | `[O]` Setări)
- [x] **Meteoriți de Aur** cu fascicul spre cer, **Dash Combo** (`×1.0 – ×2.0`) și **Misiuni Tactice** secvențiale + infinite

## Faza 6 — Scara Industrială 5 km, Radar, Relee & Setări 4K (Implementat)
- [x] **Radar Tactic Live `[M]`** (scări `240m / 750m / Planetă`) cu inele, Bază, Drone, Relee și Meteoriți
- [x] **Relee de Extracție `[G]`** (până la 6 piloni 3D pe hartă: transfer instant rucsac → Siloz + aspirare pasivă)
- [x] **Undă de Șoc pe Dash (AoE Cleave)** + aspirare din mers (`62%` viteză) + Auto-Magnet pasiv
- [x] **Setări Video 4K & Gameplay `[O]`** (4K/2K/1080p/Nativă, Borderless/Fullscreen/Windowed, MSAA, VSync, FPS, Zoom, Audio)

---

## Ce urmează — Redesign Incremental pe 6 Acte (Vezi `PLAN_INCREMENTAL.md`)
Planul complet de analiză și transformare incrementală (cele 6 Acte cu Bariere & Gardieni de Inel, Deblocare Progresivă, Evoluții la Lvl 10/20, Aliaje Stocabile, Arbore Vizual de Prestigiu și Rebalansare Matematică) se află în **[PLAN_INCREMENTAL.md](PLAN_INCREMENTAL.md)**.

- [ ] **Etapa 1:** Curba matematică rebalansată + Deblocare Progresivă (`[???]`) + Pipeline Meter (`Intrare/s vs Ieșire/s`)
- [ ] **Etapa 2:** Cele 6 Bariere Fizice, Gardienii de Inel (DPS Check) & Portalurile Warp (`[1–6]`)
- [ ] **Etapa 3:** Evoluții mecanice la Lvl 10/20 + Aliaje stocabile pentru crafting industrial
- [ ] **Etapa 4:** Arbore vizual de Prestigiu (`AC` / `FM`) stil *Nodebuster* + Ecran Victorie / Endless
