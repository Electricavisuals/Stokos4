# Anàlisi del patch `stokos4.pd` (Stokos-4 Virtual V2.0, 2020-21)

Font: `E:\FEINES\Stokos-4_Virtual\Stokos4_V2.0\Stokos4\app\src\main\res\raw\stokos4.zip` → `stokos4.pd`.
Autor del patch: Andrés Pérez López (2015). Anàlisi feta llegint el .pd com a text (objectes i connexions).
Els mòduls m2-m4 són clons de m1; aquí només s'explica m1 i les diferències.

## 1. Nivell superior (ROOT)
- 4 mòduls de veu: `pd m1`, `pd m2`, `pd m3`, `pd m4`. (`pd m1_malo` = còpia trencada, no està connectada → ignorar.)
- Cada sortida de mòdul → `*~` (mute) → `send~ cN` → `r~ cN` → suma `+~` → `dac~` (mono als dos canals).
- Mute per mòdul: `r TOGGLE_002..005` → hradio (0/1) → `[$1 10(` → `line~` (rampa 10 ms) → `*~`. En arrencar `loadbang` → 0 → tot mut; l'app activava el mòdul 1.
- `r BANG` → `s b`; `loadbang` → `s b`. **`b` = reinicialització global** (volum, posicions inicials aleatòries de rang, llavor, fase dels oscil·ladors).
- `metro 100` a ROOT: no connectat (mort).
- `pd TimeSeed`: llavor per data/hora (vegeu §4).

## 2. Un mòdul (m1)
### 2.1 Rellotge del mòdul (x1, "RelojLocal")
- `r KNOB_002` (o preset `val1-m1`) → slider 0.001..50 ("LENTO / RAPIDO") = **Reloj**.
- `r SWITCH_002` → select 1 → divisor **1** (SWITCH=1) o **10** (SWITCH=0). Per defecte 10 (loadbang).
- **x1 = Reloj / divisor** → `s x1`. És el multiplicador de temps de tot el mòdul (més gran = més lent).

### 2.2 Canvi de nota (to)
- `tgl` (encès per loadbang) → `metro` amb període aleatori: a cada tic, `random(100 · x1)` ms és el període següent.
- Cada tic → `s newNote1` → `pd newFreq` → nova freqüència → `s f1`.
- Important: el **canvi de to és independent** de l'envolupant (notes/silencis). El to pot canviar dins d'una nota.

### 2.3 `pd newFreq` — triar la freqüència (EQ de probabilitat de 10 bandes)
- `pd 10bandEq`: divideix el rang [fmin, fmax] en **10 bandes logarítmiques**: vora_k = fmin · (fmax/fmin)^(k/10), k=1..10
  (fet amb `pow 2..9` i `root10` = `expr pow($f1, 1/10.)`).
- `pd weightRandom10`: tria una banda segons 10 pesos:
  - `totalSum` = suma dels 10 pesos; cada pes es normalitza (w_i / total); acumulats.
  - `random 1000 / 1000` → cascada de `moses` → índex de banda k.
- Dins la banda k: freqüència = vora_inferior + `random(amplada)` (Hz enters).
- **Els 10 faders del mòdul (FADER_001..010) són els 10 pesos**: com un equalitzador gràfic, però de **probabilitat** de cada zona de freqüència (greus → aguts).
- (Hipòtesi antiga dels "10 bits" → **descartada**.)

### 2.4 `pd freqRanges` — rang de freqüències del mòdul
- Constants globals: fmin = **45 Hz**, fmax = **5000 Hz** (`s fmin`, `s fmax`).
- Entrades pensades: freqüència central (0..1) i amplada (0..1).
  - central = fmin + c · (fmax − fmin)   (lineal, encara que el comentari digui "log")
  - fHigh = clip(central + amplada·(fmax−fmin)/2), fLow = clip(central − …)
  - sortides → `s fmax1`, `s fmin1`.
