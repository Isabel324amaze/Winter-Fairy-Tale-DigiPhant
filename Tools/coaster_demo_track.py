#!/usr/bin/env python3
"""
Generates the DEMO coaster track  ->  Assets/WinterFairyTale/TrackData/CoasterTrack.json

Route follows the team's hand-drawn design (2026-11-23):
  villa ground floor (start = boss station 1, from the foot of the stairs) -> out through the front door -> spiral lift around the house
  -> boss station 2 -> boss station 3 -> boss station 4
  -> chain lift up the castle's grand stairs -> end station through the castle's main gate.  One-way ride.  The train stops at every boss stop and is
  re-accelerated by a launch section; big drops / airtime hills / two vertical loops between the stops.

The JSON is the only thing Unity reads. This script is just a convenient way to author it:
edit the route below and run   python3 Tools/coaster_demo_track.py   then rebuild in Unity.
A teammate's design can also be typed straight into the JSON (see SCENE_GUIDE.md).

Heights are metres above the local ground (relativeY = true), so the track follows the terrain.
Coordinates: x = east, z = north (castle side), metres.
"""
import json, math, os, sys

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "WinterFairyTale", "TrackData", "CoasterTrack.json")

nodes = []


def node(x, z, h, tag="", **kw):
    d = {"x": round(x, 3), "y": round(h, 3), "z": round(z, 3), "relativeY": True, "tag": tag}
    d.update(kw)
    nodes.append(d)


class Turtle:
    """2D pen: position (x, z) and heading in degrees (0 = north/+z, 90 = east/+x)."""

    def __init__(self, x, z, heading, h):
        self.x, self.z, self.hd, self.h = x, z, heading, h

    def dir(self, hd=None):
        a = math.radians(self.hd if hd is None else hd)
        return math.sin(a), math.cos(a)

    def straight(self, length, h_end, tag="", step=4.0, profile="lin", bump=0.0, emit_start=False, **kw):
        n = max(1, int(round(length / step)))
        dx, dz = self.dir()
        h0 = self.h
        for i in range(0 if emit_start else 1, n + 1):
            t = i / n
            if profile == "cos":
                s = 0.5 - 0.5 * math.cos(math.pi * t)
            else:
                s = t
            h = h0 + (h_end - h0) * s + bump * math.sin(math.pi * t) ** 2
            node(self.x + dx * length * t, self.z + dz * length * t, h, tag, **kw)
        self.x += dx * length
        self.z += dz * length
        self.h = h_end

    def arc(self, radius, angle, h_end, tag="", step=4.0, bump=0.0, **kw):
        """angle > 0 turns right (clockwise seen from above), < 0 turns left."""
        sgn = 1 if angle > 0 else -1
        rx, rz = self.dir(self.hd + 90 * sgn)          # towards the turn centre
        cx, cz = self.x + rx * radius, self.z + rz * radius
        a0 = math.atan2(self.x - cx, self.z - cz)       # angle of pen around the centre (same convention as heading)
        L = abs(math.radians(angle)) * radius
        n = max(2, int(round(L / step)))
        h0 = self.h
        for i in range(1, n + 1):
            t = i / n
            a = a0 + math.radians(angle) * t
            h = h0 + (h_end - h0) * (0.5 - 0.5 * math.cos(math.pi * t)) + bump * math.sin(math.pi * t) ** 2
            node(cx + math.sin(a) * radius, cz + math.cos(a) * radius, h, tag, **kw)
        a = a0 + math.radians(angle)
        self.x, self.z = cx + math.sin(a) * radius, cz + math.cos(a) * radius
        self.hd = (self.hd + angle) % 360
        self.h = h_end

    def helix(self, cx, cz, r0, r1, turns, h_end, tag="lift", step_deg=20):
        """Counter-clockwise spiral (seen from above) around (cx, cz) starting at the pen."""
        a0 = math.atan2(self.x - cx, self.z - cz)
        total = -2 * math.pi * turns  # counter-clockwise = decreasing heading-convention angle
        n = int(round(abs(math.degrees(total)) / step_deg))
        h0 = self.h
        for i in range(1, n + 1):
            t = i / n
            a = a0 + total * t
            r = r0 + (r1 - r0) * t
            node(cx + math.sin(a) * r, cz + math.cos(a) * r, h0 + (h_end - h0) * t, tag)
        a = a0 + total
        self.x, self.z = cx + math.sin(a) * r1, cz + math.cos(a) * r1
        self.hd = (math.degrees(a) - 90) % 360
        self.h = h_end

    def loop(self, height, length=24.0, swing=11.6, lateral=4.5, side=-1, n=32):
        """Vertical loop: forward f(u) = L u + swing sin(2 pi u), up = height (1 - cos 2 pi u) / 2,
        sideways shift so the exit passes beside the entry. side -1 = shift left."""
        fx, fz = self.dir()
        rx, rz = self.dir(self.hd + 90)
        h0 = self.h
        for i in range(1, n + 1):
            u = i / n
            f = length * u + swing * math.sin(2 * math.pi * u)
            up = height * (1 - math.cos(2 * math.pi * u)) / 2
            lat = side * lateral * (3 * u * u - 2 * u * u * u)
            node(self.x + fx * f + rx * lat, self.z + fz * f + rz * lat, h0 + up, "loop" if 0 < u < 1 else "")
        self.x += fx * length + rx * side * lateral
        self.z += fz * length + rz * side * lateral


