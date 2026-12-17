# Dades del panell a Unity (fase 3)

## On és cada cosa
| Què | On |
|---|---|
| Fotos del panell (2670×1600) | `Assets/Stokos/Art/Panel/` — `hardware.png`, `hardwareclean.png`, `help.png` |
| Sprites dels controls | `Assets/Stokos/Art/Controls/{Faders,Knobs,RotarySwitches,Switches,Toggles,Bang}/` |
| Definició dels 79 controls | `Assets/Stokos/Data/Resources/CONTROLS.csv` (font de veritat) |
| Tipus de dades (runtime) | `Assets/Stokos/Panel/` — assembly `Stokos.Panel`: `PanelLayout`, `PanelControlDef`, `ControlKind`, `ControlRole` |
| Importador i regles (editor) | `Assets/Stokos/Panel/Editor/` — `PanelCsvImporter`, `PanelAssetRules` |
| Tests (Edit Mode) | `Assets/Stokos/Tests/Editor/PanelLayoutImportTests.cs` |

Els PNG són una còpia de l'app V2.0 (dins `Stokos4_V2.0.rar`) i no s'han modificat. `knobLine.png` es va copiar però el CSV no el fa servir.

## CONTROLS.csv
- Té les mateixes columnes que l'app antiga, en el mateix ordre, més quatre de noves al final:
  - `module`: 0 = global/UI, 1..4 = mòdul;
  - `role`: funció física (vegeu `ControlRole` i `control-map.md` §1);
  - `roleIndex`: banda 0..9 dels faders de pes;
  - `initial`: valor inicial explícit (de moment només els toggles: TOGGLE_002 = 1).
- Es regenera des de l'original amb `python scripts/build_controls_csv.py <CONTROLS.csv original> Assets/Stokos/Data/Resources/CONTROLS.csv`. Si es canvia un rol a mà, cal canviar-lo també a l'script, o deixar de regenerar.
- Els rols `Waveform`, `NoteTime`, `FollowModule1` i `Unassigned` són **provisionals** (surten de les fotos i no del patch): pendents de l'Albert.

## Importació
- `.csv` és una extensió nativa de Unity (TextAsset). `PanelCsvImporter` s'hi registra com a importador alternatiu (`overrideExts`), i `PanelAssetRules` l'assigna automàticament a tots els `.csv` de `Assets/Stokos/Data/`. L'assignació queda desada al `.meta`.
- Resultat: el `.csv` s'importa com un `PanelLayout` (ScriptableObject de només lectura) amb referències directes als `Sprite`. La UI no carrega res per nom en temps d'execució (a l'app antiga es recarregaven els sprites a cada toc).
- Els PNG de `Assets/Stokos/Art/` s'importen com a Sprite, sense mipmaps, clamp, mida màxima 4096 (perquè la foto no baixi a 2048) i compressió HQ. Aquestes opcions només s'apliquen a la primera importació, de manera que els canvis fets a l'inspector es conserven.

## Convencions (a `PanelControlDef`)
- Coordenades en píxels de la foto, origen a dalt a l'esquerra, y cap avall. `position` és el **centre** de l'sprite.
- `hitZone`: zona tàctil. Cap zona se solapa amb una altra (ho comprova un test).
- **Fader**: `faderTopY` (valor 1) … `faderBottomY` (valor 0). Valor inicial = posició a la foto.
- **Knob**: angles en **graus**, en sentit horari des de les 12; recorregut −120°..+120°. L'app antiga interpretava l'angle del CSV com a radiants.
- **Rotatiu (galeta)**: 12 frames; el frame k està girat k·30°. L'angle del CSV és la posició inicial: 30/120/330/210° → posicions 1/4/11/7.
- **Switch**: `switchLeftX` / `switchCenterX` / `switchRightX`. És de 3 posicions si el CSV té `xCtrPos` (substitueix els índexs fixos 56/59/62/65 del Java). Valor = índex de posició (0 = esquerra).
- **Toggle / Bang**: `frames = [off, on]`.
- No s'usa mai l'índex de fila com a identificador. Es busca per `name` o per (`module`, `role`, `roleIndex`) amb `PanelLayout.Find(...)`.
