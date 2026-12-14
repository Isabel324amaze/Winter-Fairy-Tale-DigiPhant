// ending-plan: with the train parked at the castle station (Play mode, real positions), plan the ending on the hall floor:
//   - floor height under the hand-in-hand ring (every degree)
//   - A* walking paths for the four friends, platform spot -> ring slot, sized for each friend, steps up <= 0.45 m /
//     down <= 0.85 m (hops), the train and every hall object as obstacles
// The plan goes to Assets/RoyalRider_Modeling/Data/EndingPlan.json and, after Play mode, into RRM_Ending (scene saved).
using System;
using System.Collections.Generic;
using System.IO;
using DigiPhant;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RoyalRiderModeling.EditorTools
{
    public static partial class RRM_Tools
    {
        [Serializable] class PlanPath { public Vector3[] points = new Vector3[0]; }
        [Serializable] class EndingPlan { public float[] ringFloor = new float[0]; public PlanPath[] paths = new PlanPath[0]; public string notes = ""; }
        const string PlanPathFile = Root + "/Data/EndingPlan.json";

        // vertices / indices of any mesh, readable or not (the train FBX meshes are not readable)
        public static bool ReadMesh(Mesh m, out Vector3[] verts, out int[] tris)
        {
            verts = null; tris = null;
            if (m == null) return false;
            if (m.isReadable) { verts = m.vertices; tris = m.triangles; return true; }
            try
            {
                using (var arr = Mesh.AcquireReadOnlyMeshData(m))
                {
                    var d = arr[0];
                    var v = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp);
                    d.GetVertices(v); verts = v.ToArray(); v.Dispose();
                    var list = new List<int>();
                    for (int s = 0; s < d.subMeshCount; s++)
                    {
                        var sm = d.GetSubMesh(s);
                        var idx = new NativeArray<int>(sm.indexCount, Allocator.Temp);
                        d.GetIndices(idx, s); list.AddRange(idx); idx.Dispose();
                    }
                    tris = list.ToArray();
                }
                return verts.Length > 0 && tris.Length > 0;
            }
            catch (Exception) { return false; }
        }

        static int epPhase = -1; static double epT; static float epSavedStart; static bool epSavedAuto, epSavedForce;

        static void StartEndingPlan()
        {
            var loco = UnityEngine.Object.FindAnyObjectByType<DigiPhantLocomotion>();
            var seq = UnityEngine.Object.FindAnyObjectByType<EndingSequence>();
            if (loco == null || seq == null) { Log("FAIL ending-plan: run ending-setup first"); return; }
            epSavedStart = loco.railStartDistance; epSavedAuto = seq.autoStart; epSavedForce = seq.forceCompanions;
            loco.railStartDistance = loco.railTrack.length - 0.2f; seq.autoStart = false; seq.forceCompanions = true;
            epPhase = 0; epT = EditorApplication.timeSinceStartup;
            EditorApplication.update -= EndingPlanTick; EditorApplication.update += EndingPlanTick;
            SuspendCameraBridge();
            EditorApplication.isPlaying = true;
            Log("ending-plan: entering Play mode (result in RRM_ENDING_PLAN.txt)");
        }

        static void EndingPlanTick()
        {
            if (epPhase < 0) return;
            if (epPhase == 2)
            {
                if (EditorApplication.isPlaying) return;
                var loco = UnityEngine.Object.FindAnyObjectByType<DigiPhantLocomotion>();
                var seq = UnityEngine.Object.FindAnyObjectByType<EndingSequence>();
                if (loco != null) loco.railStartDistance = epSavedStart;
                if (seq != null)
                {
                    seq.autoStart = epSavedAuto; seq.forceCompanions = epSavedForce;
                    string path = System.IO.Path.Combine(ProjectDir, PlanPathFile);
                    if (File.Exists(path))
                    {
                        var plan = JsonUtility.FromJson<EndingPlan>(File.ReadAllText(path));
                        seq.ringFloor = plan.ringFloor;
                        seq.friendPaths = new EndingSequence.PathData[plan.paths.Length];
                        for (int i = 0; i < plan.paths.Length; i++) seq.friendPaths[i] = new EndingSequence.PathData { points = plan.paths[i].points };
                        EditorSceneManager.MarkSceneDirty(seq.gameObject.scene);
                        EditorSceneManager.SaveScene(seq.gameObject.scene);
                        File.AppendAllText(System.IO.Path.Combine(ProjectDir, "RRM_ENDING_PLAN.txt"), "applied to RRM_Ending, scene saved\n");
                    }
                }
                epPhase = -1; EditorApplication.update -= EndingPlanTick;
                return;
            }
            if (!EditorApplication.isPlaying) { if (EditorApplication.timeSinceStartup - epT > 90) { epPhase = -1; EditorApplication.update -= EndingPlanTick; } return; }
            if (EditorApplication.timeSinceStartup - epT < 3.0) return;
            string report;
            try { report = ComputeEndingPlan(); }
            catch (Exception e) { report = "FAIL " + e; }
            File.WriteAllText(System.IO.Path.Combine(ProjectDir, "RRM_ENDING_PLAN.txt"), report);
            epPhase = 2;
            EditorApplication.isPlaying = false;
        }

        static string ComputeEndingPlan()
        {
            var log = new System.Text.StringBuilder("ending plan " + DateTime.Now.ToString("HH:mm:ss") + "\n");
            var seq = UnityEngine.Object.FindAnyObjectByType<EndingSequence>();
            var rider = GameObject.Find("Elephant Travel/Circus Elephant");
            if (seq == null || rider == null) return "FAIL ending-plan: missing RRM_Ending or the riding elephant";
            Vector3 seatPos = rider.transform.position;
            Vector3 fwd = rider.transform.forward; fwd.y = 0; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            log.AppendLine($"  riding elephant at {V(seatPos)}, train heading {V(fwd)}");

            // obstacles: hall + the parked train (riders and friends excluded)
            // the train is not added here (millions of triangles): its cells are marked unwalkable below, and the
            // ending-test checks every character against the real train triangles
            var grid = StaticTris(new Vector3(0f, 30.5f, 175f), 16f);
            // floor grid with climbable clearance: obstacles count only above floor + 0.45 (higher steps are hopped onto)
            float x0 = -4.0f, z0 = 165.0f, cell = 0.125f; int nx = 65, nz = 105;
            var floor = new float[nx, nz]; var clr = new float[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float x = x0 + i * cell, z = z0 + j * cell;
                    float fl = SurfaceY(grid, x, z, 31.2f, false, out string who);
                    floor[i, j] = fl;
                    if (float.IsInfinity(fl) || who.Contains("Coach") || who.Contains("Giraffe") || who.Contains("Track_")) { clr[i, j] = -1; continue; }
                    var o = new Obb { c = new Vector3(x, fl + 1.1f, z), ax = Vector3.right, ay = Vector3.up, az = Vector3.forward, h = new Vector3(0.01f, 0.65f, 0.01f) };
                    float d = float.MaxValue;
                    foreach (int k in grid.Query(new Bounds(o.c, new Vector3(3f, 1.4f, 3f))))
                    {
                        var t = grid.tris[k];
                        if (t.bb.max.y <= fl + 0.45f) continue;
                        d = Mathf.Min(d, ObbTri(o, t.a, t.b, t.c));
                    }
                    clr[i, j] = d;
                }
            // ring floor
            var ringFloor = new float[360];
            for (int d = 0; d < 360; d++)
            {
                var p = seq.ringCentre + new Vector3(Mathf.Cos(d * Mathf.Deg2Rad) * seq.ringHalfX, 0f, Mathf.Sin(d * Mathf.Deg2Rad) * seq.ringHalfZ);
                ringFloor[d] = SurfaceY(grid, p.x, p.z, seq.ringCentre.y + 0.3f, false, out _);
            }
            int steps = 0; for (int d = 0; d < 360; d++) if (Mathf.Abs(ringFloor[d] - ringFloor[(d + 1) % 360]) > 0.05f) steps++;
            log.AppendLine($"  ring centre {V(seq.ringCentre)} radius {seq.ringHalfX:F2}: floor {Min(ringFloor):F2}..{Max(ringFloor):F2}, {steps} step crossings");

            // friends: platform spot (same rule as EndingSequence) -> ring slot
            float[] slotDeg = { 90f + 4 * 72f, 90f + 72f, 90f + 3 * 72f, 90f + 2 * 72f };
            var director = UnityEngine.Object.FindAnyObjectByType<WinterFairyTale.BossDirector>();
            var plan = new EndingPlan { ringFloor = ringFloor, paths = new PlanPath[4] };
            for (int f = 0; f < 4; f++)
            {
                float side = f % 2 == 0 ? 1f : -1f, along = f < 2 ? 0.55f : -0.65f;
                var land = new Vector3(seatPos.x, 0f, seatPos.z) + right * (side * 1.85f) + fwd * along;
                land.y = SurfaceY(grid, land.x, land.z, 31f, false, out _);
                float sd = slotDeg[f] * Mathf.Deg2Rad;
                var slot = seq.ringCentre + new Vector3(Mathf.Cos(sd) * seq.ringHalfX, 0f, Mathf.Sin(sd) * seq.ringHalfZ);
                slot.y = ringFloor[Mathf.RoundToInt(slotDeg[f]) % 360];
                float radius = 0.34f;
                if (director != null)
                {
                    var bosses = new List<WinterFairyTale.BossActor>(director.bosses); bosses.Sort((a, b) => a.order.CompareTo(b.order));
                    if (f < bosses.Count && bosses[f].cuteForm != null) { var h = CuteHalf(bosses[f].cuteForm, 0f); radius = Mathf.Max(h.x, h.z) * 0.85f + 0.03f; }
                }
                var pts = AStar(floor, clr, x0, z0, cell, land, slot, radius, out string why);
                if (pts == null) { log.AppendLine($"  FAIL friend {f}: no path from {V(land)} to {V(slot)} with radius {radius:F2} ({why})"); plan.paths[f] = new PlanPath(); continue; }
                plan.paths[f] = new PlanPath { points = pts.ToArray() };
                float len = 0; for (int k = 1; k < pts.Count; k++) len += Vector3.Distance(pts[k - 1], pts[k]);
                log.AppendLine($"  friend {f}: {pts.Count} waypoints, {len:F1} m, radius {radius:F2}: {string.Join(" ", pts.ConvertAll(p => V(p)))}");
            }
            Directory.CreateDirectory(System.IO.Path.Combine(ProjectDir, Root + "/Data"));
            File.WriteAllText(System.IO.Path.Combine(ProjectDir, PlanPathFile), JsonUtility.ToJson(plan, true));
            log.AppendLine("  plan written to " + PlanPathFile);
            return log.ToString();
        }

        static float Min(float[] a) { float m = float.MaxValue; foreach (var v in a) m = Mathf.Min(m, v); return m; }
        static float Max(float[] a) { float m = float.MinValue; foreach (var v in a) m = Mathf.Max(m, v); return m; }

        static List<Vector3> AStar(float[,] floor, float[,] clr, float x0, float z0, float cell, Vector3 from, Vector3 to, float radius, out string why)
        {
            int nx = floor.GetLength(0), nz = floor.GetLength(1);
            int Ix(float x) => Mathf.Clamp(Mathf.RoundToInt((x - x0) / cell), 0, nx - 1);
            int Iz(float z) => Mathf.Clamp(Mathf.RoundToInt((z - z0) / cell), 0, nz - 1);
            int si = Ix(from.x), sj = Iz(from.z), gi = Ix(to.x), gj = Iz(to.z);
            bool Ok(int i, int j) => clr[i, j] >= radius;
            why = "";
            if (!Ok(si, sj)) { why = $"start cell clearance {clr[si, sj]:F2}"; }
            if (!Ok(gi, gj)) { why += $" goal cell clearance {clr[gi, gj]:F2}"; }
            var g = new float[nx, nz]; var came = new int[nx, nz];
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) { g[i, j] = float.MaxValue; came[i, j] = -1; }
            var open = new SortedSet<(float, int)>();
            g[si, sj] = 0; open.Add((0, si * nz + sj));
            int[] di = { 1, -1, 0, 0, 1, 1, -1, -1 }, dj = { 0, 0, 1, -1, 1, -1, 1, -1 };
            bool found = false;
            while (open.Count > 0)
            {
                var cur = open.Min; open.Remove(cur);
                int ci = cur.Item2 / nz, cj = cur.Item2 % nz;
                if (ci == gi && cj == gj) { found = true; break; }
                for (int k = 0; k < 8; k++)
                {
                    int ni = ci + di[k], nj = cj + dj[k];
                    if (ni < 0 || nj < 0 || ni >= nx || nj >= nz) continue;
                    bool endpoint = (ni == gi && nj == gj);
                    if (!Ok(ni, nj) && !endpoint) continue;
                    float dy = floor[ni, nj] - floor[ci, cj];
                    if (dy > 0.45f || dy < -0.85f || float.IsInfinity(dy)) continue;
                    float step = (k < 4 ? 1f : 1.4142f) * cell;
                    float cost = g[ci, cj] + step + Mathf.Abs(dy) * 1.5f + Mathf.Max(0, radius + 0.25f - clr[ni, nj]) * 0.6f;
                    if (cost < g[ni, nj])
                    {
                        if (g[ni, nj] < float.MaxValue) open.Remove((g[ni, nj] + H(ni, nj), ni * nz + nj));
                        g[ni, nj] = cost; came[ni, nj] = ci * nz + cj;
                        open.Add((cost + H(ni, nj), ni * nz + nj));
                    }
                }
            }
            float H(int i, int j) => Mathf.Sqrt((i - gi) * (i - gi) + (j - gj) * (j - gj)) * cell;
            if (!found) { why += " no connection"; return null; }
            var cells = new List<(int, int)>();
            for (int c = gi * nz + gj; c != -1; c = came[c / nz, c % nz]) { cells.Add((c / nz, c % nz)); if (c == si * nz + sj) break; }
            cells.Reverse();
            // string pulling: keep a waypoint wherever the floor changes, straight lines elsewhere when the corridor is clear
            var pts = new List<Vector3>();
            Vector3 P((int, int) c) => new Vector3(x0 + c.Item1 * cell, floor[c.Item1, c.Item2], z0 + c.Item2 * cell);
            int a = 0;
            pts.Add(from);
            while (a < cells.Count - 1)
            {
                int b = a + 1;
                for (int k = cells.Count - 1; k > a + 1; k--)
                {
                    if (LineClear(floor, clr, x0, z0, cell, P(cells[a]), P(cells[k]), radius)) { b = k; break; }
                }
                pts.Add(P(cells[b]));
                a = b;
            }
            pts[pts.Count - 1] = to;
            return pts;
        }

        static bool LineClear(float[,] floor, float[,] clr, float x0, float z0, float cell, Vector3 p, Vector3 q, float radius)
        {
            if (Mathf.Abs(p.y - q.y) > 0.05f) return false;
            int nx = floor.GetLength(0), nz = floor.GetLength(1);
            float len = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(q.x, 0, q.z));
            for (float s = 0; s <= len; s += cell * 0.5f)
            {
                var x = Vector3.Lerp(p, q, len > 0 ? s / len : 0);
                int i = Mathf.Clamp(Mathf.RoundToInt((x.x - x0) / cell), 0, nx - 1), j = Mathf.Clamp(Mathf.RoundToInt((x.z - z0) / cell), 0, nz - 1);
                if (clr[i, j] < radius || Mathf.Abs(floor[i, j] - p.y) > 0.05f) return false;
            }
            return true;
        }
    }
}
