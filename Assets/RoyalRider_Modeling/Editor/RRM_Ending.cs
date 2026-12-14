// Ending (settlement) cutscene tools for the RoyalRider Modeling scene.
//   inspect-ending : print the castle end station, party hall, cake / candles, boss seats, train and reference cameras
using System.Collections.Generic;
using System.Linq;
using DigiPhant;
using UnityEditor;
using UnityEngine;
using WinterFairyTale;

namespace RoyalRiderModeling.EditorTools
{
    public static partial class RRM_Tools
    {
        public const string StandingElephantFbx = Root + "/Characters/StandingElephant.fbx";

        // Standing elephant (teammates' rigged FBX): Generic rig, readable meshes; report the scale that matches the riding elephant.
        static void ImportStandingElephant()
        {
            AssetDatabase.ImportAsset(StandingElephantFbx, ImportAssetOptions.ForceUpdate);
            var imp = (ModelImporter)AssetImporter.GetAtPath(StandingElephantFbx);
            if (imp == null) { Log("FAIL elephant: " + StandingElephantFbx + " missing"); return; }
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.importAnimation = false;
            imp.importCameras = false; imp.importLights = false;
            imp.isReadable = true;
            imp.SaveAndReimport();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(StandingElephantFbx);
            var inst = Object.Instantiate(model);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            float Leg(Transform root)
            {
                Transform F(string n) { foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }
                var a = F("elephant_l_Femur_bone"); var b = F("elephant_l_Tibia_bone"); var c = F("elephant_Head_bone"); var d = F("elephant_Trunk1_bone");
                return a && b ? Vector3.Distance(a.position, b.position) + (c && d ? Vector3.Distance(c.position, d.position) : 0) : -1;
            }
            var rs = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var bb = new Bounds(inst.transform.position, Vector3.zero);
            foreach (var r in rs) bb.Encapsulate(r.bounds);
            float standLeg = Leg(inst.transform);
            var rider = GameObject.Find("Elephant Travel/Circus Elephant");
            float rideLeg = rider ? Leg(rider.transform) : -1;
            float scale = rideLeg > 0 && standLeg > 0 ? rideLeg / standLeg : 0.55f;
            Log($"elephant: {rs.Length} skinned meshes, bones {inst.GetComponentsInChildren<Transform>(true).Length}, size at import scale {V(bb.size)} (min y {bb.min.y:F3}); " +
                $"femur->tibia + head->trunk: standing {standLeg:F4}, riding {rideLeg:F4} -> scale {scale:F4} (height {bb.size.y * scale:F2} m)");
            Object.DestroyImmediate(inst);
        }

        static void EndingLayoutShots()
        {
            System.IO.Directory.CreateDirectory(PreviewDir);
            Render("Ending_Layout_Side", new Vector3(9f, 32.5f, 173f), new Vector3(0f, 29.8f, 174.5f), 55f);
            Render("Ending_Layout_Top", new Vector3(0f, 52f, 178f), new Vector3(0f, 29.8f, 178.2f), 50f);
            Render("Ending_Layout_FromHall", new Vector3(3.5f, 32.2f, 186.5f), new Vector3(0f, 30.2f, 172f), 60f);
            Render("Ending_Layout_Cam23", new Vector3(-4.5f, 32.2f, 178.3f), new Vector3(-4.5f, 32.2f, 178.3f) + new Vector3(0.64f, 0.14f, 0.75f), 66f);
            Log("ending layout shots -> " + PreviewDir);
        }

        // Clearance profile around the cake: for each ring radius, the free space for a character standing on it
        // (box: radial half-depth rd, tangential half-width tw, 0.05..1.7 m above the floor), against all static triangles.
        static void RingProfile()
        {
            Vector3 c = new Vector3(0f, 0f, 183.4f);
            var grid = StaticTris(new Vector3(0f, 31f, 182.6f), 12f);
            float floor = SurfaceY(grid, 0f, 177.8f, 31f, false, out _);
            Log($"ring profile: floor {floor:F2}, cake centre ({c.x},{c.z})");
            foreach (var (rd, tw, label) in new[] { (0.55f, 0.45f, "facing the cake (elephant body depth)"), (0.72f, 0.40f, "walking along the ring (elephant ears radial)") })
            {
                Log($"  -- {label}: radial half {rd}, tangential half {tw}");
                for (float R = 3.9f; R <= 6.7f; R += 0.1f)
                {
                    float worst = float.MaxValue; float worstA = 0; string who = "";
                    for (float a = 0; a < 360f; a += 3f)
                    {
                        float ar = a * Mathf.Deg2Rad;
                        var radial = new Vector3(Mathf.Cos(ar), 0f, Mathf.Sin(ar));
                        var o = new Obb { c = c + radial * R + Vector3.up * (floor + 0.875f), ax = radial, ay = Vector3.up, az = Vector3.Cross(radial, Vector3.up), h = new Vector3(rd, 0.825f, tw) };
                        float d = StaticClearance(o, grid, floor + 0.03f, false, out string n);
                        if (d < worst) { worst = d; worstA = a; who = n; }
                    }
                    Log($"  R={R:F1}: min clearance {(worst == float.MaxValue ? "free" : worst.ToString("F2"))} at {worstA:F0} deg ({who})");
                }
            }
        }