# ----------------------------------------------------------------------------- the route
HOUSE = (0.0, -132.0)
CASTLE = (0.0, 180.0)
R0, R1 = 15.0, 21.0                      # spiral radius grows so the upper turn clears the lower one
STOP_H = 1.3                             # track centre above ground at the boss stops

# ---- Boss station 1: the ride starts INSIDE the villa (house local coordinates = world - (0, *, -132); the front door
# faces north, +z).  The elephant wakes up upstairs, comes down the straight stair in the middle of the house and boards
# at its foot: the track runs from the foot of the stairs (local z = 1.33) along the rose carpet (x = 0) straight NORTH,
# through the hall doorway (z 5.15), the entrance vestibule and the open front door of the pavilion (z 6.8), over the
# porch between the portico columns and the front steps.  The 8.1 m train parks with its LAST car at the foot of the
# stairs and its front car out on the porch (CoasterPreviewRide.startS = end of the station - 2 m, but at least
# station start + train length + 0.3 m, so the last car never hangs off the start of the track: 8.4 m).  The coal boss
# (cookfire spirit) stands on the kitchen floor west of the train, beside the stair foot.  Outside, the track curls
# LEFT (west) onto a circle around the house and joins the counter-clockwise spiral lift, which still ends due east of
# the house heading north at 30 m - everything after the helix is unchanged.
# Heights are metres above the local floor: kitchen floor inside the house footprint (0.6 m above the plaza deck,
# |z| <= 5.5), plaza deck outside (vestibule, porch).  Both give the same absolute height, so the station is level.
HALL_H, DECK_H = 0.95, 1.55                        # track 0.95 m above the hall floor = 1.55 m above the deck
STAIR_FOOT_Z = -3.95 + 22 * 0.24                   # first riser of the stair (WFT_Builder_Interior.cs StairTopZ + StairN * StairGoing)
ST_Z0, ST_Z1 = STAIR_FOOT_Z + 0.35, 12.0           # station: from just in front of the first step (the round spine cap, r 0.25,
                                                   # stays clear of the riser carpet) to past the front steps
HOUSE_HALF_D = 5.5                                 # kitchen floor (relative heights) only inside |z| <= 5.5
CURL_R = 4.0                                       # left curl from the porch onto the circle around the house
BOSS1 = dict(label="Boss_1", boss="coal", noPlatform=True, stageSide=-1, bossOffset=2.7)


def hall_h(z_local):
    return HALL_H if z_local < HOUSE_HALF_D - 0.3 else DECK_H


t = Turtle(HOUSE[0], HOUSE[1] + ST_Z0, 0.0, HALL_H)
st_z = [ST_Z0, 3.4, 4.9, 7.0, 9.0, 10.6]           # no node near the footprint edge (z 5.5): the spline stays level
st_mid = (ST_Z0 + ST_Z1) * 0.5                     # PlaceBosses / BuildCoaster use the middle sample of the section
BOSS1["bossAlong"] = round((STAIR_FOOT_Z + 0.35) - st_mid, 2)   # boss level with the stair foot / rear car
for z in st_z:
    node(HOUSE[0], HOUSE[1] + z, hall_h(z), "station", **BOSS1)
