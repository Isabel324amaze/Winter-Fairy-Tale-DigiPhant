// Winter Fairy Tale - story levels 3 (mine), 4 (dark castle hall) and 5 (party), the hooks document and the preview
// states. See WFT_Builder_Levels.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        // ================================================================== L3 mine
        static void BuildLevel3(Transform root)
        {
            var marks = Group("Marks", root);
            PrepareCave();
            if (caveC == null || caveC.Count < 4) { Log("  WARN levels L3: no track through the mine area, mine skipped"); return; }
            float f0 = caveFloorRef + 0.35f;

            // ---- where the track runs inside the mine (sample range), and the timber frames with miners' lamps
            var inMine = new List<int>();
            for (int i = 0; i < coaster.n; i++)
            {
                if (CoasterHidden(coaster, i)) continue;
                Vector3 p = coaster.P[i];
                if (p.z > MineSouthFace - 0.5f && p.z < MineCliffZ + 1f && p.x > MineX0 && p.x < MineX1) inMine.Add(i);
            }
            var lanterns = new List<Vector3>();
            var tmb = new MeshBuilder(3);
            int frames = 0, frameSkips = 0;
            float lastS = -99f;
            const float frameHalf = 1.95f, frameTop = 3.7f;
            foreach (int i in inMine)
            {
                float s = i * coaster.sp;
                Vector3 p = coaster.P[i];
                if (s - lastS < 8f) continue;
                if (!float.IsNaN(caveGhost.x) && Vector3.Distance(p, caveGhost) < 6f) continue;   // the ghost's chamber stays open
                // never over another part of the track (the full turn passes over itself): the posts would stand in it
                bool over = false;
                for (int j = 0; j < coaster.n && !over; j++)
                {
                    if (Mathf.Abs(j - i) * coaster.sp < 20f || CoasterHidden(coaster, j)) continue;
                    Vector3 q = coaster.P[j];
                    if (new Vector2(q.x - p.x, q.z - p.z).magnitude < 4.5f && Mathf.Abs(q.y - p.y) < 6.5f) over = true;   // WFT: L3 v3 - the spiral's layers are 7.5 m apart
                }
                if (over) { frameSkips++; continue; }
                Vector3 side = coaster.Rt[i]; side.y = 0f; side.Normalize();
                Vector3 up = Vector3.up;
                float beamY = p.y + frameTop;
                bool ok = true;
                var feet = new Vector3[2];
                for (int k = 0; k < 2; k++)
                {
                    float sg = k == 0 ? -1f : 1f;
                    Vector3 top = p + side * sg * frameHalf; top.y = beamY;
                    if (CaveAir(top + Vector3.up * 0.3f) > -0.25f) ok = false;          // the beam end must stay inside the bore
                    Vector3 foot = top; foot.y = p.y - 3f;
                    bool hit = false;
                    for (float y = p.y + 0.5f; y > p.y - 3.5f; y -= 0.1f) { if (CaveAir(new Vector3(top.x, y, top.z)) > 0f) { foot.y = y - 0.15f; hit = true; break; } }
                    if (!hit) ok = false;
                    feet[k] = foot;
                }
                if (!ok) { frameSkips++; continue; }
                lastS = s;
                for (int k = 0; k < 2; k++)
                {
                    Vector3 top = new Vector3(feet[k].x, beamY, feet[k].z);
                    tmb.Box(0, (feet[k] + top) * 0.5f, new Vector3(0.24f, top.y - feet[k].y, 0.24f));
                    float sg = k == 0 ? 1f : -1f;
                    tmb.Tube(0, new[] { top + Vector3.down * 0.7f, top + side * sg * 0.55f + Vector3.down * 0.12f }, 0.06f, 5);
                    // a miner's lamp on every post (hangs outward, away from the riders)
                    Vector3 lan = top - side * sg * 0.32f + Vector3.down * 0.5f;
                    tmb.Tube(1, new[] { top - side * sg * 0.32f + Vector3.down * 0.12f, lan + Vector3.up * 0.14f }, 0.014f, 4);
                    tmb.Sphere(2, lan, Vector3.one * 0.14f, 1);
                    tmb.Box(1, lan + Vector3.up * 0.15f, new Vector3(0.18f, 0.05f, 0.18f));
                    lanterns.Add(lan);
                }
                Vector3 bc = (feet[0] + feet[1]) * 0.5f; bc.y = beamY + 0.12f;
                tmb.Push(bc, Quaternion.LookRotation(Vector3.Cross(side, up), up), Vector3.one);
                tmb.Box(0, Vector3.zero, new Vector3(2f * frameHalf + 0.5f, 0.26f, 0.28f));
                tmb.Pop();
                frames++;
            }

            // ---- the mine gate where the mine's own rock begins (inside the snow ridge's tunnel)
            int gi = inMine.Count > 0 ? inMine[0] : 0;
            {
                Vector3 p = coaster.P[gi];
                Vector3 side = coaster.Rt[gi]; side.y = 0f; side.Normalize();
                Vector3 fwd = Vector3.Cross(side, Vector3.up);
                Vector3 c = new Vector3(p.x, 0f, MineSouthFace + 0.25f);
                float floorY = p.y - 3f;
                for (float y = p.y + 0.5f; y > p.y - 8f; y -= 0.1f) { if (CaveAir(new Vector3(c.x, y, c.z + 0.3f)) > 0f && SnowRidgeGround(c.x, c.z, y + 0.2f) > y - 0.5f) { floorY = y; break; } }
                floorY = Mathf.Max(floorY, SnowRidgeGround(c.x, c.z, p.y));
                float top = p.y + 4.6f;
                foreach (float sg in new[] { -1f, 1f })
                {
                    Vector3 q = c + side * sg * 2.35f;
                    tmb.Box(0, new Vector3(q.x, (floorY + top) * 0.5f, q.z), new Vector3(0.34f, top - floorY, 0.34f));
                    Vector3 lan = new Vector3(q.x, p.y + 3.0f, q.z) + side * sg * 0.3f - fwd * 0.3f;
                    tmb.Sphere(2, lan, Vector3.one * 0.18f, 1);
                    tmb.Box(1, lan + Vector3.up * 0.2f, new Vector3(0.22f, 0.06f, 0.22f));
                    lanterns.Add(lan);
                }
                tmb.Push(new Vector3(c.x, top + 0.2f, c.z), Quaternion.LookRotation(fwd, Vector3.up), Vector3.one);
                tmb.Box(0, Vector3.zero, new Vector3(5.8f, 0.4f, 0.4f));
                tmb.Pop();
                var tex = SignTexture("L3_MineSignText", new[] { "CRYSTAL MINE" }, "mind your heads", 768, 256);
                SignFace("L3_MineSign", root, new Vector3(c.x, top + 0.72f, c.z - 0.25f), Quaternion.LookRotation(Vector3.back), new Vector2(2.4f, 0.8f), tex);
            }
            LevelMesh("L3_MineTimber", root, tmb, true, "M_L_Timber", "M_L_Iron", "M_L_LanternAmber");

            // ---- glowing gems in the walls all along the bore (the mine's other light): lilac, pink, mint, gold clusters
            var gems = new List<(Vector3 p, Vector3 n, int c)>();
            var rnd = new System.Random(303);
            for (int k = 0; k < 3000 && gems.Count < 62; k++)
            {
                int ci = rnd.Next(caveC.Count);
                Vector3 o = caveC[ci];
                Vector3 t = (caveC[Mathf.Min(caveC.Count - 1, ci + 1)] - caveC[Mathf.Max(0, ci - 1)]); t.y = 0f; t.Normalize();
                Vector3 sd = new Vector3(t.z, 0f, -t.x);
                float az = ((float)rnd.NextDouble() - 0.5f) * 2.6f + (rnd.Next(2) == 0 ? 0f : Mathf.PI);
                Vector3 dir = (sd * Mathf.Cos(az) + Vector3.up * Mathf.Sin(az) * 0.9f + Vector3.up * 0.25f).normalized;
                Vector3 hit = Vector3.zero; bool found = false;
                for (float tt = 1.2f; tt < 7f; tt += 0.1f) { Vector3 q = o + dir * tt; if (CaveAir(q) > 0f) { hit = q; found = true; break; } }
                if (!found) continue;
                float hty; CaveAir(hit, out hty);
                if (float.IsNaN(hty) || hit.y < hty - CaveFloorDrop + 0.6f) continue;     // not on the floor (WFT: L3 v3 - the bore's own floor)
                if (mineHallOn && Mathf.Abs(MineHallLocal(hit).x) < 7.5f && MineHallLocal(hit).z > -11f && MineHallLocal(hit).z < 2f) continue;   // the ore hall stays clear for the claw game
                if (gems.Any(g => Vector3.Distance(g.p, hit) < 3.2f)) continue;
                if (lanterns.Any(l => Vector3.Distance(l, hit) < 1.5f)) continue;
                const float e = 0.25f;
                Vector3 n = new Vector3(CaveAir(hit + Vector3.right * e) - CaveAir(hit - Vector3.right * e), CaveAir(hit + Vector3.up * e) - CaveAir(hit - Vector3.up * e), CaveAir(hit + Vector3.forward * e) - CaveAir(hit - Vector3.forward * e));
                gems.Add((hit, -n.normalized, rnd.NextDouble() < 0.55 ? 0 : rnd.Next(1, 4)));
            }
            {
                var omb = new MeshBuilder(5);
                var glints = new MeshBuilder(1);
                foreach (var g in gems)
                {
                    var rot = Quaternion.FromToRotation(Vector3.up, g.n);
                    int cnt = 2 + rnd.Next(5);
                    for (int c = 0; c < cnt; c++)
                    {
                        Vector3 off = rot * new Vector3(((float)rnd.NextDouble() - 0.5f) * 0.5f, 0f, ((float)rnd.NextDouble() - 0.5f) * 0.5f);
                        Vector3 d = (g.n + rot * new Vector3(((float)rnd.NextDouble() - 0.5f) * 1.0f, 0f, ((float)rnd.NextDouble() - 0.5f) * 1.0f)).normalized;
                        float len = c == 0 ? Mathf.Lerp(0.45f, 0.82f, (float)rnd.NextDouble()) : Mathf.Lerp(0.19f, 0.48f, (float)rnd.NextDouble());
                        float width = len * Mathf.Lerp(0.12f, 0.22f, (float)rnd.NextDouble());
                        Vector3 b = g.p + off - g.n * 0.22f;
                        omb.Push(b, Quaternion.FromToRotation(Vector3.up, d), Vector3.one);
                        omb.Lathe(1 + g.c, new[] { V2(0.001f, 0f), V2(width, 0.02f), V2(width * 0.85f, len * 0.76f), V2(0.001f, len) }, 6);
                        omb.Pop();
                    }
                    omb.Push(g.p - g.n * 0.22f, rot, Vector3.one);
                    omb.Sphere(0, Vector3.zero, new Vector3(0.38f, 0.29f, 0.34f), 1, 0.22f, 2f, gems.IndexOf(g));
                    omb.Pop();
                }
                LevelMesh("L3_GlowGems", root, omb, false, "M_L_Rock", "M_L_GemLilac", "M_L_GemPink", "M_L_GemMint", "M_L_GemGold");
                // Tiny mineral flecks on walls and overhead, baked into one mesh and kept out of the riders' space.
                for (int i = 0; i < caveC.Count; i += 2)
                {
                    Vector3 center = caveC[i];
                    if (center.z < MineSouthFace + 1f || center.z > MineCliffZ - 1f || CaveAir(center) > -0.5f) continue;
                    Vector3 tangent = caveC[Mathf.Min(i + 1, caveC.Count - 1)] - caveC[Mathf.Max(0, i - 1)];
                    Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;
                    for (int j = 0; j < 3; j++)
                    {
                        float angle = Mathf.Lerp(-0.33f, Mathf.PI + 0.33f, (float)rnd.NextDouble());
                        Vector3 dir = side * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
                        for (float radius = 1.5f; radius < 7f; radius += 0.09f)
                        {
                            if (CaveAir(center + dir * radius) < 0f) continue;
                            Vector3 fleck = center + dir * (radius - 0.16f);
                            if (CaveAir(fleck) < 0f)
                            {
                                float size = Mathf.Lerp(0.014f, 0.045f, (float)rnd.NextDouble());
                                glints.Sphere(0, fleck, Vector3.one * size, 0);
                            }
                            break;
                        }
                    }
                }
                LevelMesh("L3_MineralGlints", root, glints, false, "M_L_MineGlint");
            }

            // ---- the cave mountain (signed distances -> surface nets); vertex colours darken with depth, lamps and gems tint
            var cave = BuildCaveMesh(root, lanterns, gems.Select(g => g.p).ToList(), f0);
            if (cave != null) AddTris(cave.GetComponent<MeshRenderer>());
            AddTrisUnder(root);
            MineRockChecks();
            // the low north-east sunset shines in through the north portal: an invisible, shadow-only plug across the bore
            // just inside the portal keeps the mine dark (the train passes through it)
            {
                int bi = -1; float bd = float.MaxValue;
                for (int i = 0; i < caveC.Count; i++) { float d = Mathf.Abs(caveC[i].z - (MineCliffZ - 2.5f)); if (d < bd && (float.IsNaN(caveGhost.x) || caveC[i].z > caveGhost.z + 3f)) { bd = d; bi = i; } }
                if (bi > 0 && bd < 3f)
                {
                    Vector3 t = (caveC[Mathf.Min(caveC.Count - 1, bi + 1)] - caveC[bi - 1]).normalized;
                    var pmb = new MeshBuilder(1);
                    pmb.Box(0, Vector3.zero, new Vector3(12f, 12f, 0.3f));
                    var plug = LevelMesh("L3_SunPlug_ShadowOnly", root, pmb, true, "M_L_Timber");
                    plug.transform.SetPositionAndRotation(caveC[bi], Quaternion.LookRotation(t, Vector3.up));
                    plug.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    Log("  levels L3: shadow-only sun plug in the north bore at " + caveC[bi].ToString("F1"));
                }
            }

            // ---- mine lights (3 of the 12): warm miners' light at the bottom of the turn and at the gate, lilac at the ghost
            var lightSpots = new List<(Vector3, Color, float)>();
            {
                // WFT: L3 v3 - the warm light hangs over the ore hall at the bottom (the claw game is played there)
                if (mineHallOn) lightSpots.Add((mineHallO + mineHallF * (-2.2f) + Vector3.up * 3.4f, new Color(1f, 0.78f, 0.56f), 3.2f));
                else
                {
                    int low = inMine[0]; foreach (int i in inMine) if (coaster.P[i].y < coaster.P[low].y) low = i;
                    lightSpots.Add((coaster.P[low] + Vector3.up * 3.6f, new Color(1f, 0.76f, 0.52f), 3.0f));
                }
                int early = inMine[Mathf.Min(inMine.Count - 1, Mathf.RoundToInt(10f / coaster.sp))];
                lightSpots.Add((coaster.P[early] + Vector3.up * 3.6f, new Color(1f, 0.78f, 0.55f), 2.6f));
                if (!float.IsNaN(caveGhost.x)) lightSpots.Add((caveGhost + new Vector3(0f, 4.2f, 1.2f), new Color(0.80f, 0.62f, 1f), 3.2f));
            }
            foreach (var lp in lightSpots)
            {
                var l = new GameObject("L3_MineLight").AddComponent<Light>();
                l.transform.SetParent(root, false);
                l.transform.position = lp.Item1;
                l.type = LightType.Point; l.color = lp.Item2; l.range = 9f; l.intensity = lp.Item3; l.shadows = LightShadows.None;
                levelLights.Add(l);
            }

            // ---- the ghost beside the track with room above and around her
            var ghost = GameObject.Find("Coaster_Bosses/Boss_ghost");
            if (ghost != null)
            {
                var ga = ghost.GetComponent<BossActor>();
                Bounds bb = BossBodyBounds(ga != null && ga.bossForm != null ? ga.bossForm : ghost.transform, ghost.transform.position);
                // rock overhead: the lowest cave surface above her body, over her head and the corners of her bounds
                float ceil = float.PositiveInfinity;
                foreach (var o in new[] { Vector2.zero, new Vector2(-0.7f, -0.7f), new Vector2(0.7f, -0.7f), new Vector2(-0.7f, 0.7f), new Vector2(0.7f, 0.7f) })
                    ceil = Mathf.Min(ceil, CeilAbove(new Vector3(bb.center.x + o.x * bb.extents.x, bb.center.y, bb.center.z + o.y * bb.extents.z)));
                Mark(marks, "L3_Mark_Ghost", 3, StageMark.Kind.Character, ghost.transform.position, ghost.transform.eulerAngles.y, Mathf.Max(bb.extents.x, bb.extents.z), "Wispy appears beside the track by the ore hall");
                Log("  levels L3: ghost " + bb.size.ToString("F1") + " on the track at " + ghost.transform.position.ToString("F1") + ", " + (float.IsPositiveInfinity(ceil) ? "open above" : (ceil - bb.max.y).ToString("F2") + " m under the rock"));
            }

            // ---- WFT: L3 v3 - the ore hall at the bottom: where Isabel's Ghost Mine (claw) game is played with the main camera.
            //      A ShowcaseStageLayout (station 3) tells the game where its stage goes: playOrigin = the hall's stage origin
            //      (forward = from the stopped train to the winch), scaled MineHallK; the lens / target are Isabel's view x K.
            if (mineHallOn)
            {
                var hall = new GameObject("L3_OreHall_Showcase").transform;
                hall.SetParent(marks, false);
                var lay = hall.gameObject.AddComponent<DigiPhant.ShowcaseStageLayout>();
                lay.stationNumber = 3;
                lay.playInWorld = true;
                lay.worldScale = MineHallK;
                Transform Sub(string n, Vector3 pos, Quaternion rot) { var t = new GameObject(n).transform; t.SetParent(hall, false); t.SetPositionAndRotation(pos, rot); return t; }
                var rot = Quaternion.LookRotation(mineHallF, Vector3.up);
                Vector3 W(Vector3 local) { return mineHallO + mineHallR * (local.x * MineHallK) + Vector3.up * (local.y * MineHallK) + mineHallF * (local.z * MineHallK); }
                lay.playOrigin = Sub("PlayOrigin", mineHallO - Vector3.up * 0.025f, rot);
                lay.cameraPosition = Sub("CameraPosition", W(new Vector3(0f, 4.48f, -14.90f)), rot);
                lay.cameraTarget = Sub("CameraTarget", W(new Vector3(-0.12f, 1.80f, -0.25f)), rot);
                Mark(marks, "L3_Mark_OreHall", 3, StageMark.Kind.Spot, mineHallO, rot.eulerAngles.y, 6.6f, "the ore hall at the bottom of the mine, right of the stopped train: the claw game (three amethysts for the ghost) is played here, in the real cave, with the main camera (ShowcaseStageLayout L3_OreHall_Showcase, scale " + MineHallK + ")");
                // miners' lamps on four posts round the hall (their glow is in the rock's vertex colours; no extra lights)
                var hmb = new MeshBuilder(3);
                foreach (var c in new[] { new Vector2(-5.6f, -1.2f), new Vector2(5.6f, -1.2f), new Vector2(-5.6f, -4.8f), new Vector2(5.6f, -4.8f) })
                {
                    Vector3 top = mineHallO + mineHallR * c.x + mineHallF * c.y + Vector3.up * (mineHallTrackY - mineHallO.y + 3.6f);
                    float fy = float.NaN;
                    for (float y = top.y; y > mineHallTrackY - 3f; y -= 0.1f) if (CaveAir(new Vector3(top.x, y, top.z)) > 0f) { fy = y - 0.1f; break; }
                    if (float.IsNaN(fy) || CaveAir(top + Vector3.up * 0.3f) > -0.2f) continue;
                    var foot = new Vector3(top.x, fy, top.z);
                    hmb.Box(0, (foot + top) * 0.5f, new Vector3(0.22f, top.y - foot.y, 0.22f));
                    Vector3 lan = top - mineHallR * Mathf.Sign(c.x) * 0.35f + Vector3.down * 0.45f;
                    hmb.Tube(1, new[] { top - mineHallR * Mathf.Sign(c.x) * 0.35f + Vector3.down * 0.1f, lan + Vector3.up * 0.14f }, 0.014f, 4);
                    hmb.Sphere(2, lan, Vector3.one * 0.15f, 1);
                    hmb.Box(0, top + Vector3.down * 0.05f - mineHallR * Mathf.Sign(c.x) * 0.2f, new Vector3(0.5f, 0.1f, 0.12f));
                    lanterns.Add(lan);
                }
                LevelMesh("L3_OreHallLamps", root, hmb, true, "M_L_Timber", "M_L_Iron", "M_L_LanternAmber");
                // the floor under the deposits must be Isabel's face plane (they sit on it): measure it at the deposit area
                float faceErr = 0f;
                Vector3 nrm = new Vector3(0f, 0.65f, -0.76f).normalized;
                for (float fx = -3.5f; fx <= 3.5f; fx += 0.5f)
                    for (float fd = 1.5f; fd <= 5.5f; fd += 0.5f)
                    {
                        Vector3 onFace = W(new Vector3(0f, 3.12f, 0.05f) + Vector3.right * fx + new Vector3(0f, -0.76f, -0.65f) * fd);
                        Vector3 nw = (mineHallR * nrm.x + Vector3.up * nrm.y + mineHallF * nrm.z).normalized;
                        float want = -0.56f * MineHallK, got = float.NaN;
                        for (float u = 1.2f; u > -1.2f; u -= 0.02f) if (CaveAir(onFace + nw * u) > 0f) { got = u; break; }
                        if (float.IsNaN(got)) { faceErr = 9f; continue; }
                        faceErr = Mathf.Max(faceErr, Mathf.Abs(got - want));
                    }
                Log("  levels L3: ore hall (claw game) at " + mineHallO.ToString("F1") + " facing " + mineHallF.ToString("F2") + ", scale " + MineHallK + ", face floor within " + faceErr.ToString("F2") + " m of Isabel's plane" + (faceErr > 0.2f ? "  WARN the deposits would float / sink" : ""));
                Note("L3: the claw game (three amethysts for the ghost) is played in the ore hall at the bottom of the mine with the main camera; ShowcaseStageLayout 'L3_OreHall_Showcase' (station 3, playInWorld) gives the stage origin, scale and view.");
            }

            // ---- riders' sight lines round the bends (8 m ahead from the eyes)
            int clear = 0, total = 0;
            float worst = 1f; int worstI = -1;
            for (int n = 0; n < inMine.Count; n += 4)
            {
                int i = inMine[n], j = Mathf.Min(coaster.n - 1, i + Mathf.RoundToInt(8f / coaster.sp));
                Vector3 e = coaster.P[i] + coaster.N[i] * 2.0f, t = coaster.P[j] + coaster.N[j] * 2.0f;
                float hit = SegmentHit(e, t);
                total++;
                if (hit >= 1f) clear++;
                else if (hit < worst) { worst = hit; worstI = i; }
            }
            Log("  levels L3: riders' sight 8 m ahead clear at " + clear + "/" + total + " points" + (worstI >= 0 ? " (narrow bends: worst blocked at " + (worst * 8f).ToString("F1") + " m, s = " + (worstI * coaster.sp).ToString("F0") + ")" : ""));
            Log("  levels L3: narrow bore r " + CaveR + " m, " + (caveShafts.Count / 2) + " crossing shaft segments, " + frames + " timber frames (" + frameSkips + " left out), " + lanterns.Count + " miners' lamps, " + gems.Count + " glowing gem clusters, " + lightSpots.Count + " point lights");
            Note("L3: the mine is dug down into the ground: a narrow bore that spirals down two turns (7.5 m a turn) to the ore hall at the bottom, then a chain lift back up and out of the north portal. Light comes from the miners' lamps (amber) and the glowing gems. Wispy appears beside the track (L3_Mark_Ghost) and asks for three amethysts.");

            // cameras: the mine gate from the ridge tunnel, the full turn from the train, the ghost from the riders
            int stopMid = inMine.Count > 0 ? inMine[inMine.Count / 2] : 0, stopEnd = stopMid;
            foreach (var s in coaster.sections) if (s.label == "Boss_Mine") { stopMid = Idx(coaster, (s.first + s.last) / 2); stopEnd = Idx(coaster, s.last); }
            Vector3 gp = coaster.P[gi];
            int gb = Mathf.Max(0, gi - Mathf.RoundToInt(10f / coaster.sp));
            camLevelSpecs.Add(new CamSpec { name = "Cam35_L3_MineGate", pos = coaster.P[gb] + coaster.N[gb] * 2.2f, target = gp + Vector3.up * 2.4f, fov = 62f, near = 0.1f });
            // WFT: L3 v3 - the spiral down: from the riders' eyes half way down the first turn, looking along the bend and down
            int hv = inMine[Mathf.Min(inMine.Count - 1, inMine.Count / 4)], hv2 = Mathf.Min(coaster.n - 1, hv + Mathf.RoundToInt(10f / coaster.sp));
            camLevelSpecs.Add(new CamSpec { name = "Cam36_L3_SpiralDown", pos = coaster.P[hv] + coaster.N[hv] * 2.2f - coaster.T[hv] * 1.0f, target = coaster.P[hv2] + coaster.N[hv2] * 0.9f, fov = 70f, near = 0.1f });
            if (mineHallOn)
            {
                Vector3 W(Vector3 local) { return mineHallO + mineHallR * (local.x * MineHallK) + Vector3.up * (local.y * MineHallK) + mineHallF * (local.z * MineHallK); }
                camLevelSpecs.Add(new CamSpec { name = "Cam37a_L3_OreHall", pos = W(new Vector3(0f, 4.48f, -14.90f)), target = W(new Vector3(-0.12f, 1.80f, -0.25f)), fov = 52f, near = 0.1f });
            }
            // the mountain from above (the old full turn had opened a hole in its top at about (118, 68))
            camLevelSpecs.Add(new CamSpec { name = "Cam37b_L3_MountainTop", pos = new Vector3(118f, 62f, 40f), target = new Vector3(118f, 10f, 72f), fov = 50f, near = 0.3f });
            Vector3 gh = float.IsNaN(caveGhost.x) ? coaster.P[stopEnd] : caveGhost;
            int eyeI = Mathf.Max(0, stopEnd + Mathf.RoundToInt(5f / coaster.sp));
            camLevelSpecs.Add(new CamSpec { name = "Cam37_L3_GhostOnTrack", pos = coaster.P[eyeI] + coaster.N[eyeI] * 1.9f - coaster.T[eyeI] * 1.2f, target = gh + Vector3.up * 1.9f, fov = 64f, near = 0.1f });
        }

        /// <summary>WFT: L3 v3 - rock checks on the cave field: over every bore (centre line and 1.8 m to each side) the rock up
        /// to the mountain's outside, and to the next bore above (the spiral's layers), away from the two portals. Thin rock is
        /// what opened the old hole at the top (two crossing bores and less than one 0.75 m mesh cell of rock).</summary>
        static void MineRockChecks()
        {
            if (caveC == null) return;
            float skyMin = float.MaxValue, layerMin = float.MaxValue; Vector3 skyAt = Vector3.zero, layerAt = Vector3.zero;
            int cols = 0;
            for (int i = 0; i < caveC.Count; i += 2)
            {
                Vector3 c = caveC[i];
                if (c.z < MineSouthFace + MinePortalBand || c.z > MineCliffZ - MinePortalBand) continue;
                Vector3 t = caveC[Mathf.Min(caveC.Count - 1, i + 1)] - caveC[Mathf.Max(0, i - 1)]; t.y = 0f;
                if (t.sqrMagnitude < 1e-6f) continue;
                t.Normalize();
                Vector3 sd = new Vector3(t.z, 0f, -t.x);
                foreach (float off in new[] { 0f, -1.8f, 1.8f })
                {
                    Vector3 q = c + sd * off;
                    if (CaveAir(q) > 0f) continue;
                    cols++;
                    float y = q.y;
                    while (y < q.y + 12f && CaveAir(new Vector3(q.x, y, q.z)) < 0f) y += 0.1f;
                    float airTop = y;
                    float y2 = y;
                    while (y2 < airTop + 40f && CaveAir(new Vector3(q.x, y2, q.z)) >= 0f && MineRock(new Vector3(q.x, y2, q.z)) < 0f) y2 += 0.1f;
                    float th = y2 - airTop;
                    if (MineRock(new Vector3(q.x, y2, q.z)) >= 0f) { if (th < skyMin) { skyMin = th; skyAt = new Vector3(q.x, airTop, q.z); } }
                    else if (th < layerMin) { layerMin = th; layerAt = new Vector3(q.x, airTop, q.z); }
                }
            }
            Log("  levels L3: rock over the bores (" + cols + " columns, portals excluded): to the outside min " + (skyMin < float.MaxValue ? skyMin.ToString("F2") + " m at " + skyAt.ToString("F1") : "-") +
                "; between the spiral's layers min " + (layerMin < float.MaxValue ? layerMin.ToString("F2") + " m at " + layerAt.ToString("F1") : "-") +
                (skyMin < MineRockTop - 0.15f ? "  WARN rock to the outside thinner than " + MineRockTop + " m" : "") +
                (layerMin < 1.0f ? "  WARN rock between bores thinner than 1 m (the mesh would open)" : ""));
        }

        /// <summary>WFT: L3 v3 - rays straight down from the sky over the mountain (every 0.5 m, portals excluded): the first
        /// surface each meets must be the mountain's outside, never the cave inside (= a hole you can see from above).</summary>
        static void MineSkyHoles(List<Vector3> verts, List<int> inner, List<int> outer)
        {
            const float cell = 1f;
            var grid = new Dictionary<long, List<int>>();
            var all = new List<int>(outer.Count + inner.Count); all.AddRange(outer); all.AddRange(inner);
            for (int t = 0; t + 2 < all.Count; t += 3)
            {
                Vector3 a = verts[all[t]], b = verts[all[t + 1]], c = verts[all[t + 2]];
                int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / cell), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / cell);
                int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / cell), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / cell);
                for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                {
                    long k = ((long)x << 32) ^ (uint)z; List<int> l;
                    if (!grid.TryGetValue(k, out l)) grid[k] = l = new List<int>();
                    l.Add(t);
                }
            }
            int rays = 0, holes = 0; Vector3 first = Vector3.zero;
            for (float x = MineX0 + 1f; x < MineX1 - 1f; x += 0.5f)
                for (float z = MineSouthFace + MinePortalBand; z < MineCliffZ - MinePortalBand; z += 0.5f)
                {
                    List<int> l;
                    if (!grid.TryGetValue(((long)Mathf.FloorToInt(x / cell) << 32) ^ (uint)Mathf.FloorToInt(z / cell), out l)) continue;
                    float best = float.NegativeInfinity; bool innerHit = false;
                    foreach (int t in l)
                    {
                        Vector3 a = verts[all[t]], b = verts[all[t + 1]], c = verts[all[t + 2]];
                        float det = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                        if (Mathf.Abs(det) < 1e-9f) continue;
                        float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / det;
                        float l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / det;
                        float l3 = 1f - l1 - l2;
                        if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                        float y = l1 * a.y + l2 * b.y + l3 * c.y;
                        if (y > best) { best = y; innerHit = t >= outer.Count; }
                    }
                    if (float.IsNegativeInfinity(best)) continue;
                    rays++;
                    if (innerHit) { if (holes == 0) first = new Vector3(x, best, z); holes++; }
                }
            Log("  levels L3: sky check over the cave mountain: " + rays + " rays from above, " + holes + " reach the cave inside first" +
                (holes > 0 ? "  WARN hole in the mountain top at " + first.ToString("F1") : " (no holes: only the entrance and the exit open)"));
        }

        /// <summary>Lowest surface above p (+inf when nothing).</summary>
        /// <summary>Lowest scene surface straight above p (all triangles, no grid: for one-off checks).</summary>
        static float CeilAbove(Vector3 p)
        {
            float best = float.PositiveInfinity;
            for (int id = 0; id < sceneTris.owner.Count; id++)
            {
                Vector3 a = sceneTris.v[id * 3], b = sceneTris.v[id * 3 + 1], c = sceneTris.v[id * 3 + 2];
                if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) <= p.y) continue;
                if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > p.x || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < p.x) continue;
                if (Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > p.z || Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < p.z) continue;
                float det = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(det) < 1e-9f) continue;
                float l1 = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / det;
                float l2 = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / det;
                float l3 = 1f - l1 - l2;
                if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                float y = l1 * a.y + l2 * b.y + l3 * c.y;
                if (y > p.y && y < best) best = y;
            }
            return best;
        }

        static float CeilAt(Vector3 p)
        {
            float best = float.PositiveInfinity;
            foreach (int id in TrisNear(p, 0.01f))
            {
                Vector3 a = sceneTris.v[id * 3], b = sceneTris.v[id * 3 + 1], c = sceneTris.v[id * 3 + 2];
                float det = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(det) < 1e-9f) continue;
                float l1 = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / det;
                float l2 = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / det;
                float l3 = 1f - l1 - l2;
                if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                float y = l1 * a.y + l2 * b.y + l3 * c.y;
                if (y > p.y && y < best) best = y;
            }
            return best;
        }

        /// <summary>Fraction (0..1) along a -> b of the first scene triangle hit; 1 = clear.</summary>
        static float SegmentHit(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float L = d.magnitude, best = 1f;
            if (L < 1e-4f) return 1f;
            var seen = new HashSet<int>();
            for (float t = 0f; t <= L; t += TriCell * 0.5f)
            {
                Vector3 q = a + d * (t / L);
                foreach (int id in TrisNear(q, 0.5f))
                {
                    if (!seen.Add(id)) continue;
                    Vector3 v0 = sceneTris.v[id * 3], v1 = sceneTris.v[id * 3 + 1], v2 = sceneTris.v[id * 3 + 2];
                    Vector3 e1 = v1 - v0, e2 = v2 - v0, pv = Vector3.Cross(d, e2);
                    float det = Vector3.Dot(e1, pv);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    float inv = 1f / det; Vector3 tv = a - v0;
                    float u = Vector3.Dot(tv, pv) * inv; if (u < 0f || u > 1f) continue;
                    Vector3 qv = Vector3.Cross(tv, e1);
                    float v = Vector3.Dot(d, qv) * inv; if (v < 0f || u + v > 1f) continue;
                    float tt = Vector3.Dot(e2, qv) * inv;
                    if (tt > 0.02f && tt < best) best = tt;
                }
            }
            return best;
        }

        /// <summary>Surface nets over the mine rock (rock = inside the mountain and outside the cave air). Two submeshes:
        /// the outer snow / slate skin (M_SR_RidgeSnow) and the cave inside (M_SR_TunnelRock), both vertex coloured.</summary>
        static GameObject BuildCaveMesh(Transform root, List<Vector3> lanterns, List<Vector3> gems, float floorY)
        {
            const float cs = 0.75f;
            float minH = float.MaxValue, maxH = float.MinValue;
            for (float x = MineX0; x <= MineX1; x += 2f) for (float z = MineZ0; z <= MineZ1; z += 2f) { minH = Mathf.Min(minH, H(x, z)); maxH = Mathf.Max(maxH, MineHeight(x, z)); }
            float y0 = minH - 3f, y1 = maxH + 1.5f;
            foreach (var c in caveC) y0 = Mathf.Min(y0, c.y - CaveLift - 3f);   // WFT: L3 v3 - the bores go down into the ground
            if (mineHallOn) y0 = Mathf.Min(y0, mineHallTrackY - 3f);
            int nx = Mathf.CeilToInt((MineX1 - MineX0) / cs), ny = Mathf.CeilToInt((y1 - y0) / cs), nz = Mathf.CeilToInt((MineZ1 - MineZ0) / cs);
            var f = new float[nx + 1, ny + 1, nz + 1];
            Func<Vector3, float> F = p => { float m = MineRock(p); return m > 1.6f ? m : Mathf.Max(m, -CaveAir(p)); };   // > 0 outside the rock
            for (int i = 0; i <= nx; i++)
                for (int k = 0; k <= nz; k++)
                    for (int j = 0; j <= ny; j++)
                        f[i, j, k] = F(new Vector3(MineX0 + i * cs, y0 + j * cs, MineZ0 + k * cs));
            var vid = new Dictionary<int, int>();
            var verts = new List<Vector3>();
            Func<int, int, int, int> key = (i, j, k) => (i * (ny + 1) + j) * (nz + 1) + k;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                    for (int k = 0; k < nz; k++)
                    {
                        int neg = 0;
                        for (int c = 0; c < 8; c++) if (f[i + (c & 1), j + ((c >> 1) & 1), k + ((c >> 2) & 1)] < 0f) neg++;
                        if (neg == 0 || neg == 8) continue;
                        Vector3 sum = Vector3.zero; int cnt = 0;
                        for (int e = 0; e < 12; e++)
                        {
                            int a = CubeEdge[e, 0], b = CubeEdge[e, 1];
                            int ai = i + (a & 1), aj = j + ((a >> 1) & 1), ak = k + ((a >> 2) & 1);
                            int bi = i + (b & 1), bj = j + ((b >> 1) & 1), bk = k + ((b >> 2) & 1);
                            float fa = f[ai, aj, ak], fb = f[bi, bj, bk];
                            if ((fa < 0f) == (fb < 0f)) continue;
                            float t = fa / (fa - fb);
                            sum += Vector3.Lerp(new Vector3(ai, aj, ak), new Vector3(bi, bj, bk), t); cnt++;
                        }
                        Vector3 g = sum / cnt;
                        vid[key(i, j, k)] = verts.Count;
                        verts.Add(new Vector3(MineX0 + g.x * cs, y0 + g.y * cs, MineZ0 + g.z * cs));
                    }
            var inner = new List<int>(); var outer = new List<int>();
            // The four cells are ordered around the positive grid axis at each edge below.
            // Use the field's sign change to set winding; warped quads can flip a cross-product test.
            Action<int, int, int, int, bool> quad = (a, b, c, d, flip) =>
            {
                Vector3 mid = (verts[a] + verts[b] + verts[c] + verts[d]) * 0.25f;
                var list = CaveAir(mid) < 1.4f ? inner : outer;
                if (!flip) { list.Add(a); list.Add(b); list.Add(c); list.Add(a); list.Add(c); list.Add(d); }
                else { list.Add(a); list.Add(c); list.Add(b); list.Add(a); list.Add(d); list.Add(c); }
            };
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= ny; j++)
                    for (int k = 0; k <= nz; k++)
                    {
                        float f0v = f[i, j, k];
                        // x edge
                        if (i < nx && j > 0 && k > 0 && j < ny && k < nz && (f0v < 0f) != (f[i + 1, j, k] < 0f))
                        {
                            int a, b, c, d;
                            if (vid.TryGetValue(key(i, j - 1, k - 1), out a) && vid.TryGetValue(key(i, j, k - 1), out b) && vid.TryGetValue(key(i, j, k), out c) && vid.TryGetValue(key(i, j - 1, k), out d))
                                quad(a, b, c, d, f0v >= 0f);
                        }
                        if (j < ny && i > 0 && k > 0 && i < nx && k < nz && (f0v < 0f) != (f[i, j + 1, k] < 0f))
                        {
                            int a, b, c, d;
                            if (vid.TryGetValue(key(i - 1, j, k - 1), out a) && vid.TryGetValue(key(i, j, k - 1), out b) && vid.TryGetValue(key(i, j, k), out c) && vid.TryGetValue(key(i - 1, j, k), out d))
                                quad(a, b, c, d, f0v >= 0f);
                        }
                        if (k < nz && i > 0 && j > 0 && i < nx && j < ny && (f0v < 0f) != (f[i, j, k + 1] < 0f))
                        {
                            int a, b, c, d;
                            if (vid.TryGetValue(key(i - 1, j - 1, k), out a) && vid.TryGetValue(key(i, j - 1, k), out b) && vid.TryGetValue(key(i, j, k), out c) && vid.TryGetValue(key(i - 1, j, k), out d))
                                quad(a, b, c, d, f0v >= 0f);
                        }
                    }
            MineSkyHoles(verts, inner, outer);   // WFT: L3 v3
            // normals from the field, colours: snow on top / slate on steep faces outside; inside darker with depth
            var norms = new List<Vector3>(verts.Count); var cols = new List<Color>(verts.Count);
            const float e2 = 0.3f;
            Color snow = new Color(1.0f, 0.98f, 1.0f), slate = new Color(0.70f, 0.68f, 0.80f), rock = new Color(0.62f, 0.58f, 0.72f), amber = new Color(1.0f, 0.70f, 0.42f);
            foreach (var v in verts)
            {
                Vector3 n = new Vector3(F(v + Vector3.right * e2) - F(v - Vector3.right * e2), F(v + Vector3.up * e2) - F(v - Vector3.up * e2), F(v + Vector3.forward * e2) - F(v - Vector3.forward * e2)).normalized;
                norms.Add(n);
                float air = CaveAir(v);
                if (air < 1.4f)
                {
                    // bright at the gate, darkest in the middle, the open north portal brings light back
                    float depth = Mathf.Min(Smooth01(MineSouthFace + 1f, MineSouthFace + 16f, v.z), 1f - Smooth01(MineCliffZ - 9f, MineCliffZ, v.z));
                    // (the colour is also the occlusion that keeps sky reflection / rim / sheen out: dark here = really dark)
                    float b = Mathf.Lerp(0.36f, 0.12f, depth) * (0.76f + 0.37f * Mathf.PerlinNoise(v.z * 0.65f + v.x * 0.48f, v.y * 1.55f));   // the gate face is in the sunset shadow: start near its brightness
                    if (mineHallOn)   // WFT: L3 v3 - the ore hall is lit for the claw game (the face is what the players look at)
                    {
                        Vector3 hq = MineHallLocal(v);
                        float lit = (1f - Smooth01(6.0f, 8.5f, Mathf.Abs(hq.x))) * (1f - Smooth01(1.5f, 3.5f, hq.z)) * Smooth01(-12.5f, -9.5f, hq.z);
                        b = Mathf.Lerp(b, 0.34f * (0.82f + 0.36f * Mathf.PerlinNoise(v.x * 0.45f + v.z * 0.45f, v.y * 2.1f)), lit);   // strata on the ore face
                    }
                    Color c = rock * b;
                    if (n.y > 0.6f) c = Color.Lerp(c, new Color(0.72f, 0.66f, 0.80f) * b * 1.15f, 0.6f);   // dusty floor
                    float warm = 0f;
                    foreach (var l in lanterns) { float d = (v - l).sqrMagnitude; if (d < 30f) warm += Mathf.Exp(-d / 5f); }
                    c += amber * Mathf.Min(0.6f, warm * 0.55f);
                    float glint = 0f;
                    foreach (var g in gems) { float d = (v - g).sqrMagnitude; if (d < 16f) glint += Mathf.Exp(-d / 3f); }
                    c += new Color(0.62f, 0.42f, 0.95f) * Mathf.Min(0.16f, glint * 0.14f);   // the gems' lilac glow on the rock
                    c.a = 1f;
                    cols.Add(c);
                }
                else
                {
                    Color c = Color.Lerp(slate, snow, Smooth01(0.35f, 0.72f, n.y));
                    c.a = 1f;
                    cols.Add(c);
                }
            }
            var mesh = new Mesh { name = "L3_CaveMountain", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetColors(cols);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(outer, 0); mesh.SetTriangles(inner, 1);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, Gen + "/Meshes/L3_CaveMountain.asset");
            var go = new GameObject("L3_CaveMountain");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { Mat("M_SR_RidgeSnow"), Mat("M_SR_TunnelRock") };
            mr.shadowCastingMode = ShadowCastingMode.On;
            Log("  levels L3: cave mountain " + nx + "x" + ny + "x" + nz + " cells, " + verts.Count + " vertices, " + (outer.Count / 3) + " outside + " + (inner.Count / 3) + " cave triangles");
            return go;
        }

        static string FxFirst(ParticleSystem ps)
        {
            var buf = new ParticleSystem.Particle[ps.main.maxParticles];
            int n = ps.GetParticles(buf);
            if (n == 0) return "";
            var r = ps.GetComponent<ParticleSystemRenderer>();
            return ", first at " + buf[0].position.ToString("F2") + " size " + buf[0].GetCurrentSize(ps).ToString("F2") + " colour " + buf[0].GetCurrentColor(ps) + ", renderer " + (r != null && r.enabled) + " mat " + (r != null && r.sharedMaterial != null ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "none");
        }

        static readonly int[,] CubeEdge = { { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 }, { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 }, { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 } };

        // ================================================================== L4 dark castle hall
        static Vector3 CakeW { get { return PartyOrigin + CakeC; } }   // cake centre on the hall floor (world)
        static float HallFloorW { get { return PartyOrigin.y + HF; } }

        static void BuildLevel4(Transform root)
        {
            var marks = Group("Marks", root);
            if (!PartyHallOn) { Log("  WARN levels L4: no party hall (procedural castle off)"); return; }
            var castle = GameObject.Find("FairyCastle");
            var mgo = new GameObject("L4_PartyHallMood");
            mgo.transform.SetParent(levelsDyn, false);
            partyMood = mgo.AddComponent<PartyHallMood>();
            var cake = new List<Renderer>(); var hall = new List<Renderer>(); var partyOnly = new List<GameObject>();
            if (castle != null)
                foreach (var r in castle.GetComponentsInChildren<Renderer>(true))
                {
                    for (var t = r.transform; t != null; t = t.parent)
                    {
                        if (t.name.StartsWith("Castle_BirthdayCake")) { cake.Add(r); break; }
                        if (t.name.StartsWith("Castle_PartyHall") || t.name.StartsWith("Castle_PartyProps")) { hall.Add(r); break; }
                    }
                    if (r.name.StartsWith("Castle_PartyCandleFlame") || r.name.StartsWith("Castle_PartyFlameAura") || r.name.StartsWith("Castle_PartyWish")) partyOnly.Add(r.gameObject);
                }
            partyMood.cake = cake.ToArray(); partyMood.hall = hall.ToArray(); partyMood.partyOnly = partyOnly.ToArray();
            partyMood.mood = 0f;
            Log("  levels L4: hall mood drives " + cake.Count + " cake renderers, " + hall.Count + " hall renderers, " + partyOnly.Count + " party-only objects");

            // ---- L4 (2026-12-07): the puzzle room against the keep's east face, its doors, Isabel's in-world jigsaw and the
            //      cake's four candles (WFT_Builder_Levels_Castle4.cs); the old foyer in front of the keep is gone
            BuildL4Room(root, marks, HallFloorW, CakeW);
        }

        /// <summary>Riders' eye position when the train stands at the castle end station (front coach).</summary>
        static Vector3 RidersEyeAtFinish()
        {
            int last = coaster.n - 1;
            foreach (var s in coaster.sections) if (s.kind == "station") last = Idx(coaster, s.last);
            int i = Mathf.Max(0, last - Mathf.RoundToInt(1.4f / coaster.sp));
            return coaster.P[i] + coaster.N[i] * 1.55f;
        }

        // ================================================================== L5 party
        const float LoopRDefault = 4.55f;

        static void BuildLevel5(Transform root)
        {
            var marks = Group("Marks", root);
            if (!PartyHallOn) return;
            float fy = HallFloorW;
            Vector3 c = CakeW;
            Vector3 hc = new Vector3(PartyOrigin.x, fy, PartyOrigin.z);

            // ---- the walk round the cake: the widest free ring
            float bestR = LoopRDefault, bestFree = -1f;
            foreach (float r in new[] { 4.3f, 4.45f, 4.6f, 4.75f, 4.9f, 5.05f })
            {
                float free = float.MaxValue;
                for (int i = 0; i < 48; i++)
                {
                    float a = i * Mathf.PI * 2f / 48f;
                    string w;
                    free = Mathf.Min(free, FreeRadius(OnFloor(c + new Vector3(Mathf.Cos(a) * r, 0.5f, Mathf.Sin(a) * r), 0.8f), GiraffeH, out w));
                }
                if (free > bestFree + 0.02f) { bestFree = free; bestR = r; }
            }
            var loop = new List<Vector3>();
            for (int i = 0; i < 24; i++)
            {
                float a = -Mathf.PI / 2f - i * Mathf.PI * 2f / 24f;   // from the front (door side), clockwise seen from above
                loop.Add(OnFloor(c + new Vector3(Mathf.Cos(a) * bestR, 0.5f, Mathf.Sin(a) * bestR), 0.8f) + Vector3.up * 0.02f);
            }
            var loopP = MakePath(marks, "L5_Path_CakeLoop", 5, loop, 2f * bestFree, 0.9f, true, "everyone walks once round the cake (single file: Evaluate(d - k * 1.6)); radius " + bestR.ToString("F2") + " m");
            PathClearance(loopP, GiraffeH, GiraffeR + 0.1f);
            PreviewTube("CakeLoop", loop.Concat(new[] { loop[0] }).Select(p => p + Vector3.up * 0.04f).ToList(), 0.04f, "M_L_LanternMint");

            // ---- the gift vending machine: the freest spot by the hall wall, clear of the loop and the doorway
            Vector3 vp = Vector3.zero; float vyaw = 0f, vscore = float.MinValue, vfree = 0f;
            for (int k = 0; k < 48; k++)
            {
                float a = k * Mathf.PI * 2f / 48f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 p = OnFloor(hc + dir * (HAp - 0.85f) + Vector3.up * 0.5f, 0.8f);
                if (Mathf.Abs(p.y - fy) > 0.2f) continue;
                if (Mathf.Abs(p.x - hc.x) < 3.0f && p.z < hc.z - 2f) continue;                        // the doorway approach
                float dl = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.z));
                if (p.x > hc.x && Mathf.Abs(p.z - L4DoorZ) < 4.5f) continue; // east hall entrance and door swing
                if (dl < bestR + GiraffeR + 0.95f) continue;                                           // the loop
                string w;
                float free = FreeRadius(p, 2.1f, out w);
                if (free < 0.8f) continue;
                float score = Mathf.Min(free, 1.2f) + 0.6f * Vector3.Dot(dir, Vector3.back);           // prefer the front, seen from the door
                if (score > vscore) { vscore = score; vp = p; vyaw = LookYaw(p, hc); vfree = free; }
            }
            bool inHall = vscore > float.MinValue;
            if (!inHall)
            {
                // fallback: the courtyard just outside the castle door, beside the end station
                vp = OnFloor(new Vector3(-4.5f, fy + 0.5f, 172.5f), 2f); vyaw = 90f;
                Log("  WARN levels L5: no free spot by the hall wall, the vending machine goes outside the door");
            }
            if (inHall)
            {
                vp = new Vector3(-1.25f, fy, 188.75f);
                vyaw = 166.85f;
            }
            var vm = BuildVendingMachine(root, vp, vyaw);
            AddTrisUnder(vm.transform);
            Quaternion vr = Quaternion.Euler(0f, vyaw, 0f);
            Vector3 vf = vr * Vector3.forward, vright = vr * Vector3.right;
            Mark(marks, "L5_Mark_Vending", 5, StageMark.Kind.Spot, vp, vyaw, 0.75f, "gift vending machine (1.2 x 2.1 x 0.9 m, front = +Z of this mark), free radius " + vfree.ToString("F2") + " m");
            Mark(marks, "L5_UI_Exchange", 5, StageMark.Kind.UIPanel, vp + vf * 0.9f + Vector3.up * 1.55f + vright * 0.05f, Quaternion.LookRotation(vf), 0.4f,
                "exchange UI (diamonds -> gift), in front of the machine's screen at eye height", new Vector2(0.8f, 0.55f));
            Mark(marks, "L5_Mark_OutputSlot", 5, StageMark.Kind.Slot, vp + vf * 0.47f + Vector3.up * 0.42f, vyaw, 0.25f, "the gift drops out here (tray at the bottom front)");
            var pick = Mark(marks, "L5_Mark_PickupGift", 5, StageMark.Kind.Character, vp + vf * 1.35f, vyaw + 180f, GiraffeR, "a character stands here to take the gift from the tray");
            CheckMark(pick, GiraffeH);

            // ---- the gift hand-off: the elephant in front of the cake, the givers facing it
            Vector3 ele = OnFloor(c + new Vector3(0f, 0.5f, -(bestR + 0.15f)), 0.8f);
            var eleM = Mark(marks, "L5_Mark_GiftElephant", 5, StageMark.Kind.Character, ele, 180f, ElephantR, "the birthday elephant receives the gifts here, the cake behind it");
            Mark(eleM.transform, "L5_Icon_Elephant", 5, StageMark.Kind.HeadIcon, ele + Vector3.up * (ElephantH + 0.4f), 180f, 0.25f, "head prompt");
            var giverPos = new[] { new Vector3(-1.3f, 0f, -1.8f), new Vector3(1.3f, 0f, -1.8f), new Vector3(0f, 0f, -2.6f) };
            for (int i = 0; i < giverPos.Length; i++)
            {
                Vector3 g = OnFloor(ele + giverPos[i] + Vector3.up * 0.5f, 0.8f);
                var gm = Mark(marks, "L5_Mark_GiftGiver_" + (i + 1), 5, StageMark.Kind.Character, g, LookYaw(g, ele), GiraffeR, "a friend gives the gift from here (facing the elephant)");
                CheckMark(gm, GiraffeH);
            }
            CheckMark(eleM, ElephantH);
            StandIn("Elephant5", ele, 180f, ElephantH, ElephantR * 2f, new Color(0.78f, 0.74f, 0.92f), ele + Vector3.up * (ElephantH + 0.4f));

            // ---- the results panel (diamonds, time, total score: the game computes the score)
            // above and just behind the elephant, between the party (standing toward the door) and the cake
            Vector3 rp = new Vector3(c.x, fy + 2.6f, c.z - bestR + 0.6f);
            Vector3 viewer = new Vector3(c.x, fy + 1.55f, c.z - bestR - 2.0f);
            var res = Mark(marks, "L5_UI_Results", 5, StageMark.Kind.UIPanel, rp, Quaternion.LookRotation(viewer - rp), 0.5f,
                "results panel 1.6 x 1.0 m (the original results screen, in the hall): rows below; the game computes the total from diamonds and time", new Vector2(1.6f, 1.0f));
            string[] rows = { "Diamonds", "Time", "Score" };
            for (int i = 0; i < rows.Length; i++)
                Mark(res.transform, "L5_UI_Results_" + rows[i], 5, StageMark.Kind.UIPanel, rp + Vector3.up * (0.28f - i * 0.28f), res.transform.rotation, 0.1f,
                    rows[i] == "Diamonds" ? "diamonds collected (DiamondCollection.Collected / Total)" : rows[i] == "Time" ? "clear time" : "total score (diamonds + time, from the game)", new Vector2(1.4f, 0.24f));
            Note("L5: vending machine L5_Mark_Vending (exchange UI L5_UI_Exchange, output L5_Mark_OutputSlot, pickup L5_Mark_PickupGift); the elephant L5_Mark_GiftElephant and givers L5_Mark_GiftGiver_1..3; the walk round the cake L5_Path_CakeLoop; results L5_UI_Results(_Diamonds/_Time/_Score). The boss-fight music is the game side's.");
            Log("  levels L5: cake loop radius " + bestR.ToString("F2") + " m (free radius " + bestFree.ToString("F2") + " m), vending machine " + (inHall ? "in the hall" : "outside") + " at " + vp.ToString("F1") + " facing " + vyaw.ToString("F0") + " deg");

            camLevelSpecs.Add(new CamSpec { name = "Cam40_L5_VendingMachine", pos = vp + vf * 4.2f + Vector3.up * 1.8f + vright * 1.2f, target = vp + Vector3.up * 1.1f, fov = 58f, near = 0.1f });
            camLevelSpecs.Add(new CamSpec { name = "Cam41_L5_CakeLoop", pos = hc + new Vector3(4.6f, 7.6f, -5.6f), target = c + Vector3.up * 0.8f, fov = 70f, near = 0.1f });
        }

        static GameObject BuildVendingMachine(Transform root, Vector3 foot, float yaw)
        {
            var mb = new MeshBuilder(8);
            const int sBody = 0, sTrim = 1, sDark = 2, sGlass = 3, sScreen = 4, sGiftA = 5, sGiftB = 6, sGiftC = 7;
            float W = 1.2f, Hh = 2.0f, D = 0.85f;
            float gx = -0.12f, gw = 0.82f, gy0 = 0.75f, gh = 1.1f, zf = D * 0.5f, cav = 0.32f;
            // body: a solid back block plus a front frame round the window, so the gift shelves sit in a real cavity
            mb.Box(sBody, new Vector3(0f, Hh * 0.5f + 0.05f, (-D * 0.5f + zf - cav) * 0.5f), new Vector3(W, Hh, D - cav));
            {
                float x0 = -W * 0.5f, x1 = W * 0.5f, wx0 = gx - gw * 0.5f, wx1 = gx + gw * 0.5f, y0 = 0.05f, y1 = Hh + 0.05f, zc = zf - cav * 0.5f;
                mb.Box(sBody, new Vector3((x0 + wx0) * 0.5f, (y0 + y1) * 0.5f, zc), new Vector3(wx0 - x0, y1 - y0, cav));
                mb.Box(sBody, new Vector3((wx1 + x1) * 0.5f, (y0 + y1) * 0.5f, zc), new Vector3(x1 - wx1, y1 - y0, cav));
                mb.Box(sBody, new Vector3(gx, (y0 + gy0) * 0.5f, zc), new Vector3(gw, gy0 - y0, cav));
                mb.Box(sBody, new Vector3(gx, (gy0 + gh + y1) * 0.5f, zc), new Vector3(gw, y1 - gy0 - gh, cav));
            }
            mb.Box(sTrim, new Vector3(0f, 0.04f, 0f), new Vector3(W + 0.08f, 0.08f, D + 0.08f));
            mb.Box(sTrim, new Vector3(0f, Hh + 0.09f, 0f), new Vector3(W + 0.1f, 0.08f, D + 0.1f));
            // scalloped crest with a star
            mb.Push(new Vector3(0f, Hh + 0.13f, 0.05f), Quaternion.identity, Vector3.one);
            mb.Lathe(sBody, new[] { V2(0.55f, 0f), V2(0.5f, 0.14f), V2(0.32f, 0.26f), V2(0.001f, 0.3f) }, 24);
            mb.Pop();
            mb.Star(sTrim, new Vector3(0f, Hh + 0.62f, 0.05f), Vector3.right, Vector3.up, Vector3.forward, 5, 0.17f, 0.075f, 0.05f);
            // glass front with shelves of gifts behind it
            mb.Box(sDark, new Vector3(gx, gy0 + gh * 0.5f, zf - cav + 0.01f), new Vector3(gw, gh, 0.02f));
            for (int s = 0; s < 3; s++)
            {
                float sy = gy0 + 0.05f + s * 0.36f;
                mb.Box(sTrim, new Vector3(gx, sy, zf - 0.1f), new Vector3(gw, 0.025f, 0.2f));
                for (int g = 0; g < 3; g++)
                {
                    float x = gx - 0.26f + g * 0.26f, sz = 0.13f + 0.03f * ((s + g) % 2);
                    int sm = sGiftA + (s + g) % 3;
                    mb.Box(sm, new Vector3(x, sy + 0.012f + sz * 0.5f, zf - 0.1f), new Vector3(sz * 1.1f, sz, sz));
                    mb.Box(sTrim, new Vector3(x, sy + 0.012f + sz * 0.5f, zf - 0.1f), new Vector3(sz * 1.12f, sz * 1.02f, 0.025f));
                }
            }
            mb.Box(sGlass, new Vector3(gx, gy0 + gh * 0.5f, zf + 0.005f), new Vector3(gw, gh, 0.01f));
            mb.Tube(sTrim, new[] { new Vector3(gx - gw * 0.5f, gy0, zf + 0.02f), new Vector3(gx - gw * 0.5f, gy0 + gh, zf + 0.02f), new Vector3(gx + gw * 0.5f, gy0 + gh, zf + 0.02f), new Vector3(gx + gw * 0.5f, gy0, zf + 0.02f), new Vector3(gx - gw * 0.5f, gy0, zf + 0.02f) }, 0.022f, 5);
            // control panel: screen, diamond slot, three buttons
            float px = 0.43f;
            mb.Box(sScreen, new Vector3(px, 1.6f, zf + 0.012f), new Vector3(0.22f, 0.16f, 0.02f));
            mb.Box(sDark, new Vector3(px, 1.36f, zf + 0.012f), new Vector3(0.05f, 0.12f, 0.02f));
            for (int b = 0; b < 3; b++) mb.Sphere(b == 1 ? sGiftB : sGiftA, new Vector3(px, 1.12f - b * 0.11f, zf + 0.02f), new Vector3(0.04f, 0.04f, 0.02f), 1);
            // output tray: a dark recess with a pearl flap
            mb.Box(sDark, new Vector3(0f, 0.42f, zf - 0.08f), new Vector3(0.62f, 0.3f, 0.18f));
            mb.Box(sTrim, new Vector3(0f, 0.27f, zf + 0.01f), new Vector3(0.7f, 0.03f, 0.04f));
            mb.Box(sTrim, new Vector3(0f, 0.58f, zf + 0.01f), new Vector3(0.7f, 0.03f, 0.04f));
            var go = LevelMesh("L5_GiftVendingMachine", root, mb, true, "M_L_VendBody", "M_L_VendTrim", "M_L_VendDark", "M_L_VendGlass", "M_L_VendScreen", "M_L_GiftA", "M_L_GiftB", "M_L_GiftC");
            go.transform.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        // ================================================================== after the cameras: level cameras, photo, hooks doc
        static void FinishLevels()
        {
            if (!LevelsOn) return;
            var root = GameObject.Find("_PreviewCameras");
            if (root != null)
                foreach (var cs in camLevelSpecs)
                {
                    var cam = Cam(root.transform, cs.name, cs.pos, cs.target, cs.fov, false);
                    if (cs.near > 0f) cam.nearClipPlane = cs.near;
                }
            if (partyMood != null)
            {
                var l = GameObject.Find("WarmLight_PartyHall");
                if (l != null) partyMood.hallLight = l.GetComponent<Light>();
                RenderCakePhoto();
            }
            var bridge = UnityEngine.Object.FindAnyObjectByType<DigiPhantTrackBridge>();
            if (bridge != null) { bridge.kitchenFight = kitchenFight; bridge.partyMood = partyMood; bridge.revealAtFinish = false; }
            // story v2: the glue that opens the foyer door / lights the hall when the candle is beaten and moves the train
            // from the mist stop to the forest pickup in the team's ride (our bridge does the forest move itself)
            if (levelsDyn != null)
            {
                var gg = new GameObject("_StoryFlow");
                gg.transform.SetParent(levelsDyn, false);
                var glue = gg.AddComponent<StoryFlowGlue>();
                glue.doors = l4HallDoor;
                glue.roomDoor = l4RoomDoor;
                glue.frontDoor = l4FrontDoor;
                glue.candles = l4Candles;
                glue.partyMood = partyMood;
                glue.director = UnityEngine.Object.FindAnyObjectByType<BossDirector>();
                Log("  levels: story flow glue (forest move + puzzle room door / hall doors / hall lights / candles), room door " + (glue.roomDoor != null) + ", hall doors " + (glue.doors != null) + ", candles " + (glue.candles != null) + ", hall mood " + (partyMood != null));
            }
            WriteStageHooks();
        }

        static void RenderCakePhoto()
        {
            string path = Gen + "/Textures/Puzzle_CakePhoto.png";
            partyMood.Init();
            partyMood.SetMood(1f, 0f);
            Vector3 c = CakeW;
            Vector3 pos = new Vector3(c.x + 0.4f, HallFloorW + 2.2f, 176.6f);
            var go = new GameObject("_CakePhotoCam");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(c + Vector3.up * 3.6f - pos);
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 58f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
            cam.enabled = false;
            var cd = cam.GetUniversalAdditionalCameraData(); cd.renderPostProcessing = true; cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            try { RenderCameraToPng(cam, path, 1024, 1024); }
            catch (Exception e) { Log("  WARN levels L4: cake photo " + e.Message); }
            UnityEngine.Object.DestroyImmediate(go);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Log("  levels L4: puzzle photo " + path + (tex != null ? " " + tex.width + "x" + tex.height : " MISSING"));
            if (l4Layout != null) l4Layout.cakePicture = tex;   // Isabel's jigsaw shows the revealed cake
            // (no stand-in panel in the foyer: Isabel's ShowcasePuzzle builds its own puzzle stage and camera)
            partyMood.SetMood(1f, 0f);   // the saved scene shows the party look in the editor ...
            partyMood.mood = 0f;          // ... and play mode starts dark (PartyHallMood.Init applies 'mood')
        }

        /// <summary>STAGE_HOOKS.md / .json next to the README: every mark and path the game uses, per level.</summary>
        static void WriteStageHooks()
        {
            var md = new StringBuilder();
            md.Append("# Stage hooks (Snow Ridge story levels)\n\nGenerated by the scene builder v" + Version + " - do not edit (rebuilt every build).\n");
            md.Append("Scene: `" + ScenePath + "`. Find a mark at run time with `StageMark.Get(\"name\")`, a path with `GameObject.Find(name).GetComponent<StagePath>()`.\n");
            md.Append("Positions are world metres; yaw = facing (degrees, 0 = +Z). Characters: elephant " + ElephantH + " m tall / " + ElephantR + " m round, giraffes " + GiraffeH + " m / " + GiraffeR + " m.\n\n");
            md.Append("## Components\n\n");
            md.Append("- `StageFX` (fire / smoke / embers): `SetLevel(0..1, seconds)`, `Extinguish()`, `Ignite()`.\n");
            md.Append("- `KitchenFight` on `_LevelsDynamic/L1_KitchenFight`: `SetProgress(p)`, `Victory()`, `ResetFight()`.\n");

            md.Append("- `PartyHallMood` on `_LevelsDynamic/L4_PartyHallMood`: `SetMood(0 dark .. 1 party, seconds)`.\n");
            md.Append("- `DigiPhantTrackBridge`: `AtWalk` (the train stands at the drop-off: matched cues do not move it), `WalkPending`, `SkipWalk()` (moves the train from the forest drop-off to the pickup), `autoSkipWalk`.\n\n");
            string[] titles = { "", "Level 1 - kitchen", "Level 2 - mist stop", "Level 3 - mine", "Level 4 - dark castle hall", "Level 5 - party and results" };
            var json = new StringBuilder("{\n  \"version\": \"" + Version + "\",\n  \"marks\": [\n");
            bool firstM = true;
            for (int lv = 1; lv <= 5; lv++)
            {
                md.Append("## " + titles[lv] + "\n\n");
                foreach (var n in levelHookNotes.Where(s => s.StartsWith("L" + lv + ":"))) md.Append(n.Substring(3).Trim() + "\n\n");
                md.Append("| name | kind | position | yaw | radius / size | note |\n|---|---|---|---|---|---|\n");
                foreach (var m in levelMarks.Where(x => x != null && x.level == lv))
                {
                    Vector3 p = m.transform.position;
                    string sz = m.kind == StageMark.Kind.UIPanel ? m.size.x.ToString("F2") + " x " + m.size.y.ToString("F2") : m.radius.ToString("F2");
                    md.Append("| `" + m.name + "` | " + m.kind + " | " + p.ToString("F2") + " | " + m.transform.eulerAngles.y.ToString("F0") + " | " + sz + " | " + (m.note ?? "").Replace("|", "/") + " |\n");
                    json.Append(firstM ? "" : ",\n").Append("    {\"name\": \"" + m.name + "\", \"level\": " + lv + ", \"kind\": \"" + m.kind + "\", \"pos\": [" + F3(p) + "], \"yaw\": " + m.transform.eulerAngles.y.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
                        ", \"radius\": " + m.radius.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + ", \"size\": [" + m.size.x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + ", " + m.size.y.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "], \"note\": \"" + Esc(m.note) + "\"}");
                    firstM = false;
                }
                var ps = levelPaths.Where(x => x != null && x.level == lv).ToList();
                if (ps.Count > 0)
                {
                    md.Append("\n| path | length | width | speed | loop | note |\n|---|---|---|---|---|---|\n");
                    foreach (var p in ps) md.Append("| `" + p.name + "` | " + p.Length.ToString("F1") + " m | " + p.width.ToString("F2") + " | " + p.speed.ToString("F1") + " | " + (p.closedLoop ? "yes" : "no") + " | " + (p.note ?? "").Replace("|", "/") + " |\n");
                }
                md.Append("\n");
            }
            json.Append("\n  ],\n  \"paths\": [\n");
            bool firstP = true;
            foreach (var p in levelPaths.Where(x => x != null))
            {
                json.Append(firstP ? "" : ",\n").Append("    {\"name\": \"" + p.name + "\", \"level\": " + p.level + ", \"loop\": " + (p.closedLoop ? "true" : "false") + ", \"length\": " + p.Length.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) +
                    ", \"points\": [" + string.Join(", ", p.points.Select(q => "[" + F3(q) + "]")) + "], \"note\": \"" + Esc(p.note) + "\"}");
                firstP = false;
            }
            json.Append("\n  ]\n}\n");
            File.WriteAllText(Path.Combine(ProjectRoot, Root + "/STAGE_HOOKS.md"), md.ToString());
            File.WriteAllText(Path.Combine(ProjectRoot, Root + "/STAGE_HOOKS.json"), json.ToString());
            Log("  levels: hooks written to " + Root + "/STAGE_HOOKS.md (+ .json)");
        }

        static string F3(Vector3 p) { var ci = System.Globalization.CultureInfo.InvariantCulture; return p.x.ToString("F2", ci) + ", " + p.y.ToString("F2", ci) + ", " + p.z.ToString("F2", ci); }
        static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\""); }

        // ================================================================== preview states (per camera)
        /// <summary>Sets the level objects up for one preview camera (null = back to the saved state).</summary>
        static void LevelsPreviewState(string cam)
        {
            if (!LevelsOn) return;
            var prev = GameObject.Find(StagePreviewName);
            if (prev == null) foreach (var t in Resources.FindObjectsOfTypeAll<Transform>()) if (t.name == StagePreviewName && t.parent == null && t.gameObject.scene.IsValid()) { prev = t.gameObject; break; }
            bool level = cam != null && (cam.StartsWith("Cam3") || cam.StartsWith("Cam4"));
            if (prev != null) prev.SetActive(level);
            var mood = UnityEngine.Object.FindAnyObjectByType<PartyHallMood>();
            if (mood != null)
            {
                mood.Init();
                bool dark = cam != null && cam.Contains("_L4_") && !cam.Contains("Reveal");
                mood.SetMood(dark ? 0f : 1f, 0f);
                if (cam == null) { mood.SetMood(1f, 0f); mood.mood = 0f; }   // editor shows the party, play mode starts dark
            }
            var fight = UnityEngine.Object.FindAnyObjectByType<KitchenFight>();
            if (fight != null)
            {
                if (fight.stoveFire != null) fight.stoveFire.Init();
                if (fight.smoke != null) fight.smoke.Init();
                if (fight.coalEmbers != null) fight.coalEmbers.Init();
                fight.SetProgress(cam != null && cam.Contains("Victory") ? 1f : 0.15f, 0f);
                foreach (var ps in new[] { fight.smoke, fight.coalEmbers })
                    if (ps != null && ps.particles != null)
                    {
                        ps.particles.Simulate(6f, true, true);
                        if (cam != null && cam.StartsWith("Cam30")) Log("  fx check " + ps.name + ": level " + ps.Current.ToString("F2") + ", " + ps.particles.particleCount + " particles, rate x" + ps.particles.emission.rateOverTimeMultiplier.ToString("F2")
                            + FxFirst(ps.particles));
                    }
                if (fight.stoveFire != null) fight.stoveFire.Tick(0.37f);
                if (cam == null) fight.ResetFight();
            }
            var claw = UnityEngine.Object.FindAnyObjectByType<ClawRig>();
            if (claw != null) { claw.angle = cam != null ? -22f : 0f; claw.length = cam != null ? 5.2f : 2.5f; claw.open = 0.7f; claw.Apply(); }
        }
    }
}
