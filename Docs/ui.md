# Interfície (fases 6 i 7)

Codi a `Assets/Stokos/UI/` (assembly `Stokos.UI`), muntat per `Assets/Stokos/App/StokosApp.cs`.
L'escena no necessita cap configuració: `StokosApp` es crea sol en carregar la primera escena.

## Estructura
- `PanelView`: omple la pantalla i manté el panell a 2670:1600 amb franges (letterbox). Tot el panell es dibuixa en píxels de la foto i s'escala sencer.
- Un `ControlElement` per control, que ocupa exactament la zona tàctil del CSV. Cada element dibuixa el control en la skin activa:
  - **foto**: sprites originals (fills de l'element);
  - **vectorial**: `Painter2D` a `DrawVector` (`generateVisualContent`), amb un color per mòdul (1 ambre, 2 turquesa, 3 corall, 4 violeta).
- `VectorBackground`: placa, orelles del rack, franja dels toggles, cargols i la placa "STOKOS 4" de la skin vectorial.
- `PanelState` (a `Stokos.Panel`) guarda el valor de cada control; la UI hi escriu i el so (`EngineBinding`) en llegeix.
- Es redibuixa només el control que canvia (mode retingut de UI Toolkit). No hi ha redibuix continu.

## Gestos
| Control | Gest |
|---|---|
| Fader | arrossegar en vertical; relatiu, el cursor no salta on es toca |
| Knob | arrossegar amunt (o a la dreta) = sentit horari; el valor surt de l'angle |
| Switch 2 pos. | toc = canvia; arrossegar = posició més propera |
| Switch 3 pos. | toc o arrossegar = posició més propera al dit (el centre funciona) |
| Galeta (12 pos.) | arrossegar amunt/avall = un pas cada 40 px; toc = un pas endavant; dona la volta |
| Toggle | toc = encès/apagat |
| BANG | toc; s'il·lumina mentre es prem (mínim 150 ms) |

Multitouch: cada dit captura el control que toca (pointerId → control); un segon dit sobre el mateix control s'ignora.

## Botó "C" (TOGGLE_001): skin
- Un toc alterna foto ↔ foto neta, com a l'app original.
- El tercer toc d'una ràfega (cada toc a ≤ 0,5 s de l'anterior, `SkinControl.MaxTapGap`) passa a la skin vectorial.
- Des de la vectorial, un toc torna a la foto.
- El botó és encès quan la skin no és la foto.

L'ajuda (TOGGLE_006) sempre es mostra amb la foto `help.png` i només els toggles, en qualsevol skin.
