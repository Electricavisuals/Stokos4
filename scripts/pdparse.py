"""Pure Data patch -> readable netlist (read-only analysis tool).

Usage:
    python scripts/pdparse.py <patch.pd> [canvas_path] > out.txt

    canvas_path filters one canvas, e.g. "root/m1" or "root/m1/newFreq".

Each object is printed as  #idx [kind] text  <- sources  -> outlet->dest:inlet.
For every canvas, inlet/outlet ORDER is printed sorted by x coordinate,
because that is how Pd numbers the inlets/outlets of a subpatch (not by
object index). Ignoring this gives wrong wiring conclusions.
"""
import re
import sys


def records(text):
    """Split a .pd file into records (';' not escaped, followed by newline)."""
    for part in re.split(r'(?<!\\);\s*\n', text):
        part = part.replace('\n', ' ').strip()
        if part:
            yield part


class Canvas:
    def __init__(self, name, parent):
        self.name = name
        self.parent = parent
        self.objs = []      # (kind, text, subcanvas or None)
        self.conns = []     # (src, outlet, dst, inlet)
        self.children = []

    def path(self):
        parts, c = [], self
        while c:
            parts.append(c.name)
            c = c.parent
        return '/'.join(reversed(parts))


def parse(path):
    text = open(path, encoding='latin-1').read()
    root = cur = None
    allc = []
    for rec in records(text):
        tok = rec.split()
        if tok[0] == '#N' and tok[1] == 'canvas':
            name = tok[6] if len(tok) > 7 else 'root'
            c = Canvas(name, cur)
            allc.append(c)
            if cur:
                cur.children.append(c)
            else:
                root = c
            cur = c
        elif tok[0] == '#X':
            kind = tok[1]
            if kind == 'restore':
                sub = cur
                cur = cur.parent
                cur.objs.append(('sub', ' '.join(tok[4:]), sub))
            elif kind in ('obj', 'msg', 'floatatom', 'symbolatom', 'text', 'listbox'):
                t = ' '.join(tok[4:])
                if kind == 'obj' and len(tok) > 4 and tok[4] in ('inlet', 'outlet', 'inlet~', 'outlet~'):
                    t += f' @x={tok[2]}'
                cur.objs.append((kind, t, None))
            elif kind == 'connect':
                cur.conns.append(tuple(int(x) for x in tok[2:6]))
            # coords, array, etc. do not create objects
    return root, allc


def io_order(c, kind):
    """Inlets/outlets of a canvas sorted by x: list of object indices."""
    io = [(int(t.split('@x=')[1]), i) for i, (k, t, _) in enumerate(c.objs)
          if k == 'obj' and t.split()[0] in (kind, kind + '~')]
    return [i for _, i in sorted(io)]


def dump(c, out):
    out.append('=' * 60)
    out.append(f'CANVAS {c.path()}  ({len(c.objs)} objs)')
    for i, (k, t, _) in enumerate(c.objs):
        if k == 'text':
            out.append(f'  #{i:3d} // {t}')
            continue
        ins = [f'{s}:{so}' for (s, so, d, di) in c.conns if d == i]
        outs = [f'{so}->{d}:{di}' for (s, so, d, di) in c.conns if s == i]
        out.append(f'  #{i:3d} [{k}] {t}   <- {",".join(ins)}   -> {",".join(outs)}')
    for kind in ('inlet', 'outlet'):
        order = io_order(c, kind)
        if order:
            out.append(f'  {kind.upper()} ORDER (by x): ' + ', '.join(f'{n}=#{i}' for n, i in enumerate(order)))
    for ch in c.children:
        dump(ch, out)


def main():
    root, allc = parse(sys.argv[1])
    flt = sys.argv[2] if len(sys.argv) > 2 else None
    out = []
    for c in ([x for x in allc if x.path() == flt] if flt else [root]):
        dump(c, out)
    sys.stdout.buffer.write(('\n'.join(out) + '\n').encode('utf-8'))


if __name__ == '__main__':
    main()
