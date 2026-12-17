"""Generate the 79-row control table (markdown, Catalan) for Docs/control-map.md.

Usage:
    python scripts/gen_control_table.py <CONTROLS.csv> > table.md

Roles come from the analysis of stokos4.pd (scripts/pd_module_summary.py) and
the annotated photos (DiccionariStokos.png, Indicacions-panell-Stokos4.jpg).
"UI" initial values are derived from the photo positions stored in the CSV:
  fader : (yMaxLim - yPos) / (yMaxLim - yMinLim)   (1 = top)
  knob  : angle in degrees, normalised (angle + 120) / 240
  switch: xPos == xMaxPos -> 1 (right), xMinPos -> 0 (left)
  rotary: angle / 30 -> position 0..11
"""
import csv
import sys

# Weight-fader defaults stored in the patch sliders (init=1, sent on load),
# indexed by band 0 (low) .. 9 (high). From pd_module_summary.py.
PATCH_WEIGHTS = {
    1: [1.0, 0.2, 0.43, 0.17, 0.05, 0.39, 0.32, 0.36, 0.09, 0.36],
    2: [1.0, 0.2, 0.43, 0.17, 0.05, 0.39, 0.32, 0.36, 0.09, 0.36],
    3: [0.97, 0.18, 0.45, 0.17, 0.06, 0.49, 0.33, 0.39, 0.09, 0.40],
    4: [0.83, 0.72, 0.39, 0.10, 0.17, 0.43, 0.35, 0.85, 0.24, 0.34],
}
# (center fader, width fader) per module, by physical position (inner = center).
RANGE_FADERS = {1: ('FADER_012', 'FADER_011'), 2: ('FADER_024', 'FADER_023'),
                3: ('FADER_036', 'FADER_035'), 4: ('FADER_048', 'FADER_047')}

SWITCHES = {
    'SWITCH_001': (1, 'Doc.: rellotge *slave* de m1 → a m1 no té sentit', '0/1', '—', '**No connectat**: ?'),
    'SWITCH_002': (1, 'Velocitat ràpida/lenta: 1 = ÷1 (lenta), 0 = ÷10 (ràpida)', '0/1', '1 (el Java el força)', 'OK'),
    'SWITCH_003': (1, "Doc.: **forma d'ona**", '0/1/2', 'sinus (fix)', '**No connectat**'),
    'SWITCH_004': (2, 'Doc.: rellotge *slave* de m1', '0/1', '—', '**No connectat** (el patch usa SWITCH_006)'),
    'SWITCH_005': (2, 'Velocitat ràpida/lenta: 1 = ÷1, 0 = ÷20', '0/1', '1 (el Java el força)', 'OK'),
    'SWITCH_006': (2, "Patch: sincronia amb m1 (0 = segueix m1, 1 = intern). Doc.: forma d'ona", '0/1/2', '1 (intern)', 'Conflicte patch ↔ doc.; global'),
    'SWITCH_007': (3, 'Doc.: rellotge *slave* de m1', '0/1', '—', '**No connectat**'),
    'SWITCH_008': (3, 'Velocitat ràpida/lenta: 1 = ÷1, 0 = ÷20', '0/1', '0 (÷20)', 'OK'),
    'SWITCH_009': (3, "Patch: sincronia amb m1. Doc.: forma d'ona", '0/1/2', '1 (intern)', 'Conflicte patch ↔ doc.; global'),
    'SWITCH_010': (4, 'Doc.: rellotge *slave* de m1 (a la foto: "?")', '0/1', '—', '**No connectat**'),
    'SWITCH_011': (4, 'Velocitat ràpida/lenta: 1 = ÷1, 0 = ÷20', '0/1', '0 (÷20)', 'OK'),
    'SWITCH_012': (4, "Patch: sincronia amb m1. Doc.: forma d'ona", '0/1/2', '1 (intern)', 'Conflicte patch ↔ doc.; global'),
}

TOGGLES = {
    'TOGGLE_001': ('UI', 'Fons net (`hardwareclean.png`)', '0/1', '0', '—', 'Només UI'),
    'TOGGLE_002': ('m1', 'Mute mòdul 1 (rampa 10 ms)', '0/1', '1 (encès)', "0 → l'app l'encén", 'OK'),
    'TOGGLE_003': ('m2', 'Mute mòdul 2', '0/1', '0', '0', 'OK'),
    'TOGGLE_004': ('m3', 'Mute mòdul 3', '0/1', '0', '0', 'OK'),
    'TOGGLE_005': ('m4', 'Mute mòdul 4', '0/1', '0', '0', 'OK'),
    'TOGGLE_006': ('UI', 'Ajuda (`help.png`; només es veuen els toggles)', '0/1', '0', '—', 'Només UI'),
}


