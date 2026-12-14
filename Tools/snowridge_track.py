#!/usr/bin/env python3
"""
Snow Ridge variant of the demo track: TrackData/CoasterTrack.json with the two stretches the Blender scene
"Phanny Natural Snow Ridge" re-routes, taken from that scene's ride backbone
(ExternalModels/SnowRidge/snowridge.json, written by BlenderModels/SnowRidge/export_snowridge.py):

  A  after Boss 2's launch: the old loop by the lake shore becomes a tall hill and then a dive through the
     snow-ridge tunnel, back down to Boss 3's brake run;
  B  after Boss 3: the second loop becomes a camelback hill, back down to Boss 4's brake run.

Everything else (the indoor start at the foot of the villa stairs = Boss 1 in the kitchen, the spiral lift, the
three boss stops and the castle climb) stays exactly as in the demo track, so the bosses, seats and the DigiPhant
train's 4 x 10 rhythm segments keep working. The Blender backbone is the spine centre, 0.34 m under the node line.

    python3 Tools/snowridge_track.py         -> Assets/WinterFairyTale/TrackData/CoasterTrack_SnowRidge.json
    python3 Tools/coaster_analyze.py Assets/WinterFairyTale/TrackData/CoasterTrack_SnowRidge.json
"""
import json, math, os

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "WinterFairyTale")
SRC = os.path.join(ROOT, "TrackData", "CoasterTrack.json")
OUT = os.path.join(ROOT, "TrackData", "CoasterTrack_SnowRidge.json")
BLEND = os.path.join(ROOT, "ExternalModels", "SnowRidge", "snowridge.json")
SPINE_TO_NODE = 0.34
STEP = 2.4   # metres between new nodes along the backbone (the old track used 3-4 m; the new hills are steeper)

# Each span: keep the demo nodes up to and including `keep`, replace the ones before `resume` with nodes from the
# backbone. The old nodes outside these ranges lie within 0.4 m of the Blender ride. The Blender ride has a few
# kinks (radius < 2 m where it was spliced onto the old track, and at the crests), so the replaced stretch is smoothed
# with a Gaussian along the path (SIGMA m, faded to zero over the first/last FADE m so it still meets the old nodes).
# Tags by backbone index ranges; "speed" = launch target at the end of the run / brake exit speed:
#   A  the launch out of Boss 2 keeps pushing up the hill (LSM), crest at ~6 m/s; a trim brake before the tunnel
#      bottom lets the train roll through the lantern-lit tunnel slowly; Boss 3's brake run follows
#   B  powered climb up the camelback after Boss 3 (crest ~6 m/s), free run down to Boss 4's brake run
SIGMA, FADE = 2.4, 4.0
SPANS = [
    {"keep": 96, "resume": 140, "name": "A ridge hill + tunnel",
     "tags": [("launch", 1029, 1104, 6.0), ("brake", 1146, 1170, 9.0), ("brake", 1222, 1241, 0.0)]},
    {"keep": 156, "resume": 202, "name": "B camelback",
     "tags": [("launch", 1380, 1488, 6.0)]},
]

src = json.load(open(SRC))
blend = json.load(open(BLEND))
bb = [(p[0], p[1] + SPINE_TO_NODE, p[2]) for p in blend["backbone"]]
S = [0.0]
for k in range(1, len(bb)):
    S.append(S[-1] + math.dist(bb[k], bb[k - 1]))
nodes = src["nodes"]
GROUND = blend["backboneGround"]


def nearest_k(x, z):
    return min(range(len(bb)), key=lambda k: (bb[k][0] - x) ** 2 + (bb[k][2] - z) ** 2)


def smoothstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def smoothed(k0, k1):
    out = {}
    for k in range(k0, k1 + 1):
        acc, wsum = [0.0, 0.0, 0.0], 0.0
        j = k
        while j > 0 and S[k] - S[j] < 3 * SIGMA: j -= 1
        while j < len(bb) and S[j] - S[k] < 3 * SIGMA:
            w = math.exp(-0.5 * ((S[j] - S[k]) / SIGMA) ** 2)
            for i in range(3): acc[i] += bb[j][i] * w
            wsum += w
            j += 1
        fade = smoothstep(0, FADE, S[k] - S[k0]) * smoothstep(0, FADE, S[k1] - S[k])
        out[k] = tuple(bb[k][i] + (acc[i] / wsum - bb[k][i]) * fade for i in range(3))
    return out


# the team's classic track has a shorter outdoor start (8 nodes instead of 12, palace boarding of 2026-12-04); the spans
# above count nodes of the original 241-node file, so they move with the difference (the start is replaced below anyway)
SHIFT = len(nodes) - 241
for sp in SPANS: sp["keep"] += SHIFT; sp["resume"] += SHIFT
out_nodes, cursor = [], 0
for sp in SPANS:
    out_nodes.extend(nodes[cursor:sp["keep"] + 1])
    a, b = nodes[sp["keep"]], nodes[sp["resume"]]
    k0, k1 = nearest_k(a["x"], a["z"]), nearest_k(b["x"], b["z"])
    sm = smoothed(k0, k1)
    new, last_s = [], S[k0]
    for k in range(k0 + 1, k1):
        if S[k] - last_s >= STEP and S[k1] - S[k] > STEP * 0.6:
            new.append(k)
            last_s = S[k]
    dev = 0.0
    for k in new:
        p = sm[k]
        dev = max(dev, math.dist(p, bb[k]))
        # relative to the terrain (the Blender scene's copy of the Unity terrain), like the demo nodes around it
        nd = {"x": round(p[0], 3), "y": round(p[1] - GROUND[k], 3), "z": round(p[2], 3), "relativeY": True, "tag": "",
              "note": "snow ridge " + sp["name"]}
        for tg, ka, kb, spd in sp["tags"]:
            if ka <= k <= kb:
                nd["tag"] = tg
                if spd > 0: nd["speed"] = spd
        out_nodes.append(nd)
    print("%s: old nodes %d..%d (%d) -> %d backbone nodes (k %d..%d), top %.1f m, max shift from the Blender ride %.2f m" %
          (sp["name"], sp["keep"] + 1, sp["resume"] - 1, sp["resume"] - sp["keep"] - 1, len(new), k0, k1,
           max(sm[k][1] for k in new), dev))
    cursor = sp["resume"]
out_nodes.extend(nodes[cursor:])
# the launch out of Boss 2 now runs on up the hill: one target speed for the whole run
for nd in out_nodes:
    if nd.get("tag") == "launch" and nd.get("speed") == 23.0:
        nd["speed"] = 6.0

# ---------------------------------------------------------------------------------------------------------------------
# v1.18 five levels (team sheet "01 KITCHEN / 02 FOREST / 03 MINE / 04 CASTLE / 05 PARTY"):
#   1  the fight with the coal imp happens on foot in the villa kitchen; the train waits on a platform in front of the
#      house (seen through the open front door), so the indoor start, the spiral lift and the long run to the old Boss 2
#      go: a short run takes the train straight to
#   2  the forest drop-off station; the track ends at a barrier ("track closed ahead, walk to the next station"), the
#      riders walk through the forest maze with the campfire friend (the giant's friendly form), and board again at the
#      forest pickup station (the old Boss 2 platform). The stretch in between is "hidden": no rails, no supports; the
#      game moves the train across it (DigiPhantTrackBridge.SkipWalk) while the riders walk;
#   3  the snow-ridge tunnel leads into the mine cave (built by WFT_Builder_Levels): an S-bend after the bore, the ghost
#      stop with the ghost on the LEFT so the mining strip on the right stays clear, a curve out of the cave;
#   4  the old Boss 4 stop is only a brake now; the candle waits on top of the cake in the castle hall (friendly form)
#      and the riders solve the cake puzzle at the castle station; 5 the party follows in the hall.
# Boss order: coal (kitchen) -> giant = campfire (forest) -> ghost (mine) -> candle (castle).
HOUSE_Z = -132.0 + 14.6          # track centre line in front of the villa steps (house centre z -132, steps end at +11.2)