t.z, t.h = HOUSE[1] + ST_Z1, DECK_H
node(t.x, t.z, t.h, "lift")                                                # end of the station (first lift node)
phi = 90.0 + math.degrees(math.atan(CURL_R / ST_Z1))                       # curl left until tangent to a circle around the house
t.arc(CURL_R, -phi, 3.0, "lift", step=1.6)
r_join = math.hypot(t.x - HOUSE[0], t.z - HOUSE[1])
a_join = math.atan2(t.x - HOUSE[0], t.z - HOUSE[1])
turns = 2.0 - (math.pi / 2 - a_join) / (2 * math.pi)                       # end due east of the house, heading north, as before
t.helix(HOUSE[0], HOUSE[1], r_join, R1, turns, 30.0, "lift")              # ~1.7 turns around the house, up to 30 m
t.straight(5, 30.3)                                                        # crest
t.straight(50, 2.5, profile="cos", step=3)                                # first drop (north, behind the hero camera)
t.straight(8, 2.5)                                                         # pull out of the drop before turning
t.arc(25, 60, 4.0)                                                         # banked right turn to the north-east
t.straight(50, 3.5, bump=7.5, step=3)                                     # airtime hill
t.straight(10, 2.0, "brake")
t.straight(16, STOP_H, "stop", step=4, label="Boss_2", stageSide=1, boss="candle")   # ---- Boss station 2 (south-east)
t.straight(12, 1.8, "launch", speed=23.0)
t.arc(26, -60, 2.0)                                                        # turn to the north
t.straight(12, 2.0)                                                        # unbank before the loop
t.loop(20.0)                                                               # vertical loop 1
t.straight(3, 1.8)
t.straight(6, 1.6, "brake")
t.straight(16, STOP_H, "stop", label="Boss_3", stageSide=1, boss="ghost")     # ---- Boss station 3 (east)
t.straight(8, 1.8, "launch", speed=21.0)
t.arc(26, -90, 2.5, bump=5.0, step=3)                                     # camelback hill inside a big left turn (airtime)
t.straight(8, 2.0)
t.straight(22, 1.8, "launch", speed=22.0)                                 # booster (no stop here: four boss stations in total)
t.loop(18.0, length=21.0, swing=10.6, side=-1)                             # vertical loop 2 (heading west)
t.straight(2, 1.8)
t.straight(5, 1.6, "brake")
t.straight(12, STOP_H, "stop", label="Boss_4", stageSide=-1, boss="giant")    # ---- Boss station 4 (below the castle, stage to the south)
# powered turn (tyre drive) north onto the axis of the castle's grand stairs (x = 0)
t.arc(t.x - CASTLE[0], 90, 1.5, "lift", step=3)

# ----------------------------------------------------------------------------- into the castle gate
# Chain lift straight up the middle of the grand stairs, across the top terrace and through the opened
# main gate; the end station runs from the top of the stairs through the gate into the castle courtyard
# and the buffer stop sits just short of the main tower.  Absolute heights (relativeY = false) because the
# castle base is not terrain.  Castle base geometry (Castle_Base, scale 1.3, centre (0, 17, 180)):
CY, CSC, CZ = 17.0, 1.3, 180.0
TERRACE_Y = CY + CSC * 9.0                 # top of the upper tier (28.7)
GATE_Z = (CZ + CSC * -10.5, CZ + CSC * -7.5)   # gate passage (166.35 .. 170.25)
TOWER_FRONT_Z = CZ + CSC * (2.0 - 6.2)     # front facet of the main tower in the courtyard (174.5)
LIFT_SLOPE, SAG_LEN, CREST_LEN = 0.65, 6.0, 6.0   # 33 deg lift; every step cleared by >= 1.05 m, crest radius >= ~5 m
TRACK_Y = 29.8                             # track centre on the terrace (deck 0.65 m above it)
STATION_Z0, END_Z = 159.0, 171.5           # station from the top of the stairs to the courtyard


def base_top(z):
    """Top surface of the castle base along x = 0 (step tops / landing / terrace), world metres."""
    zl = (z - CZ) / CSC
    if zl < -33: return None
    if zl < -24.0: return CY + CSC * (min(9, int((zl + 33) / 0.9)) + 1) * 0.5
    if zl < -23.4: return CY + CSC * 5.0
    if zl < -17.0: return CY + CSC * (5 + (min(7, int((zl + 23.4) / 0.8)) + 1) * 0.5)
    return TERRACE_Y


def smooth(a, b, x):
    u = max(0.0, min(1.0, (x - a) / (b - a)))
    return u * u * (3 - 2 * u)


def lift_profile(z_from, y_from):
    """Height along the stairs: slope eases in (sag), constant 33 deg climb, eases out (crest) at TRACK_Y."""
    z_c = z_from + (TRACK_Y - y_from) / LIFT_SLOPE + SAG_LEN / 2 - CREST_LEN / 2
    out, y, z, dz = [], y_from, z_from, 0.05
    while z < STATION_Z0 + 1e-6:
        out.append((z, y))
        y += LIFT_SLOPE * smooth(z_from, z_from + SAG_LEN, z) * (1 - smooth(z_c, z_c + CREST_LEN, z)) * dz
        z += dz
    return out