        static void RingMap()
        {
            Vector3 c = new Vector3(0f, 0f, 183.4f);
            var grid = StaticTris(new Vector3(0f, 31f, 182.6f), 12f);
            Log("ring map (facing the cake, radial 0.55 x tangential 0.45, from floor+0.20 m): '.' free >= 0.10 m, '-' 0..0.10, '#' blocked; columns every 6 deg from 0 (+x) counter-clockwise; south (entrance) = 270");
            var hdr = new System.Text.StringBuilder("        ");
            for (int a = 0; a < 360; a += 6) hdr.Append(a % 90 == 0 ? "|" : " ");
            Log(hdr.ToString());
            for (float R = 4.0f; R <= 6.6f; R += 0.2f)
            {
                var row = new System.Text.StringBuilder($"R={R:F1}  ");
                for (int a = 0; a < 360; a += 6)
                {
                    float ar = a * Mathf.Deg2Rad;
                    var radial = new Vector3(Mathf.Cos(ar), 0f, Mathf.Sin(ar));
                    var p = c + radial * R;
                    float fl = SurfaceY(grid, p.x, p.z, 31.2f, false, out _);
                    // feet step over anything lower than 0.20 m (floor rims, gold inlay rings): box from floor + 0.20 to + 1.70
                    var o = new Obb { c = p + Vector3.up * (fl + 0.95f), ax = radial, ay = Vector3.up, az = Vector3.Cross(radial, Vector3.up), h = new Vector3(0.55f, 0.75f, 0.45f) };
                    float d = StaticClearance(o, grid, fl + 0.20f, false, out _);
                    row.Append(d >= 0.10f ? '.' : d >= 0f ? '-' : '#');
                }
                float f270 = SurfaceY(grid, c.x, c.z - R, 31.2f, false, out string w270);
                Log(row + $"   floor@270 {f270:F2} ({w270})");
            }
        }

        static void RingProbe()
        {
            Vector3 c = new Vector3(0f, 0f, 183.4f);
            var grid = StaticTris(new Vector3(0f, 31f, 182.6f), 12f);
            foreach (var (R, a) in new[] { (5.0f, 270f), (5.0f, 300f), (4.8f, 210f), (6.0f, 200f) })
            {
                float ar = a * Mathf.Deg2Rad;
                var radial = new Vector3(Mathf.Cos(ar), 0f, Mathf.Sin(ar));
                var p = c + radial * R;
                float fl = SurfaceY(grid, p.x, p.z, 31.2f, false, out string fw);
                var o = new Obb { c = p + Vector3.up * (fl + 0.875f), ax = radial, ay = Vector3.up, az = Vector3.Cross(radial, Vector3.up), h = new Vector3(0.55f, 0.825f, 0.45f) };
                var big = new Bounds(o.c, Vector3.one * 3f);
                Log($"probe R={R} a={a}: floor {fl:F3} on {fw}, box y {fl + 0.05f:F3}..{fl + 1.7f:F3}");
                int k = 0;
                foreach (int i in grid.Query(big))
                {
                    var t = grid.tris[i];
                    if (t.bb.max.y <= fl + 0.03f) continue;
                    float d = ObbTri(o, t.a, t.b, t.c);
                    if (d < 0 && k++ < 6) Log($"   hit {t.who} tri y {t.bb.min.y:F3}..{t.bb.max.y:F3} x {t.bb.min.x:F2}..{t.bb.max.x:F2} z {t.bb.min.z:F2}..{t.bb.max.z:F2} sep {d:F3}");
                }
                Log($"   overlapping triangles: {k}");
            }
        }

