"""Builds Docs/simulacio-altures.html from the offline pitch simulation (scripts/pitch_sim.cs).

Usage: python scripts/build_pitch_sim_html.py <dir with events_2min_m*.csv, events_30min_m*.csv, 2min_info.txt> <out.html>
The simulation runs in the Unity editor (csharp-exec, class PitchSim): the real StokosModule with the
start-up panel state gives the note times and the app's pitches ("ALTURES 1974"); a prototype of the
1974 note generator (20-bit LFSR + 10 faders as DAC weights) gives the machine's pitch for the same notes.
"""
import csv, json, math, os, statistics as st, sys

src, out = sys.argv[1], sys.argv[2]


def load(tag, m):
    rows = list(csv.DictReader(open(os.path.join(src, f"events_{tag}_m{m}.csv"))))
    return [(float(r["t"]), float(r["app"]), float(r["real"])) for r in rows]


info = {}
for line in open(os.path.join(src, "2min_info.txt")):
    parts = line.strip().split(";")
    if not parts[0]:
        continue
    d = dict(p.split("=") for p in parts[1:])
    info[int(parts[0][1:])] = {
        "lo": float(d["lo"]), "hi": float(d["hi"]), "relax": float(d["relax"]), "p": float(d["p"]),
        "tickMs": 50 * float(d["clock"]) / float(d["div"]), "w": [float(x) for x in d["w"].split("|")],
    }


def pct(a, q):
    a = sorted(a)
    return a[min(len(a) - 1, int(q * (len(a) - 1) + 0.5))]


def stats(ev, k):
    f = [e[k] for e in ev]
    c = [1200 * math.log2(b / a) for a, b in zip(f, f[1:])]
    d = [b - a for a, b in zip(f, f[1:])]
    lf = [math.log(x) for x in f]
    mu = st.mean(lf)
    var = sum((x - mu) ** 2 for x in lf)
    ac = sum((a - mu) * (b - mu) for a, b in zip(lf, lf[1:])) / var if var > 0 else 0
    return {
        "n": len(f),
        "distinct": len(set(round(x) for x in f)),
        "p5": pct(f, 0.05), "med": st.median(f), "p95": pct(f, 0.95),
        "jump": st.median([abs(x) for x in c]) if c else 0,
        "small": 100 * sum(abs(x) < 100 for x in c) / max(1, len(c)),
        "big": 100 * sum(abs(x) >= 1200 for x in c) / max(1, len(c)),
        "rep": 100 * sum(abs(x) < 1 for x in d) / max(1, len(d)),
        "mem": ac,
    }


def timing(ev, seconds):
    t = [e[0] for e in ev]
    gaps = [b - a for a, b in zip(t, t[1:])]
    return {"perMin": 60 * len(t) / seconds, "medGap": st.median(gaps) if gaps else 0, "maxGap": max(gaps) if gaps else 0}


data = []
for m in (1, 3):
    short, long_ = load("2min", m), load("30min", m)
    data.append({
        "module": m, "info": info[m],
        "notes": [[round(t, 4), round(a, 1), round(r, 1)] for t, a, r in short],
        "long": [[round(a, 1), round(r, 1)] for _, a, r in long_],
        "stats": {
            "short": {"app": stats(short, 1), "real": stats(short, 2), "time": timing(short, 120)},
            "long": {"app": stats(long_, 1), "real": stats(long_, 2), "time": timing(long_, 1800)},
        },
    })

html = open(os.path.join(os.path.dirname(__file__), "pitch_sim_template.html"), encoding="utf-8").read()
html = html.replace("/*DATA*/null", json.dumps(data, separators=(",", ":")))
open(out, "w", encoding="utf-8", newline="\n").write(html)
print("wrote", out, len(html), "bytes")