assert abs(t.x - CASTLE[0]) < 0.01 and abs(t.hd) < 0.01, "the turn must end on the stair axis heading north"
z_start = t.z
y_start = 17.0 + 1.5                       # hill ground (17) + the turn's last relative height
prof = lift_profile(z_start, y_start)
for zz in [z_start + 1.5 * k for k in range(1, 100)]:
    if zz > STATION_Z0 - 0.75: break
    yy = min(prof, key=lambda q: abs(q[0] - zz))[1]
    node(CASTLE[0], zz, yy, "lift", relativeY=False)
n_st = 5
for k in range(n_st + 1):                  # narrow platforms (2 m per side) so they fit through the gate arch
    node(CASTLE[0], STATION_Z0 + (END_Z - STATION_Z0) * k / n_st, TRACK_Y, "station", relativeY=False,
         label="Station_Castle", noRoof=True, platformWidth=2.0)

# ----------------------------------------------------------------------------- quick checks (approximate ground)
def lake_sdf(x, z):
    qx, qz = (x - 15) / 48, (z - 15) / 34
    dm = (math.hypot(qx, qz) - 1) * 38
    # channel
    ax, az, bx, bz = 4, -14, 4, -44
    tt = max(0, min(1, ((x - ax) * (bx - ax) + (z - az) * (bz - az)) / ((bx - ax) ** 2 + (bz - az) ** 2)))
    dc = math.hypot(x - (ax + (bx - ax) * tt), z - (az + (bz - az) * tt)) - 7
    return min(dm, dc)


problems = []
for i, nd in enumerate(nodes):
    x, z = nd["x"], nd["z"]
    r_rim = math.hypot(x - 0, z - 15)
    if not nd.get("relativeY", True): continue   # castle stairs / gate nodes (checked separately below)
    if r_rim > 156 and math.hypot(x - HOUSE[0], z - HOUSE[1]) > 36: problems.append(f"node {i} ({x:.0f},{z:.0f}) close to the terrain rim (r={r_rim:.0f})")
    if lake_sdf(x, z) < 6: problems.append(f"node {i} ({x:.0f},{z:.0f}) over/near the lake")
    # castle base ellipse (34 x 24 scaled 1.3, + margin) and the grand stairs in front of it
    if nd.get("relativeY", True) and ((x / 48) ** 2 + ((z - 180) / 35) ** 2 < 1 or (abs(x) < 9 and z > 134)):
        problems.append(f"node {i} ({x:.0f},{z:.0f}) inside the castle footprint")
    if math.hypot(x + 78, z - 62) < 40: problems.append(f"node {i} ({x:.0f},{z:.0f}) inside the courtyard")
    if math.hypot(x - 31, z - 24) < 10: problems.append(f"node {i} near the island")

def base_top_or_ground(x, z):
    bt = base_top(z) if abs(x) < 6 else None
    return bt if bt is not None else 17.0


# castle stairs / gate: centripetal Catmull-Rom (same as Unity) of the absolute nodes vs the steps and the gate
def _cr(p0, p1, p2, p3, u):
    d = lambda a, b: max(1e-3, math.sqrt(math.dist(a, b)))
    t0, t1 = 0.0, d(p0, p1); t2 = t1 + d(p1, p2); t3 = t2 + d(p2, p3)
    tt = t1 + (t2 - t1) * u
    L = lambda a, b, ta, tb: [a[k] * (tb - tt) / (tb - ta) + b[k] * (tt - ta) / (tb - ta) for k in range(3)]
    a1, a2, a3 = L(p0, p1, t0, t1), L(p1, p2, t1, t2), L(p2, p3, t2, t3)
    return L(L(a1, a2, t0, t2), L(a2, a3, t1, t3), t1, t2)


ia = next(i for i, nd in enumerate(nodes) if not nd.get("relativeY", True)) - 1
pts = [(nd["x"], nd["y"] if not nd.get("relativeY", True) else 17.0 + nd["y"], nd["z"]) for nd in nodes[ia - 1:]]
min_cl, at = 1e9, 0
for i in range(1, len(pts) - 2):
    for k in range(20):
        q = _cr(pts[i - 1], pts[i], pts[i + 1], pts[i + 2], k / 20)
        bt = base_top(q[2])
        if bt is None or abs(q[0]) > 1: continue
        cl = q[1] - max(base_top(q[2] + dz) or 0 for dz in (-0.45, -0.2, 0, 0.2, 0.45))
        if cl < min_cl: min_cl, at = cl, q[2]
