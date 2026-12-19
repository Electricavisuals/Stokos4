# Mapa de controls — Stokos-4 Virtual V2 (fase 2)

Estat: **esborrany per revisar amb l'Albert**. Complementa `Docs/patch-analysis.md` (§5).
Les preguntes obertes estan al §7. No s'ha implementat res: aquest document només fixa què fa cada control.

## 0. Fonts
- Patch de referència: `stokos4.pd` dins `stokos4.zip`, extret de **`Stokos4_V2.0.rar`**. La carpeta `Stokos4_V2.0\` que cita el CLAUDE.md no existeix descomprimida a `E:\FEINES\Stokos-4_Virtual\`; només hi ha el `.rar`. S'ha extret a una carpeta temporal, sense tocar l'origen.
- `CONTROLS.csv` i el codi Java (`Fader`, `Knob`, `Switch`, `R_Switch`, `Toggle`, `Bang`, `Stokos4`) del mateix `.rar`.
- Documentació gràfica: `DiccionariStokos.png` i `Indicacions-panell-Stokos4.jpg` (fotos anotades del **mòdul 4 real**, amb l'etiqueta "4"), `Etiquetatge dels controls del Stokos-4 per virtualització.png` (noms dels controls sobre el panell).
- Correus de l'Andrés Pérez (`PD\IndicacionsAndrésPerez*.html`, febrer 2015).
- Font de Pd vanilla 0.51-4 (`g_vslider.c`, `x_time.c`, `x_misc.c`, `g_hdial.c`, `g_toggle.c`), per verificar el comportament dels objectes.
- Scripts d'anàlisi a `scripts/`:
  - `pdparse.py`: llista d'objectes i connexions d'un `.pd`, amb l'ordre real dels inlets.
  - `pd_module_summary.py`: resum de cada mòdul.
  - `gen_control_table.py`: genera la taula del §3.

## 1. Disposició física (igual als 4 mòduls, en mirall)
Els mòduls 1–2 són a l'esquerra i els 3–4 a la dreta (en mirall). Cada mòdul té, de fora cap al centre del panell:
10 faders de pes · columna de controls (galeta, knob, switch de 3 posicions, knob) · 2 faders de rang.

| Funció | m1 | m2 | m3 | m4 | Font |
|---|---|---|---|---|---|
| 10 pesos de banda (esquerra → dreta = greu → agut) | FADER_001…010 | FADER_013…022 | FADER_034…025 | FADER_046…037 | patch + fotos |
| Alçada tonal central (fader interior) | FADER_012 | FADER_024 | FADER_036 | FADER_048 | patch + fotos |
| Amplada del rang / "modulació tonal" (fader exterior) | FADER_011 | FADER_023 | FADER_035 | FADER_047 | patch + fotos |
| Galeta (què fa sonar: densitats A-G, rellotges R1-R4, KN; 12 pos., `maquina-real.md` §11) | R_SWITCH_001 | R_SWITCH_002 | R_SWITCH_003 | R_SWITCH_004 | patch + fotos |
| Knob: velocitat de seqüència (rellotge) | KNOB_002 | KNOB_004 | KNOB_006 | KNOB_008 | patch + fotos |
| Knob: temps d'envolupant / llargada de notes | KNOB_001 | KNOB_003 | KNOB_005 | KNOB_007 | **només fotos** |
| Switch 3 pos.: forma d'ona | SWITCH_003 | SWITCH_006 | SWITCH_009 | SWITCH_012 | **fotos** (el patch els usa per a la sincronia a m2–m4) |
| Switch: velocitat ràpida/lenta | SWITCH_002 | SWITCH_005 | SWITCH_008 | SWITCH_011 | patch + fotos |
| Switch: rellotge *slave* del mòdul 1 | SWITCH_001 (?) | SWITCH_004 | SWITCH_007 | SWITCH_010 | **només Diccionari** (a la foto "Indicacions" hi posa "?") |
| Mute | TOGGLE_002 | TOGGLE_003 | TOGGLE_004 | TOGGLE_005 | patch |

Globals: BANG = "reset de seqüència"; TOGGLE_001 = skin (foto / foto neta / vectorial, vegeu `Docs/ui.md`); TOGGLE_006 = ajuda; TOGGLE_007 (nou a la V2) = pàgina Config (sortides i reverb).

Notes:
- A m3 i m4 la numeració dels faders va de fora cap endins (FADER_025 és a x=2379, a l'extrem dret). El patch els connecta en ordre invers i el resultat és coherent: als quatre mòduls, l'esquerra de la pantalla és greu.
- Que el fader interior sigui la central i l'exterior l'amplada es dedueix del patch (m1, m3, m4) i de les dues fotos anotades. Per a m2 s'aplica la mateixa regla per simetria, perquè el patch no hi està connectat.

## 2. Convencions de valors

### 2.1 Què enviava l'app antiga (Java → Pd)
| Tipus | Valor enviat | Observacions |
|---|---|---|
| Fader | 0..1 (dalt = 1), en continu mentre s'arrossega | Correcte. |
| Knob | `map(Y absoluta del dit, −H/3, H/3, 0, 1)` ≈ **0,5..2,0** segons l'alçada de la pantalla | Bug: no depenia de l'angle. L'angle visual queda limitat a ±120°. |
| Switch 2 pos. | 0 (esquerra) / 1 (dreta) | El Java envia SWITCH_002 i SWITCH_005 = 0 i després 1 en arrencar (força "lenta" a m1 i m2), possiblement abans que el patch estigui carregat. |
| Switch 3 pos. | 0 / (res al centre) / 1 | La posició central no enviava res. |
| Rotatiu (galeta) | float continu 0..11 (no enter) | Pd en fa `int()` i el retalla a 0..11. |
| Toggle | 0 / 1 | TOGGLE_002 envia 1 en arrencar. |
| Bang | bang `BANG` | Sense feedback visual. |

Convenció pactada amb l'Andrés el 2015: faders i knobs 0..1, switches 0/1, galetes enters.

### 2.2 Comportament de Pd que condiciona els rangs (verificat a la font 0.51)
- **`vsl` no retalla el valor que rep per l'inlet**: el treu tal qual (`x_fval`), i el rang i l'escala log només afecten la posició gràfica.
  - Conseqüència: la freqüència central i l'amplada sempre van ser **lineals** des de l'app, tot i que l'Andrés les va posar en logarítmic ("ahora está en logarítmico"). La intenció era logarítmica.
  - Conseqüència: els valors de preset fora de rang (val5 = 800 o 1000) **s'apliquen sense retallar**.
- `random N`: retorna un enter dins [0, N−1]. Si N < 1, retorna sempre 0. La llavor és determinista per a cada procés: sense `TimeSeed`, cada arrencada repetia la mateixa seqüència.
- `metro`: amb període ≤ 0 fa servir 1 ms. El període nou s'aplica al tic següent.
- `delay`: un float a l'inlet esquerre fixa el temps i arrenca el retard.
- `moses`: es compara amb `<` estricte.
- `hradio`: retalla l'índex a 0..N−1.
- `[date]` i `[time]` no són vanilla, i a libpd no es creaven. Per això `TimeSeed` no feia res a l'app (`tSeed10` = 0).

## 3. Taula dels 79 controls
Llegenda:
- **Rang al motor**: el que rep el paràmetre del patch.
- **Inicial UI**: la posició de la foto, guardada al CSV.
- **Inicial patch**: el valor amb què arrencava el so.

Els dos valors inicials **no coincideixen**: l'app antiga mostrava la foto però sonava amb els valors del patch fins que l'usuari tocava el control.

| # | Control | Tipus | Mòdul | Funció (patch / doc. gràfica) | Rang al motor | Inicial UI (foto/CSV) | Inicial patch | Estat |
|---|---|---|---|---|---|---|---|---|
| 1 | BANG | bang | global | Reset de seqüència: `b` → re-sorteja central/amplada, volum, fase de la quadrada, llavor | — | — | — | OK |
| 2 | FADER_001 | fader | m1 | Pes de probabilitat, banda 0 (greu) | 0..1 lineal | 0.32 | 1.00 | OK |
| 3 | FADER_002 | fader | m1 | Pes de probabilitat, banda 1 | 0..1 lineal | 0.77 | 0.20 | OK |
| 4 | FADER_003 | fader | m1 | Pes de probabilitat, banda 2 | 0..1 lineal | 0.73 | 0.43 | OK |
| 5 | FADER_004 | fader | m1 | Pes de probabilitat, banda 3 | 0..1 lineal | 0.66 | 0.17 | OK |
| 6 | FADER_005 | fader | m1 | Pes de probabilitat, banda 4 | 0..1 lineal | 0.64 | 0.05 | OK |
| 7 | FADER_006 | fader | m1 | Pes de probabilitat, banda 5 | 0..1 lineal | 0.76 | 0.39 | OK |
| 8 | FADER_007 | fader | m1 | Pes de probabilitat, banda 6 | 0..1 lineal | 0.80 | 0.32 | OK |
| 9 | FADER_008 | fader | m1 | Pes de probabilitat, banda 7 | 0..1 lineal | 0.78 | 0.36 | OK |
| 10 | FADER_009 | fader | m1 | Pes de probabilitat, banda 8 | 0..1 lineal | 0.69 | 0.09 | OK |
| 11 | FADER_010 | fader | m1 | Pes de probabilitat, banda 9 (aguda) | 0..1 lineal | 0.63 | 0.36 | OK |
| 12 | FADER_011 | fader | m1 | Amplada del rang (modulació tonal) | 0..1 (lineal a l'app; log segons l'Andrés) | 0.65 | aleatori (BANG) | OK (però m2 també el llegeix: bug) |
| 13 | FADER_012 | fader | m1 | Alçada tonal central | 0..1 (lineal a l'app; log segons l'Andrés) | 0.00 | aleatori (BANG) | OK (però m2 també el llegeix: bug) |
| 14 | FADER_013 | fader | m2 | Pes de probabilitat, banda 0 (greu) | 0..1 lineal | 0.97 | 1.00 | OK |
| 15 | FADER_014 | fader | m2 | Pes de probabilitat, banda 1 | 0..1 lineal | 0.68 | 0.20 | OK |
| 16 | FADER_015 | fader | m2 | Pes de probabilitat, banda 2 | 0..1 lineal | 0.40 | 0.43 | OK |
| 17 | FADER_016 | fader | m2 | Pes de probabilitat, banda 3 | 0..1 lineal | 0.63 | 0.17 | OK |
| 18 | FADER_017 | fader | m2 | Pes de probabilitat, banda 4 | 0..1 lineal | 0.14 | 0.05 | OK |
| 19 | FADER_018 | fader | m2 | Pes de probabilitat, banda 5 | 0..1 lineal | 0.62 | 0.39 | OK |
| 20 | FADER_019 | fader | m2 | Pes de probabilitat, banda 6 | 0..1 lineal | 0.44 | 0.32 | OK |
| 21 | FADER_020 | fader | m2 | Pes de probabilitat, banda 7 | 0..1 lineal | 0.53 | 0.36 | OK |
| 22 | FADER_021 | fader | m2 | Pes de probabilitat, banda 8 | 0..1 lineal | 0.37 | 0.09 | OK |
| 23 | FADER_022 | fader | m2 | Pes de probabilitat, banda 9 (aguda) | 0..1 lineal | 0.79 | 0.36 | OK |
| 24 | FADER_023 | fader | m2 | Amplada del rang (modulació tonal) | 0..1 (lineal a l'app; log segons l'Andrés) | 0.88 | aleatori (BANG) | **No connectat** (m2 llegeix FADER_011/012) |
| 25 | FADER_024 | fader | m2 | Alçada tonal central | 0..1 (lineal a l'app; log segons l'Andrés) | 0.88 | aleatori (BANG) | **No connectat** (m2 llegeix FADER_011/012) |
| 26 | FADER_025 | fader | m3 | Pes de probabilitat, banda 9 (aguda) | 0..1 lineal | 0.73 | 0.40 | OK |
| 27 | FADER_026 | fader | m3 | Pes de probabilitat, banda 8 | 0..1 lineal | 0.46 | 0.09 | OK |
| 28 | FADER_027 | fader | m3 | Pes de probabilitat, banda 7 | 0..1 lineal | 0.25 | 0.39 | OK |
| 29 | FADER_028 | fader | m3 | Pes de probabilitat, banda 6 | 0..1 lineal | 0.19 | 0.33 | OK |
| 30 | FADER_029 | fader | m3 | Pes de probabilitat, banda 5 | 0..1 lineal | 0.42 | 0.49 | OK |
| 31 | FADER_030 | fader | m3 | Pes de probabilitat, banda 4 | 0..1 lineal | 0.21 | 0.06 | OK |
| 32 | FADER_031 | fader | m3 | Pes de probabilitat, banda 3 | 0..1 lineal | 0.28 | 0.17 | OK |
| 33 | FADER_032 | fader | m3 | Pes de probabilitat, banda 2 | 0..1 lineal | 0.38 | 0.45 | OK |
| 34 | FADER_033 | fader | m3 | Pes de probabilitat, banda 1 | 0..1 lineal | 0.24 | 0.18 | OK |
| 35 | FADER_034 | fader | m3 | Pes de probabilitat, banda 0 (greu) | 0..1 lineal | 0.31 | 0.97 | OK |
| 36 | FADER_035 | fader | m3 | Amplada del rang (modulació tonal) | 0..1 (lineal a l'app; log segons l'Andrés) | 0.41 | aleatori (BANG) | OK |
| 37 | FADER_036 | fader | m3 | Alçada tonal central | 0..1 (lineal a l'app; log segons l'Andrés) | 0.60 | aleatori (BANG) | OK |
| 38 | FADER_037 | fader | m4 | Pes de probabilitat, banda 9 (aguda) | 0..1 lineal | 0.80 | 0.34 | OK |
| 39 | FADER_038 | fader | m4 | Pes de probabilitat, banda 8 | 0..1 lineal | 0.71 | 0.24 | OK |
| 40 | FADER_039 | fader | m4 | Pes de probabilitat, banda 7 | 0..1 lineal | 0.52 | 0.85 | OK |
| 41 | FADER_040 | fader | m4 | Pes de probabilitat, banda 6 | 0..1 lineal | 0.38 | 0.35 | OK |
| 42 | FADER_041 | fader | m4 | Pes de probabilitat, banda 5 | 0..1 lineal | 0.21 | 0.43 | OK |
| 43 | FADER_042 | fader | m4 | Pes de probabilitat, banda 4 | 0..1 lineal | 0.06 | 0.17 | OK |
| 44 | FADER_043 | fader | m4 | Pes de probabilitat, banda 3 | 0..1 lineal | 0.22 | 0.10 | OK |
| 45 | FADER_044 | fader | m4 | Pes de probabilitat, banda 2 | 0..1 lineal | 0.43 | 0.39 | OK |
| 46 | FADER_045 | fader | m4 | Pes de probabilitat, banda 1 | 0..1 lineal | 0.59 | 0.72 | OK |
| 47 | FADER_046 | fader | m4 | Pes de probabilitat, banda 0 (greu) | 0..1 lineal | 0.78 | 0.83 | OK |
| 48 | FADER_047 | fader | m4 | Amplada del rang (modulació tonal) | 0..1 (lineal a l'app; log segons l'Andrés) | 0.77 | aleatori (BANG) | OK |
| 49 | FADER_048 | fader | m4 | Alçada tonal central | 0..1 (lineal a l'app; log segons l'Andrés) | 0.53 | aleatori (BANG) | OK |
| 50 | R_SWITCH_001 | rotatiu 12 pos. | m1 | Galeta: preset de temps (val1, val3..val6) | 0..11 | pos. 1 (30°) | preset 9 | OK (posició UI ≠ preset inicial) |
| 51 | R_SWITCH_002 | rotatiu 12 pos. | m2 | Galeta: preset de temps (val1, val3..val6) | 0..11 | pos. 4 (120°) | preset 9 | OK (posició UI ≠ preset inicial) |
| 52 | R_SWITCH_003 | rotatiu 12 pos. | m3 | Galeta: preset de temps (val1, val3..val6) | 0..11 | pos. 11 (330°) | preset 10 | OK (posició UI ≠ preset inicial) |
| 53 | R_SWITCH_004 | rotatiu 12 pos. | m4 | Galeta: preset de temps (val1, val3..val6) | 0..11 | pos. 7 (210°) | preset 10 | OK (posició UI ≠ preset inicial) |
| 54 | SWITCH_001 | switch 2 pos. | m1 | Doc.: rellotge *slave* de m1 → a m1 no té sentit | 0/1 | dreta (1) | — | **No connectat**: ? |
| 55 | SWITCH_002 | switch 2 pos. | m1 | Velocitat ràpida/lenta: 1 = ÷1 (lenta), 0 = ÷185 (ràpida) | 0/1 | dreta (1) | 1 (el Java el força) | OK |
| 56 | SWITCH_003 | switch 3 pos. | m1 | Doc.: **forma d'ona** | 0/1/2 | dreta (1) | sinus (fix) | **No connectat** |
| 57 | SWITCH_004 | switch 2 pos. | m2 | Doc.: rellotge *slave* de m1 | 0/1 | esquerra (0) | — | **No connectat** (el patch usa SWITCH_006) |
| 58 | SWITCH_005 | switch 2 pos. | m2 | Velocitat ràpida/lenta: 1 = ÷1, 0 = ÷185 | 0/1 | esquerra (0) | 1 (el Java el força) | OK |
| 59 | SWITCH_006 | switch 3 pos. | m2 | Patch: sincronia amb m1 (0 = segueix m1, 1 = intern). Doc.: forma d'ona | 0/1/2 | esquerra (0) | 1 (intern) | Conflicte patch ↔ doc.; global |
| 60 | SWITCH_007 | switch 2 pos. | m3 | Doc.: rellotge *slave* de m1 | 0/1 | dreta (1) | — | **No connectat** |
| 61 | SWITCH_008 | switch 2 pos. | m3 | Velocitat ràpida/lenta: 1 = ÷1, 0 = ÷185 | 0/1 | dreta (1) | 0 (÷20) | OK |
| 62 | SWITCH_009 | switch 3 pos. | m3 | Patch: sincronia amb m1. Doc.: forma d'ona | 0/1/2 | esquerra (0) | 1 (intern) | Conflicte patch ↔ doc.; global |
| 63 | SWITCH_010 | switch 2 pos. | m4 | Doc.: rellotge *slave* de m1 (a la foto: "?") | 0/1 | esquerra (0) | — | **No connectat** |
| 64 | SWITCH_011 | switch 2 pos. | m4 | Velocitat ràpida/lenta: 1 = ÷1, 0 = ÷185 | 0/1 | esquerra (0) | 0 (÷20) | OK |
| 65 | SWITCH_012 | switch 3 pos. | m4 | Patch: sincronia amb m1. Doc.: forma d'ona | 0/1/2 | dreta (1) | 1 (intern) | Conflicte patch ↔ doc.; global |
| 66 | KNOB_001 | knob | m1 | Doc.: temps d'envolupant / llargada de les notes | ? | 115° (0.98) | — | **No connectat** |
| 67 | KNOB_002 | knob | m1 | Rellotge del mòdul (velocitat de seqüència) → `Reloj` | 0.001..50 (slider del patch) | -55° (0.27) | val1 del preset | OK (l'app antiga enviava ≈0,5..2 per la Y absoluta) |
| 68 | KNOB_003 | knob | m2 | Doc.: temps d'envolupant / llargada de les notes | ? | 45° (0.69) | — | **No connectat** |
| 69 | KNOB_004 | knob | m2 | Rellotge del mòdul (velocitat de seqüència) → `Reloj` | 0.001..50 (slider del patch) | 10° (0.54) | val1 del preset | OK (l'app antiga enviava ≈0,5..2 per la Y absoluta) |
| 70 | KNOB_005 | knob | m3 | Doc.: temps d'envolupant / llargada de les notes | ? | -90° (0.12) | — | **No connectat** |
| 71 | KNOB_006 | knob | m3 | Rellotge del mòdul (velocitat de seqüència) → `Reloj` | 0.001..50 (slider del patch) | -30° (0.38) | val1 del preset | OK (l'app antiga enviava ≈0,5..2 per la Y absoluta) |
| 72 | KNOB_007 | knob | m4 | Doc.: temps d'envolupant / llargada de les notes | ? | -45° (0.31) | — | **No connectat** |
| 73 | KNOB_008 | knob | m4 | Rellotge del mòdul (velocitat de seqüència) → `Reloj` | 0.001..50 (slider del patch) | -120° (0.00) | val1 del preset | OK (l'app antiga enviava ≈0,5..2 per la Y absoluta) |
| 74 | TOGGLE_001 | toggle (3 estats) | UI | Skin: 0 foto, 1 foto neta (`hardwareclean.png`), 2 vectorial. Ràfega de tocs (vegeu `Docs/ui.md`) | 0/1/2 | 0 | — | Només UI |
| 75 | TOGGLE_002 | toggle | m1 | Mute mòdul 1 (rampa 10 ms) | 0/1 | 1 (encès) | 0 → l'app l'encén | OK |
| 76 | TOGGLE_003 | toggle | m2 | Mute mòdul 2 | 0/1 | 0 | 0 | OK |
| 77 | TOGGLE_004 | toggle | m3 | Mute mòdul 3 | 0/1 | 0 | 0 | OK |
| 78 | TOGGLE_005 | toggle | m4 | Mute mòdul 4 | 0/1 | 0 | 0 | OK |
| 79 | TOGGLE_006 | toggle | UI | Ajuda (`help.png`; només es veuen els toggles) | 0/1 | 0 | — | Només UI |
| 80 | TOGGLE_007 | toggle (nou V2) | UI | Config: pàgina de sortides i reverb (vegeu `Docs/ui.md`) | 0/1 | 0 | — | Només UI |

## 4. Paràmetres interns de cada mòdul (no són controls; tal com és el patch)
Notació: `random(N)` = enter uniforme dins [0, N−1]. `x` = Reloj / divisor (multiplicador de temps del mòdul).

| Paràmetre | Fórmula / valor | Notes |
|---|---|---|
| Multiplicador de temps `x` | `Reloj / d`, amb d = 1 (switch = 1, "lenta") o d = 10 (m1) / 20 (m2–m4) | Més gran = més lent. El patch V2.0 de `PD\` (maig 2020) tenia ÷20 també a m1. |
| Període del canvi de to | `random(⌊100·x⌋)` ms, amb un mínim d'1 ms | Es torna a sortejar a cada tic. |
| Durada del silenci | `(val3 + random(⌊val3·val5⌋)) · x` ms | Porta a 0 (rampa d'1 ms). |
| Durada de la nota | `(val4 + random(⌊val4·val6⌋)) · x` ms | Porta a 1 (rampa d'1 ms). |
| Rang | `fc = 45 + c·4955`, `hw = w·4955/2`, `fHigh = clip(fc+hw, 45, 5000)`, `fLow = clip(fc−hw, 45, 5000)` (patch; la V2 fa servir 45-8000 Hz des del 2026-12-19, `maquina-real.md` §13) | c = central, w = amplada (0..1). Lineal (vegeu §2.2). |
| Bandes | `q = (fHigh/fLow)^(1/10)`, `e_k = fLow·q^k` | Pensat: banda k = [e_k, e_k+1). Real: desplaçada un índex (bug §6.6 de patch-analysis). |
| Tria de banda | ruleta amb pesos `w_k / Σw` (`random 1000 / 1000` + `moses`) | Si Σw = 0, no canvia la nota. |
| Freqüència | `e_k + random(⌊amplada de la banda⌋)` | Hz enters; salt sense glissando. |
| Formes d'ona | sinus ±1 · triangle ±1 · quadrada ±0,5 | Selector sense control: sempre sinus. |
| Volum | m1, m2: 15/127 ≈ 0,118 · m3, m4: 20/127 ≈ 0,157 | Fix. La suma dels 4 mòduls té un pic màxim ≈ 0,55. |
| Mute | rampa de 10 ms | — |
| BANG (`b`) | central ← random(50)/100 (≈ 0..0,49); amplada ← random(100)/100 (0..0,99); volum; fases de la quadrada (0 / 0,5); fmin/fmax = 45/5000 | El `+ tSeed10` de l'amplada està mal connectat i no se suma. |
| Sincronia (m2–m4, `clockInternal` = 0) | canvis de to ← `newNote1` de m1; porta ← `SilencisR1` de m1 | El to (bandes i rang) continua sent el propi del mòdul. |

## 5. Galetes: presets de temps per mòdul
Format de cada cel·la: **val1 (Reloj) / val3 (silenci mín.) / val4 (nota mín.) / val5 (var. silenci) / val6 (var. nota)**.
val2 no es llegeix enlloc i s'omet. En negreta, el preset que el `loadbang` carrega en arrencar.
m1 i m2 són idèntics: només difereixen en val2 a la posició 9.

| Pos. | m1 | m2 | m3 | m4 |
|---|---|---|---|---|
| 0 | 400 / 500 / 200 / 9 / 9 | 400 / 500 / 200 / 9 / 9 | 1.5 / 650 / 250 / 1000 / 9 | 1.5 / 650 / 250 / 9 / 9 |
| 1 | 7 / 1000 / 100 / 5 / 5 | 7 / 1000 / 100 / 5 / 5 | 7 / 1200 / 100 / 5 / 5 | 7 / 100 / 100 / 5 / 5 |
| 2 | 8 / 500 / 1900 / 800 / 100 | 8 / 500 / 1900 / 800 / 100 | 2 / 10 / 900 / 2 / 9 | 0.1 / 1500 / 900 / 2 / 9 |
| 3 | 10 / 10 / 900 / 2 / 9 | 10 / 10 / 900 / 2 / 9 | 3 / 100 / 200 / 2 / 9 | 10 / 3200 / 900 / 2 / 9 |
| 4 | 5 / 10 / 900 / 2 / 9 | 5 / 10 / 900 / 2 / 9 | 32 / 500 / 900 / 2 / 9 | 8 / 10 / 900 / 2 / 9 |
| 5 | 3 / 10 / 900 / 2 / 9 | 3 / 10 / 900 / 2 / 9 | 1 / 300 / 900 / 2 / 9 | 6 / 10 / 900 / 2 / 9 |
| 6 | 4 / 10 / 900 / 2 / 3 | 4 / 10 / 900 / 2 / 3 | 12 / 150 / 900 / 2 / 9 | 3 / 10 / 900 / 2 / 9 |
| 7 | 8 / 10 / 900 / 2 / 9 | 8 / 10 / 900 / 2 / 9 | 0.1 / 800 / 900 / 2 / 9 | 2.4 / 10 / 900 / 2 / 9 |
| 8 | 10 / 10 / 200 / 2 / 9 | 10 / 10 / 200 / 2 / 9 | 0.1 / 900 / 900 / 2 / 9 | 7 / 10 / 900 / 2 / 9 |
| 9 | **7 / 10 / 900 / 2 / 9** | **7 / 10 / 900 / 2 / 9** | 0.1 / 400 / 900 / 2 / 9 | 3 / 10 / 900 / 2 / 9 |
| 10 | 2 / 10 / 900 / 2 / 9 | 2 / 10 / 900 / 2 / 9 | **0.1 / 2000 / 900 / 2 / 9** | **12 / 10 / 900 / 2 / 9** |
| 11 | 5 / 10 / 900 / 2 / 9 | 5 / 10 / 900 / 2 / 9 | 0.1 / 1000 / 900 / 2 / 9 | 5 / 10 / 900 / 2 / 9 |

Observacions:
- val1 surt del rang del slider (0.001..50) a la posició 0 de m1 i m2 (400), i com que el `vsl` no retalla, s'aplica tal qual. Les posicions 2 de m1/m2 i 0 de m3 tenen variabilitats de 800 i 1000 (×800 i ×1000).
- La galeta i el knob de rellotge escriuen el mateix `Reloj`: l'últim que es toca mana.

## 6. Què sonava realment en obrir l'app antiga
- Només sonava m1 (TOGGLE_002). Preset 9: Reloj = 7. Si el `SWITCH_002 = 1` del Java va arribar al patch, x1 = 7; si no, x1 = 0,7.
- Amb x1 = 7:
  - canvi de to cada 0..0,7 s;
  - silencis de 70..210 ms;
  - notes de 6,3..63 s.
- Amb x1 = 0,7, tot és 10 vegades més ràpid.
- Però m1 obre la porta amb l'**envolupant de m2** i calcula les bandes amb el **rang de m2**. El ritme de notes i silencis que se sentia era, per tant, el de m2, que estava mut.
- La central i l'amplada sortien a l'atzar en carregar. Com que la llavor de `random` és fixa, sortien igual a cada arrencada.

## 7. Propostes i preguntes per a l'Albert
Les marcades amb ★ bloquegen la fase 4 (nucli C#).

1. ★ **Bugs del patch** (patch-analysis §6): proposo corregir-los tots. La V2 seria el que el patch volia fer, no el que feia:
   - cada mòdul fa servir la seva envolupant i el seu rang;
   - m2 llegeix FADER_023/024;
   - sincronia independent per mòdul;
   - bandes sense desplaçament;
   - protecció contra la suma de pesos = 0.
2. ★ **Estat inicial**. Dues opcions:
   - (a) la posició de la foto (CSV) fixa el valor de cada control i el so en surt;
   - (b) el so arrenca amb els valors del patch i els controls es mouen a aquesta posició.
   Recomano (a): la UI i el so són coherents des del primer moment i és l'estat de l'aparell real.
3. ★ **Controls no connectats segons les fotos**. Proposo:
   - knobs senars = temps de nota/envolupant;
   - switch de 3 posicions = forma d'ona (a m2–m4 deixa de fer de sincronia);
   - switch exterior (SWITCH_004/007/010) = *slave* del mòdul 1;
   - SWITCH_001 = sense funció (m1 no pot ser esclau de si mateix). **Confirmat per l'Albert (2026-12-19): els mòduls 2-4 tenen aquest switch i el mòdul 1 és el mestre.** No sap quina posició és "segueix": l'app fa esquerra = segueix el mòdul 1, dreta = rellotge propi (PROVISIONAL).
4. ★ **Ordre de la forma d'ona** al switch de 3 posicions. Proposta: esquerra = sinus, centre = triangle, dreta = quadrada. A l'aparell real, quin ordre és? Hi havia dent de serra? Un correu de l'Andrés parla de "saw".
5. ★ **Què fa exactament el knob senar** ("temps d'envolupant d'amplitud de les notes"). Hi ha dues opcions:
   - (a) un multiplicador de les durades de nota, 0,1×..10× en escala log, amb el centre = 1×;
   - (b) el temps d'atac i caiguda de la porta, que ara és fix a 1 ms.
   La foto suggereix (b), "envolupant d'amplitud"; el Diccionari diu "llargades de notes", que suggereix (a).
6. **Corba de la central i l'amplada**: logarítmica, que era la intenció de l'Andrés i és més musical, o lineal, que és com sonava l'app. Proposo logarítmica: `fc = 45·(5000/45)^c`, i l'amplada com a fracció de les octaves del rang.
7. **Knob de rellotge**. Proposo:
   - sentit horari = més ràpid ("velocitat");
   - Reloj logarítmic de 160 (−120°, un tic cada 8 s) a 4 (+120°, 200 ms); des del 2026-12-19, abans de 50 a 0,01;
   - quan la galeta canvia Reloj, el knob gira per mostrar-ho.
8. **Divisor ràpid**: el patch té ÷10 a m1 i ÷20 a m2–m4. Primer es va decidir ÷185, com els condensadors de la màquina (`Docs/esquemes-1974.md`). **Decidit després (Albert, 2026-12-19): el rang dels textos, d'un so cada 8 s fins a 200 per segon.** El knob va de 8 s a 200 ms i el switch ràpid divideix per 40: de 200 ms a 5 ms. Ja no s'arriba a ritme d'àudio (`maquina-real.md` §13).
9. **Llavor**: data i hora en arrencar (la intenció de `TimeSeed`), amb una llavor fixa opcional per als tests. BANG torna a sortejar.
10. **Freqüència**: Hz enters (com `random`) o contínua. Proposo contínua; la diferència és inaudible.
11. **Mescla**: mantenir els volums 15/127 i 20/127 i afegir un limitador suau al màster (a l'Android antic hi havia queixes de distorsió).

### Estat inicial: el so de l'Albert (decisió del 2026-12-19)
Substitueix les decisions del 2026-12-18 (temps d'arrencada del mòdul 1 i mòdul 3 més greu), que ja no s'apliquen.

La màquina arrenca com a la captura `Assets/Stokos/Captures/INIT.jpeg`, amb **només el mòdul 1 encès** (2, 3 i 4 apagats, preparats per encendre'ls).
- Els valors són a la columna `initial` del CSV. L'importador l'accepta a tots els controls: faders i knobs de 0 a 1, switches i galetes amb la posició.
- Els valors es van llegir de la captura per comparació d'imatges: per a cada control es compon el panell net amb l'sprite a cada valor possible, a la mateixa escala que la captura, i es queda el que s'hi assembla més. Error de lectura d'un 1 % als faders i d'uns 3° als knobs.
- La galeta mana des del primer moment (ja no hi ha una densitat d'arrencada forçada).
- Cada mòdul de l'estat inicial és també un preset de fàbrica (INIT 1 a INIT 4, vegeu `Docs/ui.md`).
- **Mòdul 1 refet (Albert, 2026-12-19, captura `preset_guapo.png`, "molt bon preset"):** valors copiats de l'app en marxa. És el nou INIT 1. A més, el mòdul 4 ja **no segueix el mòdul 1** (SWITCH_010 a la dreta, rellotge propi): "ha d'estar desvinculat del 4".

(Amplada i centre: valors amb el rang de 45-8000 Hz; a la captura, amb el de 5000 Hz, eren 0,30/0,31, 0,62/0,13, 0,17/0,10 i 0,77/0,54. Fan els mateixos Hz, `maquina-real.md` §13.)

| Mòdul | Bandes (greu → agut) | Amplada / centre | Galeta | Rellotge / nota | Ràpid-lent / forma d'ona |
|---|---|---|---|---|---|
| 1 | 1 0 0,49 0 0,53 0,08 0,32 0,17 0,32 0,08 | 0,32 / 0,11 | 1 | 0,31 / 0,87 | 0 / 2 |
| 2 | 0,14 0 0 0 0,01 0,07 0,32 1 0,32 1 | 0,39 / 0,08 | 3 | 0,25 / 0,13 | 1 / 2, lliure |
| 3 | 0,85 0,75 0,65 0,54 0,45 0,34 0,24 0,17 0,11 0,05 | 0,11 / 0,06 | 11 | 0,11 / 0,74 | 1 / 0, lliure |
| 4 | 1 0,59 0,42 0,22 0,06 0,21 0,38 0,53 0,72 0,80 | 0,48 / 0,34 | 3 | 0,84 / 0,42 | 0 / 2, lliure |