- FADER_012 → central. FADER_011 → amplada. **Correcció (fase 2):** el cablejat és correcte. A Pd, l'ordre dels inlets d'un subpatch el dona la coordenada **x** dels objectes `inlet`, no l'índex de l'objecte. Per x, l'ordre és: inlet0 = central, inlet1 = `45` (fmin), inlet2 = `5000` (fmax), inlet3 = amplada. Es pot comprovar amb `scripts/pdparse.py stokos4.pd root/m1/freqRanges` → "INLET ORDER (by x)".
- Els `vsl` deixen passar el valor rebut sense retallar-lo ni aplicar-hi l'escala log (verificat a la font de Pd 0.51). Per tant, des de l'app la central i l'amplada sempre van ser **lineals**, encara que l'Andrés les hagués passat a log.
- Valor inicial (amb `b`): random(50) i random(100) + llavor → posicions inicials aleatòries.

### 2.5 Oscil·ladors
- `r f1` → `osc~` (sinus), `pd tri` (triangle: dos `phasor~` en sentits oposats, rectificats i sumats), `pd sqr` (quadrada: `phasor~(f) + phasor~(−f)` desfasats 0.5).
- Selector de forma d'ona (select 1 2 3 → guanys 1/0) — **no està connectat a cap control**: sempre **sinus** (loadbang → 1).

### 2.6 Envolupant / porta (notes i silencis)
- Dos `del` encadenats en bucle:
  - silenci = (val3 + random(val3 · val5)) · x1  ms → porta a 0
  - nota    = (val4 + random(val4 · val6)) · x1  ms → porta a 1
