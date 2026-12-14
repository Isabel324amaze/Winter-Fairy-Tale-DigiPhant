// Winter Fairy Tale - interior of the palace house (the coaster's start station), a two-storey villa.
// The coaster starts on the ground floor: its track runs from the foot of the stairs along the rose runner (x = 0)
// straight north through the hall doorway, the vestibule and the open front door (no door leaves) and out over the
// porch (see Tools/coaster_demo_track.py). The coal boss waits on the kitchen floor west of the train.
// A separate prefab (PalaceHouse_Interior) placed at the same spot as PalaceHouse. The shell's walls and bands are
// hollow RingBox rings 2 cm behind the interior wall planes, so the rooms get their own inward-facing walls,
// floors and ceilings here; the shell's corner turrets are dressed as rounded alcoves.
//   ground floor (0.6 m)  kitchen in the palace palette (gold / brown / purple): cream terrazzo with gold, brown and
//                         lilac chips, lilac walls, walnut base units and glossy lavender wall units with gold pill
//                         handles, plum backsplash with gold drips, L-shaped island with squiggly stools, gold shelves
//                         with vases, wavy cloud ceiling panels with warm LED outlines, pendant globes. The rose runner
//                         runs from the front door straight to the foot of the stairs.
//   upper floor  (5.0 m)  bedroom with an elephant-size bed (night-sky headboard with stars and a crescent moon, star
//                         duvet, hot-air balloon mobile, balloon lamps) and a sitting corner.
// A straight staircase (reference: pastel stairs with rainbow edges) climbs from the runner up the middle of the
// house: cream treads with a rose carpet, warm gradient risers (gold to violet), lavender stringers with stripes, gold rails.
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        // dimensions shared with BuildPalaceHouse
        const float HouseW = 15f, HouseD = 11f, HouseBase = 0.6f, HouseF1 = 4.4f, HouseF2 = 4.0f;
        const float InSlab = 0.3f, InWallT = 0.35f;
        // Both faces of the pavilion share the clear opening with the exterior mesh.
        const float HouseDoorHalf = 2.25f, HouseDoorTop = HouseBase + 4.0f;
        const float TurretR = 1.55f, TurretPlinthR = 1.83f;
        // straight stair up the middle: foot at the end of the runner, rising toward the back
        const int StairN = 22;
        const float StairRise = 0.2f, StairHalfW = 0.75f;
        // Allow the full plush pad to land on the kitchen steps in the reunion shot.
        static float StairGoing => SnowRidge ? 0.30f : 0.24f;
        static float StairTopZ => SnowRidge ? -4.77f : -3.95f;
        static float StairFootZ { get { return StairTopZ + StairN * StairGoing; } }

        /// <summary>Floor tops and ceiling heights of the two storeys (house local).</summary>
        static float[] HouseFloorY { get { return new[] { HouseBase, HouseBase + HouseF1 }; } }
        static float[] HouseCeilY { get { return new[] { HouseBase + HouseF1 - InSlab, HouseBase + HouseF1 + HouseF2 - InSlab }; } }

        // warm "rainbow" in the palace palette: gold, amber, rose, mauve, lilac, violet
        static readonly Color[] RainbowPastel =
        {
            new Color(1.0f, 0.84f, 0.52f), new Color(0.98f, 0.70f, 0.48f), new Color(0.96f, 0.62f, 0.68f),
            new Color(0.86f, 0.62f, 0.82f), new Color(0.74f, 0.64f, 0.94f), new Color(0.60f, 0.50f, 0.86f),
        };

        /// <summary>Interior materials: own instances so the softer indoor shading never changes the outdoor stone.</summary>
        static void BuildInteriorMaterials()
        {
            var made = new List<Material>
            {
                Lit("M_In_Terrazzo", C(0.95f, 0.89f, 0.84f), 0.5f),
                Lit("M_In_Trim", C(1.0f, 0.96f, 0.94f), 0.35f),
                Lit("M_In_Wall", C(0.99f, 0.90f, 0.92f), 0.2f),
                Lit("M_In_Wainscot", C(0.88f, 0.82f, 0.98f), 0.35f),
                Lit("M_In_Ceiling", C(1.0f, 0.91f, 0.94f), 0.25f),
                Lit("M_In_Gold", C(1.0f, 0.80f, 0.56f), 0.6f, 0.9f),
                Lit("M_In_KitchenWall", C(0.86f, 0.77f, 0.90f), 0.25f),
                Lit("M_In_Carpet", C(0.97f, 0.74f, 0.83f), 0.1f),
                Lit("M_In_Fabric", C(1.0f, 0.84f, 0.90f), 0.35f),
                Lit("M_In_Pearl", C(0.99f, 0.96f, 0.98f), 0.6f),
                Lit("M_In_Door", C(0.99f, 0.80f, 0.72f), 0.4f),
                Lit("M_In_KUpper", C(0.74f, 0.64f, 0.90f), 0.85f),     // glossy lavender wall units
                Lit("M_In_KBase", C(0.58f, 0.41f, 0.33f), 0.7f),       // walnut base units
                Lit("M_In_Plum", C(0.50f, 0.35f, 0.58f), 0.8f),
                Lit("M_In_Caramel", C(0.86f, 0.63f, 0.42f), 0.7f),
                Lit("M_In_NightVelvet", C(0.34f, 0.26f, 0.52f), 0.4f),  // night-sky headboard
                Lit("M_In_Cooktop", C(0.13f, 0.11f, 0.17f), 0.95f),
            };
            for (int i = 0; i < RainbowPastel.Length; i++) made.Add(Lit("M_In_RB" + i, RainbowPastel[i], 0.5f));
            Glow("M_In_Daylight", new Color(1.55f, 1.45f, 1.75f, 1f));   // windows seen from the inside
            Glow("M_In_LED", new Color(2.3f, 1.85f, 1.2f, 1f));         // warm-gold ceiling LED strips
            foreach (var m in made)
            {
                if (m == null) continue;
                // rooms ignore the shell's (low-resolution) shadow: they are lit softly by the sky light and their own lamps
                if (m.HasProperty("_ShadowLift"))
                {
                    m.SetFloat("_ShadowLift", 1f);
                    m.SetColor("_ShadowTint", new Color(0.96f, 0.93f, 1.0f));
                    m.SetFloat("_RimStrength", 0.12f);
                    // cinematic: the sun that "leaks" through the walls is cut to 40 %, so the rooms sit a stop under the
                    // snow outside and the lamps (BuildLighting) shape them
                    if (Cinematic) { m.SetFloat("_SunAmount", 0.4f); m.SetColor("_ShadowTint", new Color(0.90f, 0.86f, 1.0f)); }
                    if (m.name == "M_In_KUpper" || m.name == "M_In_KBase" || m.name == "M_In_Plum" || m.name == "M_In_Caramel") m.SetFloat("_Coat", 0.7f); // glossy lacquer
                    if (m.name == "M_In_Terrazzo")
                    {
                        m.SetFloat("_Speckle", 0.8f); m.SetFloat("_SpeckleDensity", 20f);
                        m.SetColor("_Chip1", new Color(0.92f, 0.72f, 0.38f)); m.SetColor("_Chip2", new Color(0.55f, 0.38f, 0.30f));   // gold, brown
                        m.SetColor("_Chip3", new Color(0.68f, 0.56f, 0.86f)); m.SetColor("_Chip4", new Color(1.0f, 0.97f, 0.92f));    // lilac, cream
                    }
                }
                else if (m.HasProperty("_ReceiveShadows"))
                {
                    m.SetFloat("_ReceiveShadows", 0f);
                    m.EnableKeyword("_RECEIVE_SHADOWS_OFF");
                }
            }
        }

        // ---- submesh indices of PalaceHouse_Interior
        const int SFloor = 0, STrim = 1, SWall = 2, SWains = 3, SCeil = 4, SGold = 5, SKWall = 6, SCarpet = 7, SFabric = 8, SPearl = 9,
                  SDay = 10, SWarm = 11, SCrystal = 12, SDoor = 13, SUpper = 14, SBase = 15, SPlum = 16, SCaramel = 17, SCook = 18, SLed = 19, SRB = 20;
        static int SNight { get { return SRB + RainbowPastel.Length; } }

        // ---- small geometry helpers (house local, walls are axis aligned)
        static void WallRect(MeshBuilder mb, int s, Vector3 p0, Vector3 dir, float len, float y0, float y1, Vector3 n)
        {
            Vector3 a = new Vector3(p0.x, y0, p0.z), b = a + dir * len;
            mb.QuadFacing(s, a, b, b + Vector3.up * (y1 - y0), a + Vector3.up * (y1 - y0), n);
        }

        /// <summary>Interior wall segment. Bedroom: lavender wainscot + gold chair rail + blush wall. Kitchen: plain pink.
        /// Both get a cream baseboard and crown.</summary>
        static void InWallSeg(MeshBuilder mb, Vector3 p0, Vector3 dir, float len, float y0, float y1, Vector3 n, bool kitchen)
        {
            if (len < 0.01f) return;
            float wa = kitchen ? y0 : Mathf.Min(y0 + 0.9f, y1);
            if (!kitchen) WallRect(mb, SWains, p0, dir, len, y0, wa, n);
            WallRect(mb, kitchen ? SKWall : SWall, p0, dir, len, wa, y1, n);
            Vector3 mid = new Vector3(p0.x, 0f, p0.z) + dir * len * 0.5f;
            Vector3 along = new Vector3(Mathf.Abs(dir.x), 0f, Mathf.Abs(dir.z)) * len;
            Vector3 thick = new Vector3(Mathf.Abs(n.x), 0f, Mathf.Abs(n.z));
            mb.Box(STrim, new Vector3(mid.x, y0 + 0.08f, mid.z) + n * 0.03f, along + Vector3.up * 0.16f + thick * 0.06f);
            if (!kitchen)
            {
                Vector3 a = new Vector3(p0.x, wa, p0.z) + n * 0.04f;
                mb.Tube(SGold, new List<Vector3> { a, a + dir * len }, 0.035f, 4);
            }
            mb.Box(STrim, new Vector3(mid.x, y1 - 0.11f, mid.z) + n * 0.07f, along + Vector3.up * 0.22f + thick * 0.14f);
        }

        /// <summary>Rounded alcove where a shell corner turret pokes into the room: an inward-facing arc wall (radius r
        /// around the turret axis) between the two wall planes, dressed like the walls.</summary>
        static void CornerAlcove(MeshBuilder mb, float sx, float sz, float hx, float hz, float r, float y0, float y1, bool kitchen)
        {
            Vector2 c = new Vector2(sx * HouseW * 0.5f, sz * HouseD * 0.5f);
            float ex = Mathf.Abs(hx - HouseW * 0.5f), ez = Mathf.Abs(hz - HouseD * 0.5f);
            Vector2 pA = new Vector2(sx * hx, c.y - sz * Mathf.Sqrt(Mathf.Max(0f, r * r - ex * ex)));   // on the side wall
            Vector2 pB = new Vector2(c.x - sx * Mathf.Sqrt(Mathf.Max(0f, r * r - ez * ez)), sz * hz);   // on the front/back wall
            float aA = Mathf.Atan2(pA.y - c.y, pA.x - c.x), aB = Mathf.Atan2(pB.y - c.y, pB.x - c.x);
            float d = Mathf.DeltaAngle(aA * Mathf.Rad2Deg, aB * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            const int seg = 10;
            float wa = kitchen ? y0 : y0 + 0.9f;
            var rail = new List<Vector3>(); var crown = new List<Vector3>(); var basebd = new List<Vector3>();
            for (int i = 0; i < seg; i++)
            {
                float t0 = aA + d * i / seg, t1 = aA + d * (i + 1) / seg;
                Vector3 p0 = new Vector3(c.x + Mathf.Cos(t0) * r, 0f, c.y + Mathf.Sin(t0) * r), p1 = new Vector3(c.x + Mathf.Cos(t1) * r, 0f, c.y + Mathf.Sin(t1) * r);
                Vector3 nrm = new Vector3(Mathf.Cos((t0 + t1) * 0.5f), 0f, Mathf.Sin((t0 + t1) * 0.5f));
                if (!kitchen) mb.QuadFacing(SWains, p0 + Vector3.up * y0, p1 + Vector3.up * y0, p1 + Vector3.up * wa, p0 + Vector3.up * wa, nrm);
                mb.QuadFacing(kitchen ? SKWall : SWall, p0 + Vector3.up * wa, p1 + Vector3.up * wa, p1 + Vector3.up * y1, p0 + Vector3.up * y1, nrm);
            }
            for (int i = 0; i <= seg; i++)
            {
                float t = aA + d * i / seg;
                Vector3 dir = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t));
                Vector3 p = new Vector3(c.x, 0f, c.y) + dir * (r + 0.03f);
                rail.Add(p + Vector3.up * wa); crown.Add(p + dir * 0.04f + Vector3.up * (y1 - 0.11f)); basebd.Add(p + Vector3.up * (y0 + 0.08f));
            }
            if (!kitchen) mb.Tube(SGold, rail, 0.035f, 4);
            mb.Tube(STrim, crown, 0.1f, 5);
            mb.Tube(STrim, basebd, 0.07f, 5);
        }

        static void Crystal(MeshBuilder mb, int sub, Vector3 pos, float s)
        {
            mb.Push(pos, Quaternion.identity, Vector3.one * s);
            mb.LatheHard(sub, new[] { V2(0f, -0.22f), V2(0.06f, -0.05f), V2(0.06f, 0.05f), V2(0f, 0.12f) }, 6);
            mb.Pop();
        }

        /// <summary>Tiered crystal chandelier: gold chain, rings with hanging crystal drops and glowing bulbs.</summary>
        static void Chandelier(MeshBuilder mb, Vector3 top, float bottomY, IList<Vector3> tiers) // tier = (y, radius, drops)
        {
            mb.Tube(SGold, new List<Vector3> { top, new Vector3(top.x, bottomY, top.z) }, 0.03f, 6);
            mb.Push(top, Quaternion.identity, Vector3.one);
            mb.LatheHard(SGold, new[] { V2(0.3f, -0.02f), V2(0.32f, -0.08f), V2(0.05f, -0.18f) }, 16);
            mb.Pop();
            foreach (var t in tiers)
            {
                float y = t.x, r = t.y; int n = Mathf.RoundToInt(t.z);
                var ring = new List<Vector3>();
                for (int i = 0; i <= 24; i++) { float a = i * Mathf.PI * 2f / 24f; ring.Add(new Vector3(top.x + Mathf.Cos(a) * r, y, top.z + Mathf.Sin(a) * r)); }
                mb.Tube(SGold, ring, 0.022f, 5);
                for (int k = 0; k < 4; k++) { float a = k * Mathf.PI * 0.5f; mb.Tube(SGold, new List<Vector3> { new Vector3(top.x, y + 0.25f, top.z), new Vector3(top.x + Mathf.Cos(a) * r, y, top.z + Mathf.Sin(a) * r) }, 0.015f, 4); }
                for (int i = 0; i < n; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 2f / n;
                    Vector3 p = new Vector3(top.x + Mathf.Cos(a) * r, y, top.z + Mathf.Sin(a) * r);
                    Crystal(mb, SCrystal, p - Vector3.up * 0.2f, 1f);
                    if (i % 2 == 0) mb.Sphere(SWarm, p + Vector3.up * 0.07f, Vector3.one * 0.06f, 1);
                }
            }
            Crystal(mb, SCrystal, new Vector3(top.x, bottomY - 0.25f, top.z), 2.2f);
        }

        /// <summary>Axis-aligned slab (top + underside) over [x0,x1] x [z0,z1].</summary>
        static void SlabRect(MeshBuilder mb, int subTop, int subBottom, float yTop, float thick, float x0, float x1, float z0, float z1)
        {
            if (x1 - x0 < 0.01f || z1 - z0 < 0.01f) return;
            float yb = yTop - thick;
            mb.QuadFacing(subTop, new Vector3(x0, yTop, z0), new Vector3(x1, yTop, z0), new Vector3(x1, yTop, z1), new Vector3(x0, yTop, z1), Vector3.up);
            mb.QuadFacing(subBottom, new Vector3(x0, yb, z0), new Vector3(x1, yb, z0), new Vector3(x1, yb, z1), new Vector3(x0, yb, z1), Vector3.down);
        }

        /// <summary>Glossy cabinet box with a pill handle (capsule) on the front face.</summary>
        static void Cabinet(MeshBuilder mb, int sub, int handleSub, Vector3 centre, Vector3 size, Vector3 front, float handleY)
        {
            mb.Box(sub, centre, size);
            float depth = Mathf.Abs(front.x) > 0.5f ? size.x : size.z;
            Vector3 hp = centre + front * (depth * 0.5f + 0.02f) + Vector3.up * handleY;
            mb.Push(Matrix4x4.TRS(hp, Quaternion.LookRotation(front), Vector3.one));
            mb.Sphere(handleSub, Vector3.zero, new Vector3(0.11f, 0.035f, 0.03f), 1);
            mb.Pop();
        }

        /// <summary>Playful stool: round base, a wavy (S-curved) stem and a dished round seat.</summary>
        static void SquiggleStool(MeshBuilder mb, int sub, Vector3 pos, float phase)
        {
            mb.Push(pos, Quaternion.Euler(0f, phase * Mathf.Rad2Deg, 0f), Vector3.one);
            mb.Lathe(sub, new[] { V2(0.24f, 0f), V2(0.25f, 0.03f), V2(0.2f, 0.07f), V2(0.08f, 0.1f) }, 18, false, false);
            MeshBuilder.Disp wig = (ring, th, p) => { p.x += 0.07f * Mathf.Sin(p.y * 7f); return p; };
            var stem = new List<Vector2>();
            for (int i = 0; i <= 8; i++) { float y = 0.1f + i * 0.07f; stem.Add(V2(0.065f + 0.012f * Mathf.Sin(i * 1.3f), y)); }
            mb.Lathe(sub, stem, 12, false, false, wig);
            mb.Lathe(sub, new[] { V2(0.1f, 0.66f), V2(0.22f, 0.7f), V2(0.24f, 0.75f), V2(0.2f, 0.78f), V2(0f, 0.74f) }, 22, false, false);
            mb.Pop();
        }

        static void Vase(MeshBuilder mb, int sub, Vector3 pos, float h, int style)
        {
            mb.Push(pos, Quaternion.identity, Vector3.one);
            if (style == 0) mb.Lathe(sub, new[] { V2(0.05f, 0f), V2(0.08f, h * 0.3f), V2(0.04f, h * 0.8f), V2(0.05f, h), V2(0f, h) }, 14, true, false);
            else if (style == 1) mb.Lathe(sub, new[] { V2(0.07f, 0f), V2(0.09f, h * 0.5f), V2(0.07f, h * 0.9f), V2(0f, h) }, 14, true, false);
            else mb.Lathe(sub, new[] { V2(0.03f, 0f), V2(0.11f, h * 0.35f), V2(0.12f, h * 0.6f), V2(0.06f, h), V2(0f, h * 0.95f) }, 14, true, false);
            mb.Pop();
        }

        /// <summary>Little hot-air balloon: striped teardrop envelope (12 gores alternating two materials), gold band,
        /// ropes and a caramel wicker basket. basket = bottom of the basket, s = scale (envelope about 2.35 s tall).</summary>
        static void HotAirBalloon(MeshBuilder mb, Vector3 basket, float s, int subA, int subB)
        {
            var prof = new[] { V2(0.2f, 0f), V2(0.5f, 0.35f), V2(0.86f, 0.9f), V2(0.98f, 1.35f), V2(0.9f, 1.8f), V2(0.62f, 2.12f), V2(0.27f, 2.3f), V2(0f, 2.36f) };
            Vector3 e0 = basket + Vector3.up * (0.9f * s);
            const int gores = 12, perGore = 3;
            for (int g = 0; g < gores; g++)
                for (int q = 0; q < perGore; q++)
                {
                    float a0 = (g * perGore + q) * Mathf.PI * 2f / (gores * perGore), a1 = (g * perGore + q + 1) * Mathf.PI * 2f / (gores * perGore);
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    for (int i = 0; i < prof.Length - 1; i++)
                    {
                        Vector3 p00 = e0 + (d0 * prof[i].x + Vector3.up * prof[i].y) * s, p01 = e0 + (d1 * prof[i].x + Vector3.up * prof[i].y) * s;
                        Vector3 p11 = e0 + (d1 * prof[i + 1].x + Vector3.up * prof[i + 1].y) * s, p10 = e0 + (d0 * prof[i + 1].x + Vector3.up * prof[i + 1].y) * s;
                        mb.QuadFacing(g % 2 == 0 ? subA : subB, p00, p01, p11, p10, ((d0 + d1) * 0.5f).normalized + Vector3.up * 0.2f);
                    }
                }
            var band = new List<Vector3>();
            for (int i = 0; i <= 24; i++) { float a = i * Mathf.PI * 2f / 24f; band.Add(e0 + new Vector3(Mathf.Cos(a) * 0.99f, 1.35f, Mathf.Sin(a) * 0.99f) * s); }
            mb.Tube(SGold, band, 0.035f * s, 4);
            float bh = 0.32f * s, bw = 0.36f * s;
            mb.Box(SCaramel, basket + Vector3.up * (bh * 0.5f), new Vector3(bw, bh, bw));
            mb.Box(SGold, basket + Vector3.up * (bh + 0.01f * s), new Vector3(bw + 0.04f * s, 0.04f * s, bw + 0.04f * s));
            foreach (float dx in new[] { -1f, 1f })
                foreach (float dz in new[] { -1f, 1f })
                    mb.Tube(SGold, new List<Vector3> { basket + new Vector3(dx * bw * 0.45f, bh, dz * bw * 0.45f), e0 + new Vector3(dx * 0.14f, 0.02f, dz * 0.14f) * s }, 0.01f * s + 0.003f, 3);
            mb.Sphere(SWarm, e0 + Vector3.up * (0.12f * s), Vector3.one * (0.09f * s), 1);   // burner glow
        }

        /// <summary>Flat crescent moon (outer circle minus an offset inner circle) in the plane right/up, facing normal.</summary>
        static void Crescent(MeshBuilder mb, int sub, Vector3 c, Vector3 right, Vector3 up, Vector3 normal, float R)
        {
            const int n = 20;
            Vector3 ci = c + right * (R * 0.42f);
            for (int i = 0; i < n; i++)
            {
                float t0 = Mathf.Lerp(-0.62f, 0.62f, i / (float)n) * Mathf.PI, t1 = Mathf.Lerp(-0.62f, 0.62f, (i + 1) / (float)n) * Mathf.PI;
                // outer arc on the left side, inner arc (offset to the right) - both parametrised top to bottom
                Vector3 o0 = c - right * (Mathf.Cos(t0) * R) + up * (Mathf.Sin(t0) * R), o1 = c - right * (Mathf.Cos(t1) * R) + up * (Mathf.Sin(t1) * R);
                Vector3 i0 = ci - right * (Mathf.Cos(t0) * R * 0.82f) + up * (Mathf.Sin(t0) * R * 0.92f), i1 = ci - right * (Mathf.Cos(t1) * R * 0.82f) + up * (Mathf.Sin(t1) * R * 0.92f);
                mb.QuadFacing(sub, o0, o1, i1, i0, normal);
            }
        }

        static void BuildPalaceInterior(string name)
        {
            var mb = new MeshBuilder(SRB + RainbowPastel.Length + 1);
            float hx = HouseW * 0.5f - InWallT, hz = HouseD * 0.5f - InWallT;
            float[] fy = HouseFloorY, cy = HouseCeilY;
            float[] winY = { HouseBase + 1.2f, HouseBase + HouseF1 + 1.0f };
            float[] winH = { 2.5f, 2.4f };
            float vx = 3.05f, vz = HouseD * 0.5f + 1.3f - InWallT;            // vestibule inside the front pavilion
            float zFoot = StairFootZ, zTop = StairTopZ;
            float holeX = StairHalfW + 0.15f, holeZ0 = zTop, holeZ1 = zFoot + 0.12f;

            // ---------------- floors and ceilings
            mb.QuadFacing(SFloor, new Vector3(-hx, fy[0] + 0.015f, -hz), new Vector3(hx, fy[0] + 0.015f, -hz), new Vector3(hx, fy[0] + 0.015f, hz), new Vector3(-hx, fy[0] + 0.015f, hz), Vector3.up);
            mb.QuadFacing(SFloor, new Vector3(-vx, fy[0] + 0.015f, hz), new Vector3(vx, fy[0] + 0.015f, hz), new Vector3(vx, fy[0] + 0.015f, vz), new Vector3(-vx, fy[0] + 0.015f, vz), Vector3.up);
            // upper floor slab with the stair opening (carpet on top, blush ceiling below, rainbow-striped rim)
            SlabRect(mb, SCarpet, SCeil, fy[1], InSlab, -hx, hx, -hz, holeZ0);
            SlabRect(mb, SCarpet, SCeil, fy[1], InSlab, -hx, hx, holeZ1, hz);
            SlabRect(mb, SCarpet, SCeil, fy[1], InSlab, -hx, -holeX, holeZ0, holeZ1);
            SlabRect(mb, SCarpet, SCeil, fy[1], InSlab, holeX, hx, holeZ0, holeZ1);
            {
                float band = InSlab / RainbowPastel.Length;
                var rims = new[]
                {
                    (new Vector3(-holeX, 0, holeZ0), Vector3.right, holeX * 2f, Vector3.forward),
                    (new Vector3(holeX, 0, holeZ1), Vector3.left, holeX * 2f, Vector3.back),
                    (new Vector3(-holeX, 0, holeZ1), Vector3.back, holeZ1 - holeZ0, Vector3.right),
                    (new Vector3(holeX, 0, holeZ0), Vector3.forward, holeZ1 - holeZ0, Vector3.left),
                };
                foreach (var rm in rims)
                    for (int b = 0; b < RainbowPastel.Length; b++)
                        WallRect(mb, SRB + b, rm.Item1, rm.Item2, rm.Item3, fy[1] - (b + 1) * band, fy[1] - b * band, rm.Item4);
            }
            mb.QuadFacing(SCeil, new Vector3(-hx, cy[1], -hz), new Vector3(hx, cy[1], -hz), new Vector3(hx, cy[1], hz), new Vector3(-hx, cy[1], hz), Vector3.down);
            mb.QuadFacing(SCeil, new Vector3(-vx, cy[0], hz), new Vector3(vx, cy[0], hz), new Vector3(vx, cy[0], vz), new Vector3(-vx, cy[0], vz), Vector3.down);

            // ---------------- walls (inward facing), rounded turret alcoves in the corners
            for (int f = 0; f < 2; f++)
            {
                bool k = f == 0;
                float y0 = fy[f], yc = cy[f];
                float r = k ? TurretPlinthR + 0.03f : TurretR + 0.02f;          // the ground floor alcove also covers the turret plinth
                float ax = HouseW * 0.5f - Mathf.Sqrt(r * r - InWallT * InWallT); // where the alcove meets the front/back wall
                float az = HouseD * 0.5f - Mathf.Sqrt(r * r - InWallT * InWallT); // where it meets the side walls
                InWallSeg(mb, new Vector3(-ax, 0, -hz), Vector3.right, ax * 2f, y0, yc, Vector3.forward, k);       // back
                InWallSeg(mb, new Vector3(hx, 0, -az), Vector3.forward, az * 2f, y0, yc, Vector3.left, k);              // east
                InWallSeg(mb, new Vector3(-hx, 0, az), Vector3.back, az * 2f, y0, yc, Vector3.right, k);           // west
                if (!k) InWallSeg(mb, new Vector3(-ax, 0, hz), Vector3.right, ax * 2f, y0, yc, Vector3.back, false); // front
                else
                {
                    // front wall with the doorway into the vestibule (the shell has a matching gap)
                    InWallSeg(mb, new Vector3(-ax, 0, hz), Vector3.right, ax - HouseDoorHalf, y0, yc, Vector3.back, true);
                    InWallSeg(mb, new Vector3(HouseDoorHalf, 0, hz), Vector3.right, ax - HouseDoorHalf, y0, yc, Vector3.back, true);
                    WallRect(mb, SKWall, new Vector3(-HouseDoorHalf, 0, hz), Vector3.right, HouseDoorHalf * 2f, HouseDoorTop, yc, Vector3.back);
                    foreach (float sgn in new[] { -1f, 1f })   // the same wall seen from the vestibule
                        WallRect(mb, SKWall, new Vector3(sgn < 0 ? -vx : HouseDoorHalf, 0, hz - 0.001f), Vector3.right, vx - HouseDoorHalf, y0, yc, Vector3.forward);
                    WallRect(mb, SKWall, new Vector3(-HouseDoorHalf, 0, hz - 0.001f), Vector3.right, HouseDoorHalf * 2f, HouseDoorTop, yc, Vector3.forward);
                    var arch = new List<Vector3> { new Vector3(-HouseDoorHalf - 0.08f, y0, hz - 0.03f), new Vector3(-HouseDoorHalf - 0.08f, HouseDoorTop + 0.08f, hz - 0.03f), new Vector3(HouseDoorHalf + 0.08f, HouseDoorTop + 0.08f, hz - 0.03f), new Vector3(HouseDoorHalf + 0.08f, y0, hz - 0.03f) };
                    mb.Tube(SGold, arch, 0.06f, 6);
                    InWallSeg(mb, new Vector3(-vx, 0, hz), Vector3.forward, vz - hz, y0, yc, Vector3.right, true);
                    InWallSeg(mb, new Vector3(vx, 0, vz), Vector3.back, vz - hz, y0, yc, Vector3.left, true);
                    // vestibule front wall with the open front door (the shell's pavilion wall has the same opening):
                    // wall either side, lintel above, cream reveal through the pavilion wall, gold frame
                    float dh = HouseDoorHalf, dz1 = HouseD * 0.5f + 1.3f + 0.02f;            // outer face of the pavilion wall
                    InWallSeg(mb, new Vector3(vx, 0, vz), Vector3.left, vx - dh, y0, yc, Vector3.back, true);
                    InWallSeg(mb, new Vector3(-dh, 0, vz), Vector3.left, vx - dh, y0, yc, Vector3.back, true);
                    WallRect(mb, SKWall, new Vector3(dh, 0, vz), Vector3.left, dh * 2f, HouseDoorTop, yc, Vector3.back);
                    // A solid cream lining sits proud of the shell jambs and lintel.
                    // Keep their visible faces at different depths as the camera crosses the threshold.
                    const float lining = 0.025f;
                    float midZ = (vz + dz1) * 0.5f, depth = dz1 - vz;
                    float top = HouseDoorTop - lining;
                    foreach (float side in new[] { -1f, 1f })
                        mb.Box(STrim, new Vector3(side * (dh - lining * 0.5f), (top + y0) * 0.5f, midZ),
                            new Vector3(lining, top - y0, depth));
                    mb.Box(STrim, new Vector3(0f, top + lining * 0.5f, midZ), new Vector3(dh * 2f, lining, depth));
                    mb.QuadFacing(SFloor, new Vector3(-dh, y0 + 0.015f, vz), new Vector3(dh, y0 + 0.015f, vz), new Vector3(dh, y0 + 0.015f, dz1), new Vector3(-dh, y0 + 0.015f, dz1), Vector3.up);
                    mb.Tube(SGold, new List<Vector3> { new Vector3(-dh - 0.08f, y0, vz - 0.03f), new Vector3(-dh - 0.08f, HouseDoorTop + 0.08f, vz - 0.03f), new Vector3(dh + 0.08f, HouseDoorTop + 0.08f, vz - 0.03f), new Vector3(dh + 0.08f, y0, vz - 0.03f) }, 0.06f, 6);
                    foreach (float sgn in new[] { -1f, 1f })                                  // the two door leaves, swung fully open against the wall
                    {
                        mb.Box(SDoor, new Vector3(sgn * (dh + (vx - dh) * 0.5f), y0 + (HouseDoorTop - y0) * 0.5f, vz - 0.1f), new Vector3(vx - dh - 0.12f, HouseDoorTop - y0 - 0.04f, 0.06f));
                        mb.Sphere(SGold, new Vector3(sgn * (vx - 0.2f), y0 + 1.1f, vz - 0.16f), Vector3.one * 0.05f, 1);
                    }
                }
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        CornerAlcove(mb, sx, sz, hx, hz, r, y0, yc, k);
            }

            // ---------------- windows (glowing panes + gold frames; drapes upstairs). Kitchen walls with units skip theirs.
            System.Action<Vector3, Vector3, Vector3, int, bool> win = (basePos, right, n, f, drapes) =>
            {
                float w = 1.0f, h = winH[f];
                mb.ArchPatch(SDay, basePos + n * 0.015f, right, Vector3.up, n, w, h, 8);
                var fr = new List<Vector3> { basePos + n * 0.03f - right * (w * 0.5f + 0.05f) };
                float spring = h - w * 0.5f;
                for (int i = 0; i <= 10; i++) { float a = Mathf.PI - Mathf.PI * i / 10f; fr.Add(basePos + n * 0.03f + Vector3.up * (spring + Mathf.Sin(a) * (w * 0.5f + 0.05f)) + right * (Mathf.Cos(a) * (w * 0.5f + 0.05f))); }
                fr.Add(basePos + n * 0.03f + right * (w * 0.5f + 0.05f));
                mb.Tube(SGold, fr, 0.03f, 4);
                mb.Push(Matrix4x4.TRS(basePos + n * 0.1f - Vector3.up * 0.05f, Quaternion.LookRotation(n), Vector3.one));
                mb.Box(STrim, Vector3.zero, new Vector3(w + 0.35f, 0.08f, 0.2f));
                mb.Pop();
                if (!drapes) return;
                foreach (float sg in new[] { -1f, 1f })
                {
                    mb.Push(Matrix4x4.TRS(basePos + n * 0.13f + right * sg * (w * 0.5f + 0.22f) + Vector3.up * (h * 0.5f + 0.1f), Quaternion.LookRotation(n), Vector3.one));
                    mb.Box(SFabric, Vector3.zero, new Vector3(0.36f, h + 0.9f, 0.06f));
                    mb.Box(SGold, new Vector3(0f, -h * 0.18f, 0.04f), new Vector3(0.4f, 0.06f, 0.05f));
                    mb.Pop();
                }
                Vector3 rod = basePos + n * 0.16f + Vector3.up * (h + 0.55f);
                mb.Tube(SGold, new List<Vector3> { rod - right * (w * 0.5f + 0.5f), rod + right * (w * 0.5f + 0.5f) }, 0.03f, 4);
            };
            for (int f = 0; f < 2; f++)
            {
                bool k = f == 0;
                foreach (float x in new[] { -5.0f, -3.6f, 3.6f, 5.0f }) win(new Vector3(x, winY[f], hz), Vector3.right, Vector3.back, f, !k);
                foreach (float x in new[] { -4.8f, -2.4f, 0f, 2.4f, 4.8f })
                    if (!k || Mathf.Abs(x) < 0.1f) win(new Vector3(x, winY[f], -hz), Vector3.right, Vector3.forward, f, !k); // kitchen units cover the others
                foreach (float z in new[] { -2.6f, 0f, 2.6f })
                {
                    if (!(!k && Mathf.Abs(z) < 0.1f))                                    // upstairs: the headboard covers the middle one
                        win(new Vector3(hx, winY[f], z), Vector3.forward, Vector3.left, f, !k);
                    if (!(k && z < -1f)) win(new Vector3(-hx, winY[f], z), Vector3.forward, Vector3.right, f, !k); // kitchen shelves over the back-west one
                }
                if (!k)
                    foreach (float z in new[] { -1.3f, 1.3f })                     // upstairs sconces on the west wall
                    {
                        Vector3 p = new Vector3(-(hx - 0.18f), fy[f] + 2.3f, z);
                        mb.Push(p, Quaternion.identity, Vector3.one);
                        mb.LatheHard(SGold, new[] { V2(0.04f, -0.3f), V2(0.13f, -0.05f), V2(0.16f, 0f) }, 10, false, false);
                        mb.Sphere(SWarm, Vector3.up * 0.1f, Vector3.one * 0.11f, 1);
                        mb.Pop();
                    }
            }

            // ---------------- straight staircase up the middle (pastel rainbow risers, rose carpet, mint stringers)
            {
                float slope = StairRise / StairGoing, t = 0.42f;
                System.Func<float, float> ys = z => Mathf.Max(fy[0], fy[0] + (zFoot - z) * slope - t);   // underside line
                for (int s = 0; s < StairN; s++)
                {
                    float z0 = zFoot - s * StairGoing, z1 = z0 - StairGoing, top = fy[0] + (s + 1) * StairRise, bot = fy[0] + s * StairRise;
                    mb.QuadFacing(SRB + s % RainbowPastel.Length, new Vector3(-StairHalfW, bot, z0), new Vector3(StairHalfW, bot, z0), new Vector3(StairHalfW, top, z0), new Vector3(-StairHalfW, top, z0), Vector3.forward);
                    mb.QuadFacing(STrim, new Vector3(-StairHalfW, top, z0), new Vector3(StairHalfW, top, z0), new Vector3(StairHalfW, top, z1), new Vector3(-StairHalfW, top, z1), Vector3.up);
                    mb.Box(SCarpet, new Vector3(0f, top + 0.006f, (z0 + z1) * 0.5f - 0.01f), new Vector3(1.0f, 0.012f, StairGoing - 0.02f));
                    mb.Box(SCarpet, new Vector3(0f, top - StairRise * 0.5f, z0 + 0.006f), new Vector3(1.0f, StairRise, 0.012f));
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Vector3 nrm = new Vector3(sx, 0, 0);
                        mb.QuadFacing(SUpper, new Vector3(sx * StairHalfW, ys(z0), z0), new Vector3(sx * StairHalfW, ys(z1), z1), new Vector3(sx * StairHalfW, top, z1), new Vector3(sx * StairHalfW, top, z0), nrm);
                    }
                }
                float za = zFoot - t / slope;                                                   // where the underside leaves the floor
                mb.QuadFacing(STrim, new Vector3(-StairHalfW, ys(za), za), new Vector3(StairHalfW, ys(za), za), new Vector3(StairHalfW, ys(zTop), zTop), new Vector3(-StairHalfW, ys(zTop), zTop), new Vector3(0f, -1f, -slope).normalized);
                mb.QuadFacing(SUpper, new Vector3(-StairHalfW, ys(zTop), zTop), new Vector3(StairHalfW, ys(zTop), zTop), new Vector3(StairHalfW, fy[1], zTop), new Vector3(-StairHalfW, fy[1], zTop), Vector3.back);
                float band = 0.045f;                                                             // rainbow stripes along both stringers
                foreach (float sx in new[] { -1f, 1f })
                    for (int b = 0; b < RainbowPastel.Length; b++)
                    {
                        float off = 0.06f + b * band, x = sx * (StairHalfW + 0.004f);
                        Vector3 a0 = new Vector3(x, fy[0] + off, zFoot - (t - off) / slope), a1 = new Vector3(x, fy[0] + (zFoot - zTop) * slope - t + off, zTop);
                        Vector3 up = Vector3.up * band;
                        mb.QuadFacing(SRB + b, a0, a1, a1 + up, a0 + up, new Vector3(sx, 0, 0));
                    }
                foreach (float sx in new[] { -1f, 1f })                                          // slim gold handrails with posts
                {
                    float x = sx * (StairHalfW - 0.06f);
                    var rail = new List<Vector3> { new Vector3(x, fy[0] + 0.95f + StairRise, zFoot - 0.1f), new Vector3(x, fy[1] + 0.95f, zTop + 0.05f) };
                    mb.Tube(SGold, rail, 0.035f, 6);
                    for (int s = 0; s < StairN; s += 3)
                    {
                        float zc = zFoot - (s + 0.5f) * StairGoing, top = fy[0] + (s + 1) * StairRise;
                        float yr = Mathf.Lerp(rail[0].y, rail[1].y, Mathf.InverseLerp(rail[0].z, rail[1].z, zc));
                        mb.Tube(SGold, new List<Vector3> { new Vector3(x, top, zc), new Vector3(x, yr, zc) }, 0.018f, 4);
                    }
                }
            }
            // balustrade around the stair opening upstairs (open at the top of the flight)
            {
                float y0 = fy[1], bx = holeX + 0.08f, bz = holeZ1 + 0.08f;
                var lines = new[] { (new Vector3(-bx, 0, holeZ0), new Vector3(-bx, 0, bz)), (new Vector3(-bx, 0, bz), new Vector3(bx, 0, bz)), (new Vector3(bx, 0, bz), new Vector3(bx, 0, holeZ0)) };
                foreach (var ln in lines)
                {
                    float len = Vector3.Distance(ln.Item1, ln.Item2);
                    int cnt = Mathf.Max(2, Mathf.RoundToInt(len / 0.3f));
                    for (int i = 0; i <= cnt; i++)
                    {
                        Vector3 p = Vector3.Lerp(ln.Item1, ln.Item2, i / (float)cnt) + Vector3.up * y0;
                        mb.Push(p, Quaternion.identity, Vector3.one);
                        mb.Lathe(SPearl, new[] { V2(0.06f, 0f), V2(0.08f, 0.2f), V2(0.04f, 0.5f), V2(0.07f, 0.75f), V2(0.04f, 0.95f) }, 8);
                        mb.Pop();
                    }
                    mb.Tube(SGold, new List<Vector3> { ln.Item1 + Vector3.up * (y0 + 1.0f), ln.Item2 + Vector3.up * (y0 + 1.0f) }, 0.05f, 6);
                }
            }
            // rose runner from the front door to the first step (gold edges)
            {
                float y = fy[0], rz0 = zFoot - 0.02f, rz1 = vz - 0.3f;
                mb.Box(SCarpet, new Vector3(0f, y + 0.027f, (rz0 + rz1) * 0.5f), new Vector3(1.1f, 0.024f, rz1 - rz0));
                foreach (float sx in new[] { -0.57f, 0.57f }) mb.Box(SGold, new Vector3(sx, y + 0.041f, (rz0 + rz1) * 0.5f), new Vector3(0.05f, 0.006f, rz1 - rz0));
            }

            // ---------------- ground floor: kitchen in the palace palette (gold / brown / purple)
            {
                float y = fy[0], ct = y + 0.9f;                                       // worktop height
                // boarding dais east of the coaster track (the train parks from the stair foot to the front door; the coal
                // boss stands on the west side): terrazzo top with a gold edge, one step down into the kitchen. Its top
                // (0.5 m) stays under the cars (bodies from 1.19 m), its inner edge clear of the runner and the rail ties.
                // Snow Ridge: the train waits on a platform in front of the house, the kitchen floor stays open.
                if (!SnowRidge)
                {
                    float dx0 = 0.95f, dx1 = 2.05f, dza = StairFootZ + 0.25f, dzb = hz - 0.25f, dzm = (dza + dzb) * 0.5f, dzl = dzb - dza;
                    mb.Box(SBase, new Vector3((dx0 + dx1) * 0.5f, y + 0.24f, dzm), new Vector3(dx1 - dx0, 0.48f, dzl));
                    mb.Box(SFloor, new Vector3((dx0 + dx1) * 0.5f, y + 0.5f, dzm), new Vector3(dx1 - dx0 + 0.04f, 0.05f, dzl + 0.04f));
                    mb.Box(SGold, new Vector3((dx0 + dx1) * 0.5f, y + 0.47f, dzm), new Vector3(dx1 - dx0 + 0.06f, 0.02f, dzl + 0.06f));
                    mb.Box(SBase, new Vector3(dx1 + 0.2f, y + 0.12f, dzm), new Vector3(0.4f, 0.24f, dzl * 0.6f));
                    mb.Box(SFloor, new Vector3(dx1 + 0.2f, y + 0.255f, dzm), new Vector3(0.44f, 0.03f, dzl * 0.6f + 0.04f));
                }
                // back wall run: walnut base units, cream terrazzo top, plum backsplash with gold drips, lavender wall units
                float bx0 = -5.55f, bx1 = -1.2f, bzc = -hz + 0.31f;
                int nb = 7; float bw = (bx1 - bx0) / nb;
                for (int i = 0; i < nb; i++)
                    Cabinet(mb, SBase, SGold, new Vector3(bx0 + (i + 0.5f) * bw, y + 0.44f, bzc), new Vector3(bw - 0.02f, 0.86f, 0.6f), Vector3.forward, 0.3f);
                mb.Box(SFloor, new Vector3((bx0 + bx1) * 0.5f, ct + 0.03f, -hz + 0.33f), new Vector3(bx1 - bx0 + 0.04f, 0.06f, 0.66f));
                mb.Box(SGold, new Vector3((bx0 + bx1) * 0.5f, ct + 0.005f, -hz + 0.665f), new Vector3(bx1 - bx0 + 0.04f, 0.02f, 0.01f));
                mb.QuadFacing(SCook, new Vector3(-4.6f, ct + 0.062f, -hz + 0.12f), new Vector3(-3.6f, ct + 0.062f, -hz + 0.12f), new Vector3(-3.6f, ct + 0.062f, -hz + 0.6f), new Vector3(-4.6f, ct + 0.062f, -hz + 0.6f), Vector3.up);
                WallRect(mb, SPlum, new Vector3(bx0, 0, -hz + 0.004f), Vector3.right, bx1 - bx0, ct + 0.06f, y + 1.55f, Vector3.forward);
                for (int i = 0; i < 110; i++)                                              // gold drips over the plum backsplash
                {
                    float xa = Mathf.Lerp(bx0, bx1, i / 110f), xb = Mathf.Lerp(bx0, bx1, (i + 1) / 110f), xm = (xa + xb) * 0.5f;
                    float drip = 0f;
                    foreach (float c in new[] { -5.1f, -4.55f, -3.9f, -3.1f, -2.55f, -1.8f }) drip = Mathf.Max(drip, 0.3f * Mathf.Max(0f, Mathf.Cos((xm - c) * Mathf.PI / 0.22f)));
                    float yb = y + 1.36f + 0.04f * Mathf.Sin(xm * 4.1f) - drip;
                    mb.QuadFacing(SGold, new Vector3(xa, yb, -hz + 0.008f), new Vector3(xb, yb, -hz + 0.008f), new Vector3(xb, y + 1.55f, -hz + 0.008f), new Vector3(xa, y + 1.55f, -hz + 0.008f), Vector3.forward);
                }
                for (int i = 0; i < nb; i++)
                    Cabinet(mb, SUpper, SGold, new Vector3(bx0 + (i + 0.5f) * bw, y + 2.05f, -hz + 0.19f), new Vector3(bw - 0.02f, 0.95f, 0.36f), Vector3.forward, -0.36f);
                // west wall run with the sink, gold floating shelves with vases above
                float wz0 = -3.75f, wz1 = -0.65f, wxc = -hx + 0.31f;
                int nw = 5; float ww = (wz1 - wz0) / nw;
                for (int i = 0; i < nw; i++)
                    Cabinet(mb, SBase, SGold, new Vector3(wxc, y + 0.44f, wz0 + (i + 0.5f) * ww), new Vector3(0.6f, 0.86f, ww - 0.02f), Vector3.right, 0.3f);
                mb.Box(SFloor, new Vector3(-hx + 0.33f, ct + 0.03f, (wz0 + wz1) * 0.5f), new Vector3(0.66f, 0.06f, wz1 - wz0 + 0.04f));
                mb.QuadFacing(STrim, new Vector3(-hx + 0.12f, ct + 0.063f, -2.5f), new Vector3(-hx + 0.55f, ct + 0.063f, -2.5f), new Vector3(-hx + 0.55f, ct + 0.063f, -1.8f), new Vector3(-hx + 0.12f, ct + 0.063f, -1.8f), Vector3.up);
                mb.Tube(SGold, new List<Vector3> { new Vector3(-hx + 0.08f, ct + 0.06f, -2.15f), new Vector3(-hx + 0.08f, ct + 0.42f, -2.15f), new Vector3(-hx + 0.3f, ct + 0.48f, -2.15f), new Vector3(-hx + 0.36f, ct + 0.36f, -2.15f) }, 0.022f, 6);
                WallRect(mb, SPlum, new Vector3(-hx + 0.004f, 0, wz1), Vector3.back, wz1 - wz0, ct + 0.06f, y + 1.32f, Vector3.right);
                foreach (float sy in new[] { 2.5f, 3.15f })
                {
                    mb.Box(SGold, new Vector3(-hx + 0.15f, y + sy, -2.45f), new Vector3(0.28f, 0.04f, 2.0f));
                    int vi = 0;
                    foreach (float z in new[] { -3.2f, -2.75f, -2.25f, -1.75f })
                    {
                        int sub = new[] { SPlum, SCaramel, SUpper, SPearl }[(vi + (sy > 3f ? 2 : 0)) % 4];
                        Vase(mb, sub, new Vector3(-hx + 0.15f, y + sy + 0.02f, z), 0.22f + 0.08f * (vi % 2), (vi + (sy > 3f ? 1 : 0)) % 3);
                        vi++;
                    }
                }
                // tall lavender pantry units on the back-east wall
                float px0 = 2.9f, px1 = 5.55f; int np = 4; float pwd = (px1 - px0) / np;
                for (int i = 0; i < np; i++)
                    Cabinet(mb, SUpper, SGold, new Vector3(px0 + (i + 0.5f) * pwd, y + 1.45f, -hz + 0.31f), new Vector3(pwd - 0.02f, 2.9f, 0.6f), Vector3.forward, 0.0f);
                // L-shaped island: walnut body, cream terrazzo top with a gold edge, four squiggly stools
                mb.Box(SBase, new Vector3(3.9f, y + 0.46f, -1.5f), new Vector3(3.2f, 0.92f, 0.75f));
                mb.Box(SBase, new Vector3(5.2f, y + 0.46f, -0.4f), new Vector3(0.75f, 0.92f, 1.6f));
                mb.Box(SFloor, new Vector3(3.9f, y + 0.95f, -1.45f), new Vector3(3.35f, 0.07f, 0.98f));
                mb.Box(SFloor, new Vector3(5.2f, y + 0.95f, -0.35f), new Vector3(0.98f, 0.07f, 1.8f));
                mb.Box(SGold, new Vector3(3.9f, y + 0.905f, -1.45f), new Vector3(3.37f, 0.02f, 1.0f));
                mb.Box(SGold, new Vector3(5.2f, y + 0.905f, -0.35f), new Vector3(1.0f, 0.02f, 1.82f));
                Vase(mb, SPlum, new Vector3(4.9f, y + 0.985f, -1.5f), 0.36f, 2);
                mb.Push(new Vector3(3.3f, y + 0.985f, -1.55f), Quaternion.identity, Vector3.one);
                mb.Lathe(SGold, new[] { V2(0.16f, 0f), V2(0.2f, 0.06f), V2(0f, 0.03f) }, 16);
                mb.Pop();
                int si = 0;
                foreach (float x in new[] { 2.6f, 3.25f, 3.9f, 4.55f })
                {
                    SquiggleStool(mb, new[] { SPlum, SGold, SCaramel, SUpper }[si], new Vector3(x, y, -0.62f), si * 1.7f);
                    si++;
                }
                // glass pendant globes over the island
                foreach (float x in new[] { 2.9f, 3.9f, 4.9f })
                {
                    mb.Tube(SGold, new List<Vector3> { new Vector3(x, cy[0], -1.45f), new Vector3(x, y + 2.75f, -1.45f) }, 0.012f, 4);
                    mb.Sphere(SWarm, new Vector3(x, y + 2.6f, -1.45f), Vector3.one * 0.17f, 2);
                    mb.Push(new Vector3(x, 0f, -1.45f), Quaternion.identity, Vector3.one);
                    mb.Lathe(SGold, new[] { V2(0.05f, y + 2.8f), V2(0.07f, y + 2.74f) }, 10, false, false);
                    mb.Pop();
                }
                // wavy cloud ceiling panels (cream / lavender) with warm-gold LED outlines
                foreach (var cp in new[] { new Vector4(-3.9f, 0.6f, 2.35f, 0f), new Vector4(3.8f, 1.9f, 2.0f, 1f), new Vector4(3.9f, -3.2f, 1.25f, 2f) })
                {
                    var outline = new List<Vector3>(); var led = new List<Vector3>();
                    float yp = cy[0] - 0.08f;
                    for (int i = 0; i < 48; i++)
                    {
                        float a2 = i * Mathf.PI * 2f / 48f;
                        float rr = cp.z * (1f + 0.13f * Mathf.Sin(3f * a2 + cp.w) + 0.07f * Mathf.Sin(5f * a2 + 1f + cp.w));
                        outline.Add(new Vector3(cp.x + Mathf.Cos(a2) * rr, yp, cp.y + Mathf.Sin(a2) * rr));
                        led.Add(new Vector3(cp.x + Mathf.Cos(a2) * (rr - 0.04f), yp - 0.04f, cp.y + Mathf.Sin(a2) * (rr - 0.04f)));
                    }
                    led.Add(led[0]);
                    int ps = cp.w == 1f ? STrim : SUpper;
                    mb.Fan(ps, new Vector3(cp.x, yp, cp.y), outline, Vector3.down);
                    for (int i = 0; i < outline.Count; i++)
                    {
                        Vector3 a0 = outline[i], a1 = outline[(i + 1) % outline.Count];
                        Vector3 nrm = ((a0 + a1) * 0.5f - new Vector3(cp.x, yp, cp.y)).normalized;
                        mb.QuadFacing(ps, a0, a1, a1 + Vector3.up * 0.08f, a0 + Vector3.up * 0.08f, nrm);
                    }
                    mb.Tube(SLed, led, 0.025f, 4);
                }
            }

            // ---------------- upper floor: bedroom with an elephant-size bed (stars + hot-air balloons) and a sitting corner
            {
                float y = fy[1];
                // elephant bed against the east wall: 4.4 m long (head at the wall), 3.6 m wide, low and soft
                const float L = 4.4f, Wd = 3.6f;
                Vector3 bc = new Vector3(hx - 0.1f - L * 0.5f, y, -0.1f);
                float baseH = 0.35f, matH = 0.45f, top = y + baseH + matH;
                mb.Box(SCaramel, bc + new Vector3(0, baseH * 0.5f, 0), new Vector3(L, baseH, Wd));                       // caramel wood platform
                mb.Box(SGold, bc + new Vector3(0, baseH - 0.03f, 0), new Vector3(L + 0.04f, 0.04f, Wd + 0.04f));         // gold trim
                foreach (float dx in new[] { -1f, 1f })
                    foreach (float dz in new[] { -1f, 1f })
                    {
                        mb.Push(bc + new Vector3(dx * (L * 0.5f - 0.25f), 0f, dz * (Wd * 0.5f - 0.25f)), Quaternion.identity, Vector3.one);
                        mb.Lathe(SGold, new[] { V2(0.14f, 0f), V2(0.18f, 0.08f), V2(0.12f, 0.12f) }, 12, false, true);   // round gold feet
                        mb.Pop();
                    }
                mb.Box(SPearl, bc + new Vector3(0, baseH + matH * 0.5f, 0), new Vector3(L - 0.1f, matH, Wd - 0.1f));     // mattress
                mb.Sphere(SUpper, bc + new Vector3(-0.55f, top + 0.02f, 0f), new Vector3(L * 0.36f, 0.17f, Wd * 0.52f), 2); // lilac duvet
                mb.Box(SUpper, bc + new Vector3(-0.55f, baseH + matH * 0.55f, 0f), new Vector3(L * 0.7f, matH * 0.9f, Wd + 0.04f)); // duvet drop over the sides
                var srnd = new System.Random(911);
                for (int i = 0; i < 9; i++)                                                                               // gold star appliques
                {
                    float sx = bc.x - 0.55f + (float)(srnd.NextDouble() * 2 - 1) * L * 0.3f, sz = bc.z + (float)(srnd.NextDouble() * 2 - 1) * Wd * 0.38f;
                    float rr = 0.2f + 0.12f * (float)srnd.NextDouble();
                    float ex = (sx - (bc.x - 0.55f)) / (L * 0.36f), ez = (sz - bc.z) / (Wd * 0.52f);           // on the duvet's ellipsoid surface
                    float sy = top + 0.02f + 0.17f * Mathf.Sqrt(Mathf.Max(0f, 1f - ex * ex - ez * ez)) + 0.015f;
                    mb.Star(SGold, new Vector3(sx, sy, sz), Vector3.forward, Vector3.left, Vector3.up, 5, rr, rr * 0.42f, 0.03f);
                }
                foreach (float dz in new[] { -1.1f, 0f, 1.1f })                                                             // giant pillows
                    mb.Sphere(SPearl, bc + new Vector3(L * 0.5f - 0.6f, baseH + matH + 0.2f, dz), new Vector3(0.38f, 0.24f, 0.55f), 2);
                mb.Push(bc + new Vector3(L * 0.5f - 1.15f, top + 0.5f, 0.55f), Quaternion.Euler(0f, 0f, -14f), Vector3.one); // star cushion leaning on the pillows
                mb.Star(SGold, Vector3.zero, Vector3.forward, Vector3.up, Vector3.left, 5, 0.5f, 0.24f, 0.14f);
                mb.Pop();
                // night-sky headboard: plum velvet arch, gold frame, glowing stars and a gold crescent moon
                float hbW = Wd - 0.2f, hbH = 3.25f;
                mb.ArchPatch(SNight, new Vector3(hx - 0.05f, y + 0.3f, bc.z), Vector3.back, Vector3.up, Vector3.left, hbW, hbH, 16);
                var hbf = new List<Vector3> { new Vector3(hx - 0.08f, y + 0.3f, bc.z + hbW * 0.5f + 0.06f) };
                float spring = hbH - hbW * 0.5f;
                for (int i = 0; i <= 16; i++) { float a2 = Mathf.PI * i / 16f; hbf.Add(new Vector3(hx - 0.08f, y + 0.3f + spring + Mathf.Sin(a2) * (hbW * 0.5f + 0.06f), bc.z + Mathf.Cos(a2) * (hbW * 0.5f + 0.06f))); }
                hbf.Add(new Vector3(hx - 0.08f, y + 0.3f, bc.z - hbW * 0.5f - 0.06f));
                mb.Tube(SGold, hbf, 0.06f, 6);
                var hrnd = new System.Random(5150);
                for (int i = 0; i < 16; i++)
                {
                    float zz = bc.z + (float)(hrnd.NextDouble() * 2 - 1) * (hbW * 0.42f), yy = y + 1.25f + (float)hrnd.NextDouble() * (hbH - 1.3f);
                    if (yy - y - 0.3f > spring && Mathf.Abs(zz - bc.z) > Mathf.Sqrt(Mathf.Max(0f, (hbW * 0.45f) * (hbW * 0.45f) - (yy - y - 0.3f - spring) * (yy - y - 0.3f - spring)))) continue;
                    if (Vector2.Distance(new Vector2(zz, yy), new Vector2(bc.z + 0.55f, y + 2.55f)) < 0.75f) continue;
                    float rr = 0.06f + 0.08f * (float)hrnd.NextDouble();
                    mb.Star(i % 3 == 0 ? SGold : SWarm, new Vector3(hx - 0.07f, yy, zz), Vector3.back, Vector3.up, Vector3.left, i % 2 == 0 ? 4 : 5, rr, rr * 0.4f, 0.015f);
                }
                Crescent(mb, SGold, new Vector3(hx - 0.08f, y + 2.55f, bc.z + 0.55f), Vector3.back, Vector3.up, Vector3.left, 0.55f);
                // hot-air balloon mobile above the bed (striped balloons with baskets on gold strings) + hanging stars
                var balloons = new[]
                {
                    (new Vector3(bc.x - 1.1f, cy[1] - 2.35f, bc.z - 0.9f), 0.48f, SFabric, SGold),
                    (new Vector3(bc.x + 0.4f, cy[1] - 2.0f, bc.z + 0.8f), 0.42f, SUpper, STrim),
                    (new Vector3(bc.x + 0.1f, cy[1] - 2.75f, bc.z - 0.15f), 0.36f, SPlum, SGold),
                };
                foreach (var bl in balloons)
                {
                    HotAirBalloon(mb, bl.Item1, bl.Item2, bl.Item3, bl.Item4);
                    float topY = bl.Item1.y + 0.9f * bl.Item2 + 2.35f * bl.Item2;
                    mb.Tube(SGold, new List<Vector3> { new Vector3(bl.Item1.x, cy[1], bl.Item1.z), new Vector3(bl.Item1.x, topY, bl.Item1.z) }, 0.008f, 3);
                }
                var mrnd = new System.Random(4321);
                for (int i = 0; i < 7; i++)
                {
                    float xx = bc.x + (float)(mrnd.NextDouble() * 2 - 1) * 1.7f, zz = bc.z + (float)(mrnd.NextDouble() * 2 - 1) * 1.4f, yy = cy[1] - 0.6f - (float)mrnd.NextDouble() * 1.4f;
                    mb.Tube(SGold, new List<Vector3> { new Vector3(xx, cy[1], zz), new Vector3(xx, yy + 0.16f, zz) }, 0.006f, 3);
                    mb.Star(SWarm, new Vector3(xx, yy, zz), Vector3.right, Vector3.up, Vector3.forward, 5, 0.16f, 0.07f, 0.03f);
                }
                // balloon lamps beside the headboard and two plum poufs as steps at the foot of the bed
                foreach (float dz in new[] { -1f, 1f })
                {
                    Vector3 lp = new Vector3(hx - 0.45f, y, bc.z + dz * (Wd * 0.5f + 0.28f));
                    mb.Push(lp, Quaternion.identity, Vector3.one);
                    mb.LatheHard(SGold, new[] { V2(0.2f, 0f), V2(0.2f, 0.04f), V2(0.03f, 0.08f), V2(0.025f, 1.25f) }, 12, false, false);
                    mb.Pop();
                    HotAirBalloon(mb, lp + Vector3.up * 1.05f, 0.22f, SWarm, SWarm);
                }
                foreach (float dz in new[] { -0.55f, 0.55f })
                {
                    mb.Push(new Vector3(bc.x - L * 0.5f - 0.45f, y, bc.z + dz), Quaternion.identity, Vector3.one);
                    mb.Lathe(SPlum, new[] { V2(0.3f, 0f), V2(0.34f, 0.12f), V2(0.34f, 0.32f), V2(0.28f, 0.42f), V2(0f, 0.44f) }, 18);
                    mb.Lathe(SGold, new[] { V2(0.345f, 0.2f), V2(0.345f, 0.24f) }, 18);
                    mb.Pop();
                }
                // sitting corner (west): round banquette with flowers + tea table
                {
                    Vector3 c = new Vector3(-4.3f, y, -1.6f);
                    mb.Push(c, Quaternion.identity, Vector3.one);
                    mb.Lathe(SFabric, new[] { V2(1.3f, 0f), V2(1.32f, 0.38f), V2(1.22f, 0.47f), V2(0.6f, 0.47f), V2(0.5f, 1.15f), V2(0.34f, 1.25f), V2(0.3f, 1.25f) }, 32);
                    mb.Lathe(SGold, new[] { V2(1.335f, 0.1f), V2(1.335f, 0.16f) }, 32);
                    mb.LatheHard(SGold, new[] { V2(0.3f, 1.25f), V2(0.24f, 1.32f), V2(0.34f, 1.7f), V2(0.4f, 1.78f) }, 14, false, false);
                    for (int i = 0; i < 9; i++)
                    {
                        float a2 = i * 2.4f, rr = i == 0 ? 0f : 0.26f;
                        mb.Sphere(i % 3 == 0 ? SCarpet : SFabric, new Vector3(Mathf.Cos(a2) * rr, 1.92f + (i == 0 ? 0.14f : 0f), Mathf.Sin(a2) * rr), Vector3.one * 0.17f, 1, 0.1f, 2f, 300 + i);
                    }
                    mb.Pop();
                    Vector3 tt = new Vector3(-4.3f, y, 2.1f);
                    mb.Push(tt, Quaternion.identity, Vector3.one);
                    mb.LatheHard(SGold, new[] { V2(0.35f, 0f), V2(0.35f, 0.05f), V2(0.08f, 0.15f), V2(0.06f, 0.68f), V2(0.12f, 0.72f) }, 14, false, false);
                    mb.LatheHard(STrim, new[] { V2(0.62f, 0.72f), V2(0.62f, 0.78f) }, 28, true, true);
                    for (int i = 0; i < 3; i++) mb.LatheHard(SPearl, new[] { V2(0.26f - i * 0.06f, 0.92f + i * 0.2f), V2(0.26f - i * 0.06f, 0.94f + i * 0.2f) }, 18, true, true);
                    mb.Tube(SGold, new List<Vector3> { new Vector3(0, 0.78f, 0), new Vector3(0, 1.45f, 0) }, 0.015f, 4);
                    for (int i = 0; i < 10; i++) { float a2 = i * 0.63f, ti = i % 3; mb.Sphere(i % 2 == 0 ? SCarpet : SUpper, new Vector3(Mathf.Cos(a2) * (0.17f - ti * 0.05f), 0.97f + ti * 0.2f, Mathf.Sin(a2) * (0.17f - ti * 0.05f)), new Vector3(0.05f, 0.03f, 0.05f), 1); }
                    foreach (float a2 in new[] { 0.6f, 2.2f, 3.8f, 5.4f })
                    {
                        Vector3 cp = new Vector3(Mathf.Cos(a2) * 1.05f, 0f, Mathf.Sin(a2) * 1.05f);
                        mb.Push(cp, Quaternion.LookRotation(-cp), Vector3.one);
                        mb.LatheHard(SFabric, new[] { V2(0.22f, 0.42f), V2(0.24f, 0.5f), V2(0f, 0.52f) }, 14, false, false);
                        mb.Box(SFabric, new Vector3(0f, 0.8f, -0.2f), new Vector3(0.42f, 0.55f, 0.06f));
                        foreach (float dx in new[] { -0.15f, 0.15f }) foreach (float dz in new[] { -0.15f, 0.15f }) mb.Box(SGold, new Vector3(dx, 0.21f, dz), new Vector3(0.04f, 0.42f, 0.04f));
                        mb.Pop();
                    }
                    mb.Pop();
                }
                // lavender rug in front of the stair opening
                mb.Push(new Vector3(0f, y + 0.012f, 3.4f), Quaternion.identity, Vector3.one);
                mb.Lathe(SWains, new[] { V2(1.45f, 0f), V2(0f, 0f) }, 40);
                mb.Lathe(SGold, new[] { V2(1.47f, 0.004f), V2(1.32f, 0.004f) }, 40);
                mb.Pop();
                // glowing stars on the ceiling (kept clear of the stair opening and the balloon mobile)
                var rnd = new System.Random(77);
                for (int i = 0; i < 30; i++)
                {
                    float x = (float)(rnd.NextDouble() * 2 - 1) * (hx - 0.6f), z = (float)(rnd.NextDouble() * 2 - 1) * (hz - 0.6f);
                    if (Mathf.Abs(x) < holeX + 0.3f && z > holeZ0 - 0.3f && z < holeZ1 + 0.3f) continue;
                    float s2 = 0.08f + 0.1f * (float)rnd.NextDouble();
                    mb.Star(SWarm, new Vector3(x, cy[1] - 0.03f, z), Vector3.right, Vector3.forward, Vector3.down, 4, s2, s2 * 0.35f, 0.02f);
                }
            }

            var mats = new List<string> { "M_In_Terrazzo", "M_In_Trim", "M_In_Wall", "M_In_Wainscot", "M_In_Ceiling", "M_In_Gold", "M_In_KitchenWall", "M_In_Carpet",
                "M_In_Fabric", "M_In_Pearl", "M_In_Daylight", "M_GlowWarm", "M_CrystalDrop", "M_In_Door", "M_In_KUpper", "M_In_KBase", "M_In_Plum", "M_In_Caramel",
                "M_In_Cooktop", "M_In_LED" };
            for (int i = 0; i < RainbowPastel.Length; i++) mats.Add("M_In_RB" + i);
            mats.Add("M_In_NightVelvet");
            // hidden from outside (opaque window panes), so it is culled in far views and never casts shadows
            SaveLODPrefab("Architecture", name, mb, mats.ToArray(), null, null, 0f, 0.12f, false);
        }
    }
}
