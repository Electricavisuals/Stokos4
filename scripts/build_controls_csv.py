"""Build Assets/Stokos/Data/Resources/CONTROLS.csv from the original CONTROLS.csv of the old app.

Usage:
    python scripts/build_controls_csv.py <original CONTROLS.csv> <output CONTROLS.csv>

Keeps every original column untouched (same order) and appends:
    module     0 = global/UI, 1..4 = voice module
    role       physical function of the control (see Docs/control-map.md §1)
    roleIndex  band index 0 (low) .. 9 (high) for BandWeight, else empty
    initial    explicit initial value (toggles); empty = derive from the photo position

V2 layout changes (top strip 30% longer, see scripts/build_ui_art.py) are applied
on top of the original rows (V2_OVERRIDES) and new controls are appended (V2_EXTRA).

Roles come from the panel layout and the annotated photos of the real Stokos-4,
not from the Pd patch. Roles marked provisional in Docs/control-map.md
(Waveform, NoteTime, FollowModule1, Unassigned) are pending Albert's review.
"""
import csv
import sys

RANGE = {1: ('FADER_012', 'FADER_011'), 2: ('FADER_024', 'FADER_023'),
         3: ('FADER_036', 'FADER_035'), 4: ('FADER_048', 'FADER_047')}

SWITCH_ROLES = {
    1: ('Unassigned', 'ClockMultiplier', 'Waveform'),      # SWITCH_001..003
    2: ('FollowModule1', 'ClockMultiplier', 'Waveform'),   # SWITCH_004..006
    3: ('FollowModule1', 'ClockMultiplier', 'Waveform'),   # SWITCH_007..009
    4: ('FollowModule1', 'ClockMultiplier', 'Waveform'),   # SWITCH_010..012
}

TOGGLES = {'TOGGLE_001': (0, 'Skin', '0'), 'TOGGLE_002': (1, 'Mute', '1'),
           'TOGGLE_003': (2, 'Mute', '0'), 'TOGGLE_004': (3, 'Mute', '0'),
           'TOGGLE_005': (4, 'Mute', '0'), 'TOGGLE_006': (0, 'Help', '0'),
           'TOGGLE_007': (0, 'Config', '0')}

# The "C" button becomes the "U" skin selector (square letter buttons: scripts/build_letter_buttons.py).
V2_OVERRIDES = {
    'TOGGLE_001': {'xMinZon': '780', 'xMaxZon': '934',
                   'spriteName': 'toggleUi.png', 'spriteRootName': 'toggleUi'},
}

# New controls of V2 (original columns only; module/role/... come from classify()).
V2_EXTRA = [
    {'index': '80', 'name': 'TOGGLE_007', 'xPos': '1965', 'yPos': '30',
     'xMinZon': '1888', 'xMaxZon': '2042', 'yMinZon': '0', 'yMaxZon': '89',
     'spriteName': 'toggle001Clear.png', 'spriteRootName': 'toggle001Clear'},
]


def classify(name):
    """Return (module, role, roleIndex, initial) for a control name."""
    if name == 'BANG':
        return 0, 'Reset', '', ''
    prefix, num = name.rsplit('_', 1)
    k = int(num)
    if prefix == 'FADER':
        mod, j = (k - 1) // 12 + 1, (k - 1) % 12
        if j < 10:
            # m1/m2 are numbered low->high from the outer edge (left);
            # m3/m4 are numbered from the outer edge (right), so reversed.
            band = j if mod in (1, 2) else 9 - j
            return mod, 'BandWeight', str(band), ''
        center, width = RANGE[mod]
        return mod, 'RangeCenter' if name == center else 'RangeWidth', '', ''
    if prefix == 'KNOB':
        mod = (k + 1) // 2
        return mod, 'ClockSpeed' if k % 2 == 0 else 'NoteTime', '', ''
    if prefix == 'SWITCH':
        mod, j = (k - 1) // 3 + 1, (k - 1) % 3
        return mod, SWITCH_ROLES[mod][j], '', ''
    if prefix == 'R_SWITCH':
        return k, 'TimePreset', '', ''
    if prefix == 'TOGGLE':
        mod, role, init = TOGGLES[name]
        return mod, role, '', init
    raise ValueError(f'unknown control {name}')


def main():
    src, dst = sys.argv[1], sys.argv[2]
    with open(src, newline='', encoding='utf-8') as f:
        rows = list(csv.reader(f))
    header = rows[0] + ['module', 'role', 'roleIndex', 'initial']
    name_col = rows[0].index('name')
    cols = rows[0]
    out = [header]
    body = [r for r in rows[1:] if r and r[name_col]]
    for extra in V2_EXTRA:
        body.append([extra.get(c, '') for c in cols])
    for r in body:
        for c, v in V2_OVERRIDES.get(r[name_col], {}).items():
            r[cols.index(c)] = v
        mod, role, idx, init = classify(r[name_col])
        out.append(r + [str(mod), role, idx, init])
    with open(dst, 'w', newline='', encoding='utf-8') as f:
        csv.writer(f, lineterminator='\n').writerows(out)
    print(f'{len(out) - 1} controls -> {dst}')


if __name__ == '__main__':
    main()