- La porta: `[0 1(` / `[1 1(` → `line~` (rampa d'1 ms) → `s~ env1`. També `s SilencisR1` (0/1) perquè els altres mòduls la puguin seguir.
- VCA: senyal × envolupant → × volum.

### 2.7 Volum
- Fix: 15/127 ≈ 0,118 (`[15(` → slider 0..127 → /127) en rebre `b`.

### 2.8 Presets "Galletas" (6 paràmetres)
- `r R_SWITCH_001` (12 posicions) → hradio → `select 0..11` → missatge de 6 valors → `unpack` → `s val1..val6-m1`.
- val1 = Reloj (0.001..50), val2 = **no s'usa** ("NOT-FOUND"), val3 = durada mínima silenci (0..1000), val4 = durada mínima nota (0..1000), val5 = variabilitat silencis (0..10 = 0..1000%), val6 = variabilitat notes (0..10).
- Taula m1 (pos → [v1 v2 v3 v4 v5 v6]):
  0 [400 1000 500 200 9 9] · 1 [7 300 1000 100 5 5] · 2 [8 30 500 1900 800 100] · 3 [10 5000 10 900 2 9] · 4 [5 5000 10 900 2 9] · 5 [3 1700 10 900 2 9] · 6 [4 5000 10 900 2 3] · 7 [8 5000 10 900 2 9] · 8 [10 60 10 200 2 9] · 9 [7 1543 10 900 2 9] · 10 [2 100 10 900 2 9] · 11 [5 5000 10 900 2 9]
  (m2 té presets lleugerament diferents; copiar-los de cada mòdul.)
- En arrencar (loadbang): preset [7 1543 10 900 2 9].

## 3. Mòduls 2-4: sincronia amb el mòdul 1
- `r SWITCH_006` (m2), `SWITCH_009` (m3), `SWITCH_012` (m4) → `s clockInternal` (0/1).
  - **0 = segueix el mòdul 1**: notes (`newNote1`) i porta (`SilencisR1`) de m1; només el to és propi.
  - **1 = rellotge intern** propi.
- Clock range: SWITCH_005 / 008 / 011 (com SWITCH_002 a m1). Rellotge: KNOB_004 / 006 / 008. Presets: R_SWITCH_002 / 003 / 004.
- Faders: m2 → FADER_013..022 (pesos) ; m3 → 025..034 ; m4 → 037..046. Rang: m3 → FADER_035/036, m4 → FADER_047/048.

## 4. `pd TimeSeed`
- Amb `b` o `r seed`: `date` + `time` → mes + dia + h + min + s → /118 → `tSeed1` (≈ + 0,5) i `tSeed10` (×10).
- `tSeed10` desplaça les posicions inicials aleatòries de rang. `date`/`time` no són Pd vanilla (a libpd no funcionaven).

## 5. Mapa de controls (resum)
**El mapa complet és a `Docs/control-map.md`** (fase 2): els 79 controls, rangs, valors inicials, presets dels 4 mòduls i la funció dels controls no connectats segons les fotos anotades.
Correccions verificades a la fase 2:
- Divisor ràpid: ÷10 a m1, però **÷20 a m2–m4**.
- Volum: 15/127 a m1–m2, però **20/127 a m3–m4**.
- A m3 i m4 la numeració dels faders va de fora cap endins (m3: FADER_034 = banda greu … FADER_025 = aguda). A la pantalla, l'esquerra sempre és greu.
- Presets: m3 i m4 són diferents de m1 i m2. El preset inicial és el 9 a m1–m2 i el 10 a m3–m4.

| Control | Funció |
|---|---|
| BANG | reinicialitza (`b`) |
| FADER_001-010 / 013-022 / 025-034 / 037-046 | pesos de probabilitat de les 10 bandes (m1/m2/m3/m4) |
| FADER_012 / 036 / 048 | freqüència central del rang (m1/m3/m4) |
| FADER_011 / 035 / 047 | amplada del rang (correcte; vegeu §2.4) |
| FADER_023 / 024 | **no connectats** (m2 llegeix 011/012 per error) |
| KNOB_002 / 004 / 006 / 008 | rellotge del mòdul (Reloj) |
| KNOB_001 / 003 / 005 / 007 | **no connectats** |
| SWITCH_002 / 005 / 008 / 011 | rang del rellotge (÷1 / ÷10) |
| SWITCH_006 / 009 / 012 | sincronia amb m1 (0) o intern (1) |
| SWITCH_001 / 003 / 004 / 007 / 010 | **no connectats** |
| R_SWITCH_001-004 | preset "Galletas" (12 posicions) |
| TOGGLE_002-005 | mute mòdul 1-4 |
| TOGGLE_001 | només UI: canvia foto del panell |
| TOGGLE_006 | només UI: ajuda |

## 6. Bugs del patch (decidir amb l'Albert si es corregeixen a la V2)
1. **m1 usa l'envolupant de m2** (`r~ env2` al VCA; `env1` no el llegeix ningú).
2. **m1 calcula les bandes amb fmin2/fmax2** (dins `10bandEq`) en lloc de fmin1/fmax1.
3. ~~freqRanges mal cablejat~~ **Descartat a la fase 2**: el cablejat és correcte si es té en compte l'ordre dels inlets per x (vegeu §2.4). FADER_011/035/047 controlen l'amplada.
4. **m2 llegeix FADER_011/012** (els de m1) en lloc de FADER_023/024.
5. **`clockInternal` és un sol nom global**: SWITCH_006/009/012 es trepitgen; l'últim que es mou mana per als tres mòduls.
6. Última banda de `newFreq`: amplada = fmax_mòdul − vora10 (≈0 o negativa) i la primera banda comença a vora1, no a fmin (desplaçament d'un índex).
7. Selector de forma d'ona sense control (sempre sinus).
8. Divisió per zero si els 10 pesos són 0.

## 7. Implicacions per al port a C#
- Per mòdul: `ClockScale x`, `NoteRateMetro` (període random(100·x)), `BandPicker` (10 pesos, bandes log), `RangeCalc` (central/amplada), `Gate` (bucle silenci/nota amb random), `Osc` (sinus/tri/quadrada amb fase contínua), `Env` (rampa 1 ms), volum, mute (rampa 10 ms).
- Mòduls 2-4: mode sync (seguir notes i porta de m1) per mòdul, no global.
- Llavor: `System.DateTime` + `System.Random(seed)` per mòdul.