def arc(cx, cz, r, a0, a1, step):
    n = max(2, int(abs(a1 - a0) * r / step) + 1)
    return [(cx + r * math.cos(a0 + (a1 - a0) * k / (n - 1)), cz + r * math.sin(a0 + (a1 - a0) * k / (n - 1))) for k in range(n)]


def hermite(p0, t0, p1, t1, step):
    L = math.dist(p0, p1)
    n = max(2, int(L * 1.25 / step) + 1)
    out = []
    for k in range(n):
        s = k / (n - 1)
        h00, h10, h01, h11 = 2*s**3 - 3*s**2 + 1, s**3 - 2*s**2 + s, -2*s**3 + 3*s**2, s**3 - s**2
        out.append(tuple(h00 * p0[i] + h10 * t0[i] * L + h01 * p1[i] + h11 * t1[i] * L for i in range(2)))
    return out


def node(x, z, y=1.0, tag="", note="", **kw):
    nd = {"x": round(x, 3), "y": round(y, 3), "z": round(z, 3), "relativeY": True, "tag": tag, "note": note}
    nd.update(kw)
    return nd


def labelled(lbl):
    return [i for i, n in enumerate(out_nodes) if n.get("label") == lbl]


b2, b3, b4, castle = labelled("Boss_2"), labelled("Boss_3"), labelled("Boss_4"), labelled("Station_Castle")
assert b2 and b3 and b4 and castle, "demo track labels changed"
lv = []
# v2 showcase story (Isabel's four minigames lead the game; the scene follows the team sheet of 2026-12-06):
#   1  coal fight in the villa kitchen; the train waits at the platform in front of the house (giraffes already aboard)
#   2  a long run through a big forest over small hills (no lamps), to the mist stop: the giant (big form) stands in
#      front of the misty forest; the track is closed, the riders walk through the mist (Isabel's forest game) and
#      board again at the forest pickup station (the old Boss 2 platform); the walk span is hidden (no rails)
#   3  the snow-ridge hill and tunnel lead into the mountain: a narrow bore with a full turn that passes under itself,
#      ups and downs; the ghost stands ON the track about two thirds of the way in and blocks it
#   4  the castle: the track runs through the gate into a foyer room (the candle boss, Isabel's jigsaw); its back door
#      opens into the dark birthday hall
coal = dict(boss="coal", label="Station_Villa", noRoof=True, platformWidth=2.4,
            bossPos=[-2.8, 2.15, -135.2], bossYaw=24.0, note="level 1: villa platform (the coal fight is in the kitchen)")
for x in [-7.0, -5.0, -3.0, -1.0, 1.0, 3.0, 5.0, 7.0]:
    lv.append(node(x, HOUSE_Z, 0.9, "station", **coal))


