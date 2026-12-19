# Els esquemes electrònics del Stokos-4 (Lluís Callejo, 1974)

Font: `E:\FEINES\Stokos-4_Virtual\PLÀNOLS\SCANNED_HR\` (20 fulls escanejats; `HHR\` a molt alta resolució, `Retallats\` retallats). Analitzats el 2026-12-19. Fins aquell dia la V2 s'havia fet a partir del patch de Pd i de les gravacions, sense aquests plànols.

## 1. Blocs (full 001, esquema general; 012, esbós)
Per cada parella de mòduls hi ha una placa de cada (PLx1 per als mòduls 1 i 3, PLx2 per als 2 i 4):

| Placa | Funció | Full |
|---|---|---|
| PL11/PL12 | **Rellotges** (UJT), sortides R (rellotge), U (dispar de l'envolupant), entrada T (de la galeta) | 002 |
| PL21/PL22 | **Generador de temps**: registre de desplaçament de 20 bits (4 × 7496) amb XOR (7486) i portes NAND (7400) → 7 sortides A…G | 004, 009, 016 |
| SC1…SC4 | **Galetes**: commutador rotatiu de 12 posicions per mòdul | 001 |
| PL31/PL32 | **Generador de notes**: un altre registre de 20 bits (4 × 7496, 7486, 74123) → 10 bits AN…KN | 003 |
| POT + OPA | **Potenciòmetres**: els 10 faders, un per bit, sumats per un amplificador operacional | 008 |
| PL41/PL42 | Oscil·ladors **VCO 8038** + **envolupants** (7474 + CA3080) → sortides S1…S4 | 005, 006, 007, 008 |

Sortides: quatre jacks separats (S1…S4), un per mòdul.

## 2. Rellotge (full 002, "Circuitos relojes")
- Oscil·lador de relaxació amb **UJT**; resistència de càrrega 6,8 kΩ + **potenciòmetre de 1 MΩ logarítmic** (knob de velocitat de rellotge).
- Commutador **SA** (rellotge lent / ràpid) que tria el condensador: **5 µF** o **27 nF** (factor ~185). Amb T ≈ R·C: lent ≈ 34 ms … 5 s; ràpid ≈ 0,2 ms … 27 ms (fins a ritme d'àudio).
- Sortida R a través d'un 7413 (Schmitt).
- Notes del marge: "T = entrada que viene de galletas, 11 posiciones, y va a generador notas como reloj"; "U = salida para mando CK/báscula de generador envolventes" (U = T combinat amb el rellotge per una porta 7400).

## 3. Generador de temps i galetes (fulls 001, 004, 009, 012, 016, 017)
- El generador de temps és un **LFSR**: registre de 20 bits (4 × 7496 de 5 bits) amb realimentació XOR, carregat en arrencar amb un patró fix ("Preset: 1er instante 1, luego 0"; bits escrits al full: 11111 11111 11110 00001 i 11011 11100 10000 01111).
- De 3 bits del registre (D1 = A, D2 = B, D3 = C) surten **7 combinacions lògiques**, cadascuna amb una densitat diferent, és a dir el nombre de combinacions de 3 bits (de 8) en què val 1 (full 012):

| Sortida | Lògica | Densitat |
|---|---|---|
| A (1) | A·B·C | 1/8 |
| B (2) | B·C | 2/8 |
| C (3) | ¬(A + B·C) | 3/8 |
| D (4) | un bit | 4/8 |
| E (5) | A + B·C | 5/8 |
| F (6) | ¬(B·C) | 6/8 |
| G (7) | ¬(A·B·C) | 7/8 |

  (Parelles complementàries: A/G, B/F, C/E; full 012: "Ā = G", "F̄ = B", "C̄ = E".)
- **La galeta** (SC, 12 posicions; full del panell 017: "Conmutador 7×1 – Densidad") tria quina senyal dispara el mòdul (T):
  - **A…G**: una de les 7 densitats, de 1/8 a 7/8 dels tics del rellotge, pseudoaleatòria;
  - **R1…R4**: el rellotge regular d'un dels quatre mòduls (un so a cada tic, o al ritme d'un altre mòdul);
  - **KN**: els sons d'un altre mòdul (la línia de dispar del seu generador de notes).
- Com que els bits surten d'un registre de desplaçament, els tics seguits **no són independents**: el patró de bits es desplaça un lloc a cada tic, i les combinacions lògiques fan grups i buits (fulls 009 i 016: diagrames de pulsos de les combinacions, poliritmes).

## 4. Generador de notes i faders (fulls 003, 008, 014)
- Un segon LFSR de 20 bits, que avança **un pas a cada so** (el seu rellotge és T, la sortida de la galeta).
- **10 bits** del registre (AN…KN) → **10 potenciòmetres** (els 10 faders del mòdul, "orden potenciómetros vistos desde delante: A B C D E F G H J K") → sumats per un **amplificador operacional**. Cada bit commuta (transistors Q1-Q3) la tensió del seu fader de 20 kΩ lineal, que entra al sumador per 220 kΩ ("×10 ×4 = ×40").
- La **tensió d'alçada** és la suma ponderada: **V = Σ fader_i · bit_i**. Els faders **no són probabilitats de bandes** (lectura del patch de Pd), sinó **el pes de cada bit**: un fader alt fa que aquell bit mogui molt l'alçada; un fader a zero l'ignora.
- Com que el registre es desplaça, a cada so els bits passen al fader del costat: les alçades seguides estan **correlacionades**. Amb faders semblants, una tira de uns que entra o surt dona **escales de salt igual** (és el que se sent a la gravació 05, §7 de `maquina-real.md`).
- Full 014 ("Variedad mayor"): "Se escoge la A por su variedad mayor para generador notas" (disparar a cada pols, no a cada dos flancs).

## 5. VCO (full 008, "Generador VCO")
- **ICL8038** (14 potes), un per mòdul ("×4"), amb sortides **sinus, triangle i quadrada** (el commutador de forma d'ona).
- Control per corrent a través d'un transistor: la freqüència és **lineal amb la tensió** (Hz/V), no exponencial. Les alçades no segueixen cap escala temperada.
- Esbós del panell (full 017_002): els dos faders de rang es deien **"Altura" i "Margen"**: base de l'alçada i amplitud de la suma dels bits.

## 6. Envolupant (full 005, "Generador envolventes")
- Un 7474 (biestable) canvia d'estat a cada pols CK (= U del rellotge, és a dir, a cada so). Cada flanc, per condensadors de 10 µF i díodes OA202, **carrega un condensador d'1 µF per 100 Ω** (atac ≈ 0,1 ms).
- El condensador es **descarrega per 820 Ω + potenciòmetre de 1 MΩ logarítmic** (el knob d'envolupant): τ ≈ 0,8 ms … 1 s, és a dir -40 dB entre ~4 ms i ~4,6 s. Caiguda exponencial.
- Aquesta tensió, per un Darlington, dona el corrent I_ABC d'un **CA3080** (amplificador de transconductància) que fa de VCA sobre el sinus del VCO (6 Vpp).

## 7. Panell (full 017_001): què fa cada control del mòdul
| Nº | Control | Estat al full |
|---|---|---|
| 1 | Commutador 7×1 – **Densitat** (la galeta) | SÍ |
| 2 | **Envolvent** (knob) | SÍ |
| 3 | **Rellotge 1 / rellotge propi** (switch) | SÍ |
| 4 | Gen. temps 1 / gen. temps propi | NO (ratllat) |
| 5 | **Velocitat del rellotge** (knob) | SÍ |
| 6 | **Rellotge lent / ràpid** (switch) | SÍ |
| 7 | ~~Envolvent contínua~~ o mod. rellotge, 3 posicions | SÍ (ratllat a mitges) |
| 8 | Rellotge / generador de temps | NO (ratllat) |
Plaques: 3 = conversor, 4 = generador de notes, 5 = oscil·ladors.

## 8. Comparació amb la V2 (estat del 2026-12-19)
| | Màquina (esquemes) | V2 ara |
|---|---|---|
| Temps | Rellotge UJT; a cada tic, so si la combinació de 3 bits d'un LFSR val 1 (densitat k/8), o rellotge regular, o un altre mòdul | Com la màquina des del 2026-12-19 (`maquina-real.md` §11): densitats A-G d'un registre de 20 bits, R1-R4 i KN; a sobre, a les densitats, les frases de Markov (silenci / soltes / ràfega), inventades |
| Galeta | 12 pos.: 7 densitats 1/8…7/8 + 4 rellotges + 1 altre mòdul | 12 probabilitats n/32 |
| Alçada | V = Σ fader_i · bit_i d'un LFSR que avança a cada so; VCO lineal en Hz amb Altura (base) i Margen (amplitud) | ALTURES 1974: tensió aleatòria o triangle lent doblegada pels faders; ALTURES REAL: aquest registre (2026-12-19, `maquina-real.md` §10). El model del patch s'ha tret |
| Envolupant | Atac 0,1 ms, caiguda exponencial 4 ms … 4,6 s (-40 dB), knob log | Atac 2 ms, caiguda 10 ms … 4 s (log) |
| Rellotge lent/ràpid | ×185 (5 µF / 27 nF) | ÷1 / ÷40, tics de 8 s a 5 ms (200 per segon), el rang dels textos (2026-12-19; abans ÷10 o ÷20, i un moment ÷185) |
| Seguir el mòdul 1 | Switch "rellotge 1 / propi" | Switch FollowModule1 |
| Intermodulació | No es veu als esquemes (sortides separades): ve de la gravació o de la mescla externa | Mesclador tanh amb les alçades 1974 |
