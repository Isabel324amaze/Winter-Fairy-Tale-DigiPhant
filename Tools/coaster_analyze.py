#!/usr/bin/env python3
"""
Quick offline check of a coaster track JSON (no Unity needed): reproduces the generator's centripetal
Catmull-Rom sampling and energy model and prints speed / g-force hot spots.
Ground is approximated (flat ~1.5 m, plaza deck 1.55 m, castle hill), so absolute clearances are rough;
curvature, speeds and g-forces are close to what Unity's self-check reports.

    python3 Tools/coaster_analyze.py [path/to/CoasterTrack.json]
"""
import json, math, os, sys

G = 9.81
path = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "Assets", "WinterFairyTale", "TrackData", "CoasterTrack.json")
f = json.load(open(path))
nodes = f["nodes"]


def smooth01(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def ground(x, z):
    b = 1.5
    hill = 1 - smooth01(54, 102, math.hypot(x, z - 180))
    b = b + (17 - b) * hill
    if math.hypot(x, z + 132) < 22.7: b = max(b, 1.55)
    if abs(x) <= 7.5 and abs(z + 132) <= 5.5: b = max(b, 1.55 + 0.6)   # kitchen floor inside the villa
    return b


def sub(a, b): return [a[i] - b[i] for i in range(3)]
def add(a, b): return [a[i] + b[i] for i in range(3)]
def mul(a, s): return [a[i] * s for i in range(3)]
def norm(a): return math.sqrt(sum(c * c for c in a))
def dist(a, b): return norm(sub(a, b))


def cr(p0, p1, p2, p3, u):
    t0 = 0.0
    t1 = t0 + max(1e-3, math.sqrt(dist(p0, p1)))
    t2 = t1 + max(1e-3, math.sqrt(dist(p1, p2)))
    t3 = t2 + max(1e-3, math.sqrt(dist(p2, p3)))
    t = t1 + (t2 - t1) * u
    def lerp(a, b, ta, tb): return add(mul(a, (tb - t) / (tb - ta)), mul(b, (t - ta) / (tb - ta)))
    a1 = lerp(p0, p1, t0, t1); a2 = lerp(p1, p2, t1, t2); a3 = lerp(p2, p3, t2, t3)
    b1 = lerp(a1, a2, t0, t2); b2 = lerp(a2, a3, t1, t3)
    return lerp(b1, b2, t1, t2)


closed = f.get("closed", True)
ctrl = [[n["x"], (ground(n["x"], n["z"]) + n["y"]) if n.get("relativeY") else n["y"], n["z"]] for n in nodes]
m = len(ctrl)
dense, dS, nodeS = [], [], [0.0] * (m + 1)
acc = 0.0
segs = m if closed else m - 1
for i in range(segs):
    p1, p2 = ctrl[i], ctrl[(i + 1) % m]
    p0 = ctrl[(i - 1) % m] if closed else (sub(mul(p1, 2), p2) if i == 0 else ctrl[i - 1])
    p3 = ctrl[(i + 2) % m] if closed else (sub(mul(p2, 2), p1) if i + 2 >= m else ctrl[i + 2])
    steps = max(8, min(6000, math.ceil(dist(p1, p2) / 0.05)))
    for k in range(steps):
        q = cr(p0, p1, p2, p3, k / steps)
        if dense: acc += dist(dense[-1], q)
        if k == 0: nodeS[i] = acc
        dense.append(q); dS.append(acc)
if not closed:
    acc += dist(dense[-1], ctrl[-1]); dense.append(ctrl[-1]); dS.append(acc); nodeS[m - 1] = acc
L = acc
sp0 = f.get("sampleSpacing", 0.5)
n = round(L / sp0) + (0 if closed else 1)
sp = L / n if closed else L / (n - 1)
P, tags, nodeOf = [], [], []
d = seg = 0
for i in range(n):
    s = min(i * sp, L)
    while d + 1 < len(dense) and dS[d + 1] <= s: d += 1
    a = dense[d]; b = dense[d + 1] if d + 1 < len(dense) else dense[d]
    sa = dS[d]; sb = dS[d + 1] if d + 1 < len(dense) else L
    P.append(add(a, mul(sub(b, a), (s - sa) / (sb - sa) if sb > sa else 0)))
    while seg < (m - 1 if closed else m - 2) and nodeS[seg + 1] <= s: seg += 1
    nodeOf.append(seg); tags.append(nodes[seg].get("tag", ""))
T = []
for i in range(n):
    a = P[max(0, i - 1)]; b = P[min(n - 1, i + 1)]
    v = sub(b, a); T.append(mul(v, 1 / max(1e-9, norm(v))))

# speeds
runs = []
k = 0
while k < n:
    e = k
    while e + 1 < n and tags[e + 1] == tags[k]: e += 1
    runs.append((k, e)); k = e + 1
runOf = [0] * n
for ri, (a, b) in enumerate(runs):
    for i in range(a, b + 1): runOf[i] = ri
v = [0.0] * n
vp = f.get("stationSpeed", 1.5)
entry = vp
stalls = []
for i in range(n):
    tg = tags[i]; nd = nodes[nodeOf[i]]
    a, b = runs[runOf[i]]
    if tg in ("station", "hidden"): vv = f.get("stationSpeed", 1.5)   # hidden: walk span, the game moves the train across
    elif tg == "lift": vv = f.get("liftSpeed", 3.5)
    elif tg == "stop": vv = f.get("stopSpeed", 0.5)
    elif tg in ("launch", "brake"):
        if i == a: entry = vp
        if tg == "launch": target = nd.get("speed", 0) or f.get("launchSpeed", 20)
        else:
            nt = tags[b + 1] if b + 1 < n else ""
            target = nd.get("speed", 0) or (f.get("stopSpeed", 0.5) if nt == "stop" else f.get("stationSpeed", 1.5))
        frac = (i - a + 1) / (b - a + 1)
        vv = math.sqrt(max(0.25, entry ** 2 + (target ** 2 - entry ** 2) * frac))
    else:
        v2 = vp * vp - 2 * G * (P[i][1] - P[i - 1][1]) - 2 * (G * f.get("rollingFriction", 0.015) + f.get("airDrag", 0.0004) * vp * vp) * sp
        if v2 < 0.25: stalls.append(i * sp); v2 = 0.25
        vv = math.sqrt(v2)
    v[i] = vv; vp = vv

# curvature / approximate vertical g (curvature in the vertical plane of travel + gravity component)
hot = []
rmin = (1e9, 0)
for i in range(1, n - 1):
    kv = mul(sub(T[i + 1], T[i - 1]), 1 / (2 * sp))
    kap = norm(kv)
    if tags[i] in ("station", "stop", "hidden"): continue
    if kap > 1e-6 and 1 / kap < rmin[0]: rmin = (1 / kap, i * sp)
    if tags[i] in ("lift", "brake", "launch"): continue
    felt = add(mul(kv, v[i] ** 2), [0, G, 0])
    gtot = norm(felt) / G
    hot.append((gtot, i * sp, tags[i], v[i], 1 / kap if kap > 1e-6 else 1e9))

print(f"length {L:.0f} m, {n} samples, max speed {max(v):.1f} m/s, min radius {rmin[0]:.1f} m at s={rmin[1]:.0f}")
if stalls: print(f"STALL on {len(stalls)} samples, first at s={stalls[0]:.0f}")
hot.sort(reverse=True)
print("top felt-g hot spots (total |g|, s, tag, speed, radius):")
seen = []
for g_, s, tg, vv, r in hot:
    if any(abs(s - x) < 8 for x in seen): continue
    seen.append(s)
    print(f"  {g_:5.2f} g  s={s:5.0f}  {tg or 'free':6s}  v={vv:4.1f}  r={r:6.1f}")
    if len(seen) >= 10: break
for ri, (a, b) in enumerate(runs):
    tg = tags[a]
    if tg in ("stop", "station"):
        print(f"  {nodes[nodeOf[a]].get('label', tg):15s} s={a * sp:5.0f}-{b * sp:5.0f}  arrives at {v[a - 1] if a else 0:4.1f} m/s")
