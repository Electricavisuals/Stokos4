# Què en sabem, de la màquina real (Stokos-4, 1974)

Fonts de primera mà sobre com funcionava l'aparell de Lluís Callejo, independents del patch de Pd (2015), que n'és una reinterpretació. Si el patch i aquestes fonts no coincideixen, aquestes fonts expliquen la intenció original.

## 1. Josep M. Mestres Quadreny, "Lluís Callejo (1930-1987)"
Font: *Vol Ad Libitum*, IUA-UPF (`http://www.iua.upf.edu/formats/formats1/d10et.htm`). El mateix text, amb les mateixes sis lleis de probabilitat, és al programa de Phonos "Espais sonors" (`Referències\Definició_perEspaiSonor.PNG`) i en una nota manuscrita de l'Andrés, en castellà, "Parámetros que definen el Stokos-4" (`Referències\ParametrosQueDefinenElStokos4.JPG`): altura mitjana; marge mínim i màxim d'alçades, "desde unísono a todas las frecuencias audibles"; sons per unitat de temps, "un sonido cada 8 seg a 200 sonidos/seg"; grau de regularitat dels temps entre atacs; durada de cada so; percentatges de silenci. Captures a `E:\FEINES\Stokos-4_Virtual\Presentació\Assets\explicació_JM_MQ_01.png` i `_02.png` (també a `www\img\Historia\`).

> La primera iniciativa de Lluís Callejo fou la construcció d'un generador de sons aleatoris que vam denominar «Stokos 4». [...] Era tanmateix original pel fet d'estar concebut per produir sèries de tons, en quatre canals independents o interactius a voluntat, dels quals tant la seqüència d'alçades com la de temps eren aleatòries. L'aparell estava pensat per produir textures complexes de sons en les quals, per control manual, es podien variar les lleis de probabilitat que governaven la producció dels sons. Així, es podia variar:
> - l'alçada mitja del conjunt de sons;
> - els marges mínim i màxim d'alçades dins el qual es mouen els sons, des de l'uníson fins a la totalitat de la gamma acústica;
> - el nombre de sons per unitat de temps, des d'un so cada vuit segons fins a dos-cents sons per segon;
> - el grau de regularitat dels temps que separen els instants d'atac dels sons;
> - la durada dels sons individualitzats;
> - la possibilitat d'introduir diferents percentatges de silencis.
>
> Fou presentat al públic en el Festival Internacional de Música de Barcelona de l'any 1976, en el que fou el primer concert de Phonos.

## 2. Josep Manuel Berenguer ("Elmer"), correu a l'Albert, 28-11-2013
Font: `E:\FEINES\Stokos-4_Virtual\Mail de JM.Berenguer Stokos-4.pdf`. Berenguer (Barcelona, 1955) és compositor i artista intermèdia: dirigeix l'Orquestra del Caos i l'arxiu Sonoscop, va dirigir el festival Música 13 i és del patronat de la Fundació Phonos. Com a font: fiable per a la idea (un registre de desplaçament amb XOR per a les alçades, com als esquemes), però ell mateix diu que no hi va treballar ni en coneixia l'electrònica. El seu "mot de 5 bits" probablement ve dels xips 7496 (registres de 5 bits) amb què els esquemes fan el registre de 20 bits. No hi va treballar; en Gabriel Brnčić els el va ensenyar, i aleshores un dels quatre mòduls ja no funcionava.

> Tot el que sé es que el sistema tenia diversos controls que regulaven 1. El domini de la funció del control d'alçades en el que s'aplicava el comportament de la subrutina pseudoaleatòria. 2. El temps de relaxació de les envolupants d'amplitud de les notes. 3. La densitat de la generació d'altures. 4. No estic segur, però podria haver-hi un darrer control sobre la densitat espectral dels sons generats.
>
> La subrutina aleatòria agafava un mot de 5 bits per fer una operació XOR entre els bits 1 i 3, el resultat de la qual es reinjectava en el bit 1, després d'haver fet un ROL a l'esquerra, de manera que es perdia el bit més pesat, el 5, i deixava l'1 vacant [per acollir] el resultat de l'XOR. [...] per algunes entrades donava una sèrie de 2^(nombre de bits) sortides. L'algorisme no produeix un atzar de gran qualitat, però computacionalment parlant és molt eficaç.

## 3. Què se'n desprèn (comparat amb el patch)
- **Temps.** A la màquina, el temps és una sèrie d'**atacs**: una densitat (sons per segon, de 1/8 a 200), un **grau de regularitat** dels intervals entre atacs, una **durada** de cada so (temps de relaxació de l'envolupant) i un **percentatge de silencis**. El patch, en canvi, fa un bucle de silenci/nota amb durades uniformes i un canvi d'alçada independent de la porta; per això els silencis sonen regulars (entre 1× i 3× el mínim, repartiment pla).
- **Cada atac és un so nou** (una alçada nova): "sèries de tons". Al patch l'alçada canvia dins una nota.
- **Knob senar** (control-map §7.5): el "temps de relaxació de les envolupants d'amplitud" de Berenguer i "la durada dels sons" de Mestres Quadreny hi encaixen.
- **Generador pseudoaleatori de les alçades**: un registre de desplaçament (LFSR) de 5 bits. Simulat literalment (bit 1 = el de menys pes; nou bit = b1 XOR b3; ROL; el nou bit entra a l'1), la sèrie es repeteix cada **7** valors (7, 14, 29, 26, 20, 9, 19), perquè les preses 1 i 3 només fan servir 3 bits de memòria. Berenguer parla de 2^5 sortides: això ho fa la variant de preses 5 i 3 (període màxim, **31** valors). Sigui com sigui, les alçades tenen patrons curts que tornen, i això forma part del caràcter de l'aparell.

## 4. Mesures de les gravacions de l'aparell real (2026-12-19)
Mostres: `E:\FEINES\Stokos-4_Virtual\Audio\MostresAudioStokos\Stokos4_01-05.mp3` (els originals sense comprimir són a `Audio\wav\`, mateixes durades). Les del Museu no compten (indicació de l'Albert). Scripts d'anàlisi al scratchpad de la sessió (segmentació per energia amb histèresi i atacs per flux espectral).

Què hi ha:
- **01** (91 s): continu, sense silencis; diverses veus alhora, notes llargues al principi i cada cop més dens.
- **02** (36 s): sons curts amb porta oberta/tancada en sec i silencis molt desiguals; la densitat baixa al llarg de la gravació (s'hi deuria anar movent el rellotge).
- **03** (93 s): textura densa, cada so amb atac sec i caiguda lenta (0,3-0,6 s); hi ha **glissandos** (alçades que llisquen avall en ~0,3 s); al final és tan dens que es torna soroll.
- **04** (18 s): notes llargues i lentes. **05** (183 s): bordó sostingut amb una veu greu que salta per sota.

Xifres (CV = desviació / mitjana; un metrònom té 0, un atzar de Poisson 1; CV2 = la mateixa mesura però local, que no es veu afectada pels canvis de tempo):

| | CV | CV2 local |
|---|---|---|
| 02, intervals entre atacs (finestres de 12 s) | 0,59-0,65 | 0,72 |
| 02, silencis | — | 0,93 |
| 03, intervals entre atacs (3-60 s) | 0,66 | 0,60 |
| 01, intervals entre atacs (30-90 s) | 0,84 | 0,63 |
| V2 actual (silencis uniformes d'1× a 3×) | 0,29 | 0,34 |

02 en detall: 65 sons en 36 s; sons de 20 ms a 1,4 s (mediana 64 ms); silencis de 20 ms a 4,4 s (mediana 0,17 s, mitjana 0,41 s); el 74 % del temps és silenci.

Conclusions:
- Els intervals entre atacs són força irregulars (CV ≈ 0,6-0,65 a totes tres gravacions): entre el metrònom i el Poisson, més a prop del Poisson. Els silencis són gairebé exponencials (CV2 0,93): molts de curts i algun de molt llarg.
- A la 02, els silencis surten sobretot de **sons més curts que l'interval entre atacs**, no d'una durada de silenci pròpia.
- La V2 actual és dues vegades massa regular.

## 5. L'algorisme: què s'hi detecta (2026-12-19)
L'objectiu no és imitar l'estadística sinó trobar el mecanisme. Proves fetes sobre els atacs (flux espectral, resolució 1 ms) i les notes estables (seguiment de pics espectrals):

1. **Hi ha un rellotge.** Els atacs cauen sobre una graella de temps (periodograma de Rayleigh dels atacs):
   - 03, segons 10-20: període **27,21 ms**, R = 0,77 (molt fort; un atzar sense graella dona R ≈ 0); 20-30 s: 27,30 ms, R = 0,54; més endavant la graella es difumina (més veus, o el rellotge es mou).
   - 01, 45-90 s: graella més feble de ~24,2 ms (amb 48,4 i 72,6 ms).
   - El període canvia d'una gravació a l'altra: és el knob de rellotge.
2. **A cada tic, una decisió a l'atzar.** Comptats en tics, els intervals entre atacs de la 03 segueixen una llei geomètrica (1 tic: 73, 2: 123, 3: 80, 4: 64, 5: 38, 6: 31, 7: 17, 8: 12, 9: 9…), la d'una "moneda" per tic amb una probabilitat de so de **0,23-0,28** (prop de 8/32). Probablement no hi ha prou atacs d'1 tic perquè el detector fusiona atacs molt seguits.
   - Encaixa amb Mestres Quadreny: la *densitat* surt del rellotge i de la probabilitat, i la *regularitat* de la probabilitat (100 % = un so a cada tic, regular; com més baixa, més irregular).
3. **No es veu un cicle curt del registre de 5 bits.** La seqüència "sona / no sona" per tic no té autocorrelació a 7, 14, 31 ni 62 tics (sí un pic petit i constant a 49 = 7 × 7, sense explicar). Les alçades tampoc tenen un successor fix (24 % contra un 22 % d'atzar). O bé el registre corria lliure, més de pressa que el rellotge (i llavors, mostrejat als tics, sembla atzar), o bé la barreja de 4 mòduls ho amaga.
4. **Alçades discretes?** A la 01 hi ha alçades que es repeteixen exactament (±12 cents) fins a 48 vegades, i hi ha unes 147 alçades diferents (≈ 37 per mòdul, prop de les 32 d'un mot de 5 bits). Però no surt cap escala de passos iguals (ni en cents ni en Hz); amb 4 veus barrejades la prova no és concloent.

Pendent: separar una sola veu (04, 05, o la 02, que és esparsa) per mesurar el rellotge, la probabilitat i les alçades d'un sol mòdul.

## 6. Implementació: model de temps "1974" (2026-12-19)
Conviu amb el del patch (`TimingModel.Patch` / `Machine1974` a `StokosModule`); es tria amb un **botó temporal al centre del panell**, sota la placa ("MOTOR PATCH" / "MOTOR 1974", `UI/TimingSelector.cs`, desat a `PlayerPrefs` `stokos.timing`). El motor del patch es pot recuperar també amb git: etiqueta `engine-patch`.

En mode 1974, per mòdul:
- **Rellotge**: un tic cada 50 · x ms (x = rellotge / divisor, el mateix knob i el mateix switch de rang): una ràfega va a la velocitat dels canvis d'alçada del patch. PROVISIONAL. (Fins al 2026-12-19 era 12,5 · x ms: massa dens, sense silencis.)
- **Frases** (2026-12-19, petició de l'Albert: "grupuscles de tant en tant, però no sempre, entre mig de silencis i notes soltes"): cada mòdul passa per tres estats, una cadena de Markov per tics:
  - **notes soltes**: so amb probabilitat p (la galeta);
  - **silenci**: cap so; dura de mitjana 12 tics;
  - **ràfega**: so amb probabilitat 0,85; dura de mitjana 4 tics i acaba en silenci la meitat de les vegades.
  Des de "notes soltes", a cada tic hi ha una probabilitat `Singularitat × 1/12` d'entrar en ràfega i `Singularitat × 1/10` d'entrar en silenci. Singularitat 0 = moneda simple (intervals geomètrics, CV 0,87, com la mostra 03); 0,5 (valor actual, sense control al panell) dona CV ≈ 1,7, prop de la mostra 02 (CV 2,1). PROVISIONAL.
- **A cada tic**, segons l'estat, un so nou: alçada nova (EQ de probabilitat de 10 bandes, com abans) i atac.
- **p** la tria la galeta: 32, 24, 20, 16, 12, 10, 8, 6, 4, 3, 2, 1 (/32), de la posició 0 a l'11. A l'arrencada tots els mòduls tenen 8/32 (el valor mesurat a la 03) fins que es gira una galeta. PROVISIONAL: no se sap quin control ho feia a la màquina.
- **Envolupant**: atac de 2 ms i caiguda exponencial fins a -40 dB en el temps de relaxació, que dona el **knob senar** (KNOB_001/003/005/007): de 10 ms (esquerra) a 4 s (dreta), logarítmic. PROVISIONAL.
- **Seguir el mòdul 1**: els seguidors fan un so nou (amb alçada pròpia) cada vegada que en fa el mòdul 1.
- No s'ha implementat (encara): percentatge de silencis, alçades quantitzades a 32 passos, glissandos.

Tests: `Tests/Core/StokosEngineTests.cs` (`Machine1974…`): els sons cauen exactament sobre els tics, la proporció de tics amb so és p, p = 1 sona a cada tic i p = 0 calla, la caiguda arriba a -40 dB en el temps de relaxació, els seguidors sonen amb el mòdul 1.

## 7. Alçades: mostres 04 i 05 (2026-12-19)
Anàlisi amb seguiment de pics espectrals per tic (scripts a la carpeta temporal; mètode: FFT de 370 ms després de cada tic, interpolació quadràtica, comparació amb el fons).

**04** (17,8 s): drons fixos (518, 1035, ~1330, 1550 Hz, que deriven lentament) i dues veus que canvien **alhora** cada 1,274 s (rellotge regular, sense silencis). Alçades per esglaó:
- greu: 786, 641, 633, 584, 491, 482, 263, 428, 298, 166, 182, 172 Hz
- aguda: 1656, 1999, 2478, 2329, ~2427, 2374, 2246, 1917, 1656, ~1547, 1938, 2361 Hz
Valors propers però diferents (641/633, 491/482, 182/172): alçades **contínues**, sense graella. L'esglaó 1 i el 9 de la veu aguda coincideixen (1656 Hz).

**05** (182 s): un dron que puja lentament (651 → 770 Hz en 54 s) i una veu que canvia a cada tic (~0,68 s, el rellotge deriva de 0,686 a 0,665 s). La veu fa **escales de salt constant en Hz**, no en interval:
- baixant: 544 → 442 → 341 → 239 → 137 Hz (salts 102, 101, 102, 102 Hz; en proporció 1,23 / 1,30 / 1,43 / 1,75)
- pujant: 69 → 173 → 277 → 381 → 486 Hz (salts 103-105 Hz)
- dins cada nota l'alçada és fixa (±2 Hz de tremolor), sense portament.
El dibuix es repeteix cada ~13 tics (~8,8 s): 5 notes baixant, 5 pujant, i els tics de l'extrem són fora de banda (sota 45 Hz o tapats pel dron). D'un cicle al següent l'escala pujant es desplaça respecte de la baixant (+69, +44, +20, 0, −27, −50, −78 Hz…) i el salt creix lentament (102 → 132 Hz, potser un knob de rang). És exactament el que dona un **sample & hold d'una tensió triangular lenta** no sincronitzada amb el rellotge.

**Conclusions**
1. **L'oscil·lador és lineal en freqüència (Hz/V), no exponencial (V/octava).** Una tensió que canvia a pas constant dona salts iguals en Hz: les alçades **no són temperades** ni segueixen cap escala; amb una tensió aleatòria uniforme, les notes són uniformes en Hz (més densitat cap als aguts en termes musicals).
2. **La tensió d'alçada és contínua** (analògica, mostrejada pel rellotge): no hi ha 32 nivells ni quantització. Les repeticions exactes de la 01 poden venir de fonts periòdiques mostrejades com la de la 05.
3. La màquina podia fer **alçades aleatòries** (04) i **seqüències periòdiques** mostrejant una forma d'ona lenta (05).
4. Hi ha **intermodulació forta**: a cada nota f apareix un pic a 2·dron − f gairebé tan fort com la nota (p. ex. 173 + 1155 = 1330 = 2 × 665 Hz). Algun pas no lineal (mesclador, saturació) barrejava les veus.
5. La V2 ja tria freqüències contínues (banda logarítmica de l'EQ i, dins la banda, uniforme en Hz): no hi ha cap temperament que treure.

## 8. Només temps 1974; alçades 1974 per provar (2026-12-19)
- L'Albert es queda el **temps 1974** (amb frases i el tic de 50·x ms): "pinta molt bé, es queda, i l'altre algorisme pot desaparèixer". S'han tret el metro d'alçades i el bucle de notes/silencis del patch, i les 12 taules de temps de les galetes (`TimePresets`). La galeta tria p. Es pot recuperar amb `git checkout engine-patch`.
- **Alçades 1974**, com a algorisme (sense valors de les gravacions): a cada so es mostreja una "tensió" u (0..1), o bé a l'atzar o bé un **triangle lent no sincronitzat** amb el rellotge (període entre 5 i 21 tics, no enter, sortejat a cada reset/BANG; `Periodicity` = part dels sons que el segueixen, 0,35 PROVISIONAL, sense control). Els 10 faders doblegen la tensió (10 franges iguals, cada una tan probable com el seu pes) i la tensió mou un **oscil·lador lineal en Hz**: f = lo + v·(hi − lo). Salts iguals de tensió = salts iguals en Hz: mai una escala temperada.
- **Intermodulació**: mesclador no lineal tanh(4x)/4 per sortida, abans de la reverb (`StokosEngine.Intermodulation`). Des del §10, sempre actiu.
- Botó temporal: "ALTURES PATCH / ALTURES 1974" (ara "ALTURES 1974 / ALTURES REAL", §10).

## 9. Menys "slide" a ALTURES PATCH (2026-12-19; tret amb el PATCH, §10)
L'Albert notava massa lliscament a ALTURES PATCH. El codi no fa portament: l'alçada salta a l'instant. El que sona a slide és el **lligat**: la nota nova arrenca mentre l'anterior encara sona fort, i amb intervals petits l'oïda ho sent com un lliscament.
- Ara, a ALTURES PATCH, cada nota nova primer abaixa la que sona fins al 30 % en 4 ms (com a molt mig tic), hi canvia l'alçada i fa l'atac (`StokosModule.Articulation` = 0,7, PROVISIONAL, d'oïda).
- ALTURES 1974 queda lligat, com la màquina: el condensador de l'envolupant es torna a carregar des d'on és.

## 10. Fora ALTURES PATCH; entra ALTURES REAL (2026-12-19)
Després de la simulació (`Docs/simulacio-altures.html` / `.pdf`), l'Albert treu el model del patch i hi posa el de la màquina real per comparar-lo d'oïda amb ALTURES 1974.
- **ALTURES REAL** (`PitchModel.Register`), el generador de notes dels esquemes (`Docs/esquemes-1974.md`): a cada so, un registre de 20 bits avança un pas; el bit nou és l'XOR de dos bits del registre. Els bits 0 a 9 encenen els faders 1 a 10, i la tensió és la suma dels faders encesos dividida per la suma de tots. L'alçada, f = lo + v·(hi − lo), entre els faders de centre i amplada (l'Altura i el Margen de la màquina).
- Com que dos sons seguits comparteixen 9 dels 10 bits, les alçades tenen memòria: un vocabulari curt que torna i, amb faders en escala, graons que baixen.
- PROVISIONAL (els esquemes no ho diuen): realimentació dels bits 20 i 17 (la seqüència més llarga), registre inicial a partir de la llavor del mòdul (cada mòdul i cada sessió comencen diferent) i bit i → fader i.
- El selector del centre passa a ser ALTURES 1974 / ALTURES REAL. La intermodulació queda sempre activa: els dos models són la màquina de 1974.
- Amb el PATCH també se'n va la caiguda abans de cada nota del §9: els dos models que queden són lligats, com la màquina.

## 11. Galetes com la màquina (2026-12-19)
L'Albert diu que sí a fer les galetes com als esquemes (`Docs/esquemes-1974.md` §3). La galeta tria **què fa sonar** el mòdul (`StokosModule.Galeta`, posicions 0 a 11):
- **0 a 6 = A a G, densitats**: cada mòdul té un registre de temps de 20 bits que avança un lloc a cada tic del seu rellotge. De tres bits (A, B, C) surten les 7 combinacions dels esquemes, que valen 1 en 1/8 … 7/8 dels tics: A·B·C, B·C, ¬(A + B·C), A, A + B·C, ¬(B·C), ¬(A·B·C). Com que el registre es desplaça, els tics seguits estan relacionats: grups i forats, no una moneda (amb B, 2/8, la dispersió dels silencis és d'1,1 contra 0,87 d'una moneda).
- **7 a 10 = R1 a R4, rellotges**: un so a cada tic del rellotge del mòdul 1 a 4 (el del mateix mòdul és un metrònom).
- **11 = KN, notes d'un altre mòdul**: un so amb cada so del mòdul anterior (el 4 per al mòdul 1).
- Les **frases** (soltes, ràfegues i silencis, §6) es queden a sobre, només a les densitats: l'Albert les va trobar interessants. Es poden treure amb `Singularity` = 0.
- PROVISIONAL (els esquemes no ho diuen): quins bits del registre són A, B i C (els 0, 1 i 2), la realimentació (bits 20 i 17) i quin mòdul segueix KN.
- L'interruptor "segueix el mòdul 1" (m2-m4) continua manant per sobre de la galeta.
- El mòdul 1 és el mestre: només els mòduls 2-4 tenen l'interruptor (confirmat per l'Albert, 2026-12-19). La posició que vol dir "segueix" no se sap: l'app fa esquerra = segueix (PROVISIONAL).
- Comprovat de punta a punta (panell → motor, 2026-12-19): les densitats C-G donen 41, 48, 59, 77 i 88 % dels tics; R1-R4 i l'interruptor esclau segueixen el mòdul que toca.
- Parany: a l'arrencada el mòdul 4 segueix el mòdul 1. Si la galeta del mòdul 1 és a KN (les notes del 4), cadascun espera l'altre i el mòdul 1 queda mut. És la lògica de la màquina, no una avaria.
- Estat inicial: les galetes de m1, m2 i m4 són a la posició 3 (D, la meitat dels tics, igual que abans). La de m3 és a l'11: ara segueix les notes del mòdul 2.
- S'ha tret la taula de probabilitats n/32 (`TickProbability32`).

## 12. Es queda ALTURES 1974; fora ALTURES REAL i el botó (2026-12-19)
Després d'escoltar-les, l'Albert es queda **ALTURES 1974** (tensió a l'atzar o triangle lent, doblegada pels faders). ALTURES REAL (el registre dels esquemes, §10) i el botó temporal del centre s'han tret; es poden recuperar del commit `3b1c292`.
- La intermodulació queda sempre activa (`EngineBinding`).
- Els "clics" (knob de nota a 0, notes de 10 ms) són volguts.
- Nota: el correu de Berenguer (§2) descriu justament un registre de desplaçament per a les alçades, com els esquemes. La tria és d'oïda, no de fidelitat a l'esquema.

## 13. Rang d'alçades fins a 8 kHz; es queda la zona ràpida (2026-12-19)
- Les fonts diuen "des de l'uníson fins a la totalitat de la gamma acústica". L'Albert no vol tant d'agut: es perd resolució als faders i els aguts del Stokos són molestos. El rang passa de 45-5000 Hz (el del patch) a **45-8000 Hz** (`StokosModule.MaxFrequency`).
- Perquè el so d'arrencada no canviï, els valors inicials dels faders de centre i amplada del CSV s'han multiplicat per 4955/7955: fan els mateixos Hz que abans. El BANG també sorteja els mateixos Hz que el patch (`EngineBinding.PatchRangeScale`). Els presets d'usuari desats abans d'aquest canvi sonen més aguts.
- Sons per segon: les fonts diuen d'un cada 8 s fins a 200 per segon, i l'Albert decideix seguir-les. Abans s'arribava a 5.000 per segon (ritme d'àudio, els ÷185 dels condensadors). Ara el knob de rellotge va d'un tic cada 8 s a 200 ms, i el switch ràpid divideix per 40: de 200 ms a 5 ms.
- So d'arrencada: els knobs de rellotge dels mòduls 1-3 s'han recalculat per mantenir el tic (318, 297 i 996 ms). El del mòdul 4, que brunzia a ritme d'àudio, va al màxim (200 per segon).
