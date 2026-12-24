# Stokos-4 Virtual V2 — instruccions per a Claude Code

Respon sempre en català. L'usuari és Albert Callejo Amat (3D technical artist, coneix bé Unity i C#).
Abans de suposar res sobre APIs o versions, consulta la documentació o internet.

## Què és
Stokos-4 és un sintetitzador generatiu real creat el 1974 per Lluís Callejo Creus (pare de l'Albert) a Barcelona.
L'app antiga (Android, 2014-2021) n'és una versió virtual: foto del panell real + controls tàctils + so generat amb Pure Data.
Aquesta V2 la refà a Unity amb el mateix comportament, millor UX i una segona skin vectorial.
Llicència de l'original: Creative Commons 4.0 BY-NC-SA.

## Entorn
- Unity 6.7 LTS (6000.7.0f1). Projecte: `E:\FEINES\Stokos-4_Virtual_V2\Stokos4VV20`
- Hi ha instal·lat el Unity MCP (IvanMurzak) → pots operar l'editor.
- Destí: Android (Google Play, targetSdk 36), més endavant iOS/escriptori.

## Fonts de la versió antiga (NOMÉS LECTURA, no modificar mai)
Arrel: `E:\FEINES\Stokos-4_Virtual\`

1. **Versió de referència (la més recent, 2020-21):** `Stokos4_V2.0\Stokos4\app\src\main\`
   - `java\com\DimaVJ\Stokos4\*.java` — Stokos4.java (main, PApplet), Control, Fader, Knob, Switch, R_Switch, Toggle, Bang
   - `assets\CONTROLS.csv` — 79 controls: posició, zona tàctil, límits, sprites (coordenades sobre imatge 2670×1600)
   - `assets\*.png` — panell `hardware.png`, `hardwareclean.png`, `help.png`, sprites de faders, knobs, switches rotatius (12 frames), toggles, bang
   - `res\raw\stokos4.zip` — conté `stokos4.pd` (patch Pd de so, ~8.400 línies)
2. **Versió 2015 (v1, Eclipse):** `workspace\Stokos4\` — `src\...\*.java`, `assets\CONTROLS.csv` (anterior), `res\raw\synth.zip` (patch antic). Útil per comparar; si difereix de la V2.0, mana la V2.0 tret que l'Albert digui el contrari.
3. **Altres patches Pd:** `PD\` (stokos4_REMAKE_*.pd, stokos4_LAST.pd…), `PD\Meus\10BitsANota40-800Hz.pd`, `PD\xavi\` (patches grossos 2015). `PD\IndicacionsAndrésPerez*.html` (correus de l'autor del patch).
4. **Documentació gràfica:** `MANUAL_MUSEU.png`, `Panell.png`, `DiccionariStokos.png`, `Etiquetatge dels controls del Stokos-4 per virtualització.png`, `Stokos4_V2.0\Tables\CONTROLS.xls`, `MULTITOUCH_ZONES.xls`, `Stokos4_V2.0\Graphics\` (PSDs, model 3D .max, FBX).
5. **Esquemes electrònics originals (1974):** `PLÀNOLS\SCANNED_HR\` (20 fulls: rellotges, generador de temps, galetes, generador de notes, faders, VCO 8038, envolupants, panell). **Són la font de veritat del so de la màquina real**: analitzats a `Docs/esquemes-1974.md`. Gravacions de la màquina: `Audio\MostresAudioStokos\` (no les del Museu); anàlisi a `Docs/maquina-real.md`.
   Textos de primera mà: `Referències\` (paràmetres del Stokos-4, text de Phonos), `Mail de JM.Berenguer Stokos-4.pdf`, `Gestions\` (memòries de la virtualització 2013-14); resum a `Docs/maquina-real.md` §1-2.
6. **NO tocar ni copiar:** `KeyStore\`, `Stokos4_V2.0\KeyStore\` (keystore i pass.txt). Mai dins el projecte ni en cap repo.

## Decisions preses (no reobrir sense l'Albert)
- **Sense Pure Data i sense libpd** (ni LibPdIntegration, ni hvcc). El so es reescriu en C#.
- **Nucli de so i lògica en C# pur**: assembly separat (`Stokos.Core`, asmdef amb `noEngineReferences: true`), sense `UnityEngine`. Ha de poder compilar fora de Unity (portabilitat a CoreCLR / Unity 7 / Godot).
- **Sortida d'àudio** amb `OnAudioFilterRead` en un MonoBehaviour prim (com al projecte Lissajous Mobile). Res d'allocs al fil d'àudio; paràmetres via camps volatile/atòmics o cua lock-free.
- **UI amb UI Toolkit**: skin "foto" (sprites originals) + skin vectorial amb `Painter2D` (`generateVisualContent`), mateixes coordenades de CONTROLS.csv. Canvi de skin en calent.
- **Input System** amb multitouch real: cada dit captura un control (pointerId → control).
- Panell sempre amb aspecte 2670:1600 (letterbox), com l'original.

## Què fa el patch
**Fase 1 feta:** llegeix `Docs/patch-analysis.md` (anàlisi completa: estructura, mapa de controls, presets, bugs del patch).
Resum: 4 mòduls; cada un tria freqüències a l'atzar dins 10 bandes logarítmiques (45-5000 Hz) amb probabilitats
donades pels 10 faders (EQ de probabilitat), canvia de to amb un metro de període aleatori, i obre/tanca la porta amb
un bucle de durades aleatòries de nota/silenci. Mòduls 2-4 poden seguir el ritme del mòdul 1.

## Bugs coneguts de la versió antiga (NO reproduir)
App (Java):
1. Missatges enviats abans de carregar el patch (race a l'arrencada).
2. Només el primer dit (sense multitouch).
3. Knob: enviava la Y absoluta del dit, no l'angle. Ha de ser relatiu (arrossegar) i el valor ha de sortir de l'angle.
4. Switch de 3 posicions: la posició central no funcionava mai.
5. Bang sense feedback visual. Sprites recarregats a cada toc. Índexs hardcoded. Redibuix continu.
Patch: vegeu `Docs/patch-analysis.md` §6 (m1 usa env2 i fmin2/fmax2, freqRanges mal cablejat, m2 llegeix FADER_011/012,
clockInternal global, controls sense connectar: FADER_023/024, KNOB_001/003/005/007, SWITCH_001/003/004/007/010).
**Preguntar a l'Albert** quins bugs del patch es corregeixen i què han de fer els controls no connectats.

Comportaments especials que sí cal conservar:
- TOGGLE_001 (índex 74, botó "U" = UI; a l'original era el "C"): tria la skin. Cada toc passa a la skin següent, en cercle i a partir de l'actual: foto (`hardware.png`) → neta (`hardwareclean.png`) → "línia" (negre, rectangles arrodonits i barres en crema i vermell) → vectorial → foto. L'app recorda l'última skin. Decidit per l'Albert el 2026-12-18 (substitueix la ràfega de tocs del 2026-12-17).
- TOGGLE_006 (índex 79): mostra `help.png` (només es veuen els toggles).
- TOGGLE_007 (índex 80, nou a la V2): botó "C" (Config), pàgina de sortides (mono/estèreo/quad, ruteig per cables) i reverb. Franja superior un 30% més llarga (`scripts/build_ui_art.py`). Vegeu `Docs/ui.md`.
- TOGGLE_008 (índex 81, nou a la V2): botó "P" (Preset) a l'esquerra de la "U", desplegable amb selector de mòdul i presets **per mòdul** (un toc carrega al mòdul triat; un so es pot passar d'un mòdul a un altre). Decidit per l'Albert el 2026-12-18. Des del 2026-12-19: els de fàbrica (INIT 1-4 = l'estat inicial, MELODY, TEXTURE, DRONE) no es sobreescriuen mai; "+ SAVE" afegeix USER 001…n, llista amb desplaçament, pulsació llarga per canviar el nom o esborrar. Vegeu `Docs/ui.md`.
- Botons de la franja (2026-12-19): tots quadrats amb una lletra, P U 1 2 3 4 ! C, amb l'estil i la tipografia dels originals (Impact eixamplada ×2,4; `scripts/build_letter_buttons.py`). Els panells de Config i Presets (skin foto) són del to del panell, no groc. Des del 2026-12-24 el panell de les skins foto és d'alumini (originals en crema a `ArtSource/`; vegeu `Docs/ui.md`).
- TOGGLE_002 (índex 75): mòdul 1 encès en arrencar; 2, 3 i 4 apagats. Estat inicial = captura `Assets/Stokos/Captures/INIT.jpeg` (columna `initial` del CSV, 2026-12-19; vegeu `Docs/control-map.md`).
- Crèdit inicial lliscant: "Stokos 4 synth, by Lluís Callejo (1974), Virtual release by Albert Callejo Amat".

## Pla de treball (fer per fases, aturar-se i mostrar resultats a l'Albert entre fases)
1. ~~Anàlisi del patch~~ FETA → `Docs/patch-analysis.md` (revisar-la si cal amb el .pd).
2. **Mapa de controls** → completar el de `Docs/patch-analysis.md` §5 amb rangs i valors per defecte; decidir amb l'Albert els controls no connectats (pot comprovar amb l'aparell real / MANUAL_MUSEU.png).
3. **Importar assets**: copiar PNGs i CONTROLS.csv a `Assets/Stokos/Art/` i `Assets/Stokos/Data/`. Convertir el CSV a un ScriptableObject (importador d'editor) amb tipus de control i rol.
4. **Nucli C#** (`Assets/Stokos/Core/`, asmdef sense UnityEngine): `StokosEngine` (4 × `StokosModule`), rellotges, generador estocàstic, oscil·ladors amb fase contínua, envolupants, mutes, llavor. Tests unitaris (Edit Mode) per a rangs i determinisme amb llavor fixa.
5. **Pont d'àudio** (`Assets/Stokos/Audio/`): MonoBehaviour amb `OnAudioFilterRead` que crida el nucli. Mesurar CPU al dispositiu.
6. **UI skin foto** (`Assets/Stokos/UI/`): UI Toolkit, panell letterbox, controls amb sprites, multitouch, gestos correctes per tipus (fader vertical, knob rotació relativa, switch 2/3 pos, rotatiu 12 posicions, toggle, bang amb flash).
7. **UI skin vectorial**: mateixos controls dibuixats amb Painter2D; toggle de skin.
8. **Extres UX**: valor visible en arrossegar, doble toc = valor per defecte, presets (Galletas), desat de l'estat.
9. **Build Android**: targetSdk 36, IL2CPP ARM64, prova a dispositiu.

## Regles
- No modificar res a `E:\FEINES\Stokos-4_Virtual\`.
- Codi i comentaris en anglès; documentació a `Docs/` en català.
- **Diari del xat:** `Docs/diari.md`. Afegir-hi què s'ha demanat, decidit i fet a cada bloc de feina (paraules senzilles), i fer-ne commit amb la resta. No esperar al final de la sessió: la conversa es pot tancar en qualsevol moment.
- Commits petits i descriptius si hi ha git (proposar `git init` + `.gitignore` de Unity al començar).
- Si una decisió de so és dubtosa, preguntar a l'Albert abans d'inventar.