def spline(pts, step):
    """Centripetal-ish Catmull-Rom through (x, z, y) waypoints, resampled every ~step m."""
    out = []
    P = [pts[0]] + pts + [pts[-1]]
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        L = math.dist(p1[:2], p2[:2])
        n = max(1, int(L / step))
        for k in range(n):
            t = k / n
            out.append(tuple(0.5 * ((2 * p1[j]) + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t * t +
                                     (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t ** 3) for j in range(3)))
    out.append(pts[-1])
    return out


# 2 forest run: (x, z, height above the ground). The ground gets small hills in the forest (WFT_Builder_Scene.ForestHills),
#   the nodes follow it (relativeY), so the train rolls over them; chain on the climbs, free on the dips
#   (1.5 m over the hill tops at the nodes: between nodes the bumps rise a little under the rails)
forest = [(9.5, HOUSE_Z, 1.1), (18.0, -116.6, 1.5), (28.0, -114.0, 1.6), (38.0, -108.5, 1.6), (46.0, -99.0, 1.6),
          (49.5, -87.0, 1.6), (47.0, -75.0, 1.6), (41.0, -66.0, 1.6), (40.0, -56.5, 1.6), (45.5, -49.0, 1.4),
          (54.0, -45.5, 1.1), (60.0, -45.0, 1.0)]
fr = spline(forest, 3.0)
for k, (x, z, y) in enumerate(fr[:-1]):
    lv.append(node(x, z, y, "lift", note="level 1 -> 2: forest run (chain)"))
# the mist stop (platform, heading east); the giant's big form stands on the left (north), beside the train, in front of the mist
giant = dict(boss="giant", label="Station_MistDrop", bossPos=[80.0, 0.0, -38.4], bossPosRelative=True, bossYaw=-120.0,
             note="level 2: mist stop (the giant stands in front of the misty forest)")
# (the showcase ride parks the elephant coach where the boss projects onto the track: x 80, so the train stands at the
#  platform's far end, 4 m short of the barrier)
for x in [64.0, 67.0, 70.0, 73.0, 76.0, 79.0]:
    lv.append(node(x, -45.0, 1.0, "station", **giant))
for x in [81.5, 84.0]:
    lv.append(node(x, -45.0, 1.0, "brake", note="level 2: closed track to the barrier (never driven)"))
# L2 v3 (lilian-12.6-L2-mistforest): the closed track runs on INTO the misty forest (rails and supports are built, the
#   span stays "hidden" = never driven: the game moves the train across while the riders walk the campfire maze). It
#   skirts the maze's south edge (the maze fills x 88.5..114.5, z -43.5..-14.5: WFT_Builder_Levels.MazeC), turns north
#   round its east side into the forest pickup station (the maze's exit opens onto its west platform), and the train
#   then drives north out of the misty forest onto the snow-ridge hill (old node "snow ridge A" #1) and into the mine.
CLOSED = [(87.0, -45.0), (92.0, -47.3), (98.0, -48.0), (106.0, -48.0), (112.0, -48.0)]
for (x, z) in CLOSED:
    lv.append(node(x, z, 1.0, "hidden", note="level 2: closed track into the misty forest (built, never driven: the train is moved across)"))
PICK_X, ARC_C, ARC_R = 119.5, (112.0, -40.5), 7.5
for (x, z) in arc(ARC_C[0], ARC_C[1], ARC_R, -math.pi / 2, 0.0, 3.0)[1:]:
    lv.append(node(x, z, 1.0, "hidden", note="level 2: closed track round the maze's east side"))
for z in [-36.5, -32.5]:
    lv.append(node(PICK_X, z, 1.0, "hidden", note="level 2: closed track into the forest pickup"))
# the pickup station heading north, its west platform facing the maze exit (narrow: the maze trees stand close)
for z in [-28.5, -25.5, -22.5, -19.5, -16.5]:
    lv.append(node(PICK_X, z, 1.0, "station", label="Station_ForestPickup", platformWidth=2.4,
                   note="level 2: forest pickup in the misty forest (everyone boards again at the maze exit)"))
# out of the misty forest: a gentle S north-west onto the snow-ridge hill (the old launch out of Boss 2 goes)
ridge0 = next(i for i in range(b2[-1] + 1, len(out_nodes)) if out_nodes[i].get("note", "").startswith("snow ridge A"))
r0, r1 = out_nodes[ridge0], out_nodes[ridge0 + 1]
rd = (r1["x"] - r0["x"], r1["z"] - r0["z"]); rl = math.hypot(*rd); rd = (rd[0] / rl, rd[1] / rl)
ex = hermite((PICK_X, -16.5), (0.0, 1.0), (r0["x"], r0["z"]), rd, 3.0)[1:-1]
for k, (x, z) in enumerate(ex):
    f = (k + 1) / (len(ex) + 1)
    nd = node(x, z, 1.0 + (r0["y"] - 1.0) * f * f, "launch", note="level 2: out of the misty forest onto the ridge hill")
    nd["speed"] = 6.0
    lv.append(nd)
# 3 the snow-ridge hill + tunnel, then the mine inside the mountain
mine0 = b3[0] - 4                                   # where the old S-bend into the cave began
lv.extend(out_nodes[ridge0:mine0])
e = lv[-1]
# L3 v3 (2026-12-07, branch lilian-12.6-L3-mine): the mine is dug DOWN into the ground under the mountain (its outside
#   shape is unchanged; only the entrance and the exit open to the outside). Inside: a two-turn spiral to the left that
#   drops 7.5 m a turn (2 x 50 m, trimmed by brakes), out at the bottom into the ore hall, where the ghost stands ON the
#   track and blocks it: she lets the riders out only for three amethysts (Isabel's claw game, played in this hall).
#   Then a chain lift climbs back up (east side, then west along the north cliff) and out through the north portal.
#   y is above the terrain under the mountain (~1.5 m everywhere there): negative = underground. Layers of the spiral are
#   7.5 m apart so >= 1.4 m of rock stays between the bores (WFT_Builder_Levels checks it, and the rock over them).
#   The mine (south face z 41 .. north cliff z 99) is ~195 m long (was ~104 m).
MINE_C, MINE_R, MINE_PITCH, MINE_TURNS = (111.5, 64.5), 8.0, 7.5, 2
MINE_TOP = 4.5                                      # spiral start (east of the centre, heading north)
mine_bottom = MINE_TOP - MINE_PITCH * MINE_TURNS
mpts = [(e["x"], e["z"], e["y"]), (119.05, 60.0, 5.45)]
na = 24 * MINE_TURNS
for k in range(na + 1):
    a = 2 * math.pi * MINE_TURNS * k / na           # start east of the centre heading north, turning west (left)
    mpts.append((MINE_C[0] + MINE_R * math.cos(a), MINE_C[1] + MINE_R * math.sin(a), MINE_TOP - MINE_PITCH * MINE_TURNS * k / na))
spiral_end = len(mpts) - 1
# bottom: a right turn out of the spiral to the east, the ore hall straight (hall on the right = south), a left turn to
#   the north with the ghost on it, then the climb
def arc_pts(cx, cz, r, t0, t1, y, step=2.2):
    n = max(2, int(abs(t1 - t0) * r / step) + 1)
    return [(cx + r * math.cos(t0 + (t1 - t0) * i / (n - 1)), cz + r * math.sin(t0 + (t1 - t0) * i / (n - 1)), y) for i in range(1, n)]
bot = arc_pts(125.5, 64.5, 6.0, math.pi, math.pi / 2, mine_bottom)          # -> (125.5, 70.5) heading east
bot += [(127.5, 70.5, mine_bottom), (129.5, 70.5, mine_bottom), (131.5, 70.5, mine_bottom)]
bot += arc_pts(131.5, 76.5, 6.0, -math.pi / 2, 0.0, mine_bottom)           # -> (137.5, 76.5) heading north
mpts += bot
MINE_SP = 2.2
mp = spline(mpts, MINE_SP)[1:]
# stop section: three points on the hall straight; the showcase ride parks the train 5 m past its end (the train then
#   stands along the hall), the ghost stands ON the track 9.5 m past the end, on the left turn (nose ~3.8 m short of her)
mine = dict(boss="ghost", label="Boss_Mine", bossOnTrack=9.5, noPlatform=True, stageSide=0.0,
            note="level 3: the ghost blocks the track at the bottom of the mine (no platform)")
stop_i = min(range(len(mp)), key=lambda i: (mp[i][0] - 129.4) ** 2 + (mp[i][1] - 70.5) ** 2)   # stop section end
nstop = 3
spiral_n = None
for i, (x, z, y) in enumerate(mp):
    if stop_i - nstop < i <= stop_i:
        lv.append(node(x, z, y, "stop", **mine))
    elif i > stop_i:
        lv.append(node(x, z, y, "launch", speed=3.5, note="level 3: past the ghost, round the bottom turn"))
    elif z < 64.0 and abs(y - MINE_TOP) < 1.0 and x > 117.0:
        lv.append(node(x, z, y, "", note="level 3: into the mountain, the spiral starts"))
    else:
        bd = dict(speed=7.0) if y > mine_bottom + 0.05 else {}
        lv.append(node(x, z, y, "brake", note="level 3: two-turn spiral down into the ground (trim brakes)", **bd))
# the climb out: chain lift north along the east side, then west along the north cliff and out of the portal, rejoining
#   the old track past the old crest (b3 + JOIN) so there is no hard hump
JOIN = 13
j = out_nodes[b3[-1] + JOIN]; j1 = out_nodes[b3[-1] + JOIN + 1]
jd = (j1["x"] - j["x"], j1["z"] - j["z"]); jl = math.hypot(*jd); jd = (jd[0] / jl, jd[1] / jl)
climb = [(137.5, 78.7), (137.5, 84.5)]
climb += [(p[0], p[1]) for p in arc_pts(129.5, 85.5, 8.0, 0.0, math.pi / 2, 0.0, 2.6)]   # -> (129.5, 93.5) heading west
climb += [(x, z) for (x, z) in hermite((129.5, 93.5), (-1.0, 0.0), (j["x"], j["z"]), jd, 2.6)[1:-1]]
PORTAL_Y = 3.2                                      # height over the ground where the track leaves the north cliff
cl = [0.0]
for k in range(1, len(climb)): cl.append(cl[-1] + math.dist(climb[k], climb[k - 1]))
k_portal = min(range(len(climb)), key=lambda k: abs(climb[k][1] - 99.5) if climb[k][0] < 125.0 else 99.0)
for k, (x, z) in enumerate(climb):
    if k <= k_portal:
        f = cl[k] / cl[k_portal]
        y = mine_bottom + (PORTAL_Y - mine_bottom) * (f * f * (3 - 2 * f) * 0.35 + f * 0.65)
        tg = "lift"
    else:
        f = (cl[k] - cl[k_portal]) / (cl[-1] + math.dist(climb[-1], (j["x"], j["z"])) - cl[k_portal])
        y = PORTAL_Y + (j["y"] - PORTAL_Y) * f * f * (3 - 2 * f)
        tg = "launch"
    lv.append(node(x, z, y, tg, note="level 3: chain lift up and out of the mine" if tg == "lift" else "level 3: out of the north portal",
                   **({"speed": 6.0} if tg == "launch" else {})))
rest = out_nodes[b3[-1] + JOIN:]
# 4 (L4 castle, 2026-12-07): the train no longer climbs the grand stairs through the main gate. After the old Boss 4
#   brake it swings round (right U-turn, left turn) to run north along the castle's east flank, chain-lifts onto the
#   east terrace, turns west through a new arched gate in the east curtain wall and stops in the courtyard at the door
#   of a small room built against the keep's east face (WFT_Builder_Levels_MineCastle: the puzzle room, the candle
#   boss inside, its back door = a new doorway in the keep's east facet into the birthday hall). Absolute heights from
#   the lift on; the platform deck (track centre - 0.45) is level with the room / hall floor (castle terrace 28.7 +
#   1.17). Change the castle constants together with WFT_Builder (CastleC / CastleScale / L4 room constants).
CY, CSC, CZ = 17.0, 1.3, 180.0
L4_TRACK_Y = 28.7 + 1.17 + 0.45            # 30.32: deck top 29.87 = room and hall floor
L4_RUN_X = 31.0                            # the northward run on the east flank (Tower_Tall plinth reaches x 28.4)
L4_DOOR_Z = CZ + 2.6                       # axis room door -> keep east doorway (keep centre z 182.6)
L4_ROOM_EAST = 17.0                        # the room's east wall (inner face; outer 17.32) with the door
L4_END_X = L4_ROOM_EAST + 3.6              # the buffer stop reaches 1.2 m past the end: 1.9 m to walk round it to the door
L4_TURN_R = 5.0                            # left turn west onto the door axis, just short of the east gate
cut = next(i for i, n in enumerate(rest) if n.get("label") == "Boss_4")
rest = rest[:cut]                          # the camelback, down to the brake in front of the old Boss 4 stop
b4n = [n for n in out_nodes if n.get("label") == "Boss_4"]
for k, n in enumerate(b4n):                # the old Boss 4 stop is a brake now (exit at 5 m/s for the U-turn)
    n = dict(n)
    for kk in ("boss", "stageSide", "label"): n.pop(kk, None)
    n.update(tag="brake", note="old Boss 4 stop: brake before the castle's east flank")
    if k == len(b4n) - 1: n["speed"] = 5.0
    rest.append(n)
bx, bz = rest[-1]["x"], rest[-1]["z"]      # heading west here
R1 = 9.0
for k in range(1, 13):                     # right U-turn: west -> north -> east (centre north of the brake)
    a = math.radians(-90.0 - 180.0 * k / 12)
    rest.append(node(bx + R1 * math.cos(a), bz + R1 + R1 * math.sin(a), 1.4, "lift", note="level 4: U-turn below the castle (chain)"))
ux, uz = bx, bz + 2 * R1                   # heading east
R2 = L4_RUN_X - ux
for k in range(1, 9):                      # left turn: east -> north, onto x = L4_RUN_X
    a = math.radians(-90.0 + 90.0 * k / 8)
    rest.append(node(ux + R2 * math.cos(a), uz + R2 + R2 * math.sin(a), 1.5, "lift", note="level 4: onto the castle's east flank (chain)"))
z_run = uz + R2                            # heading north at (L4_RUN_X, z_run), ground = castle hill (17)
LIFT_SLOPE, SAG_LEN, CREST_LEN = 0.65, 6.0, 6.0


def smooth_(a, b, x):
    u = max(0.0, min(1.0, (x - a) / (b - a)))
    return u * u * (3 - 2 * u)


turn_z = L4_DOOR_Z - L4_TURN_R
y0 = CY + 1.5
z_c = z_run + 2.0 + (L4_TRACK_Y - y0) / LIFT_SLOPE + SAG_LEN / 2 - CREST_LEN / 2
prof, yy, zz = [], y0, z_run
while zz < turn_z + 1e-6:
    prof.append((zz, yy))
    yy += LIFT_SLOPE * smooth_(z_run + 2.0, z_run + 2.0 + SAG_LEN, zz) * (1 - smooth_(z_c, z_c + CREST_LEN, zz)) * 0.05
    zz += 0.05
assert abs(prof[-1][1] - L4_TRACK_Y) < 0.02, "the east lift does not reach the terrace before the turn (%.2f)" % prof[-1][1]
zz = z_run + 1.6
while zz < turn_z - 0.8:
    y = min(prof, key=lambda q: abs(q[0] - zz))[1]
    rest.append(node(L4_RUN_X, zz, y, "lift" if y < L4_TRACK_Y - 0.01 else "", relativeY=False, note="level 4: chain lift up the castle's east flank"))
    zz += 1.6
for k in range(0, 7):                      # left turn: north -> west, onto the door axis
    a = math.radians(90.0 * k / 6)
    rest.append(node(L4_RUN_X - L4_TURN_R + L4_TURN_R * math.cos(a), turn_z + L4_TURN_R * math.sin(a), L4_TRACK_Y, "",
                     relativeY=False, note="level 4: turn west towards the east gate"))
xs = L4_RUN_X - L4_TURN_R
castle_stop = dict(label="Station_Castle", noRoof=True, platformWidth=2.0, boss="candle",
                   bossPos=[9.6, 28.7 + 1.17, L4_DOOR_Z], bossYaw=90.0,
                   note="level 4: castle courtyard, at the puzzle room's door (the candle boss waits inside; its back door opens into the birthday hall)")
n_st = 6
for k in range(1, n_st + 1):               # through the east gate into the courtyard, the nose at the room door
    rest.append(node(xs + (L4_END_X - xs) * k / n_st, L4_DOOR_Z, L4_TRACK_Y, "station", relativeY=False, **castle_stop))
lv.extend(rest)


# ---- L4 checks against the castle (local units x 1.3 about (0, 17, 180); towers: plinth radius r x 1.28)
def cr_(p0, p1, p2, p3, u):
    d = lambda a, b: max(1e-3, math.sqrt(math.dist(a, b)))
    t0, t1 = 0.0, d(p0, p1); t2 = t1 + d(p1, p2); t3 = t2 + d(p2, p3)
    tt = t1 + (t2 - t1) * u
    L = lambda a, b, ta, tb: [a[k] * (tb - tt) / (tb - ta) + b[k] * (tt - ta) / (tb - ta) for k in range(3)]
    a1, a2, a3 = L(p0, p1, t0, t1), L(p1, p2, t1, t2), L(p2, p3, t2, t3)
    return L(L(a1, a2, t0, t2), L(a2, a3, t1, t3), t1, t2)


def base_top_(x, z):
    lx, lz = x / CSC, (z - CZ) / CSC
    if (lx / 26) ** 2 + (lz / 17) ** 2 < 1: return CY + CSC * 9
    if (lx / 34) ** 2 + (lz / 24) ** 2 < 1: return CY + CSC * 5
    return None


towers = {"Tower_Tall E": (18, -9, 3.0 * 1.28), "Tower_Mid E": (18, 9, 2.4 * 1.28), "Turret E": (6.6, -9.6, 1.5 * 1.28),
          "Tower_Dome (moved)": (25, 13, 3.3 * 1.28)}
first_abs = next(i for i, n in enumerate(lv) if n.get("note", "").startswith("level 4: U-turn")) - 2
pts = [(n["x"], n["y"] if not n.get("relativeY", True) else CY + n["y"], n["z"]) for n in lv[first_abs:]]
worst = {}
min_base, at_base = 1e9, None
for i in range(1, len(pts) - 2):
    for k in range(10):
        q = cr_(pts[i - 1], pts[i], pts[i + 1], pts[i + 2], k / 10)
        for nm, (tx, tz, tr) in towers.items():
            d = math.hypot(q[0] - tx * CSC, q[2] - (CZ + tz * CSC)) - tr * CSC
            worst[nm] = min(worst.get(nm, 1e9), d)
        bt = base_top_(q[0], q[2])
        if bt is not None and q[1] - bt < min_base: min_base, at_base = q[1] - bt, (q[0], q[2])
        if q[1] > 26 and 170 < q[2] < 195 and abs(q[2] - L4_DOOR_Z) > 0.3 and 21.4 < q[0] < 25.4: print("WARN L4: track off the east gate axis at", q)
problems_l4 = []
for nm, d in worst.items():
    print("L4 track: %-20s track centre %.2f m clear of the plinth" % (nm, d))
    if d < 1.7: problems_l4.append("track %.2f m from %s" % (d, nm))
print("L4 track: lowest over the castle base %.2f m (at x %.1f z %.1f; track underside hangs 0.79 m below)" % (min_base, at_base[0], at_base[1]))
if min_base < 1.2: problems_l4.append("track %.2f m over the castle base" % min_base)
for p_ in problems_l4: print("WARN L4:", p_)
out_nodes = lv

dst = dict(src)
dst["name"] = "Snow Ridge - showcase story: kitchen, forest and mist walk, mountain mine, castle foyer"
dst["description"] = ("Snow Ridge track (Tools/snowridge_track.py): platform in front of the villa (coal fight in the kitchen), "
                      "forest run over small hills to the mist stop (giant), hidden walk span through the mist to the forest pickup, "
                      "the snow-ridge hill and tunnel into the mountain mine (full turn under itself, ghost on the track), "
                      "camelback, castle climb into the foyer (candle); the birthday hall is behind the foyer's back door.")
dst["nodes"] = out_nodes
json.dump(dst, open(OUT, "w"), indent=1)
print("wrote", os.path.relpath(OUT), len(out_nodes), "nodes (demo track:", len(nodes), ")")
