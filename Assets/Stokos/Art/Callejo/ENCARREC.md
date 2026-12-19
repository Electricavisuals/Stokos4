# Encàrrec: retrat animat de Lluís Callejo (aparició per píxels + ullet)

Integra a aquesta app l'animació del retrat de Lluís Callejo tal com funciona a Spyro-Synth (pantalla STOKOS,
al fons dels pads). Aquí tens tot el que cal: fitxers, temps, algorisme i dues maneres de fer-ho (CPU o shader).
Font original (Unity, C#): `CallejoPortrait_referencia.cs.txt` (aquí mateix; a Spyro, `Assets/Scripts/UI/CallejoPortrait.cs`; el gronxament i la mida, a `PxPad.cs`, `Sway` i `LayoutFace`).

## Fitxers (en aquesta carpeta)
| Fitxer | Què és |
|---|---|
| `callejo.png` | Retrat, 121 × 185 px, 1 bit: blanc = píxel encès, negre = transparent |
| `callejo_ullet.png` | L'ullet: 10 fotogrames de 121 × 185 apilats en vertical (121 × 1850). Fotograma 0 = el de dalt. Mateix retall que el retrat |
| `callejo_ullet_ref_E_arrufat.gif` | Referència visual de l'ullet (com s'ha de veure); no cal fer-la servir |

Un píxel és «encès» si el seu verd > 127.

## Aspecte
- Fons transparent; els píxels encesos, d'un sol color: el verd fòsfor brillant del tema de l'app (si l'app té un
  color de tema, aquest). Alfa màxima 230/255.
- **Sense filtratge**: escalat per punts (nearest) i **a escala entera** (×k, k = floor(alçada_contenidor × 0,86 / 185),
  mínim 1), centrat. El tramat de píxels s'ha de veure net.
- Gronxament suau (posició, en píxels de pantalla, arrodonit a enters):
  `dx = round(sin(t·0,71 + fase) · 2dp)`, `dy = round(sin(t·0,53 + 1 + fase) · 1,2dp)`.

## Temps: un cicle de 30 s
| Tram | Durada | Què passa |
|---|---|---|
| Aparició | 1,2 s | Els píxels s'encenen en un ordre a l'atzar (fix), pocs al principi i accelerant fins al 100 %. Ja surten intensos (brillantor de 0,85 a 1) |
| Al 100 % | 1,5 s | Tots encesos + purpurina (cada frame, un 2 % de píxels a l'atzar en blanc verdós `#D7FFE1`). Al final d'aquest tram, l'ullet |
| Apagada | 2,2 s | Tots alhora, suau: brillantor = 1 − s(x), amb s(x) = x²(3 − 2x), x = 0..1 |
| Repòs | 25,1 s | Res |

Fórmules (u = temps dins del cicle, `t mod 30`):
- Aparició: `x = u / 1,2`; part de píxels encesos `shown = 0,01 + 0,99 · (e^(4x) − 1) / (e^4 − 1)`; brillantor `level = 0,85 + 0,15 · x`.
- Al 100 %: `shown = 1`, `level = 1`, purpurina sí.
- Apagada: `shown = 1`, `level = 1 − s(x)`.
- Repòs: `shown = 0`, `level = 0`.

**Ullet**: 10 fotogrames a 16 fps (0,625 s). Comença dins del tram al 100 % a
`max(0, 1,5 − 0,2 − 10/16) = 0,675 s`, i acaba 0,2 s abans que comenci l'apagada. Mentre dura, en lloc del retrat
es dibuixa el fotograma sencer (tots els seus píxels encesos, amb la purpurina per sobre).

**Dos retrats en contrafase** (n'hi ha un a cada pad): el segon va desplaçat mig cicle (+15 s), i el gronxament
també (fase = π). Si a la teva app només n'hi ha un, fase 0.

## L'ordre a l'atzar de l'aparició
Cada píxel té un rang fix `rank ∈ [0,1)` (sempre el mateix: llavor fixa; a Spyro, `System.Random(1974)`, l'any de
PHONOS). Un píxel del retrat es veu si `rank < shown`. No cal reproduir els mateixos números: n'hi ha prou que sigui
un ordre a l'atzar estable, que no canviï d'un cicle a l'altre.

## Opció A: CPU (com a Spyro)
Textura RGBA de 121 × 185 que es refà cada frame:
1. Esborrar-la (transparent).
2. Si hi ha ullet: encendre els píxels del fotograma. Si no, i `level > 0,003`: encendre els píxels del retrat amb `rank < shown`.
3. Color = verd del tema amb alfa `230 · level`.
4. Si hi ha purpurina: `0,02 · (píxels del retrat)` píxels a l'atzar, del retrat, en `#D7FFE1` opac.
5. Pujar la textura i dibuixar-la amb filtre per punts.
Cost: insignificant (22.000 píxels).

## Opció B: shader (fragment)
Uniforms: `portrait` (callejo.png), `wink` (callejo_ullet.png), `shown`, `level`, `sparkle` (0/1),
`winkFrame` (−1 = cap, 0..9), `seed` (un enter nou cada frame, per a la purpurina), `tint` (verd del tema).
Mostreig per punts (`GL_NEAREST`), coordenades en píxels de la imatge.

```glsl
// uv: 0..1 dins del retrat (y cap avall com la imatge); px = píxel enter
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
void main() {
    vec2 px = floor(uv * vec2(121.0, 185.0));
    bool on;
    if (winkFrame >= 0.0) {
        vec2 wuv = vec2((px.x + 0.5) / 121.0, (px.y + 0.5 + winkFrame * 185.0) / 1850.0);
        on = texture2D(wink, wuv).g > 0.5;
    } else {
        on = texture2D(portrait, (px + 0.5) / vec2(121.0, 185.0)).g > 0.5 && hash(px) < shown && level > 0.003;
    }
    bool isFace = texture2D(portrait, (px + 0.5) / vec2(121.0, 185.0)).g > 0.5;
    vec4 c = on ? vec4(tint.rgb, (230.0 / 255.0) * level) : vec4(0.0);
    if (sparkle > 0.5 && isFace && hash(px + seed) < 0.02) c = vec4(215.0, 255.0, 225.0, 255.0) / 255.0;
    gl_FragColor = c;
}
```
`shown`, `level`, `sparkle` i `winkFrame` es calculen a la CPU amb les fórmules de dalt (una vegada per frame).
`hash(px)` fa d'ordre a l'atzar estable; `hash(px + seed)` canvia cada frame per a la purpurina.

## Comprovacions
- Als 0,3 s del cicle es veuen pocs píxels i dispersos; al segon 1 ja és gairebé sencer.
- L'ullet es veu net (sense barreja amb el retrat) entre 1,875 s i 2,5 s del cicle.
- En apagar-se no queda cap píxel encès; 25 s de res.
- Ampliat, els píxels són quadrats nets (sense suavitzat).

## Si falta alguna cosa
Demana-la a l'autor: el color exacte del tema i la mida del contenidor on va el retrat.