print(f"castle stairs: track centre >= {min_cl:.2f} m above the steps (min at z={at:.1f}); the track underside hangs 0.79 m below")
if min_cl < 1.0: problems.append(f"track only {min_cl:.2f} m above the castle stairs at z={at:.1f}")
# vertical curvature of the lift's sag / crest (sampled spline, x = 0 plane)
smp = []
for i in range(1, len(pts) - 2):
    for k in range(10):
        smp.append(_cr(pts[i - 1], pts[i], pts[i + 1], pts[i + 2], k / 10))
r_min, r_at = 1e9, 0
for a_, b_, c_ in zip(smp, smp[1:], smp[2:]):
    if abs(b_[0]) > 0.01 or b_[2] < 130: continue
    ab, bc, ac = math.dist(a_, b_), math.dist(b_, c_), math.dist(a_, c_)
    cross = abs((b_[2] - a_[2]) * (c_[1] - a_[1]) - (b_[1] - a_[1]) * (c_[2] - a_[2]))
    if cross > 1e-9 and ab > 0.05 and bc > 0.05:
        rr = ab * bc * ac / (2 * cross)
        if rr < r_min: r_min, r_at = rr, b_[2]
print(f"castle lift: min vertical radius {r_min:.1f} m at z={r_at:.1f}")
if r_min < 4.5: problems.append(f"castle lift bends too sharply (radius {r_min:.1f} m at z={r_at:.1f})")
if nodes[-1]["z"] + 1.3 > TOWER_FRONT_Z: problems.append("buffer stop runs into the main tower")
print(f"gate passage z {GATE_Z[0]:.1f}..{GATE_Z[1]:.1f}, track end z {nodes[-1]['z']:.1f}, tower front z {TOWER_FRONT_Z:.1f}")

# hero camera: is any tall part of the track inside the frame in front of the castle?
cam = (-3.0, 7.6, -72.0)
fwd = math.atan2(7 - cam[0], 165 - cam[2])
for i, nd in enumerate(nodes):
    dx, dz = nd["x"] - cam[0], nd["z"] - cam[2]
    if dz <= 5: continue
    b = math.degrees(math.atan2(dx, dz) - fwd)
    h_rel = nd["y"] if nd.get("relativeY", True) else nd["y"] - base_top_or_ground(nd["x"], nd["z"])
    if abs(b) < 38 and h_rel > 6:
        problems.append(f"node {i} ({nd['x']:.0f},{nd['z']:.0f}) h={nd['y']:.0f} m visible in the hero shot at bearing {b:.0f} deg")

length = sum(math.dist((a["x"], a["y"], a["z"]), (b["x"], b["y"], b["z"])) for a, b in zip(nodes, nodes[1:]))
doc = {
    "name": "Demo - house to castle (from the team sketch)",
    "description": "DEMO track. Starts inside the villa at the foot of the stairs (boss station 1, kitchen floor), leaves through the front door, spiral lift around the house, boss stops 2-4 with launches, 2 loops, end at the castle. "
                   "Replace with the final design by editing this file (or Tools/coaster_demo_track.py) and rebuilding.",
    "closed": False,
    "sampleSpacing": 0.5,
    "gauge": 1.1,
    "supportSpacing": 7.0,
    "stationSpeed": 1.5,
    "liftSpeed": 3.5,
    "launchSpeed": 22.0,
    "stopSpeed": 0.5,
    "rollingFriction": 0.015,
    "airDrag": 0.0004,
    "autoBank": True,
    "maxAutoBank": 70.0,
    "placeholderTrain": True,
    "nodes": nodes,
}
os.makedirs(os.path.dirname(OUT), exist_ok=True)
with open(OUT, "w", encoding="utf-8") as fh:
    json.dump(doc, fh, indent=1, ensure_ascii=False)
print(f"{len(nodes)} nodes, ~{length:.0f} m polyline -> {os.path.relpath(OUT)}")
end = nodes[-1]
print(f"end station at ({end['x']:.0f}, {end['z']:.0f})")
for lab in ["Boss_1", "Boss_2", "Boss_3", "Boss_4"]:
    pts = [n for n in nodes if n.get("label") == lab]
    print(f"  {lab}: ({pts[0]['x']:.0f},{pts[0]['z']:.0f}) -> ({pts[-1]['x']:.0f},{pts[-1]['z']:.0f})")
if problems:
    print("CHECKS:")
    for p in problems: print("  -", p)
else:
    print("checks OK")
