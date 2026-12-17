"""Semantic summary of each voice module (m1..m4) of stokos4.pd.

Usage:
    python scripts/pd_module_summary.py <stokos4.pd>

Prints, per module: every [r name] and what it drives (following sliders one
hop), the clock divisor messages, the volume message, the "Galletas" preset
table and the loadbang targets. Also prints the default value stored in each
weight/range slider (vsl position / 12700, 'init' = sent on load).
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pdparse  # noqa: E402


def targets(c, i):
    return [(d, di, c.objs[d][1]) for (s, so, d, di) in c.conns if s == i]


def sources(c, i):
    return [(s, so, c.objs[s][1]) for (s, so, d, di) in c.conns if d == i]


def summarize(c, out):
    out.append(f'===== {c.name}')
    for i, (k, t, _) in enumerate(c.objs):
        if k == 'obj' and t.split()[0] in ('r', 'receive', 'r~'):
            desc = []
            for d, di, tt in targets(c, i):
                more = ''
                if tt.startswith(('vsl', 'hradio')):
                    more = ' => ' + ';'.join(f'{x[2][:30]}:in{x[1]}' for x in targets(c, d))
                desc.append(f'#{d}:in{di} {tt[:40]}{more}')
            out.append(f'  {t:18s} -> ' + ' | '.join(desc))
    for i, (k, t, _) in enumerate(c.objs):
        if k == 'obj' and t == '/ 1':
            for s, _, tt in sources(c, i):
                if tt == 't b f':
                    for s2, _, _ in sources(c, s):
                        out.append('  clock divisor msgs: ' + str([c.objs[x[0]][1] for x in sources(c, s2)]))
        if k == 'msg' and any(tt.startswith('vsl 15 128 0 127') for _, _, tt in targets(c, i)):
            out.append(f'  volume msg: {t} -> /127 = {float(t) / 127:.4f}')
        if k == 'obj' and t.startswith('select 0 1 2 3 4 5 6 7 8 9 10 11'):
            rows = sorted((so, c.objs[d][1]) for (s, so, d, di) in c.conns if s == i)
            for so, tt in rows:
                out.append(f'   preset {so:2d}: {tt}')
        if k == 'obj' and t == 'loadbang':
            out.append('  loadbang -> ' + str([x[2] for x in targets(c, i)]))
    vals = []
    for i, (k, t, _) in enumerate(c.objs):
        if k == 'obj' and t.startswith('r FADER_'):
            for d, _, tt in targets(c, i):
                if tt.startswith('vsl'):
                    a = tt.split()
                    # vsl w h min max log init snd rcv lbl ldx ldy font fs bg fg lc POS steady
                    vals.append((t[2:], round(int(a[17]) / 12700, 2), 'init' if a[6] == '1' else 'noinit'))
    out.append('  slider defaults: ' + str(sorted(vals)))


def main():
    root, allc = pdparse.parse(sys.argv[1])
    out = []
    for m in ('m1', 'm2', 'm3', 'm4'):
        summarize([x for x in allc if x.path() == 'root/' + m][0], out)
    sys.stdout.buffer.write(('\n'.join(out) + '\n').encode('utf-8'))


if __name__ == '__main__':
    main()