        // Open floor in front of the cake: the free radius around each candidate centre (anything above floor + 0.20 m counts).
        static void PlazaSearch()
        {
            var grid = StaticTris(new Vector3(0f, 31f, 178f), 14f);
            Log("plaza search: free radius (m) of a disc on the floor, centre grid x -3..3, z 172.5..180 (row = z, column = x every 0.5 m)");
            float best = 0; Vector3 bestC = Vector3.zero;
            for (float z = 180f; z >= 172.5f; z -= 0.5f)
            {
                var row = new System.Text.StringBuilder($"z={z:F1} ");
                for (float x = -3f; x <= 3.01f; x += 0.5f)
                {
                    float fl = SurfaceY(grid, x, z, 31.2f, false, out _);
                    float free = 0f;
                    for (float r = 0.5f; r <= 3.5f; r += 0.1f)
                    {
                        bool ok = true;
                        for (float a = 0; a < 360f && ok; a += 10f)
                        {
                            var p = new Vector3(x + Mathf.Cos(a * Mathf.Deg2Rad) * r, 0f, z + Mathf.Sin(a * Mathf.Deg2Rad) * r);
                            var o = new Obb { c = p + Vector3.up * (fl + 0.95f), ax = Vector3.right, ay = Vector3.up, az = Vector3.forward, h = new Vector3(0.05f, 0.75f, 0.05f) };
                            if (StaticClearance(o, grid, fl + 0.20f, false, out _) < 0.02f) ok = false;
                        }
                        if (!ok) break;
                        free = r;
                    }
                    row.Append($" {free:F1}");
                    if (free > best || (Mathf.Approximately(free, best) && z > bestC.z)) { best = free; bestC = new Vector3(x, fl, z); }
                }
                Log(row.ToString());
            }
            Log($"largest free disc: radius {best:F1} m at {V(bestC)}");
        }

        static void EntranceProfile()
        {
            var grid = StaticTris(new Vector3(0f, 30f, 173f), 8f);
            foreach (float x in new[] { 0f, -1.2f, 1.2f })
            {
                Log($"floor profile along x={x}:");
                for (float z = 168f; z <= 177.01f; z += 0.25f)
                {
                    float y = SurfaceY(grid, x, z, 33.5f, false, out string w);
                    float y2 = SurfaceY(grid, x, z, 30.25f, false, out string w2);
                    Log($"  z={z:F2}  top {y:F2} ({w})   below 30.25: {y2:F2} ({w2})");
                }
            }
            Render("Ending_Layout_Entrance", new Vector3(4.5f, 33.0f, 169.5f), new Vector3(0f, 29.8f, 174.0f), 55f);
            Render("Ending_Layout_EntranceTop", new Vector3(0.01f, 40f, 173.5f), new Vector3(0f, 29.8f, 173.5f), 40f);
        }

        // Clearance field of the hall floor: per 0.25 m cell, distance to the nearest obstacle above floor + 0.20 m
        // (lower rims are stepped over); '#' = obstacle, digits = free radius in 0.25 m steps (9 = 2.25 m or more).
        public static float[,] HallClearance(out float[,] floors, out float x0, out float z0, out float cell, bool log)
        {
            x0 = -6.75f; z0 = 168.0f; cell = 0.25f;
            int nx = 55, nz = 89;
            var grid = StaticTris(new Vector3(0f, 31f, 179f), 16f);
            var clr = new float[nx, nz]; floors = new float[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float x = x0 + i * cell, z = z0 + j * cell;
                    float fl = SurfaceY(grid, x, z, 31.0f, false, out _);
                    floors[i, j] = fl;
                    var o = new Obb { c = new Vector3(x, fl + 0.95f, z), ax = Vector3.right, ay = Vector3.up, az = Vector3.forward, h = new Vector3(0.01f, 0.75f, 0.01f) };
                    float d = float.MaxValue;
                    var big = new Bounds(o.c, new Vector3(5f, 1.6f, 5f));
                    foreach (int k in grid.Query(big))
                    {
                        var t = grid.tris[k];
                        if (t.bb.max.y <= fl + 0.20f) continue;
                        d = Mathf.Min(d, ObbTri(o, t.a, t.b, t.c));
                    }
                    clr[i, j] = d;
                }
            if (log)
            {
                Log("hall clearance map: rows z (top = far end), columns x from -6.75 every 0.25 m; '#' blocked, digit = free radius in 0.25 m (9 = 2.25+)");
                for (int j = nz - 1; j >= 0; j--)
                {
                    var row = new System.Text.StringBuilder($"z={z0 + j * cell,6:F2} ");
                    for (int i = 0; i < nx; i++)
                    {
                        float d = clr[i, j];
                        row.Append(d < 0.05f ? '#' : (char)('0' + Mathf.Min(9, Mathf.FloorToInt(d / 0.25f))));
                    }
                    Log(row.ToString());
                }
            }
            return clr;
        }

