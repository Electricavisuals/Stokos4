# Interfície (fases 6 i 7)

Codi a `Assets/Stokos/UI/` (assembly `Stokos.UI`), muntat per `Assets/Stokos/App/StokosApp.cs`.
L'escena no necessita cap configuració: `StokosApp` es crea sol en carregar la primera escena.

## Estructura
- `PanelView`: omple la pantalla i manté el panell a 2670:1600 amb franges (letterbox). Tot el panell es dibuixa en píxels de la foto i s'escala sencer.
- Un `ControlElement` per control, que ocupa exactament la zona tàctil del CSV. Cada element dibuixa el control en la skin activa:
  - **foto**: sprites originals (fills de l'element);
  - **vectorial**: `Painter2D` a `DrawVector` (`generateVisualContent`), amb un color per mòdul (1 ambre, 2 turquesa, 3 corall, 4 violeta).
  - **línia**: `Painter2D` a `DrawLine` (`LineTheme`): fons negre, rectangles arrodonits amb contorn i barres plenes, en crema i vermell amb un halo suau, lletra OCR-A. Fader: ranura plena de baix fins al valor (bandes en vermell, rang en crema). Knob: barra horitzontal de 10 passos (s'arrossega també de costat). Switch: botó segmentat, una cel·la per posició (cel·les de 36 px centrades a la zona; el toc va a la cel·la). Galeta: 12 cel·les 4 × 3. Bang: tecla quadrada amb punt vermell. Toggles: contorn apagats, plens de vermell encesos, sense franja al darrere.
- Mòduls apagats (skins vectorial i línia): quan el toggle d'un mòdul de la franja està apagat, els seus controls s'esvaeixen (opacitat 0,28, transició de 0,25 s); a la de línia també s'esvaeixen el marc i el número. Es tornen a encendre amb el toggle. A les skins foto el panell es veu tal com és (`PanelView.UpdateModuleLights`).
- `VectorBackground`: placa, orelles del rack, cargols i la placa "STOKOS 4" de la skin vectorial; a la de línia, un marc arrodonit per mòdul (unió de les zones dels seus controls, amb 24 px entre els mòduls de dalt i de baix), el número del mòdul en vermell a la cantonada i "STOKOS 4" sota, al centre.
- `TopStrip`: la franja dels toggles, un 30% més llarga que a la foto (panell x 596..2069) per fer lloc als botons nous. A les skins foto és `Art/Panel/topBar.png`; a la vectorial, una franja arrodonida. Va per sobre de la pàgina Config.
- `ConfigView`: la pàgina Config (vegeu més avall).
- Capes, de baix a dalt: fons (foto/vectorial), controls del panell, pàgina Config, franja superior, toggles, crèdit.
- `PanelState` (a `Stokos.Panel`) guarda el valor de cada control; la UI hi escriu i el so (`EngineBinding`) en llegeix.
- Es redibuixa només el control que canvia (mode retingut de UI Toolkit). No hi ha redibuix continu.

## Selector temporal de les alçades (tret el 2026-12-19)
Hi va haver un botó al centre del panell per comparar models d'alçades (PATCH / 1974 / REAL). L'Albert es queda ALTURES 1974 i el botó s'ha tret (`Docs/maquina-real.md` §12). L'app esborra la preferència antiga `stokos.pitch`.

## Panell d'alumini (2026-12-24)
Les skins foto i neta fan servir una versió en alumini del panell i de la barra. Els originals en crema són a `ArtSource/` (fora de l'app); les imatges d'`Assets/Stokos/Art` es generen a partir d'ells:
- `scripts/build_metal_panel.py <projecte>`: `hardware.png`, `hardwareclean.png` i `topBar.png`. Valors per retocar: `ALU` (to), `PAPER` (color dels paperets enganxats), `BRASS_COLOUR` (daurat que li queda al BANG), `HANDLE_CURVE` (ombra de les nanses), `HANDLE_SHINE` (brillantor de les nanses) i `strength` (reflexos).
- `scripts/build_lit_buttons.py <projecte>`: botons encesos amb halo (`HALO`), sobre un quadrat de 180 px amb el botó al centre. `ToggleControl` dona a cada imatge la seva mida real.
- `scripts/build_metal_help.py <projecte>`: `help.png` (panell en alumini, cartells grocs a gris de paper vell `CARD` = 216, 213, 203) i el marc de `rearPanel.png`.
- `ConfigView.Paper` (fons dels panells de Config i Presets) és el mateix gris de paper vell dels cartells de l'ajuda.

- Galetes: `scripts/build_metal_rotaries.py`, des dels originals de `ArtSource/RotarySwitches/`. El tornejat surt de `knobSpecular.png` i és pintat: no gira amb el telèfon.

### Reflexos amb el gir del dispositiu (prova, 2026-12-24)
- `TiltLight` (App) llegeix el sensor de gravetat (o l'acceleròmetre) i en treu la inclinació, suavitzada: x = cap a la dreta, y = més dret que els 40° habituals. No cal cap permís. Sense sensor (escriptori) no hi ha reflex. En segon pla s'apaga. Per mirar-ho a l'editor: `StokosApp.Tilt.Simulated`.
- **Knobs:** gira només la capa `knobSpecular` (`KnobControl.SetLight`: 150° de costat, 65° endavant i endarrere).
- **Xapa:** `PanelSheen`, una franja clara difusa amb dues de lleument fosques als costats. La màscara del metall nu és `sheen.png` / `sheenclean.png` (`build_metal_panel.py`). Intensitat: `Bright` i `Dark`.
- Amb un mòdul ampliat només s'actualitza la targeta, i mentre la targeta es mou, res.
- Només a les skins foto, també a la targeta del zoom; no surt a l'ajuda ni a la pàgina C.

## Gestos
| Control | Gest |
|---|---|
| Fader | el cursor va on toca el dit; lliscant el dit de costat o en diagonal, cada fader per on passa es posa a l'altura del dit (es dibuixa una corba sobre el grup, també començant entre dos faders; cada dit el seu traç) — `FaderSweep` |
| Knob | arrossegar amunt (o a la dreta) = sentit horari; el valor surt de l'angle |
| Switch 2 pos. | toc = canvia; arrossegar = posició més propera |
| Switch 3 pos. | toc o arrossegar = posició més propera al dit (el centre funciona) |
| Galeta (12 pos.) | arrossegar amunt/avall = un pas cada 40 px; toc = un pas endavant; dona la volta |
| Toggle | toc = encès/apagat |
| BANG | toc; s'il·lumina mentre es prem (mínim 150 ms) |

**Moviment suau** (2026-12-24): el dibuix dels faders i dels knobs va cap al valor amb un *easing* curt (constant de 60 ms, uns 0,2 s en total), a totes les skins i també amb els presets i el BANG. Només és el dibuix: el so canvia a l'instant. Galetes, interruptors i botons no en tenen. Codi: `EasedControl.EaseSeconds`.

Multitouch: cada dit captura el control que toca (pointerId → control); un segon dit sobre el mateix control s'ignora.

## Zoom per mòdul (2026-12-22; des del 2026-12-24, només telèfons i a totes les skins)
Al telèfon el panell sencer és massa petit. **Només als telèfons**, a les quatre skins (en tablets i escriptori els controls es toquen directament, sense zoom):
- **Què és un telèfon:** costat curt de menys de 600 dp (la regla d'Android); a iOS, tot el que no és iPad. Es torna a mirar si canvia la mida de la pantalla (plegables, pantalla partida). Codi: `Stokos.App.ScreenClass`, `PanelView.ZoomEnabled`. A l'editor, la finestra Game normal compta com a escriptori: per veure el zoom cal el Device Simulator amb un telèfon.
- **Skins digitals:** la targeta és una placa llisa (vectorial) o negra amb vora crema i el número del mòdul en vermell (línia). Un mòdul apagat hi surt esvaït, com al panell, però es pot editar.
- **Vista general:** els controls dels mòduls no es poden tocar. Un toc a la zona d'un mòdul (els seus controls i 24 px al voltant) en treu una **targeta**: la foto retallada al voltant de les zones tàctils (+46 px, perquè s'hi vegin les lletres escrites a mà; sense sortir mai de la placa de la foto, x 176-2490, perquè no hi entri l'ombra de les nanses), amb cantonades arrodonides, una vora fosca fina i una ombra suau, i amb còpies vives dels controls del mòdul.
- **Toc llarg o arrossegar** (2026-12-24): també amplia, als 0,3 s o de seguida que el dit es mou (20 px). El dit, sense aixecar-lo, continua movent el control que havia tocat (o el més proper, fins a 24 px), de manera relativa: res no canvia fins que es mou, i els altres faders no es toquen. El recorregut es divideix per l'ampliació, perquè el control segueixi el dit a la targeta. Codi: `PanelView.OpenFromPress`, `ControlElement.BeginCarry/Carry`.
- La targeta surt del lloc on és el mòdul i creix (0,42 s, *ease out*) fins al centre de la zona de sota la barra, tan gran com hi cap. La resta del panell (no la barra) s'enfosqueix.
- **Oberta:** només responen els controls de la targeta. Un toc a qualsevol lloc on no hi hagi cap control (dins la targeta, a la part fosca o als marges negres; 2026-12-24) la torna al seu lloc (0,32 s, *ease in-out*). Un sol mòdul alhora. Dins la targeta, si el dit llisca més de 12 px no és un toc (és un traç de faders) i no tanca; tampoc tanca si un altre dit aguanta un control.
- La barra de dalt queda per sobre i els seus botons funcionen sempre. El menú de presets (P) agafa el mòdul de la targeta.
- En obrir l'ajuda o la pàgina C la targeta es tanca de cop. En canviar de skin es queda oberta i canvia d'aspecte.
- Codi: `ModuleZoom` (vel fosc, targeta, ombra amb Painter2D, còpies dels controls); `PanelView` (zones dels mòduls, `zoom-catcher` per als tocs de la vista general).

### Com es mou la targeta (2026-12-24)
- En tocar un mòdul, `StokosApp.CaptureScreen` captura la pantalla un cop. La targeta que creix és un tros d'aquesta captura (`SnapshotQuad`); en arribar, es fon en 0,12 s amb els controls de veritat. En tancar, es captura la targeta i es fa a l'inrevés.
- Amb el mòdul obert, la captura fa de fons i el panell real (`stokos-base`) surt de la pantalla. Torna si canvia res fora del mòdul (preset, skin, mida): `ModuleZoom.Thaw` / `Invalidate`.
- Amb el menú de presets obert no es captura: es mou la targeta real.
- Textures d'Android: ASTC 4x4 a mida completa (`PanelAssetRules.UseAstc`), perquè el format automàtic deixa sense comprimir les mides que no són múltiples de 4.

## Art generat
`scripts/build_ui_art.py <arrel> [<ic_launcher.png>]` genera, a partir de les fotos originals:
- `Art/Panel/topBar.png`: la franja allargada pel centre (cantonades arrodonides intactes), sense els forats dels botons antics i amb els forats nous retallats.
- `Art/Controls/Buttons/buttonWide.png` / `buttonWide_ON.png`: botó ample (sense lletra) de la primera franja de la V2. Ja no es fa servir (els botons nous són quadrats), però es conserva.

`scripts/build_letter_buttons.py <arrel>` (2026-12-19) genera els botons quadrats amb lletra de la V2 i adapta la franja:
- `Art/Controls/Toggles/togglePreset.png` (P) i `toggleUi.png` (U), apagat i `_ON`. Es fan a partir del botó "C" original (`toggle001Clear`): se n'esborra la lletra (a l'apagat amb el color pla de la cara; a l'encès per difusió, de manera que es conserva la lluentor) i s'hi dibuixa la lletra nova amb el mateix estil (farciment rosa i vora vermella d'1 px apagat; blanc amb halo rosa encès).
- Tipografia: les lletres dels botons originals (C 1 2 3 4 !) són **Impact eixamplada en horitzontal** (×2,4). Als PSD no hi ha capes de text (són rasteritzades), així que s'ha deduït comparant les màscares de les lletres amb una vintena de fonts candidates; Impact és la que hi encaixa més, i amb l'eixamplament ajustat redibuixa el "C" original amb un error mitjà de 2-4/255. A l'app només hi van els bitmaps, no la font. Cap lletra és més ampla que el "C".
- El botó C (Config) és directament el sprite "C" original.
- `Art/Panel/topBar.png`: tapa els tres forats amples amb franja neta i hi obre forats quadrats (còpia del forat del botó "1") a x 706, 857 i 1965 del panell. Es pot tornar a executar: sempre parteix de les columnes netes de la franja.
- `Art/Rear/rearPanel.png`: el darrere de la màquina renderitzat amb l'estètica del frontal (`scripts/build_rear_render.py`, 2670×1600): perfils blancs mats, placa de xapa zincada bicromatada i envellida (tornassolat a baix, oxidació, ratllades), cargols de cap pla, les quatre sortides amb els números 3 4 1 2 traçats a mà amb retolador, DIN, passacables i interruptor, amb posicions i mides preses de la foto DSC_9934. Els centres dels jacks han de coincidir amb `ConfigView.Jacks`.
- `Icon/ic_launcher.png`: la icona a 144×144 (`drawable-xxhdpi`), en alumini des del 2026-12-24 (`build_icon.py`); l'antiga és a `ArtSource/Icon/`. La de 512 px de l'original és a `KeyStore\` i no es copia (regla del projecte).
- `Icon/Adaptive/{back,fore,mono}_<mida>.png`: icona adaptativa d'Android, una per mida (432, 324, 216, 162, 108, 81 px = 108 dp a cada densitat), feta per `scripts/build_icon.py` a partir d'`ArtSource/Icon/icon-1024.png` (des del 2026-12-24 també en fa la versió d'alumini, `Icon/icon-1024.png`), el màster de 1024 px de la icona original, copiat de `E:\FEINES\Stokos-4_Virtual\RENDER\ICONS\`, on hi ha totes les mides (36-1024) i els PSD. També és la icona per defecte. Hi ha tres capes, i Unity 6.7 les demana totes tres:
  - fons: alumini raspallat, amb un reflex suau que continua a la icona;
  - primer pla: la icona a 58 dp, dins la zona segura, amb la vora esvaïda perquè es fongui amb el fons; cap màscara (cercle, squircle) talla els faders ni l'"R2";
  - monocrom: silueta blanca de tot el que és més fosc que el panell, per a les icones temàtiques d'Android 13+.
  A Unity 6.7 les icones legacy i round d'Android són obsoletes; només hi ha l'adaptativa.
- `Icon/Adaptive/banner_{back,fore}_<amplada>.png` (640×360 … 160×90): banner adaptatiu d'Android TV, també de `build_icon.py`. El fons és la foto del panell (`hardware.png`) retallada a 16:9; el primer pla és buit. A Unity el banner està activat, encara que l'app no és per a TV (`AndroidTVCompatibility: 0`).
- Identificador de l'app: `com.DimaVJ.Stokos4`, el mateix que a Google Play, a Android, iOS i Standalone (`AndroidPlayerSetup.ApplyIdentifiers`).
- `Stokos > Apply Android Player Settings` assigna la icona per defecte, l'adaptativa i el banner (`AndroidPlayerSetup.ApplyIcons`). Si en falta alguna, també s'assigna sola en compilar a l'editor.

## Botons de la franja
- Normals (mutes 1-4, ajuda "!"): sprites originals amb la lletra inclosa.
- Tots són quadrats amb una lletra o símbol, d'esquerra a dreta: **P** (presets, x 706), **U** (UI = skin, x 857), 1-4 (mutes), ! (ajuda), **C** (config, x 1965). Decisió de l'Albert del 2026-12-19, que substitueix els botons amples "PRESET", "C" i "CONFIG".
- Les originals (1-4, !, i el "C" que ara és Config) fan servir els seus sprites; P i U, els de `build_letter_buttons.py`. A les skins vectorials, un quadrat arrodonit de 60 px amb la lletra.

## Botó "U" (TOGGLE_001): skin (UI)
- Cada toc passa a la skin següent, en cercle i a partir de l'actual: foto → foto neta → línia → vectorial → foto (`SkinControl.Order`; decisió de l'Albert del 2026-12-18, "1 2 4 3").
- L'app s'obre amb l'última skin que s'ha fet servir (`PlayerPrefs` `stokos.skin`, a `StokosApp`).
- El botó és encès quan la skin no és la foto. Quatre punts en columna a la dreta de la "U", de dalt a baix en l'ordre del cicle, marquen la skin actual (a la foto, vermell l'actual i gris marronós la resta).

L'ajuda (TOGGLE_006) sempre es mostra amb la foto `help.png` i només els toggles, en qualsevol skin.

## Botó "P" (TOGGLE_008): presets
- Botó quadrat a l'esquerra de la "U" (x 706). `build_ui_art.py` no s'ha de tornar a executar: tornaria a fer la franja amb forats amples (ara la fa `build_letter_buttons.py`).
- Els presets són **per mòdul**: un preset és el so d'un sol mòdul (10 faders de banda, centre i amplada, galeta, knob de rellotge, knob de nota, rang del rellotge i forma d'ona). Es desa des de qualsevol mòdul i es carrega a qualsevol mòdul: per exemple, una melodia al 1 i una textura al 3. Es guarda per rol (`BandWeight0..9`, `ClockSpeed`…), no per nom de control (`PanelPresets.Key`).
- Obre un desplegable (`PresetMenu`) sota el botó:
  - a dalt, el selector de mòdul 1 2 3 4;
  - a sota, la llista: primer els presets de fàbrica i després els de l'usuari; si té més de 8 files, es desplaça arrossegant-la amunt i avall (o amb la roda del ratolí);
  - al final, el botó "+ SAVE n".
- Gestos (decisió de l'Albert del 2026-12-19: els de fàbrica no es poden sobreescriure mai):
  - un toc a un preset el carrega al mòdul triat, encén el mòdul i tanca el menú;
  - "+ SAVE n" sempre demana el nom (Albert, 2026-12-19): obre l'editor amb el nom lliure següent proposat ("USER 001", "USER 002"…; si se n'esborra un, el seu nom es torna a fer servir). OK el desa al final de la llista, CANCEL no desa res; un nom buit fa servir el proposat. La fila mostra "SAVED" un moment;
  - mantenir premut 0,7 s un preset d'usuari obre l'editor: canviar-li el nom (majúscules, fins a 16 lletres), esborrar-lo o cancel·lar. Els de fàbrica no reaccionen a la pulsació llarga;
  - arrossegar més de 14 px desplaça la llista i anul·la el toc i la pulsació llarga;
  - un toc fora del menú el tanca; obrir l'ajuda o el Config també.
- Estil segons la skin: paper crema del panell amb lletra OCR-A (foto), franja fosca (vectorial), negre i vermell (línia). Queden destacats el mòdul triat i l'últim preset carregat o desat en aquell mòdul.
- No es guarda: l'encès/apagat del mòdul (carregar l'encén), els controls sense funció (SWITCH_001), els toggles de la UI ni el bang. El selector "segueix el mòdul 1" sí que es guarda; el mòdul 1 no en té i l'ignora.
- Els presets d'usuari es desen a `PlayerPrefs` (`stokos.userpresets`: una línia per preset, "nom", tabulador i dades). Les 4 caselles antigues (`stokos.modulepreset.0..3`) es converteixen en presets d'usuari el primer cop i s'esborren.
- Presets de fàbrica:
  1. INIT 1 a INIT 4: cada mòdul de l'estat inicial (el so de l'Albert, `Docs/control-map.md`). Es poden carregar a qualsevol mòdul: per exemple, INIT 3 al mòdul 1.
  2. MELODY, TEXTURE i DRONE (PROVISIONALS, s'han d'afinar d'oïda). La resta de controls prenen el valor inicial del mòdul on es carreguen.
     - MELODY: pes a les bandes mitjanes (3-6), rellotge moderat, sinus.
     - TEXTURE: totes les bandes, rellotge ràpid, triangle.
     - DRONE: només les bandes greus (0-2), rellotge lent, sinus.
- Tests: `Tests/Editor/PanelPresetsTests.cs`.

## Botó "C" (TOGGLE_007): config, sortides i reverb
Obre una pàgina amb la foto del darrere de la màquina i les seves quatre sortides (jacks marcats 3 4 1 2 d'esquerra a dreta, un per mòdul). L'ajuda i la Config s'exclouen. La franja i els toggles continuen visibles; el mateix botó la tanca.
- **Sortida**: MONO (1 altaveu), STEREO (L, R) o QUAD (FL, FR, RL, RR). Es dibuixen els altaveus al voltant del retrat (abans, del cap d'un oient) i un cable de cada jack al seu altaveu (vermell a la skin foto, color del mòdul a la vectorial).
- **Ruteig**: arrossegar un jack fins a un altaveu; o tocar el jack per passar-lo a l'altaveu següent. Cada configuració guarda els seus cables. Per defecte els cables segueixen els jacks (3 4 | 1 2) i no es creuen: estèreo m3, m4 → L i m1, m2 → R; quad (jacks interiors al davant, exteriors al darrere) m4 FL, m1 FR, m3 RL, m2 RR.
- **Cables** (2026-12-19): no passen mai per sobre dels números dels jacks (ni els escrits a mà de la foto ni els de la skin vectorial). Com les línies de l'ajuda: **trams rectes, girs de 45° i un xamfrà petit a cada cantonada** (Albert, 2026-12-19, en lloc de corbes). Tots els cables paral·lels van a la mateixa distància (24 px, també els endolls a l'altaveu). Els **altaveus són just damunt dels buits** per on pugen els cables per defecte, i aquests pugen rectes: L i FL entre el 3 i el 4, R i FR entre l'1 i el 2, RL i RR al costat dels jacks de fora; el mono, damunt del retrat, amb els cables pujant pels dos costats. Si l'endoll no és just a sobre del buit, el cable fa un tram horitzontal just sota l'altaveu (els que venen més de fora, més amunt, per no creuar-se), o per sota del retrat si el creuaria. Les rutes desades abans que els cables seguissin els jacks (creuades) es descarten i tornen les de per defecte (`OutputSettings`, `routes=2`). Si dos cables comparteixen buit, n'agafen un costat cadascun, i els endolls d'un mateix altaveu segueixen l'ordre dels jacks (3 4 1 2), de manera que no es creuen.
- **Reverb**: ROOM, HALL, PLATE o CATHEDRAL (Freeverb amb pre-delay, una per altaveu, sense fuites entre canals) i quantitat 0-100 %. A 0 % la cua s'apaga sola.
- Al dispositiu: si té 4 o més canals el quad surt directe (5.1/7.1: canals 0, 1, 4, 5); amb 2 canals (mòbils) el quad es renderitza **binaural per a auriculars** (`Stokos.Core.Binaural`): els quatre altaveus virtuals a ±30° i ±110° al voltant del cap, amb retard interaural (Woodworth), ombra del cap (filtre de Brown-Duda), una mica de tall d'aguts per als del darrere i una reflexió primerenca per altaveu perquè el so quedi fora del cap. La pàgina avisa que cal fer servir auriculars.
- **Estètica** (skin foto): la de l'ajuda (`help.png`): requadre de paper del mateix crema que el panell (221, 213, 199; mediana dels píxels clars de `hardwareclean.png`; abans era el groc de l'ajuda) amb vora fosca fina i ombra suau, lletra OCR-A en negre, destacats i selecció en vermell (244, 41, 39), cables vermells com les línies de l'ajuda i etiquetes dels altaveus com petites etiquetes de paper. La skin vectorial conserva els seus colors però també fa servir OCR-A. Font: OCR-A de John Sauter, domini públic (`UI/Resources/Fonts/OCRA.ttf`, llicència a `UI/Fonts/OCRA-LICENSE.txt`).
- Tot es desa a `PlayerPrefs` (`stokos.output`). Per defecte: mono i reverb al 0 %, com l'original.
- **Sota la franja de botons** (skins foto): a la pàgina de configuració hi ha un tros del panell frontal, perquè pels forats dels botons no es vegi el darrere de la màquina.
- **Retrat de Lluís Callejo** (Albert, 2026-12-19): al mig dels altaveus, on hi havia el cap de l'oient (tret). Cada 30 s apareix punt a punt en un ordre a l'atzar fix, es manté amb purpurina i pica l'ullet, s'apaga i reposa 25 s; el primer cop, 4 s després d'obrir la pàgina. És l'animació de Spyro-Synth (allà, fòsfor verd d'oscil·loscopi); aquí, punts de llum càlida amb un halo suau. Píxels nets: cada punt fa un nombre enter de píxels de pantalla. Art i encàrrec a `Assets/Stokos/Art/Callejo/` (`ENCARREC.md`, l'script de referència només com a exemple; les imatges a `Resources/`, llegibles, sense compressió ni filtre). Codi: `Stokos.UI.CallejoPortrait`; tests: `Tests/Editor/CallejoPortraitTests.cs`.
- **PLAY IN BACKGROUND** (Albert, 2026-12-19): continua sonant amb la pantalla apagada o des d'una altra app. Es desa a `stokos.background` (per defecte apagat).
  - A Android, Unity atura el seu àudio quan l'app passa a segon pla. Amb el botó encès, un fil propi (`Stokos.Audio.BackgroundAudio`) envia el motor a un `AudioTrack` (`Assets/Plugins/Android/StokosAudioTrack.java`) i la sortida de Unity calla. Un servei en primer pla de tipus *mediaPlayback* (`StokosAudioService.java`) manté l'app desperta i mostra la notificació que Android exigeix. El manifest l'amplia `Stokos.Build.Editor.BackgroundAudioManifest`.
  - Al primer cop demana permís de notificacions (Android 13+). Google Play demana declarar l'ús del servei *mediaPlayback* a la Play Console.
  - A escriptori només activa `Application.runInBackground`. **Només es pot provar al dispositiu.**

Nucli: `Stokos.Core.OutputSettings`, `ReverbChannel`, `StokosEngine.Process`. Tests: `Tests/Core/OutputRoutingTests.cs`, `Tests/Core/BinauralTests.cs`.
