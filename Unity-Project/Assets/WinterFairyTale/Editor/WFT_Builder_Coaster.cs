// Winter Fairy Tale - roller coaster track generator (data driven).
//
// The track is defined ONLY by the JSON file Assets/WinterFairyTale/TrackData/CoasterTrack.json
// (see SCENE_GUIDE.md › Coaster track). Replacing that file with another design and rebuilding is all
// that is needed: route corridor, ground flattening, tree clearing, rails, supports, stations, boss stops
// and the runtime CoasterTrack data are all derived from it.
//
// Pipeline: nodes -> centripetal Catmull-Rom (closed circuit or one-way) -> even arc-length samples
// -> energy-based speed estimate (station / lift / launch / brake / stop / free running)
// -> banking target (explicit per node, or automatic from speed) -> frames by parallel transport with a
// smooth roll correction (works through vertical loops) -> chunked meshes + supports + stations + stops
// -> self-checks in WFT_BUILD_LOG.txt.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale.EditorTools
{
    /// <summary>JSON root of a coaster track file. Missing fields keep these defaults.</summary>
    [Serializable]
    public class CoasterTrackFile
    {
        public string name = "";
        public string description = "";
        [Tooltip("true: circuit (last node connects back to the first); false: one-way ride from the first node to the last")]
        public bool closed = true;
        [Tooltip("metres between generated samples")] public float sampleSpacing = 0.5f;
        [Tooltip("distance between running-rail centres")] public float gauge = 1.1f;
        [Tooltip("metres between supports on normal track")] public float supportSpacing = 7f;
        public float stationSpeed = 1.5f;
        public float liftSpeed = 3.5f;
        [Tooltip("speed at the end of a \"launch\" section unless the node sets its own speed")] public float launchSpeed = 20f;
        [Tooltip("creep speed used for the energy estimate in a \"stop\" section (the train actually halts there)")] public float stopSpeed = 0.5f;
        [Tooltip("rolling resistance coefficient (deceleration = g * value)")] public float rollingFriction = 0.015f;
        [Tooltip("air drag per metre (deceleration = value * v^2)")] public float airDrag = 0.0004f;
        [Tooltip("true: bank angles are computed from speed and curvature; node.bank is ignored")] public bool autoBank = false;
        public float maxAutoBank = 70f;
        [Tooltip("place a simple placeholder train in the first station")] public bool placeholderTrain = true;
        public CoasterNode[] nodes;
    }

    /// <summary>One control point. The tag applies to the track from this node to the next one.</summary>
    [Serializable]
    public class CoasterNode
    {
        public float x, y, z;
        [Tooltip("true: y is metres above the ground / plaza deck / water surface instead of absolute height")] public bool relativeY;
        [Tooltip("degrees, positive = track rolls to the right (use for right-hand turns)")] public float bank;
        [Tooltip("\"station\", \"lift\", \"launch\", \"brake\", \"stop\" (boss stop: train halts), \"loop\" (inverted, no supports) or empty")]
        public string tag = "";
        [Tooltip("launch: target speed at the end (m/s); brake: speed at the end; 0 = file default")] public float speed;
        [Tooltip("station/stop: true = no canopy roof over this platform")] public bool noRoof;
        [Tooltip("stop: side of the boss stage, 1 = right of travel, -1 = left, 0 = none")] public float stageSide = 1f;
        [Tooltip("station/stop: name used in the hierarchy, e.g. \"Boss_D\"")] public string label = "";
        [Tooltip("station/stop: platform width per side in metres (0 = default: station 3.2, stop 2.2); narrow it to pass through a gate")] public float platformWidth;
        [Tooltip("station/stop: true = build no platform here (e.g. a station inside a building that has its own floor)")] public bool noPlatform;
        [Tooltip("station/stop: id of the boss that waits here (\"coal\", \"candle\", \"ghost\", \"giant\"); empty = none")] public string boss = "";
        [Tooltip("boss station without a stage: boss stands this far beside the track (metres, on the stageSide), default 3")] public float bossOffset;
        [Tooltip("boss station without a stage: shift of the boss along the track from the middle of the station (metres, + = forward)")] public float bossAlong;
        [Tooltip("station/stop with a boss: world position of the boss instead of the station side (e.g. the coal imp in the kitchen)")] public float[] bossPos;
        [Tooltip("bossPos y is metres above the ground")] public bool bossPosRelative;
        [Tooltip("with bossPos: yaw of the boss in degrees (0 = facing +Z)")] public float bossYaw;
        [Tooltip("the boss is a friend from the start: only its friendly form is shown (campfire in the maze, candle on the cake)")] public bool bossFriendly;
        [Tooltip("stop with a boss: the boss stands ON the track this many metres past the end of the stop section, facing the train (the ghost blocking the mine); 0 = off")] public float bossOnTrack;
        public string note = "";
    }

    public static partial class WFT_Builder
    {
        static string CoasterJsonPath => SnowRidge ? Root + "/TrackData/CoasterTrack_SnowRidge.json" : Root + "/TrackData/CoasterTrack.json";
        const float SpineDrop = 0.55f, SpineR = 0.24f, RailR = 0.09f, Gravity = 9.81f;
        const float StageR = 6f, StageOffset = 11f;

        class CoasterSection { public string kind, label, boss = ""; public int first, last; public float stageSide, platformWidth, bossOffset, bossAlong; public bool noRoof, noPlatform; public Vector3 stageCentre; public float deckOuter;
            public bool hasBossPos, bossFriendly; public Vector3 bossPos; public float bossYaw; }

        /// <summary>Hidden walk span (Snow Ridge forest): part of the ride data, but no rails, supports, diamonds or checks;
        /// the game moves the train across it while the riders walk.</summary>
        static bool CoasterHidden(CoasterData c, int i) { return c.tag[i] == "hidden"; }

        class CoasterData
        {
            public CoasterTrackFile file;
            public bool closed;
            public int n;
            public float sp, length;
            public Vector3[] P, T, N, Rt;
            public float[] v;
            public string[] tag;
            public int[] nodeOf;
            public int start; // iteration start (first station sample on a circuit, 0 on a one-way track)
            public List<CoasterSection> sections = new List<CoasterSection>();
        }

        static CoasterData coaster;

        // ------------------------------------------------------------------ loading
        static CoasterTrackFile LoadCoasterFile()
        {
            string full = Path.Combine(ProjectRoot, CoasterJsonPath);
            if (!File.Exists(full)) { Log("  coaster: no track file at " + CoasterJsonPath + " - track skipped"); return null; }
            var f = JsonUtility.FromJson<CoasterTrackFile>(File.ReadAllText(full));
            if (f == null || f.nodes == null || f.nodes.Length < 4) throw new Exception("coaster track file needs at least 4 nodes");
            foreach (var nd in f.nodes) { nd.tag = (nd.tag ?? "").Trim().ToLowerInvariant(); nd.label = nd.label ?? ""; }
            return f;
        }

        /// <summary>Rough 2D route from the node XZ positions (used before the 3D track exists).</summary>
        static List<Vector2> CoasterNodeRouteXZ(CoasterTrackFile f)
        {
            var ctrl = new Vector2[f.nodes.Length];
            for (int i = 0; i < ctrl.Length; i++) ctrl[i] = new Vector2(f.nodes[i].x, f.nodes[i].z);
            return CatmullRom(ctrl, f.closed, 8);
        }

        /// <summary>2D corridor (ground footprint) from the finished 3D samples, every ~4 m.</summary>
        static List<Vector2> CoasterCorridorXZ(CoasterData c)
        {
            var res = new List<Vector2>();
            int step = Mathf.Max(1, Mathf.RoundToInt(4f / c.sp));
            for (int i = 0; i < c.n; i += step) res.Add(new Vector2(c.P[i].x, c.P[i].z));
            if (!c.closed && (c.n - 1) % step != 0) res.Add(new Vector2(c.P[c.n - 1].x, c.P[c.n - 1].z));
            return res;
        }

        // ------------------------------------------------------------------ centre line
        static Vector3 CentripetalCR(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
        {
            float t0 = 0f;
            float t1 = t0 + Mathf.Max(1e-3f, Mathf.Sqrt(Vector3.Distance(p0, p1)));
            float t2 = t1 + Mathf.Max(1e-3f, Mathf.Sqrt(Vector3.Distance(p1, p2)));
            float t3 = t2 + Mathf.Max(1e-3f, Mathf.Sqrt(Vector3.Distance(p2, p3)));
            float t = Mathf.Lerp(t1, t2, u);
            Vector3 a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1;
            Vector3 a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2;
            Vector3 a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3;
            Vector3 b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2;
            Vector3 b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3;
            return (t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2;
        }

        static Vector3 FlatUp(Vector3 t)
        {
            Vector3 u = Vector3.up - t * Vector3.Dot(Vector3.up, t);
            return u.sqrMagnitude < 1e-8f ? Vector3.forward : u.normalized;
        }

        /// <summary>Double-reflection parallel transport of reference vector r from (x0,t0) to (x1,t1).</summary>
        static Vector3 Transport(Vector3 x0, Vector3 x1, Vector3 t0, Vector3 t1, Vector3 r)
        {
            Vector3 v1 = x1 - x0;
            float c1 = Vector3.Dot(v1, v1);
            if (c1 < 1e-12f) return r;
            Vector3 rL = r - (2f / c1) * Vector3.Dot(v1, r) * v1;
            Vector3 tL = t0 - (2f / c1) * Vector3.Dot(v1, t0) * v1;
            Vector3 v2 = t1 - tL;
            float c2 = Vector3.Dot(v2, v2);
            Vector3 res = c2 < 1e-12f ? rL : rL - (2f / c2) * Vector3.Dot(v2, rL) * v2;
            res -= t1 * Vector3.Dot(t1, res);
            return res.sqrMagnitude < 1e-10f ? FlatUp(t1) : res.normalized;
        }

        /// <summary>Sample index k steps after the iteration start (wraps on a circuit, clamps on a one-way track).</summary>
        static int Idx(CoasterData c, int k)
        {
            if (!c.closed) return Mathf.Clamp(k, 0, c.n - 1);
            return ((c.start + k) % c.n + c.n) % c.n;
        }

        static int Next(CoasterData c, int i) { return c.closed ? (i + 1) % c.n : Mathf.Min(i + 1, c.n - 1); }
        static int Prev(CoasterData c, int i) { return c.closed ? (i - 1 + c.n) % c.n : Mathf.Max(i - 1, 0); }

        /// <summary>Resolves heights, samples the curve, estimates speeds and computes frames. Sets <see cref="coaster"/>.</summary>
        static void PrepareCoaster(CoasterTrackFile f)
        {
            int m = f.nodes.Length;
            bool closed = f.closed;
            var ctrl = new Vector3[m];
            for (int i = 0; i < m; i++)
            {
                var nd = f.nodes[i];
                ctrl[i] = new Vector3(nd.x, nd.relativeY ? CoasterGround(nd.x, nd.z) + nd.y : nd.y, nd.z);
            }

            // dense polyline + arc length of every node
            var dense = new List<Vector3>();
            var denseS = new List<float>();
            var nodeS = new float[m + 1];
            float acc = 0f;
            int segCount = closed ? m : m - 1;
            for (int i = 0; i < segCount; i++)
            {
                Vector3 p1 = ctrl[i], p2 = ctrl[(i + 1) % m];
                Vector3 p0 = closed ? ctrl[(i - 1 + m) % m] : (i == 0 ? 2f * p1 - p2 : ctrl[i - 1]);
                Vector3 p3 = closed ? ctrl[(i + 2) % m] : (i + 2 >= m ? 2f * p2 - p1 : ctrl[i + 2]);
                int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(p1, p2) / 0.05f), 8, 6000);
                for (int k = 0; k < steps; k++)
                {
                    Vector3 q = CentripetalCR(p0, p1, p2, p3, k / (float)steps);
                    if (dense.Count > 0) acc += Vector3.Distance(dense[dense.Count - 1], q);
                    if (k == 0) nodeS[i] = acc;
                    dense.Add(q);
                    denseS.Add(acc);
                }
            }
            if (closed)
            {
                acc += Vector3.Distance(dense[dense.Count - 1], dense[0]);
                nodeS[m] = acc;
            }
            else
            {
                acc += Vector3.Distance(dense[dense.Count - 1], ctrl[m - 1]);
                dense.Add(ctrl[m - 1]);
                denseS.Add(acc);
                nodeS[m - 1] = acc;
                nodeS[m] = acc;
            }
            float L = acc;
            float sp0 = Mathf.Max(0.1f, f.sampleSpacing);
            int n = closed ? Mathf.Max(16, Mathf.RoundToInt(L / sp0)) : Mathf.Max(16, Mathf.RoundToInt(L / sp0) + 1);
            float sp = closed ? L / n : L / (n - 1);

            var c = new CoasterData { file = f, closed = closed, n = n, sp = sp, length = L };
            c.P = new Vector3[n]; c.T = new Vector3[n]; c.N = new Vector3[n]; c.Rt = new Vector3[n];
            c.v = new float[n]; c.tag = new string[n]; c.nodeOf = new int[n];
            int d = 0, seg = 0;
            int lastSeg = closed ? m - 1 : m - 2;
            for (int i = 0; i < n; i++)
            {
                float s = Mathf.Min(i * sp, L);
                while (d + 1 < dense.Count && denseS[d + 1] <= s) d++;
                bool hasNext = d + 1 < dense.Count;
                Vector3 a = dense[d], b = hasNext ? dense[d + 1] : (closed ? dense[0] : dense[d]);
                float sa = denseS[d], sb = hasNext ? denseS[d + 1] : L;
                c.P[i] = Vector3.Lerp(a, b, sb > sa ? Mathf.Clamp01((s - sa) / (sb - sa)) : 0f);
                while (seg < lastSeg && nodeS[seg + 1] <= s) seg++;
                c.nodeOf[i] = seg;
                c.tag[i] = f.nodes[seg].tag;
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 tv = c.P[Next(c, i)] - c.P[Prev(c, i)];
                c.T[i] = tv.sqrMagnitude > 1e-10f ? tv.normalized : (i > 0 ? c.T[i - 1] : Vector3.forward);
            }

            c.start = 0;
            if (closed)
                for (int i = 0; i < n; i++)
                    if (c.tag[i] == "station" && c.tag[(i - 1 + n) % n] != "station") { c.start = i; break; }
            if (Array.IndexOf(c.tag, "station") < 0) Log("  WARN coaster: no node tagged \"station\"");
            if (!closed && c.tag[0] != "station") Log("  WARN coaster: a one-way track should start with a \"station\" node");

            FindSections(c);
            EstimateSpeeds(c);
            var bank = BankTargets(c, nodeS);
            ComputeFrames(c, bank);
            coaster = c;
        }

        /// <summary>Runs of equal tags in iteration order: run length (samples) and offset of each k in its run.</summary>
        static void TagRuns(CoasterData c, out int[] runLen, out int[] runPos)
        {
            int n = c.n;
            runLen = new int[n]; runPos = new int[n];
            int k = 0;
            while (k < n)
            {
                int e = k;
                while (e + 1 < n && c.tag[Idx(c, e + 1)] == c.tag[Idx(c, k)]) e++;
                for (int j = k; j <= e; j++) { runLen[j] = e - k + 1; runPos[j] = j - k; }
                k = e + 1;
            }
        }

        static void FindSections(CoasterData c)
        {
            c.sections.Clear();
            int k = 0;
            while (k < c.n)
            {
                string tg = c.tag[Idx(c, k)];
                int e = k;
                while (e + 1 < c.n && c.tag[Idx(c, e + 1)] == tg) e++;
                if (tg == "station" || tg == "lift" || tg == "launch" || tg == "brake" || tg == "stop" || tg == "hidden")
                {
                    var nd = c.file.nodes[c.nodeOf[Idx(c, k)]];
                    int count = 0;
                    foreach (var s in c.sections) if (s.kind == tg) count++;
                    string label = nd.label.Length > 0 ? nd.label : (tg == "stop" ? "Stop_" + (count + 1) : tg == "station" ? "Station_" + (count + 1) : tg + "_" + (count + 1));
                    c.sections.Add(new CoasterSection { kind = tg, label = label, first = k, last = e, stageSide = nd.stageSide, platformWidth = nd.platformWidth, noRoof = nd.noRoof || tg == "stop",
                        noPlatform = nd.noPlatform, boss = (nd.boss ?? "").Trim().ToLowerInvariant(), bossOffset = nd.bossOffset, bossAlong = nd.bossAlong,
                        bossFriendly = nd.bossFriendly, bossYaw = nd.bossYaw, hasBossPos = nd.bossPos != null && nd.bossPos.Length == 3 });
                    var added = c.sections[c.sections.Count - 1];
                    if (added.hasBossPos)
                    {
                        var bp = new Vector3(nd.bossPos[0], nd.bossPos[1], nd.bossPos[2]);
                        if (nd.bossPosRelative) bp.y += H(bp.x, bp.z);
                        added.bossPos = bp;
                    }
                    else if (nd.bossOnTrack > 0f && added.boss.Length > 0)
                    {
                        // standing on the rails ahead of the stop, facing back along the track at the train
                        int ib = Mathf.Min(c.n - 1, Idx(c, e) + Mathf.RoundToInt(nd.bossOnTrack / c.sp));
                        Vector3 back = -c.T[ib]; back.y = 0f;
                        added.hasBossPos = true;
                        added.bossPos = c.P[ib] + Vector3.up * 0.12f;
                        added.bossYaw = back.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(back.normalized).eulerAngles.y : 0f;
                    }
                }
                k = e + 1;
            }
        }

        static int stallCount;

        static void EstimateSpeeds(CoasterData c)
        {
            var f = c.file;
            int[] runLen, runPos;
            TagRuns(c, out runLen, out runPos);
            float vPrev = f.stationSpeed, runEntry = f.stationSpeed;
            stallCount = 0;
            float firstStallS = -1f;
            for (int k = 0; k < c.n; k++)
            {
                int i = Idx(c, k), ip = Idx(c, k - 1);
                string tg = c.tag[i];
                var nd = f.nodes[c.nodeOf[i]];
                float v;
                if (tg == "station" || tg == "hidden") v = f.stationSpeed;       // hidden: the train is moved across, no physics
                else if (tg == "lift") v = f.liftSpeed;
                else if (tg == "stop") v = f.stopSpeed;
                else if (tg == "launch" || tg == "brake")
                {
                    if (runPos[k] == 0) runEntry = vPrev;
                    float target;
                    if (tg == "launch") target = nd.speed > 0f ? nd.speed : f.launchSpeed;
                    else
                    {
                        string nextTag = c.tag[Idx(c, k - runPos[k] + runLen[k])];
                        target = nd.speed > 0f ? nd.speed : nextTag == "stop" ? f.stopSpeed : f.stationSpeed;
                        if (runPos[k] == 0 && runEntry < target) Log("  WARN coaster: train reaches the brakes at s=" + (i * c.sp).ToString("F0") + " at only " + runEntry.ToString("F1") + " m/s");
                    }
                    float frac = (runPos[k] + 1f) / runLen[k];
                    float v2 = Mathf.Lerp(runEntry * runEntry, target * target, frac);
                    // a launch also has to carry the train up any slope inside it
                    v = Mathf.Sqrt(Mathf.Max(0.25f, v2));
                }
                else
                {
                    float v2 = vPrev * vPrev - 2f * Gravity * (c.P[i].y - c.P[ip].y)
                               - 2f * (Gravity * f.rollingFriction + f.airDrag * vPrev * vPrev) * c.sp;
                    if (v2 < 0.25f)
                    {
                        if (stallCount == 0) firstStallS = i * c.sp;
                        stallCount++;
                        v2 = 0.25f;
                    }
                    v = Mathf.Sqrt(v2);
                }
                c.v[i] = v;
                vPrev = v;
            }
            if (stallCount > 0) Log("  WARN coaster: train would stall (speed ~0) on " + stallCount + " samples, first at s=" + firstStallS.ToString("F0") + " m");
        }

        static float SmoothStep01(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>Target bank angle per sample (degrees, positive = roll right).</summary>
        static float[] BankTargets(CoasterData c, float[] nodeS)
        {
            var f = c.file;
            int n = c.n, m = f.nodes.Length;
            var bank = new float[n];
            if (!f.autoBank)
            {
                for (int i = 0; i < n; i++)
                {
                    int j = c.nodeOf[i];
                    int j1 = c.closed ? (j + 1) % m : Mathf.Min(j + 1, m - 1);
                    float s0 = nodeS[j], s1 = nodeS[j + 1];
                    float t = s1 > s0 ? (i * c.sp - s0) / (s1 - s0) : 0f;
                    bank[i] = Mathf.Lerp(f.nodes[j].bank, f.nodes[j1].bank, SmoothStep01(t));
                }
                return bank;
            }
            // automatic: zero lateral force at the estimated speed, from horizontal curvature.
            // Only upright samples are meaningful (loops/steep parts are bridged later by ComputeFrames),
            // so the others are excluded from the smoothing average.
            var eligible = new bool[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 a = c.P[Prev(c, Prev(c, i))], b = c.P[i], e = c.P[Next(c, Next(c, i))];
                Vector3 ta = new Vector3(b.x - a.x, 0, b.z - a.z), tb = new Vector3(e.x - b.x, 0, e.z - b.z);
                float la = ta.magnitude, lb = tb.magnitude;
                string tg = c.tag[i];
                eligible[i] = tg != "loop" && Mathf.Abs(c.T[i].y) < 0.85f;
                if (la < 1e-3f || lb < 1e-3f || tg == "station" || tg == "stop") { bank[i] = 0f; continue; }
                ta /= la; tb /= lb;
                if ((ta + tb).sqrMagnitude < 1e-6f) { eligible[i] = false; continue; }
                Vector3 kh = (tb - ta) / (0.5f * (la + lb));
                Vector3 right = Vector3.Cross(Vector3.up, (ta + tb).normalized);
                float sign = Mathf.Sign(Vector3.Dot(kh, right));
                // banked about the (pitched) tangent: tan(phi) = v^2 cos(pitch) kappa_h / g
                float cp = Mathf.Sqrt(Mathf.Max(0f, 1f - c.T[i].y * c.T[i].y));
                float ang = Mathf.Atan(c.v[i] * c.v[i] * cp * kh.magnitude / Gravity) * Mathf.Rad2Deg;
                bank[i] = Mathf.Clamp(sign * ang, -f.maxAutoBank, f.maxAutoBank);
            }
            int win = Mathf.Max(1, Mathf.RoundToInt(5f / c.sp));
            for (int pass = 0; pass < 2; pass++)
            {
                var tmp = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float sum = 0f; int cnt = 0;
                    for (int k = -win; k <= win; k++)
                    {
                        int j = i + k;
                        if (c.closed) j = (j + n) % n; else if (j < 0 || j >= n) continue;
                        if (!eligible[j]) continue;
                        sum += bank[j]; cnt++;
                    }
                    tmp[i] = cnt > 0 ? sum / cnt : 0f;
                }
                bank = tmp;
            }
            return bank;
        }

        static void ComputeFrames(CoasterData c, float[] bank)
        {
            int n = c.n;
            // anchors: upright, not steep, not in a loop - their roll is known (bank target)
            Func<int, bool> isAnchor = i => c.tag[i] != "loop" && Mathf.Abs(c.T[i].y) < 0.85f;
            Func<int, Vector3> want = i => Quaternion.AngleAxis(-bank[i], c.T[i]) * FlatUp(c.T[i]);
            var U = new Vector3[n];
            var corr = new float[n];
            var anchor = new bool[n];

            if (!c.closed)
            {
                // one-way: transport outward from the first anchor in both directions; index order = path order
                int a0 = -1;
                for (int i = 0; i < n; i++) if (isAnchor(i)) { a0 = i; break; }
                if (a0 < 0) throw new Exception("coaster: no upright section found - check the track file");
                U[a0] = FlatUp(c.T[a0]);
                for (int i = a0; i < n - 1; i++) U[i + 1] = Transport(c.P[i], c.P[i + 1], c.T[i], c.T[i + 1], U[i]);
                for (int i = a0; i > 0; i--) U[i - 1] = Transport(c.P[i], c.P[i - 1], c.T[i], c.T[i - 1], U[i]);
                int first = -1, lastA = -1;
                float last = 0f;
                for (int i = 0; i < n; i++)
                {
                    anchor[i] = isAnchor(i);
                    if (!anchor[i]) continue;
                    float raw = Vector3.SignedAngle(U[i], want(i), c.T[i]);
                    last = first < 0 ? raw : last + Mathf.DeltaAngle(last, raw);
                    if (first < 0) first = i;
                    corr[i] = last;
                    lastA = i;
                }
                for (int i = 0; i < n; i++)
                {
                    if (anchor[i]) continue;
                    if (i < first) { corr[i] = corr[first]; continue; }
                    if (i > lastA) { corr[i] = corr[lastA]; continue; }
                    int a = i - 1; while (!anchor[a]) a--;
                    int b = i + 1; while (!anchor[b]) b++;
                    float cb = corr[a] + Mathf.DeltaAngle(corr[a], corr[b]);
                    corr[i] = Mathf.Lerp(corr[a], cb, SmoothStep01((i - a) / (float)(b - a)));
                }
                for (int i = 0; i < n; i++) SetFrame(c, i, corr[i], U[i]);
                return;
            }

            // circuit: local iteration starts at an anchor so the open end of the transported frame (the seam)
            // always lies between two anchors and no interpolated gap crosses it.
            int k0 = -1;
            for (int k = 0; k < n; k++) if (isAnchor(Idx(c, k))) { k0 = k; break; }
            if (k0 < 0) throw new Exception("coaster: no upright section found - check the track file");
            Func<int, int> K = k => Idx(c, k0 + k);
            int i0 = K(0);
            U[i0] = FlatUp(c.T[i0]);
            for (int k = 0; k < n - 1; k++)
            {
                int a = K(k), b = K(k + 1);
                U[b] = Transport(c.P[a], c.P[b], c.T[a], c.T[b], U[a]);
            }
            float lastC = 0f;
            bool any = false;
            for (int k = 0; k < n; k++)
            {
                int i = K(k);
                anchor[k] = isAnchor(i);
                if (!anchor[k]) continue;
                float raw = Vector3.SignedAngle(U[i], want(i), c.T[i]);
                lastC = !any ? raw : lastC + Mathf.DeltaAngle(lastC, raw);
                any = true;
                corr[k] = lastC;
            }
            for (int k = 0; k < n; k++)
            {
                if (anchor[k]) continue;
                int a = k - 1; while (!anchor[a]) a--;
                int b = k + 1; while (b < n && !anchor[b]) b++;
                float ca = corr[a];
                float cb;
                if (b < n) cb = corr[b];
                else
                {
                    // trailing gap: measure the start anchor against the frame transported past the seam
                    int il = K(n - 1), ist = K(0);
                    Vector3 uSeam = Transport(c.P[il], c.P[ist], c.T[il], c.T[ist], U[il]);
                    cb = Vector3.SignedAngle(uSeam, want(ist), c.T[ist]);
                }
                cb = ca + Mathf.DeltaAngle(ca, cb);
                corr[k] = Mathf.Lerp(ca, cb, SmoothStep01((k - a) / (float)(b - a)));
            }
            for (int k = 0; k < n; k++) { int i = K(k); SetFrame(c, i, corr[k], U[i]); }
        }

        static void SetFrame(CoasterData c, int i, float corrDeg, Vector3 u)
        {
            Vector3 nn = Quaternion.AngleAxis(corrDeg, c.T[i]) * u;
            nn = (nn - c.T[i] * Vector3.Dot(nn, c.T[i])).normalized;
            c.N[i] = nn;
            c.Rt[i] = Vector3.Cross(nn, c.T[i]).normalized;
        }

        // ------------------------------------------------------------------ ground helpers
        const float PlazaDeckR = 22.7f;
        static float PlazaDeckTop { get { return PlazaY + 0.55f; } }

        static bool OverWater(float x, float z, float margin) { return LakeSDF(x, z) < margin; }

        /// <summary>Ground under (x, z) for supports, platforms and clearance. fromY: only surfaces below this height
        /// count (Snow Ridge: the tunnel floor under a track point inside the ridge, not the ridge's top).</summary>
        static float CoasterGround(float x, float z, float fromY = float.MaxValue)
        {
            if (fromY < float.MaxValue)
            {
                float mf = MineFloorBelow(x, z, fromY);   // WFT: L3 v3 - in the mine the floor is the cave's, under the terrain
                if (!float.IsNaN(mf)) return mf;
            }
            float g = H(x, z);
            if (SnowRidge) g = Mathf.Max(g, SnowRidgeGround(x, z, fromY));
            if (!UseExternalCastle) g = Mathf.Max(g, CastleBaseTop(x, z)); // castle terraces + grand stairs (supports stand on the steps)
            if (Mathf.Abs(x - HouseC.x) <= HouseW * 0.5f && Mathf.Abs(z - HouseC.y) <= HouseD * 0.5f) g = Mathf.Max(g, PlazaY + 0.55f + HouseBase); // kitchen floor inside the villa
            if (Vector2.Distance(new Vector2(x, z), PlazaC) < PlazaDeckR) g = Mathf.Max(g, PlazaDeckTop);
            if (LakeSDF(x, z) < 0f) g = Mathf.Max(g, 0f);
            return g;
        }

        static bool IsPlatformTag(string tg) { return tg == "station" || tg == "stop"; }

        // ------------------------------------------------------------------ build
        static void BuildCoaster(Transform parent)
        {
            var c = coaster;
            BuildCoasterTrackMeshes(c, parent);
            BuildCoasterSupports(c, parent);
            foreach (var s in c.sections)
            {
                if (IsPlatformTag(s.kind) && !s.noPlatform) BuildCoasterPlatform(c, s, parent);
                if (s.hasBossPos) { s.stageCentre = s.bossPos; continue; }   // the boss stands somewhere else (kitchen, maze, cake)
                // boss station without a stage (e.g. the kitchen): the boss stands on the floor beside the track
                if (s.boss.Length > 0 && s.stageCentre == Vector3.zero)
                {
                    int im = Mathf.Clamp(Idx(c, (s.first + s.last) / 2 + Mathf.RoundToInt(s.bossAlong / c.sp)), 0, c.n - 1);
                    Vector3 side = new Vector3(c.Rt[im].x, 0f, c.Rt[im].z).normalized;
                    float off = s.bossOffset > 0.1f ? s.bossOffset : 3f;
                    if (s.deckOuter > 0f) off = Mathf.Max(off, s.deckOuter + 1.5f);      // there is a platform: stand on the ground beyond it
                    Vector3 bp = c.P[im] + side * (Mathf.Sign(Mathf.Approximately(s.stageSide, 0f) ? 1f : s.stageSide) * off);
                    s.stageCentre = new Vector3(bp.x, CoasterGround(bp.x, bp.z), bp.z);
                    Log("  coaster " + s.kind + " '" + s.label + "': no platform, boss '" + s.boss + "' at " + s.stageCentre.ToString("F1"));
                }
            }
            var ride = c.file.placeholderTrain ? BuildPlaceholderTrain(c, parent) : null;
            BuildCoasterDiamonds(c, parent);
            var data = parent.gameObject.AddComponent<CoasterTrack>();
            data.sourceFile = CoasterJsonPath;
            data.closedLoop = c.closed;
            data.spacing = c.sp;
            data.length = c.length;
            for (int i = 0; i < c.n; i++) { data.points.Add(c.P[i]); data.ups.Add(c.N[i]); data.speeds.Add(c.v[i]); }
            foreach (var s in c.sections)
            {
                var sec = new CoasterTrack.Section
                {
                    kind = s.kind, label = s.label, boss = s.boss,
                    start = Idx(c, s.first) * c.sp, end = Idx(c, s.last) * c.sp,
                    stagePosition = s.stageCentre
                };
                data.sections.Add(sec);
                if (s.kind == "station" && data.stationEnd <= 0f) { data.stationStart = sec.start; data.stationEnd = sec.end; }
                if (s.kind == "lift" && data.liftEnd <= 0f) { data.liftStart = sec.start; data.liftEnd = sec.end; }
                if (s.kind == "brake" && data.brakeEnd <= 0f) { data.brakeStart = sec.start; data.brakeEnd = sec.end; }
            }
            if (ride != null) { ride.track = data; ride.Park(); }   // park the cars in the first station
            PlaceBosses(parent);
            BuildDigiPhantTrain(c, parent, data);   // the team's DigiPhant train replaces the placeholder when its prefab exists
            CoasterSelfChecks(c);
        }

        static void SweepTube(MeshBuilder mb, int sub, CoasterData c, int a, int b, float offR, float offN, float radius, int sides)
        {
            int count = b - a + 1;
            var start = new int[count];
            var centres = new Vector3[count];
            for (int k = 0; k < count; k++)
            {
                int i = (a + k) % c.n;
                Vector3 ctr = c.P[i] + c.Rt[i] * offR + c.N[i] * offN;
                centres[k] = ctr;
                start[k] = mb.verts.Count;
                for (int j = 0; j < sides; j++)
                {
                    float ang = j * Mathf.PI * 2f / sides;
                    mb.V(ctr + (Mathf.Cos(ang) * c.Rt[i] + Mathf.Sin(ang) * c.N[i]) * radius);
                }
            }
            for (int k = 0; k < count - 1; k++)
            {
                Vector3 mid = (centres[k] + centres[k + 1]) * 0.5f;
                for (int j = 0; j < sides; j++)
                {
                    int j1 = (j + 1) % sides;
                    int p = start[k] + j, q = start[k] + j1, r = start[k + 1] + j1, s = start[k + 1] + j;
                    mb.TriOutward(sub, p, q, r, mid);
                    mb.TriOutward(sub, p, r, s, mid);
                }
            }
        }

        static void BuildCoasterTrackMeshes(CoasterData c, Transform parent, string prefix = "Coaster")
        {
            float g2 = c.file.gauge * 0.5f;
            int chunk = Mathf.Max(20, Mathf.RoundToInt(100f / c.sp));
            int tieEvery = Mathf.Max(1, Mathf.RoundToInt(1.6f / c.sp));
            int srTieEvery = Mathf.Max(1, Mathf.RoundToInt(1.0f / c.sp));
            int ringEvery = Mathf.Max(1, Mathf.RoundToInt(8f / c.sp));
            int bulbEvery = Mathf.Max(1, Mathf.RoundToInt(2.4f / c.sp));
            int finEvery = Mathf.Max(1, Mathf.RoundToInt(1.0f / c.sp));
            int chunks = 0, tris = 0;
            int endIdx = c.closed ? c.n : c.n - 1; // one-way track: last sample is the end, no wrap
            // visible runs (a hidden walk span splits a one-way track into pieces, each with an end cap and a buffer stop)
            var runs = new List<Vector2Int>();
            // L2 v3: the closed walk span is built too (the track runs on into the misty forest, rails + supports); it
            // stays "hidden" for the ride (never driven: the train is moved across) and gets no buffer stop: the level's
            // TRACK CLOSED barrier marks where the ride ends
            runs.Add(new Vector2Int(0, endIdx));
            foreach (var run in runs)
            for (int a = run.x; a < run.y; a += chunk)
            {
                int b = Mathf.Min(a + chunk, run.y); // inclusive end; on a circuit index n wraps to 0 so chunks join
                var mb = new MeshBuilder(5); // rail, spine, ties, gold, glow
                SweepTube(mb, 0, c, a, b, -g2, 0f, RailR, 8);
                SweepTube(mb, 0, c, a, b, g2, 0f, RailR, 8);
                SweepTube(mb, 1, c, a, b, 0f, -SpineDrop, SpineR, 10);
                for (int i = a; i < b; i++)
                {
                    Vector3 spine = c.P[i] - c.N[i] * SpineDrop;
                    string tg = c.tag[i];
                    if (SnowRidge)
                    {
                        // Snow Ridge: flat timber cross ties under both rails every ~1 m, resting on the spine
                        if (i % srTieEvery == 0)
                        {
                            mb.Push(Matrix4x4.TRS(c.P[i] - c.N[i] * 0.2f, Quaternion.LookRotation(c.T[i], c.N[i]), Vector3.one));
                            mb.Box(2, Vector3.zero, new Vector3(c.file.gauge + 0.36f, 0.24f, 0.17f));
                            mb.Pop();
                        }
                    }
                    else if (i % tieEvery == 0)
                        foreach (float side in new[] { -1f, 1f })
                            mb.Tube(2, new[] { c.P[i] + c.Rt[i] * side * g2, spine + c.Rt[i] * side * 0.1f }, 0.05f, 5);
                    if (i % ringEvery == 0 && (c.closed || i > 0))
                        mb.Tube(3, new[] { spine - c.T[i] * 0.09f, spine + c.T[i] * 0.09f }, SpineR + 0.05f, 10);
                    if ((tg == "lift" || tg == "launch") && i % bulbEvery == 0)
                        foreach (float side in new[] { -1f, 1f })
                            mb.Sphere(4, c.P[i] + c.Rt[i] * side * (g2 + 0.2f) - c.N[i] * 0.05f, Vector3.one * 0.075f, 0);
                    if (tg == "launch" && i % finEvery == 0)
                    {
                        // magnetic launch fins between the rails (gold plates standing on the spine)
                        mb.Push(Matrix4x4.TRS(c.P[i] - c.N[i] * 0.22f, Quaternion.LookRotation(c.T[i], c.N[i]), Vector3.one));
                        mb.Box(3, Vector3.zero, new Vector3(0.06f, 0.42f, 0.7f));
                        mb.Pop();
                    }
                }
                if (!c.closed && a == run.x)
                {
                    // start of a one-way track (e.g. at the foot of the villa stairs): round gold caps close the rail and spine tubes
                    foreach (float side in new[] { -1f, 1f }) mb.Sphere(3, c.P[a] + c.Rt[a] * side * g2, Vector3.one * (RailR * 1.15f), 1);
                    mb.Sphere(3, c.P[a] - c.N[a] * SpineDrop, Vector3.one * (SpineR * 1.05f), 1);
                }
                if (!c.closed && b == run.y)
                {
                    // buffer stop at the end of a one-way track (and where the rails end at a hidden walk span)
                    int e = run.y;
                    mb.Push(Matrix4x4.TRS(c.P[e] + c.T[e] * 0.6f - c.N[e] * 0.1f, Quaternion.LookRotation(c.T[e], c.N[e]), Vector3.one));
                    mb.Box(2, new Vector3(0, 0f, 0.3f), new Vector3(c.file.gauge + 0.8f, 1.1f, 0.6f));
                    mb.Box(3, new Vector3(0, 0.62f, 0.3f), new Vector3(c.file.gauge + 0.9f, 0.14f, 0.7f));
                    // warm lamps on the track's real end; plain gold knobs where the rails stop at a walk span (the forest has no lamps)
                    foreach (float side in new[] { -1f, 1f }) mb.Sphere(e < c.n - 1 ? 3 : 4, new Vector3(side * 0.45f, 0.2f, -0.05f), Vector3.one * 0.16f, 1);
                    mb.Pop();
                }
                var go = SceneMesh(prefix + "_Track_" + chunks.ToString("00"), parent, mb, "M_TrackRail", "M_TrackSpine", "M_TrackTie", "M_Gold", "M_GlowWarm");
                tris += go.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;
                chunks++;
            }
            Log("  coaster track: " + chunks + " mesh chunks, " + tris + " triangles");
        }

        static void BuildCoasterSupports(CoasterData c, Transform parent, string prefix = "Coaster")
        {
            var root = Group("Supports", parent);
            int every = Mathf.Max(1, Mathf.RoundToInt(c.file.supportSpacing / c.sp));
            int platformEvery = Mathf.Max(1, Mathf.RoundToInt(3f / c.sp));
            int chunk = Mathf.Max(20, Mathf.RoundToInt(100f / c.sp));
            int placed = 0, skipWater = 0, skipPath = 0, skipInverted = 0, skipUnder = 0, skipLow = 0, skipKeepOut = 0, nudged = 0;
            int guardSamples = Mathf.RoundToInt(6f / c.sp);
            float lastSupportS = -1f, maxGap = 0f;
            MeshBuilder mb = null;
            int curChunk = -1, meshIdx = 0;
            Action flush = () =>
            {
                if (mb != null && mb.verts.Count > 0)
                {
                    SceneMesh(prefix + "_Supports_" + meshIdx.ToString("00"), root, mb, "M_Support", "M_Gold");
                    meshIdx++;
                }
                mb = null;
            };
            int loopEvery = Mathf.Max(1, Mathf.RoundToInt(6f / c.sp));
            int loopLegs = 0, legsInTrainPath = 0, trestles = 0;
            for (int i = 0; i < c.n; i++)
            {
                bool platform = IsPlatformTag(c.tag[i]);
                bool loopTag = c.tag[i] == "loop";
                // a one-way track that starts in a station: the first column stands 0.5 m in from the open end, so its
                // footing stays clear of whatever the track starts against (the first step of the villa stairs)
                int phase = !c.closed && platform && i < platformEvery ? Mathf.Max(1, Mathf.RoundToInt(0.5f / c.sp)) : 0;
                if ((i - phase) % (platform ? platformEvery : loopTag ? loopEvery : every) != 0) continue;
                if (i / chunk != curChunk) { flush(); curChunk = i / chunk; }
                if (loopTag || c.N[i].y < 0.05f) // only truly vertical/inverted track; steep banks still get columns
                {
                    // inverted / vertical track: A-frame of two legs splayed sideways (out of the loop plane)
                    Vector3 attach = c.P[i] - c.N[i] * SpineDrop;
                    Vector3 side = new Vector3(c.Rt[i].x, 0f, c.Rt[i].z);
                    float hh = attach.y - CoasterGround(attach.x, attach.z);
                    if (loopTag && hh > 3f && side.sqrMagnitude > 0.04f)
                    {
                        side.Normalize();
                        if (mb == null) mb = new MeshBuilder(2);
                        float lr = Mathf.Min(0.42f, 0.16f + 0.008f * hh);
                        foreach (float sg in new[] { -1f, 1f })
                        {
                            Vector3 fxz = attach + side * sg * Mathf.Max(3f, hh * 0.45f);
                            if (OverWater(fxz.x, fxz.z, 1f)) continue;
                            Vector3 foot = new Vector3(fxz.x, CoasterGround(fxz.x, fxz.z) - 0.2f, fxz.z);
                            if (LegHitsTrack(c, i, foot, attach - (attach - foot).normalized * 1.2f, guardSamples)) continue;
                            if (LegHitsTrainEnvelope(c, foot, attach, lr, true, true)) { legsInTrainPath++; continue; }   // inverted track: the leg would cross the riders' space (or the rails next to the loop)
                            mb.Tube(0, new[] { foot, attach }, lr, 8);
                            mb.Push(foot, Quaternion.identity, Vector3.one);
                            mb.LatheHard(0, new[] { V2(lr * 2.2f, -0.3f), V2(lr * 2.2f, 0.45f), V2(lr * 1.2f, 0.6f) }, 8, false, true);
                            mb.Pop();
                            loopLegs++;
                        }
                        mb.Sphere(1, attach, Vector3.one * (SpineR + 0.08f), 1); // gold joint where the legs meet the spine
                    }
                    else skipInverted++;
                    continue;
                }
                // footings must not land on the villa's front steps / in its doorways or on the plaza arch's pillars:
                // slide the column up to 2 m along the track to a free spot, or leave it out
                int k = -1;
                for (int tryN = 0; tryN <= 8 && k < 0; tryN++)
                {
                    int cand = i + ((tryN & 1) == 0 ? tryN / 2 : -(tryN + 1) / 2);
                    if (cand < 0 || cand >= c.n || IsPlatformTag(c.tag[cand]) != platform) continue;
                    Vector3 tp = c.P[cand] - c.N[cand] * SpineDrop;
                    float hc = tp.y - CoasterGround(tp.x, tp.z, tp.y);
                    if (!SupportKeepOut(new Vector2(tp.x, tp.z), Mathf.Min(0.6f, 0.2f + 0.0075f * hc) * 2.3f)) k = cand;
                }
                if (k < 0) { skipKeepOut++; continue; }
                if (k != i) nudged++;
                Vector3 top = c.P[k] - c.N[k] * SpineDrop;
                if (OverWater(top.x, top.z, 1.5f)) { skipWater++; continue; }
                var xz = new Vector2(top.x, top.z);
                if (DistPath(footpath, xz, false) < 2.4f || (Mathf.Abs(top.x - BridgePos.x) < 15f && Mathf.Abs(top.z - BridgePos.z) < 4.5f)) { skipPath++; continue; }
                float gy = CoasterGround(top.x, top.z, top.y);
                float h = top.y - gy;
                if (h < 0.25f) { skipLow++; continue; }
                bool blocked = false;
                for (int j = 0; j < c.n && !blocked; j++)
                {
                    int di = Mathf.Abs(k - j);
                    if (c.closed) di = Mathf.Min(di, c.n - di);
                    if (di < guardSamples) continue;
                    Vector3 q = c.P[j];
                    float d2 = new Vector2(q.x - top.x, q.z - top.z).sqrMagnitude;
                    // another part of the track below this column, or a platform/canopy under it
                    if (q.y < top.y - 0.6f && q.y > gy - 0.5f && d2 < 2.2f * 2.2f) blocked = true;
                    else if (!platform && IsPlatformTag(c.tag[j]) && q.y < top.y && d2 < 5.5f * 5.5f) blocked = true;
                }
                if (blocked) { skipUnder++; continue; }
                if (mb == null) mb = new MeshBuilder(2);
                if (SnowRidge)
                {
                    // Snow Ridge: two-post timber trestle (posts, cap beam, X braces) like the Blender mine ride
                    // where both posts can't stand (spiral coils, steps, doors) the classic single column is used instead
                    if (BuildTrestle(mb, c, k, top, gy, guardSamples))
                    {
                        placed++; trestles++;
                        float sT = k * c.sp;
                        if (lastSupportS >= 0f && !platform) maxGap = Mathf.Max(maxGap, sT - lastSupportS);
                        lastSupportS = sT;
                        continue;
                    }
                }
                float r = Mathf.Min(0.6f, 0.2f + 0.0075f * h);
                mb.Push(new Vector3(top.x, gy, top.z), Quaternion.identity, Vector3.one);
                mb.LatheHard(0, new[] { V2(r * 2.3f, -0.5f), V2(r * 2.3f, 0.25f), V2(r * 1.35f, 0.45f) }, 10, false, true);
                // shaft stops just under the spine and narrows into a saddle so thick columns don't poke through it
                float shaftTop = Mathf.Max(0.45f, h - SpineR * 0.8f);
                mb.Lathe(0, new[] { V2(r, 0.4f), V2(r, shaftTop) }, 10, false, true);
                if (h > shaftTop + 0.01f) mb.LatheHard(0, new[] { V2(r, shaftTop), V2(Mathf.Min(r, SpineR * 0.9f), h) }, 10, false, true);
                if (h > 1.6f) mb.LatheHard(1, new[] { V2(r, h - 0.9f), V2(r * 1.32f, h - 0.82f), V2(r * 1.32f, h - 0.55f), V2(r, h - 0.47f) }, 10);
                mb.Pop();
                if (h > 16f)
                {
                    // splayed side legs for tall columns
                    Vector3 side = new Vector3(c.Rt[k].x, 0f, c.Rt[k].z);
                    if (side.sqrMagnitude > 1e-4f)
                    {
                        side.Normalize();
                        Vector3 knee = new Vector3(top.x, gy + h * 0.62f, top.z);
                        foreach (float sg in new[] { -1f, 1f })
                        {
                            Vector3 footXZ = new Vector3(top.x, 0, top.z) + side * sg * h * 0.2f;
                            if (OverWater(footXZ.x, footXZ.z, 1f)) continue;
                            Vector3 foot = new Vector3(footXZ.x, CoasterGround(footXZ.x, footXZ.z) - 0.2f, footXZ.z);
                            if (LegHitsTrack(c, k, foot, knee, guardSamples) || SupportKeepOut(new Vector2(foot.x, foot.z), r * 1.6f)) continue;
                            if (LegHitsTrainEnvelope(c, foot, knee, r * 0.65f, true, false)) { legsInTrainPath++; continue; }
                            mb.Tube(0, new[] { foot, knee }, r * 0.65f, 8);
                            mb.Push(foot, Quaternion.identity, Vector3.one);
                            mb.LatheHard(0, new[] { V2(r * 1.6f, -0.3f), V2(r * 1.6f, 0.45f), V2(r * 0.9f, 0.6f) }, 8, false, true);
                            mb.Pop();
                        }
                    }
                }
                placed++;
                float s = k * c.sp;
                if (lastSupportS >= 0f && !platform) maxGap = Mathf.Max(maxGap, s - lastSupportS);
                lastSupportS = s;
            }
            flush();
            Log("  coaster supports: " + placed + " placed + " + loopLegs + " loop legs (" + legsInTrainPath + " legs left out: they crossed the train's space); skipped water " + skipWater + ", footpath/bridge " + skipPath +
                ", inverted/steep " + skipInverted + ", over other track/platform " + skipUnder + ", on ground " + skipLow +
                ", villa steps/doors or arch pillars " + skipKeepOut + " (" + nudged + " moved aside); longest gap " + maxGap.ToString("F0") + " m" +
                (SnowRidge ? "; " + trestles + " of them two-post trestles" : ""));
        }

        static float DistPointSeg3(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>True if a support footing (circle of radius footR) would stand on the villa's front steps, in its
        /// hall doorway / entrance vestibule / front door (the train drives through them at floor level), or on a pillar
        /// of the plaza's entrance arch. Keep in sync with BuildPalaceHouse (portico steps) and BuildEntranceArch.</summary>
        static bool SupportKeepOut(Vector2 xz, float footR)
        {
            float lx = xz.x - HouseC.x, lz = xz.y - HouseC.y;           // villa placed with rotation 0, front door at +z
            float wallIn = HouseD * 0.5f - InWallT, pavFront = HouseD * 0.5f + 1.3f + 0.3f;
            if (Mathf.Abs(lx) < 2.6f + footR && lz > wallIn - footR - 0.15f && lz < pavFront + footR) return true; // doorways + vestibule
            float steps0 = HouseD * 0.5f + 1.3f + 1.9f + 1.1f - 0.25f, steps1 = steps0 + 2f * 0.45f + 0.5f;
            if (Mathf.Abs(lx) < 3.8f + footR && lz > steps0 - footR && lz < steps1 + footR) return true;          // front steps
            foreach (float sx in new[] { -7.2f, 7.2f })                                                          // entrance arch pillars
                if (Vector2.Distance(xz, PlazaC + new Vector2(sx, 21.5f)) < 1.05f + footR + 0.1f) return true;
            return false;
        }

        /// <summary>True if a support leg (foot..top) would pass through another part of the track (train envelope)
        /// or stand on a station / boss platform.</summary>
        /// <summary>Space the train and its riders need around the track centre line: up to 2.4 m along the track's up
        /// vector (the DigiPhant giraffes' heads reach 2.1 m) and 0.95 m to each side (coaches are 1.55 m wide).</summary>
        const float TrainEnvelopeHeight = 2.4f, TrainEnvelopeHalfWidth = 0.95f;

        /// <summary>True when a support leg (tube a-b of the given radius) passes through the train's space anywhere along the
        /// track - e.g. the A-frame legs under the top of a loop, where "down" points into the inverted riders - or (checkTrack;
        /// bIsSpineJoint: b is where the leg meets the spine) through the track itself, rails, spine and the wheels
        /// under the coaches, anywhere except the leg's own joint: a loop leg can run along the steep loop exit and graze its
        /// rails a few metres later, closer than LegHitsTrack looks (found by the DigiPhant clearance sweep at s=493).</summary>
        static bool LegHitsTrainEnvelope(CoasterData c, Vector3 a, Vector3 b, float radius, bool checkTrack = false, bool bIsSpineJoint = false)
        {
            float structDown = SpineDrop + SpineR, structHalf = c.file.gauge * 0.5f + RailR + 0.12f;
            float len = Vector3.Distance(a, b);
            int steps = Mathf.Max(2, Mathf.CeilToInt(len / 0.2f));
            Vector3 mn = Vector3.Min(a, b) - Vector3.one * 3f, mx = Vector3.Max(a, b) + Vector3.one * 3f;
            for (int j = 0; j < c.n; j++)
            {
                Vector3 p = c.P[j];
                if (p.x < mn.x || p.y < mn.y || p.z < mn.z || p.x > mx.x || p.y > mx.y || p.z > mx.z) continue;
                for (int k = 0; k <= steps; k++)
                {
                    Vector3 q = Vector3.Lerp(a, b, k / (float)steps) - p;
                    if (Mathf.Abs(Vector3.Dot(q, c.T[j])) > c.sp * 0.5f + radius) continue;
                    float ln = Vector3.Dot(q, c.N[j]), lr = Vector3.Dot(q, c.Rt[j]);
                    if (ln > 0.1f - radius && ln < TrainEnvelopeHeight + radius && Mathf.Abs(lr) < TrainEnvelopeHalfWidth + radius) return true;
                    if (checkTrack && ln > -structDown - radius && ln < 0.1f + radius && Mathf.Abs(lr) < structHalf + radius &&
                        (!bIsSpineJoint || Vector3.Distance(q + p, b) > SpineR + radius + 0.6f)) return true;
                }
            }
            return false;
        }

        static bool LegHitsTrack(CoasterData c, int self, Vector3 foot, Vector3 top, int guardSamples)
        {
            float clear = c.file.gauge * 0.5f + RailR + 1.4f;
            for (int j = 0; j < c.n; j += 2)
            {
                int di = Mathf.Abs(self - j);
                if (c.closed) di = Mathf.Min(di, c.n - di);
                if (di < guardSamples) continue;
                Vector3 q = c.P[j];
                if (DistPointSeg3(q, foot, top) < clear) return true;
                if (IsPlatformTag(c.tag[j]) && new Vector2(q.x - foot.x, q.z - foot.z).sqrMagnitude < 5.5f * 5.5f) return true;
            }
            return false;
        }

        /// <summary>Last iteration index of a platform section, excluding the trailing spline segment that leads
        /// into the next (differently tagged) node - that segment may already curve or climb.</summary>
        static int PlatformLast(CoasterData c, CoasterSection sec)
        {
            int m = c.file.nodes.Length;
            int last = sec.last;
            while (last > sec.first)
            {
                int i = Idx(c, last);
                int nextNode = c.closed ? (c.nodeOf[i] + 1) % m : Mathf.Min(c.nodeOf[i] + 1, m - 1);
                if (c.file.nodes[nextNode].tag == sec.kind) break;
                last--;
            }
            return last - sec.first >= 8 ? last : sec.last;
        }

        /// <summary>Station (canopy, both sides) or boss stop (open platforms + boss stage + reserved marker).</summary>
        static void BuildCoasterPlatform(CoasterData c, CoasterSection sec, Transform parent)
        {
            int platLast = PlatformLast(c, sec);
            int ia = Idx(c, sec.first), ib = Idx(c, platLast);
            if (platLast - sec.first < 4) { Log("  WARN coaster: " + sec.label + " section too short, no platform built"); return; }
            bool stop = sec.kind == "stop";
            Vector3 a = c.P[ia], b = c.P[ib];
            Vector3 dir = new Vector3(b.x - a.x, 0, b.z - a.z);
            float len = dir.magnitude;
            dir /= Mathf.Max(1e-4f, len);
            float trackY = (a.y + b.y) * 0.5f;
            Vector3 mid = new Vector3((a.x + b.x) * 0.5f, 0f, (a.z + b.z) * 0.5f);
            float floorY = Mathf.Min(CoasterGround(a.x, a.z), CoasterGround(b.x, b.z), CoasterGround(mid.x, mid.z)) - 0.15f;
            float g2 = c.file.gauge * 0.5f;
            float pw = sec.platformWidth > 0.1f ? sec.platformWidth : stop ? 2.2f : 3.2f; // platform width per side
            float deckTop = trackY - 0.45f;
            float inner = g2 + 0.45f;            // gap between rail and platform edge
            float colX = inner + pw - 0.45f;
            sec.deckOuter = inner + pw;
            float roofW = colX + 0.75f, roofRise = 1.6f, colH = 4.1f;
            bool mistArrival = sec.label == "Station_MistDrop";
            float roofLen = Mathf.Max(6f, len - 10f);
            float roofCenter = 0f;
            if (mistArrival)
            {
                // Keep the entrance fixed and leave the engine nose past the platform at rest.
                const float deckExtension = 0.7f;
                float originalEntrance = -(roofLen + deckExtension) * 0.5f;
                mid += dir * (deckExtension * 0.5f);
                len += deckExtension;
                float farPortal = len * 0.5f + 0.18f;
                roofCenter = (originalEntrance + farPortal) * 0.5f;
                roofLen = farPortal - originalEntrance;
            }

            const float bearingInset = 0.34f; // keep each capital fully beneath the vault
            float columnSpan = roofLen * 0.5f - (mistArrival ? bearingInset : 0f);
            var mb = new MeshBuilder(7); // deck pink, cream, roof lavender, gold, glow, snow, deck lavender
            mb.Push(Matrix4x4.TRS(new Vector3(mid.x, 0f, mid.z), Quaternion.LookRotation(dir), Vector3.one));
            foreach (float sg in new[] { -1f, 1f })
            {
                float cx = sg * (inner + pw * 0.5f);
                float hgt = Mathf.Max(0.2f, deckTop - floorY);
                mb.Box(stop ? 6 : 0, new Vector3(cx, deckTop - hgt * 0.5f, 0f), new Vector3(pw, hgt, len + 1f));
                mb.Box(3, new Vector3(sg * (inner + 0.12f), deckTop + 0.012f, 0f), new Vector3(0.18f, 0.03f, len + 1f)); // gold safety edge
                if (sec.noRoof)
                {
                    // low gold-topped lamp posts instead of a canopy
                    int lamps = Mathf.Max(2, Mathf.RoundToInt(len / 7f) + 1);
                    if (stop && lamps % 2 == 1) lamps = Mathf.Max(2, lamps - 1);       // no post in the middle: it would stand between the riders and the boss
                    for (int k = 0; k < lamps; k++)
                    {
                        float z = Mathf.Lerp(-len * 0.5f + 1f, len * 0.5f - 1f, k / (float)(lamps - 1));
                        mb.Push(new Vector3(sg * (inner + pw - 0.3f), deckTop, z), Quaternion.identity, Vector3.one);
                        mb.LatheHard(1, new[] { V2(0.16f, 0f), V2(0.16f, 0.2f), V2(0.08f, 0.3f) }, 10, false, true);
                        mb.Lathe(1, new[] { V2(0.07f, 0.3f), V2(0.06f, 2.1f) }, 8, false, true);
                        mb.Sphere(4, new Vector3(0, 2.35f, 0), Vector3.one * 0.2f, 1);
                        mb.LatheHard(3, new[] { V2(0.24f, 2.5f), V2(0.05f, 2.75f) }, 8, true, false);
                        mb.Pop();
                    }
                    continue;
                }
                int cols = mistArrival ? 2 : Mathf.Max(2, Mathf.RoundToInt(roofLen / 6f) + 1);
                for (int k = 0; k < cols; k++)
                {
                    float z = roofCenter + Mathf.Lerp(-columnSpan, columnSpan, k / (float)(cols - 1));
                    mb.Push(new Vector3(sg * colX, deckTop, z), Quaternion.identity, Vector3.one);
                    mb.LatheHard(1, new[] { V2(0.32f, 0f), V2(0.32f, 0.3f), V2(0.2f, 0.42f) }, 12, false, true);
                    mb.Lathe(1, new[] { V2(0.17f, 0.42f), V2(0.15f, colH - 0.35f) }, 12);
                    mb.LatheHard(3, new[] { V2(0.15f, colH - 0.35f), V2(0.26f, colH - 0.12f), V2(0.26f, colH) }, 12, false, true);
                    mb.Pop();
                }
            }
            if (!sec.noRoof)
            {
                mb.Push(Vector3.forward * roofCenter, Quaternion.identity, Vector3.one);
                // barrel roof (outer lavender, inner cream) + snow + gold eaves + string lights
                int arc = 14;
                int lenSeg = Mathf.Max(2, Mathf.RoundToInt(roofLen / 2f));
                float baseY = deckTop + colH;
                Func<float, float, Vector3> roofPt = (u, z) =>
                {
                    float ang = Mathf.PI * u;
                    return new Vector3(-Mathf.Cos(ang) * roofW, baseY + Mathf.Sin(ang) * roofRise, z);
                };
                for (int i = 0; i < arc; i++)
                    for (int k = 0; k < lenSeg; k++)
                    {
                        float u0 = i / (float)arc, u1 = (i + 1) / (float)arc;
                        float z0 = Mathf.Lerp(-roofLen * 0.5f, roofLen * 0.5f, k / (float)lenSeg), z1 = Mathf.Lerp(-roofLen * 0.5f, roofLen * 0.5f, (k + 1) / (float)lenSeg);
                        Vector3 p00 = roofPt(u0, z0), p10 = roofPt(u1, z0), p11 = roofPt(u1, z1), p01 = roofPt(u0, z1);
                        Vector3 nOut = new Vector3(-Mathf.Cos(Mathf.PI * (u0 + u1) * 0.5f) / roofW, Mathf.Sin(Mathf.PI * (u0 + u1) * 0.5f) / roofRise, 0f).normalized;
                        mb.QuadFacing(2, p00, p10, p11, p01, nOut);
                        mb.QuadFacing(1, p00 - nOut * 0.06f, p10 - nOut * 0.06f, p11 - nOut * 0.06f, p01 - nOut * 0.06f, -nOut);
                        if (u0 >= 0.2f && u1 <= 0.8f)
                            mb.QuadFacing(5, p00 + nOut * 0.09f, p10 + nOut * 0.09f, p11 + nOut * 0.09f, p01 + nOut * 0.09f, nOut);
                    }
                foreach (float zEnd in new[] { -roofLen * 0.5f, roofLen * 0.5f })
                {
                    var outline = new List<Vector3>();
                    for (int i = 0; i <= arc; i++) outline.Add(roofPt(i / (float)arc, zEnd));
                    if (mistArrival && zEnd > 0f)
                    {
                        // An open gold rib frames the forest at the exit of the platform.
                        mb.Tube(3, outline, .13f, 10);
                        continue;
                    }
                    mb.Fan(2, new Vector3(0f, baseY, zEnd), outline, new Vector3(0, 0, Mathf.Sign(zEnd)));
                    mb.Fan(2, new Vector3(0f, baseY, zEnd), outline, new Vector3(0, 0, -Mathf.Sign(zEnd)));
                    mb.Star(4, new Vector3(0f, baseY + roofRise * 0.55f, zEnd + Mathf.Sign(zEnd) * 0.12f), Vector3.right, Vector3.up, Vector3.forward, 4, 0.55f, 0.14f, 0.1f);
                }
                foreach (float sg in new[] { -1f, 1f })
                {
                    mb.Tube(3, new[] { new Vector3(sg * roofW, baseY, -roofLen * 0.5f), new Vector3(sg * roofW, baseY, roofLen * 0.5f) }, 0.09f, 6);
                    StringLights(mb, 4, -1, new Vector3(sg * (roofW - 0.05f), baseY - 0.05f, -roofLen * 0.5f), new Vector3(sg * (roofW - 0.05f), baseY - 0.05f, roofLen * 0.5f), 0.35f, 0.9f, 0.08f);
                }
                if (mistArrival)
                {
                    foreach (float x in new[] { -colX, colX })
                        foreach (float z in new[] { -columnSpan, columnSpan })
                            AddMistRoofBearing(mb, x, z, baseY, roofPt, arc);
                    for (int i = 0; i < MistStationLights.LampCount; i++)
                    {
                        float z = MistStationLights.LampOffset(i, roofLen * .5f);
                        AddMistCeilingLantern(mb, new Vector3(0f, baseY + roofRise, z));
                    }
                }
                mb.Pop();
            }
            if (stop && Mathf.Abs(sec.stageSide) > 0.01f)
            {
                // round boss stage beside the stop (the boss itself is added in a later phase).
                // On sloped ground the top sits on the highest rim point and the skirt reaches the lowest one.
                float sg = Mathf.Sign(sec.stageSide);
                Quaternion rot = Quaternion.LookRotation(dir);
                Vector3 local = new Vector3(sg * StageOffset, 0f, 0f);
                Vector3 world = new Vector3(mid.x, 0f, mid.z) + rot * local;
                float gMax = CoasterGround(world.x, world.z), gMin = gMax;
                for (int k = 0; k < 12; k++)
                {
                    float ang = k * Mathf.PI / 6f;
                    float gk = CoasterGround(world.x + Mathf.Cos(ang) * (StageR + 0.4f), world.z + Mathf.Sin(ang) * (StageR + 0.4f));
                    gMax = Mathf.Max(gMax, gk); gMin = Mathf.Min(gMin, gk);
                }
                float topY = gMax + 0.45f;
                sec.stageCentre = new Vector3(world.x, topY, world.z);
                Vector3 sl = new Vector3(local.x, topY, local.z);
                float skirt = gMin - 0.3f - topY; // relative to the stage top (negative)
                mb.Push(sl, Quaternion.identity, Vector3.one);
                mb.LatheHard(1, new[] { V2(StageR + 0.4f, skirt), V2(StageR + 0.4f, -0.25f), V2(StageR, -0.15f), V2(StageR, 0f) }, 48, false, false);
                mb.Lathe(0, new[] { V2(StageR, 0f), V2(0f, 0f) }, 48);
                mb.Lathe(6, new[] { V2(StageR * 0.72f, 0.02f), V2(StageR * 0.62f, 0.02f) }, 48);
                mb.Lathe(3, new[] { V2(StageR + 0.42f, -0.33f), V2(StageR + 0.42f, -0.21f) }, 48);
                var star = new List<Vector3>();
                for (int i = 0; i < 16; i++)
                {
                    float ang = i * Mathf.PI / 8f;
                    float rr = i % 2 == 0 ? StageR * 0.5f : StageR * 0.2f;
                    star.Add(new Vector3(Mathf.Cos(ang) * rr, 0.025f, Mathf.Sin(ang) * rr));
                }
                mb.Fan(3, new Vector3(0f, 0.025f, 0f), star, Vector3.up);
                mb.Pop();
                // walkway from the platform edge down (or up) to the stage: stepped slabs that reach the ground
                float walkFrom = inner + pw, walkTo = StageOffset - StageR;
                if (walkTo > walkFrom + 0.2f)
                {
                    const int stepsN = 4;
                    float stepW = (walkTo - walkFrom) / stepsN;
                    for (int k = 0; k < stepsN; k++)
                    {
                        float x0 = walkFrom + k * stepW, xm = x0 + stepW * 0.5f;
                        float tread = Mathf.Lerp(deckTop, topY, (k + 0.5f) / stepsN);
                        Vector3 wpos = new Vector3(mid.x, 0f, mid.z) + rot * new Vector3(sg * xm, 0f, 0f);
                        float gnd = CoasterGround(wpos.x, wpos.z) - 0.3f;
                        float hgt = Mathf.Max(0.15f, tread - gnd);
                        mb.Box(6, new Vector3(sg * xm, tread - hgt * 0.5f, 0f), new Vector3(stepW + 0.05f, hgt, 2.4f));
                    }
                }
            }
            mb.Pop();
            var go = SceneMesh("Coaster_" + sec.label, parent, mb, "M_StonePink", "M_StoneCream", "M_RoofLavender", "M_Gold", "M_GlowWarm", "M_SnowBright", "M_StoneLavender");
            if (mistArrival) go.AddComponent<MistStationLights>();
            if (sec.label == "Station_Villa" && sec.noRoof)
            {
                var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                FlattenVillaForecourt(mesh, mid.z, deckTop);
                EditorUtility.SetDirty(mesh);
            }
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            Log("  coaster " + sec.kind + " '" + sec.label + "': " + len.ToString("F0") + " m platform" + (sec.noRoof ? "" : ", roof " + roofLen.ToString("F0") + " m") +
                ", deck top y=" + deckTop.ToString("F2") + (stop && sec.stageCentre != Vector3.zero ? ", boss stage at " + sec.stageCentre.ToString("F0") : ""));
        }

        // Each bearing sits on a capital and follows the facets of the barrel vault above it.
        static void AddMistRoofBearing(MeshBuilder mb, float x, float z, float baseY,
            Func<float, float, Vector3> roofPt, int arc)
        {
            const float halfWidth = 0.30f, halfDepth = 0.26f;
            float bottom = baseY - 0.025f;
            mb.Box(3, new Vector3(x, baseY, z), new Vector3(0.64f, 0.09f, 0.56f));
            for (int i = 0; i < arc; i++)
            {
                Vector3 a = roofPt(i / (float)arc, z), b = roofPt((i + 1) / (float)arc, z);
                float left = Mathf.Max(x - halfWidth, a.x), right = Mathf.Min(x + halfWidth, b.x);
                if (right <= left) continue;
                // Seat the bearing inside the 6 cm roof lining.
                float ly = Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.x, b.x, left)) - 0.025f;
                float ry = Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.x, b.x, right)) - 0.025f;
                Vector3 lb = new Vector3(left, bottom, z - halfDepth), rb = new Vector3(right, bottom, z - halfDepth);
                Vector3 lt = new Vector3(left, ly, lb.z), rt = new Vector3(right, ry, rb.z);
                Vector3 depth = Vector3.forward * (2f * halfDepth);
                mb.QuadFacing(1, lb, rb, rt, lt, Vector3.back);
                mb.QuadFacing(1, lb + depth, lt + depth, rt + depth, rb + depth, Vector3.forward);
                mb.QuadFacing(1, lt, rt, rt + depth, lt + depth, Vector3.up);
                if (left == x - halfWidth) mb.QuadFacing(1, lb, lt, lt + depth, lb + depth, Vector3.left);
                if (right == x + halfWidth) mb.QuadFacing(1, rb, rb + depth, rt + depth, rt, Vector3.right);
            }
        }

        static void AddMistCeilingLantern(MeshBuilder mb, Vector3 crown)
        {
            mb.Push(crown, Quaternion.identity, Vector3.one);
            // A ceiling rose and short brass stem support a milk-glass railway pendant.
            mb.LatheHard(3, new[] { V2(.09f,-.18f), V2(.21f,-.12f), V2(.26f,-.08f), V2(.26f,-.035f) }, 24, true, true);
            mb.Lathe(3, new[] { V2(.045f,-.60f), V2(.045f,-.14f) }, 12, true, true);
            mb.Lathe(3, new[] { V2(.41f,-.74f), V2(.43f,-.70f), V2(.37f,-.66f), V2(.24f,-.63f), V2(.13f,-.55f), V2(.08f,-.51f) }, 28, true, true);
            mb.Lathe(4, new[] { V2(.06f,-1.09f), V2(.20f,-1.065f), V2(.31f,-1.00f), V2(.39f,-.90f), V2(.40f,-.80f), V2(.35f,-.735f) }, 28, true, true);
            mb.LatheHard(3, new[] { V2(.055f,-1.13f), V2(.095f,-1.09f), V2(.09f,-1.065f) }, 18, true, true);
            mb.Pop();
        }

        // The boarding gangway replaces the house-side lower deck. Reuse the
        // plaza paving and seat the original lamps directly on that surface.
        static bool FlattenVillaForecourt(Mesh mesh, float trackZ, float deckTop)
        {
            var vertices = mesh.vertices;
            bool HouseSide(int i) => vertices[i].z < trackZ;
            int[] KeptTriangles(int submesh)
            {
                var source = mesh.GetTriangles(submesh);
                var kept = new List<int>(source.Length);
                for (int i = 0; i < source.Length; i += 3)
                {
                    int a = source[i], b = source[i + 1], c = source[i + 2];
                    bool lowDeck = HouseSide(a) && HouseSide(b) && HouseSide(c)
                        && Mathf.Max(vertices[a].y, vertices[b].y, vertices[c].y) < deckTop + 0.04f;
                    if (!lowDeck) { kept.Add(a); kept.Add(b); kept.Add(c); }
                }
                return kept.ToArray();
            }

            var floor = KeptTriangles(0);
            bool changed = floor.Length != mesh.GetIndexCount(0);
            if (changed)
            {
                var edge = KeptTriangles(3);
                for (int i = 0; i < vertices.Length; i++)
                    if (HouseSide(i) && vertices[i].y >= deckTop - 0.005f)
                        vertices[i].y -= deckTop - PlazaDeckTop;
                mesh.SetTriangles(floor, 0);
                mesh.SetTriangles(edge, 3);
            }

            // Shift the central forecourt lamp into the bay west of the new terrace.
            // Its stone base, stem, lantern and brass shade are separate submeshes.
            var moved = new HashSet<int>();
            var endLamp = new HashSet<int>();
            foreach (int submesh in new[] { 1, 3, 4 })
            {
                foreach (int index in mesh.GetTriangles(submesh))
                {
                    Vector3 point = vertices[index];
                    if (Mathf.Abs(point.z - (trackZ - 3.10f)) >= 0.29f) continue;
                    if (Mathf.Abs(point.x + 0.25f) < 0.29f) moved.Add(index);
                    if (Mathf.Abs(point.x - 5.50f) < 0.30f) endLamp.Add(index);
                }
            }
            foreach (int index in moved) vertices[index].x -= 1.58f;
            foreach (int index in endLamp) vertices[index].x += 3.15f;
            if (!changed && moved.Count == 0 && endLamp.Count == 0) return false;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            return true;
        }

        public static void RefreshVillaForecourt()
        {
            const string path = Root + "/Generated_SnowRidge/Meshes/Coaster_Station_Villa.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh) throw new InvalidOperationException("Cannot find the villa station mesh");
            if (FlattenVillaForecourt(mesh, -117.40f, 1.994156f))
            {
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
            }
            RefreshL1BoardingMesh();
        }

        /// <summary>Simple 3-car placeholder train parked in the first station (the team's real train replaces it).
        /// Each car is its own object that follows the track, one bench of two seats per car (six seats: the front row
        /// for the elephant, the four behind it for the defeated bosses). CoasterPreviewRide can drive it in play mode.</summary>
        static CoasterPreviewRide BuildPlaceholderTrain(CoasterData c, Transform parent)
        {
            CoasterSection st = null;
            foreach (var s in c.sections) if (s.kind == "station") { st = s; break; }
            if (st == null) return null;
            const float carLen = 2.4f, gap = 0.45f;
            var root = Group("Train_Placeholder", parent);
            var ride = root.gameObject.AddComponent<CoasterPreviewRide>();
            // front of the train 2 m before the end of the station, but never with the last car hanging off the start of a
            // one-way track (the villa station starts right at the foot of the stairs)
            ride.startS = Idx(c, st.last) * c.sp - 2f;
            if (!c.closed) ride.startS = Mathf.Max(ride.startS, Idx(c, st.first) * c.sp + 3 * carLen + 2 * gap + 0.3f);
            ride.carLift = 0.62f;
            int seat = 1;
            for (int k = 0; k < 3; k++)
            {
                var mb = new MeshBuilder(4); // body pink, seats lavender, gold, glow
                mb.Box(0, Vector3.zero, new Vector3(1.5f, 0.75f, carLen));
                mb.Box(1, new Vector3(0, 0.66f, -0.78f), new Vector3(1.3f, 0.62f, 0.22f));      // seat back
                mb.Box(1, new Vector3(0, 0.42f, -0.12f), new Vector3(1.3f, 0.1f, 1.1f));        // cushion (top at 0.47)
                mb.Box(1, new Vector3(0, 0.6f, -0.12f), new Vector3(0.08f, 0.3f, 1.0f));        // armrest between the two seats
                mb.Box(2, new Vector3(0, 0.39f, 0f), new Vector3(1.56f, 0.06f, carLen + 0.04f));
                mb.Tube(2, new List<Vector3> { new Vector3(-0.72f, 0.5f, 0.36f), new Vector3(-0.72f, 0.82f, 0.2f), new Vector3(0.72f, 0.82f, 0.2f), new Vector3(0.72f, 0.5f, 0.36f) }, 0.04f, 6); // lap bar (seat point + 0.35 up, 0.32 ahead)
                if (k == 0)
                {
                    mb.Sphere(0, new Vector3(0, 0.05f, carLen * 0.5f), new Vector3(0.75f, 0.4f, 0.55f), 2);
                    mb.Star(3, new Vector3(0, 0.45f, carLen * 0.5f + 0.45f), Vector3.right, Vector3.up, Vector3.forward, 5, 0.35f, 0.15f, 0.08f);
                }
                var car = SceneMesh("Car_" + (k + 1), root, mb, "M_RoofPink", "M_StoneLavender", "M_Gold", "M_GlowStar");
                car.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
                ride.cars.Add(car.transform);
                ride.carOffsets.Add(carLen * 0.5f + k * (carLen + gap));
                if (k > 0)                                                               // seats for the four defeated bosses
                    foreach (float sx in new[] { -0.36f, 0.36f })
                    {
                        var sa = new GameObject("Seat_" + seat++);
                        sa.transform.SetParent(car.transform, false);
                        sa.transform.localPosition = new Vector3(sx, 0.47f, -0.12f);
                    }
            }
            return ride;
        }

        // ------------------------------------------------------------------ preview cameras derived from the track
        static void AddCoasterCameras()
        {
            var c = coaster;
            // first vertical loop, seen side-on
            int la = -1, lb = -1;
            for (int k = 0; k < c.n; k++)
            {
                int i = Idx(c, k);
                if (c.tag[i] == "loop") { if (la < 0) la = k; lb = k; }
                else if (la >= 0) break;
            }
            if (la >= 0)
            {
                Vector3 ctr = Vector3.zero;
                for (int k = la; k <= lb; k++) ctr += c.P[Idx(c, k)];
                ctr /= (lb - la + 1);
                Vector3 t = c.T[Idx(c, la)]; t.y = 0f; t.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, t);
                Vector3 pos = ctr - side * 34f - t * 8f;
                pos.y = CoasterGround(pos.x, pos.z) + 17f; // above the treetops so the forest doesn't hide the loop
                camSpecs.Add(new CamSpec { name = "Cam10_Coaster_Loop", pos = pos, target = ctr + Vector3.up * 2f, fov = 50f });
            }
            // all boss stops from above
            Vector3 sum = Vector3.zero; int cnt = 0;
            foreach (var s in c.sections) if (s.kind == "stop") { sum += c.P[Idx(c, (s.first + s.last) / 2)]; cnt++; }
            if (cnt > 0)
            {
                Vector3 ctr = sum / cnt;
                camSpecs.Add(new CamSpec { name = "Cam11_Coaster_BossStops", pos = ctr + new Vector3(-95f, 85f, -70f), target = ctr + Vector3.up * 2f, fov = 50f });
            }
            // end station in front of the castle
            CoasterSection last = null;
            foreach (var s in c.sections) if (s.kind == "station") last = s;
            if (last != null)
            {
                // look along the track into the end station from behind and to the left of its start
                int i0 = Idx(c, last.first), i1 = Idx(c, last.last);
                Vector3 t = c.P[i1] - c.P[i0]; t.y = 0f; t.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, t);
                Vector3 pos = c.P[i0] - t * 24f - side * 9f + Vector3.up * 4f;
                camSpecs.Add(new CamSpec { name = "Cam12_Castle_EndStation", pos = pos, target = c.P[i1] + Vector3.up * 2.5f, fov = 50f });
                // the rider's reveal: from the end of the station straight through the keep's door at the cake
                if (PartyHallOn)
                    camSpecs.Add(new CamSpec { name = "Cam22_PartyHall_RiderView", pos = c.P[i1] - t * 1.0f + Vector3.up * 1.2f, target = PartyOrigin + new Vector3(0f, 5.7f, 0.8f), fov = 55f, near = 0.1f });
            }
            // (Cam13, the rider's view of the diamonds, is added by BuildCoasterDiamonds from the trails it placed)
        }

        // ------------------------------------------------------------------ self checks
        static void CoasterSelfChecks(CoasterData c)
        {
            int n = c.n;
            float g2 = c.file.gauge * 0.5f;
            float vMax = 0f, vMinFree = float.MaxValue, gMax = float.MinValue, gMin = float.MaxValue, latMax = 0f, rMin = float.MaxValue;
            float sVMinFree = 0, sGMax = 0, sGMin = 0, sLat = 0, sRMin = 0;
            float clearMin = float.MaxValue, sClear = 0, pathClearMin = float.MaxValue, sPath = 0;
            int collide = 0;
            float yMax = float.MinValue, sYMax = 0;
            int from = c.closed ? 0 : 1, to = c.closed ? n : n - 1;
            for (int i = 0; i < n; i++)
            {
                string tg = c.tag[i];
                Vector3 p = c.P[i];
                if (tg == "hidden") continue;
                if (p.y > yMax) { yMax = p.y; sYMax = i * c.sp; }
                vMax = Mathf.Max(vMax, c.v[i]);
                bool interior = i >= from && i < to;
                Vector3 kv = interior ? (c.T[Next(c, i)] - c.T[Prev(c, i)]) / (2f * c.sp) : Vector3.zero;
                float kap = kv.magnitude;
                if (kap > 1e-5f && 1f / kap < rMin && !IsPlatformTag(tg)) { rMin = 1f / kap; sRMin = i * c.sp; }
                if (interior && !IsPlatformTag(tg) && tg != "lift" && tg != "brake" && tg != "launch")
                {
                    if (c.v[i] < vMinFree) { vMinFree = c.v[i]; sVMinFree = i * c.sp; }
                    Vector3 felt = c.v[i] * c.v[i] * kv + Vector3.up * Gravity;
                    float gv = Vector3.Dot(felt, c.N[i]) / Gravity, gl = Vector3.Dot(felt, c.Rt[i]) / Gravity;
                    if (gv > gMax) { gMax = gv; sGMax = i * c.sp; }
                    if (gv < gMin) { gMin = gv; sGMin = i * c.sp; }
                    if (Mathf.Abs(gl) > latMax) { latMax = Mathf.Abs(gl); sLat = i * c.sp; }
                }
                float low = Mathf.Min(Mathf.Min((p + c.Rt[i] * g2).y, (p - c.Rt[i] * g2).y) - RailR, (p - c.N[i] * SpineDrop).y - SpineR);
                float gy = CoasterGround(p.x, p.z, p.y);
                float clr = low - gy;
                if (clr < -0.05f) collide++;
                if (!IsPlatformTag(tg) && clr < clearMin) { clearMin = clr; sClear = i * c.sp; }
                if (DistPath(footpath, new Vector2(p.x, p.z), false) < 2.5f && clr < pathClearMin) { pathClearMin = clr; sPath = i * c.sp; }
            }
            // closest approach between parts of the track at least 25 m apart along it
            float selfMin = float.MaxValue, sSelfA = 0, sSelfB = 0;
            int guard = Mathf.RoundToInt(25f / c.sp);
            for (int i = 0; i < n; i += 2)
                for (int j = i + guard; j < n; j += 2)
                {
                    if (c.closed && n - (j - i) < guard) continue;
                    if (CoasterHidden(c, i) || CoasterHidden(c, j)) continue;
                    float dd = (c.P[i] - c.P[j]).sqrMagnitude;
                    if (dd < selfMin) { selfMin = dd; sSelfA = i * c.sp; sSelfB = j * c.sp; }
                }
            selfMin = Mathf.Sqrt(selfMin);
            Log("  coaster '" + c.file.name + "': " + (c.closed ? "circuit" : "one-way") + ", length " + c.length.ToString("F0") + " m, " + n + " samples @ " + c.sp.ToString("F2") + " m, nodes " + c.file.nodes.Length);
            var secText = new System.Text.StringBuilder();
            foreach (var s in c.sections) secText.Append(" " + s.label + "[" + (Idx(c, s.first) * c.sp).ToString("F0") + "-" + (Idx(c, s.last) * c.sp).ToString("F0") + "]");
            Log("    sections (s, m):" + secText);
            Log("    highest point " + yMax.ToString("F1") + " m at s=" + sYMax.ToString("F0") + "; max speed " + vMax.ToString("F1") + " m/s (" + (vMax * 3.6f).ToString("F0") + " km/h)" +
                "; min free-running speed " + vMinFree.ToString("F1") + " m/s at s=" + sVMinFree.ToString("F0"));
            Log("    vertical g " + gMin.ToString("F2") + " (s=" + sGMin.ToString("F0") + ") .. " + gMax.ToString("F2") + " (s=" + sGMax.ToString("F0") + ")" +
                "; max lateral g " + latMax.ToString("F2") + " (s=" + sLat.ToString("F0") + "); min radius " + rMin.ToString("F1") + " m (s=" + sRMin.ToString("F0") + ")");
            Log("    min clearance above ground/water " + clearMin.ToString("F2") + " m (s=" + sClear.ToString("F0") + ")" +
                (pathClearMin < float.MaxValue ? "; over footpath " + pathClearMin.ToString("F2") + " m (s=" + sPath.ToString("F0") + ")" : "") +
                "; closest track-to-track " + selfMin.ToString("F2") + " m (s=" + sSelfA.ToString("F0") + " / " + sSelfB.ToString("F0") + ")");
            if (collide > 0) Log("  WARN coaster: " + collide + " samples intersect the ground");
            if (gMax > 5f || gMin < -1.5f) Log("  WARN coaster: vertical g outside -1.5..5");
            if (latMax > 1.8f) Log("  WARN coaster: lateral g above 1.8 (bank the turns more)");
            if (selfMin < 3f) Log("  WARN coaster: two parts of the track pass within 3 m of each other");
            if (pathClearMin < 3.2f) Log("  WARN coaster: less than 3.2 m headroom over the footpath");
            if (c.closed && Vector3.Distance(c.P[n - 1], c.P[0]) > c.sp * 1.5f) Log("  WARN coaster: circuit does not close smoothly");
        }

        // TDF cinematic lighting (WFT_Builder_Scene keeps the forest off the boss stages)
        /// <summary>Ground positions of the boss stages (same construction as BuildCoasterPlatform), available before
        /// the track is built so the forest can keep trees, rocks and bushes off them.</summary>
        static List<Vector2> BossStageCentresXZ()
        {
            var res = new List<Vector2>();
            if (coaster == null) return res;
            foreach (var sec in coaster.sections)
            {
                if (sec.kind != "stop" || Mathf.Abs(sec.stageSide) < 0.01f) continue;
                Vector3 a = coaster.P[Idx(coaster, sec.first)], b = coaster.P[Idx(coaster, PlatformLast(coaster, sec))];
                Vector3 dir = new Vector3(b.x - a.x, 0f, b.z - a.z).normalized;
                Vector3 w = (a + b) * 0.5f + new Vector3(dir.z, 0f, -dir.x) * (Mathf.Sign(sec.stageSide) * StageOffset);
                res.Add(new Vector2(w.x, w.z));
            }
            return res;
        }

        static bool OnBossStage(List<Vector2> stages, Vector2 p, float margin)
        {
            foreach (var s in stages) if (Vector2.Distance(p, s) < StageR + margin) return true;
            return false;
        }

    }
}