def ui_value(r):
    n = r['name']
    if n.startswith('FADER'):
        y, a, b = int(r['yPos']), int(r['yMinLim']), int(r['yMaxLim'])
        return f'{max(0.0, (b - y) / (b - a)):.2f}'
    if n.startswith('KNOB'):
        a = int(r['angle'])
        return f'{a}° ({(a + 120) / 240:.2f})'
    if n.startswith('SWITCH'):
        x = r['xPos']
        return 'dreta (1)' if x == r['xMaxPos'] else ('esquerra (0)' if x == r['xMinPos'] else 'centre')
    if n.startswith('R_SW'):
        return f"pos. {int(r['angle']) // 30} ({r['angle']}°)"
    return '—'


def fader_row(n):
    k = int(n.split('_')[1])
    mod, j = (k - 1) // 12 + 1, (k - 1) % 12
    if j < 10:
        # m1/m2 numbered low->high left->right; m3/m4 numbered from the outer (right) edge.
        band = j if mod in (1, 2) else 9 - j
        tag = ' (greu)' if band == 0 else ' (aguda)' if band == 9 else ''
        return mod, f'Pes de probabilitat, banda {band}{tag}', '0..1 lineal', f'{PATCH_WEIGHTS[mod][band]:.2f}', 'OK'
    center, width = RANGE_FADERS[mod]
    role = 'Alçada tonal central' if n == center else 'Amplada del rang (modulació tonal)'
    status = {1: 'OK (però m2 també el llegeix: bug)', 2: '**No connectat** (m2 llegeix FADER_011/012)'}.get(mod, 'OK')
    return mod, role, '0..1 (lineal a l\'app; log segons l\'Andrés)', 'aleatori (BANG)', status


def main():
    rows = list(csv.DictReader(open(sys.argv[1], encoding='utf-8')))
    out = ['| # | Control | Tipus | Mòdul | Funció (patch / doc. gràfica) | Rang al motor | Inicial UI (foto/CSV) | Inicial patch | Estat |',
           '|---|---|---|---|---|---|---|---|---|']
    for r in rows:
        i, n, ui = r['index'], r['name'], ui_value(r)
        if n == 'BANG':
            out.append(f'| {i} | BANG | bang | global | Reset de seqüència: `b` → re-sorteja central/amplada, volum, fase de la quadrada, llavor | — | — | — | OK |')
        elif n.startswith('FADER'):
            mod, role, rng, pv, st = fader_row(n)
            out.append(f'| {i} | {n} | fader | m{mod} | {role} | {rng} | {ui} | {pv} | {st} |')
        elif n.startswith('R_SW'):
            k = int(n[-1])
            pv = 'preset 9' if k <= 2 else 'preset 10'
            out.append(f'| {i} | {n} | rotatiu 12 pos. | m{k} | Galeta: preset de temps (val1, val3..val6) | 0..11 | {ui} | {pv} | OK (posició UI ≠ preset inicial) |')
        elif n.startswith('SWITCH'):
            mod, role, rng, pv, st = SWITCHES[n]
            typ = 'switch 3 pos.' if r['xCtrPos'] else 'switch 2 pos.'
            out.append(f'| {i} | {n} | {typ} | m{mod} | {role} | {rng} | {ui} | {pv} | {st} |')
        elif n.startswith('KNOB'):
            k = int(n.split('_')[1])
            mod = (k + 1) // 2
            if k % 2 == 0:
                out.append(f'| {i} | {n} | knob | m{mod} | Rellotge del mòdul (velocitat de seqüència) → `Reloj` | 0.001..50 (slider del patch) | {ui} | val1 del preset | OK (l\'app antiga enviava ≈0,5..2 per la Y absoluta) |')
            else:
                out.append(f"| {i} | {n} | knob | m{mod} | Doc.: temps d'envolupant / llargada de les notes | ? | {ui} | — | **No connectat** |")
        elif n.startswith('TOGGLE'):
            d = TOGGLES[n]
            out.append(f'| {i} | {n} | toggle | {d[0]} | {d[1]} | {d[2]} | {d[3]} | {d[4]} | {d[5]} |')
    sys.stdout.buffer.write(('\n'.join(out) + '\n').encode('utf-8'))


if __name__ == '__main__':
    main()