        static void InspectEnding()
        {
            var t = Track();
            t.Evaluate(t.length - 0.01f, out var endP, out var endQ);
            Log($"track end s={t.length:F1} p={V(endP)} fwd={V(endQ * Vector3.forward)}");
            foreach (var sec in t.sections) if (sec.kind == "station") Log($"  station {sec.label} s={sec.start:F1}..{sec.end:F1}");

            Bounds RB(GameObject g)
            {
                var b = new Bounds(g.transform.position, Vector3.zero);
                foreach (var r in g.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
                return b;
            }
            Log("\nobjects whose name matches party/cake/candle/hall/seat/boss/train/coach/elephant/giraffe/rider/castle:");
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            foreach (var tr in all.OrderBy(x => PathOf(x)))
            {
                string n = tr.name.ToLowerInvariant();
                if (!(n.Contains("party") || n.Contains("cake") || n.Contains("candle") || n.Contains("hall") || n.Contains("seat") ||
                      n.StartsWith("boss") || n.StartsWith("train") || n.Contains("coach") || n.Contains("elephant") || n.Contains("giraffe") ||
                      n.Contains("rider") || n.StartsWith("castle"))) continue;
                int depth = PathOf(tr).Count(c => c == '/');
                if (depth > 4) continue;
                var b = RB(tr.gameObject);
                Log($"  {PathOf(tr)}  active={tr.gameObject.activeInHierarchy} pos={V(tr.position)} scale={V(tr.lossyScale)} bounds c={V(b.center)} size={V(b.size)}");
            }
            var dir = Object.FindAnyObjectByType<BossDirector>(FindObjectsInactive.Include);
            if (dir != null)
            {
                Log($"\nBossDirector on {PathOf(dir.transform)}: bosses {dir.bosses.Count}, seats {dir.seats.Count}");
                for (int i = 0; i < dir.seats.Count; i++) Log($"  seat {i}: {(dir.seats[i] ? PathOf(dir.seats[i]) + " " + V(dir.seats[i].position) : "none")}");
                foreach (var a in dir.bosses) Log($"  boss {a.bossId}: bossForm={(a.bossForm ? a.bossForm.name : "-")} cuteForm={(a.cuteForm ? a.cuteForm.name : "-")}");
            }
            foreach (var loco in Object.FindObjectsByType<DigiPhantLocomotion>(FindObjectsInactive.Include))
                Log($"\nDigiPhantLocomotion on {PathOf(loco.transform)}: railTrack={(loco.railTrack ? loco.railTrack.name : "-")} followCamera={(loco.followCamera ? loco.followCamera.name : "-")} rhythm={loco.enableRhythmRide}");
            foreach (var c in Object.FindObjectsByType<DigiPhantController>(FindObjectsInactive.Include))
                Log($"DigiPhantController on {PathOf(c.transform)}");
            Log("\nreference cameras:");
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
                if (cam.name.StartsWith("Cam2") || cam.name.StartsWith("Cam12") || cam == Camera.main)
                    Log($"  {cam.name} pos={V(cam.transform.position)} fwd={V(cam.transform.forward)} fov={cam.fieldOfView:F0} main={(cam == Camera.main)}");
            // which elephant renders, flame materials, floor around the cake
            foreach (var name in new[] { "Circus Elephant", "Elephant — collective puppet", "Seated Elephant Preview" })
            {
                var go = GameObject.Find("Elephant Travel/" + name);
                if (go == null) { Log("  missing " + name); continue; }
                var rs = go.GetComponentsInChildren<Renderer>(true);
                int on = rs.Count(r => r.enabled && r.gameObject.activeInHierarchy);
                Log($"  rider '{name}': {rs.Length} renderers, {on} enabled; types {string.Join(",", rs.Select(r => r.GetType().Name).Distinct())}");
            }
            var flame = GameObject.Find("Castle_PartyCandleFlame");
            if (flame != null)
                foreach (var r in flame.GetComponentsInChildren<Renderer>(true))
                    Log($"  flame renderer {r.name}: materials [{string.Join(", ", r.sharedMaterials.Select(m => m ? m.name + "(" + m.shader.name + ")" : "null"))}] submeshes {(r.GetComponent<MeshFilter>()?.sharedMesh?.subMeshCount ?? 0)}");
            var aura = GameObject.Find("Castle_PartyFlameAura");
            if (aura != null) foreach (var r in aura.GetComponentsInChildren<Renderer>(true)) Log($"  aura renderer {r.name}: {string.Join(", ", r.sharedMaterials.Select(m => m ? m.name : "null"))}");
            var grid = StaticTris(new Vector3(0, 30, 180), 14f);
            foreach (var p in new[] { new Vector2(0, 172), new Vector2(0, 176), new Vector2(-4, 178), new Vector2(4, 178), new Vector2(-5.5f, 183), new Vector2(5.5f, 183), new Vector2(0, 188.5f), new Vector2(-1.5f, 172.5f), new Vector2(1.5f, 172.5f) })
            {
                float y = SurfaceY(grid, p.x, p.y, 31.5f, false, out string who);
                Log($"  floor at ({p.x},{p.y}): y={y:F2} on {who}");
            }
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
            Log($"\nlights: {lights.Count(l => l.type == LightType.Point)} point, {lights.Count(l => l.type == LightType.Directional)} directional");
        }
    }
}
