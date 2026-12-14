// Winter Fairy Tale - level 4 (2026-12-07): the castle's puzzle room.
// The ride enters the castle through a gate in the east curtain wall (WFT_Builder_Assets: Castle_Gate at local z
// L4SideGateZ) and stops in the courtyard at the door of a small room built against the keep's east face:
//   L4_PuzzleRoom    podium floor level with the hall floor, blush plaster walls, plum wainscot, gilt dado rail, sandstone
//                    pilasters and cornice, leaded arched windows, opal sconces (after Isabel's cake hall in
//                    ShowcasePuzzle.Hall.cs), a flat roof with a balustrade; the porch joins it to the station platforms
//   L4_RoomDoor      double door in the room's east wall (StoryDoors, swings into the room): opens by itself as the
//                    train comes close (StoryFlowGlue, by distance along the track)
//   L4_HallDoors     double door in the keep's new east doorway (facet 7) into the dark birthday hall: the candle opens it
//                    when the jigsaw is done
//   L4_FrontDoors    the hall's old front doorway (facet 5, towards the main gate): shut until the hall lights come up
//   L4_PuzzleLayout  Isabel's ShowcaseStageLayout (station 4, inWorld): the jigsaw is laid on this room's floor and played
//                    through the main camera (cameraPosition / cameraTarget / cameraFov)
//   L4_CakeCandles   CakeCandles: the four candle flames of the cake in light order (coal, giant, ghost, candle)
// Marks for the riders' places during the puzzle (where the meeting cutscene leaves them) and the walk paths are checked
// against the scene triangles like the other levels (no WARN allowed).
using System;
using System.Collections.Generic;
using System.Linq;
using DigiPhant;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        // ---- L4 room (world metres). The door axis z is the east gate's (castle local L4SideGateZ).
        static float L4DoorZ { get { return CastleC.y + L4SideGateZ * CastleScale; } }
        const float L4RoomEastX = 17.0f, L4RoomSouthZ = 176.6f, L4RoomNorthZ = 188.6f, L4RoomH = 6.4f, L4WallT = 0.32f;
        const float L4DoorHalf = 1.25f, L4DoorSpring = 2.6f;
        /// <summary>x of the track's last node (Tools/snowridge_track.py L4_END_X).</summary>
        const float L4TrackEndX = 20.6f;
        /// <summary>Keep's outer wall apothem (the grand tower R = 6, octagon) in world metres.</summary>
        static float L4KeepAp { get { return 6f * Mathf.Cos(Mathf.PI / 8f) * CastleScale; } }
        /// <summary>Isabel's stage frame: forward = -X (towards the hall), her door line (local z 4.65) on the keep's outer face.</summary>
        static Vector3 L4PlayOrigin { get { return new Vector3(PartyOrigin.x + L4KeepAp + 4.65f, HallFloorW, L4DoorZ); } }
        static Vector3 L4Stage(float lx, float ly, float lz) { return L4PlayOrigin + new Vector3(-lz, ly, lx); }

        /// <summary>The riders' places in the room while the jigsaw is played (foot, yaw): either side of the play area.</summary>
        static readonly (string id, Vector3 local, float yaw)[] L4Places =
        {
            ("elephant", new Vector3(-3.55f, 0f, -2.55f), -25f),
            ("giraffe3", new Vector3(-5.0f, 0f, -0.15f), 10f),
            ("giraffe6", new Vector3(4.55f, 0f, 1.25f), 170f),
            ("coal", new Vector3(-4.35f, 0f, -4.05f), -30f),
            ("giant", new Vector3(4.75f, 0f, -0.55f), 170f),
            ("ghost", new Vector3(4.15f, 0f, -2.6f), -150f),
        };

        /// <summary>x of the keep's outer surface at world z (east side; facets 6, 7, 0 of the octagon).</summary>
        static float L4KeepX(float z)
        {
            float ap = L4KeepAp, dz = z - PartyOrigin.z, half = ap * Mathf.Tan(Mathf.PI / 8f);
            if (Mathf.Abs(dz) <= half) return PartyOrigin.x + ap;
            return PartyOrigin.x + ap / Mathf.Cos(Mathf.PI / 4f) - Mathf.Abs(dz);
        }

        static void BuildL4Room(Transform root, Transform marks, float fy, Vector3 cake)
        {
            float courtY = PartyOrigin.y;                      // castle terrace (courtyard floor)
            float zA = L4DoorZ, top = fy + L4RoomH;
            float xS = L4KeepX(L4RoomSouthZ), xN = L4KeepX(L4RoomNorthZ);
            LMat("M_L4_Plaster", new Color(0.94f, 0.79f, 0.84f), 0.35f);       // blush plaster (Isabel: AC7B84)
            LMat("M_L4_Wainscot", new Color(0.60f, 0.46f, 0.60f), 0.4f);       // plum panelling (674C64)
            LMat("M_L4_Sandstone", new Color(0.93f, 0.84f, 0.74f), 0.3f);      // pilasters, skirting, cornice (D5B696)
            LMat("M_L4_Ivory", new Color(0.99f, 0.94f, 0.84f), 0.35f);         // capitals, sills (F0D9AE)
            LMat("M_L4_Parquet", new Color(0.80f, 0.64f, 0.60f), 0.45f);       // inlaid floor (AF8D86)
            LMat("M_L4_Walnut", new Color(0.50f, 0.34f, 0.32f), 0.45f);        // floor border (653E31)
            LMat("M_L4_DoorBlue", new Color(0.50f, 0.56f, 0.76f), 0.45f);      // lacquered door leaves (465771)
            LGlow("M_L4_Glass", new Color(1.25f, 1.32f, 1.45f));               // leaded windows (daylight)
            LGlow("M_L4_Opal", new Color(2.4f, 2.0f, 1.5f));                   // sconce globes
            var room = Group("L4_PuzzleRoom", root);

            // ---------------------------------------------------------------- shell: outside stone, inside plaster
            {
                var mb = new MeshBuilder(5);   // 0 castle wall, 1 plaster, 2 roof, 3 cream trim, 4 gold
                float wy0 = courtY - 0.3f, wy1 = top + 0.45f;
                // south / north walls: from the keep (a little into its wall) to the east wall
                foreach (float sg in new[] { -1f, 1f })
                {
                    float zIn = sg < 0f ? L4RoomSouthZ : L4RoomNorthZ, zOut = zIn + sg * L4WallT;
                    float x0 = (sg < 0f ? xS : xN) - 0.15f, x1 = L4RoomEastX + L4WallT;
                    mb.Box(0, new Vector3((x0 + x1) * 0.5f, (wy0 + wy1) * 0.5f, (zIn + zOut) * 0.5f + sg * 0.005f), new Vector3(x1 - x0, wy1 - wy0, L4WallT - 0.01f));
                    mb.QuadFacing(1, new Vector3(x0, fy, zIn), new Vector3(L4RoomEastX, fy, zIn), new Vector3(L4RoomEastX, top, zIn), new Vector3(x0, top, zIn), new Vector3(0f, 0f, -sg));
                }
                // east wall with the arched doorway: both faces + the reveal
                {
                    Vector3 right = Vector3.forward, n = Vector3.right;
                    // the faces are built about the door axis zA; the wall is longer on one side when zA is off centre
                    float hS = zA - (L4RoomSouthZ - L4WallT), hN = (L4RoomNorthZ + L4WallT) - zA;
                    float hw = Mathf.Max(hS, hN);
                    Vector3 oOut = new Vector3(L4RoomEastX + L4WallT, 0f, zA), oIn = new Vector3(L4RoomEastX, 0f, zA);
                    HallArchFace(mb, 0, oOut, right, n, hw, wy0, wy1, L4DoorHalf, fy, fy + L4DoorSpring, 16);
                    HallArchFace(mb, 1, oIn, right, -n, hw, fy, top, L4DoorHalf, fy, fy + L4DoorSpring, 16);
                    // below the room floor on the inside: the podium's face (cream)
                    mb.QuadFacing(3, new Vector3(L4RoomEastX, courtY, zA - hw), new Vector3(L4RoomEastX, courtY, zA + hw), new Vector3(L4RoomEastX, fy, zA + hw), new Vector3(L4RoomEastX, fy, zA - hw), -n);
                    foreach (float s in new[] { -1f, 1f })
                        mb.QuadFacing(3, new Vector3(L4RoomEastX, fy, zA + s * L4DoorHalf), new Vector3(L4RoomEastX + L4WallT, fy, zA + s * L4DoorHalf), new Vector3(L4RoomEastX + L4WallT, fy + L4DoorSpring, zA + s * L4DoorHalf), new Vector3(L4RoomEastX, fy + L4DoorSpring, zA + s * L4DoorHalf), new Vector3(0f, 0f, -s));
                    for (int i = 0; i < 16; i++)
                    {
                        float b0 = Mathf.PI * i / 16f, b1 = Mathf.PI * (i + 1) / 16f;
                        Vector3 p0 = new Vector3(0f, fy + L4DoorSpring + Mathf.Sin(b0) * L4DoorHalf, zA + Mathf.Cos(b0) * L4DoorHalf);
                        Vector3 p1 = new Vector3(0f, fy + L4DoorSpring + Mathf.Sin(b1) * L4DoorHalf, zA + Mathf.Cos(b1) * L4DoorHalf);
                        Vector3 nIn = (new Vector3(0f, fy + L4DoorSpring, zA) - (p0 + p1) * 0.5f).normalized;
                        mb.QuadFacing(3, p0 + Vector3.right * L4RoomEastX, p1 + Vector3.right * L4RoomEastX, p1 + Vector3.right * (L4RoomEastX + L4WallT), p0 + Vector3.right * (L4RoomEastX + L4WallT), nIn);
                    }
                    // the gold arch frame on the outside (seen from the train) and a keystone
                    var fr = new List<Vector3> { new Vector3(L4RoomEastX + L4WallT + 0.05f, fy, zA - L4DoorHalf - 0.12f) };
                    for (int i = 0; i <= 18; i++) { float a = Mathf.PI - Mathf.PI * i / 18f; fr.Add(new Vector3(L4RoomEastX + L4WallT + 0.05f, fy + L4DoorSpring + Mathf.Sin(a) * (L4DoorHalf + 0.12f), zA + Mathf.Cos(a) * (L4DoorHalf + 0.12f))); }
                    fr.Add(new Vector3(L4RoomEastX + L4WallT + 0.05f, fy, zA + L4DoorHalf + 0.12f));
                    mb.Tube(4, fr, 0.11f, 6);
                    mb.Box(3, new Vector3(L4RoomEastX + L4WallT + 0.1f, fy + L4DoorSpring + L4DoorHalf + 0.22f, zA), new Vector3(0.2f, 0.42f, 0.3f));
                }
                // roof: slab, cream cornice band, balusters and a rail (like the castle's curtain walls)
                {
                    var outline = new List<Vector3>
                    {
                        new Vector3(L4RoomEastX + L4WallT + 0.25f, 0f, L4RoomSouthZ - L4WallT - 0.25f), new Vector3(L4RoomEastX + L4WallT + 0.25f, 0f, L4RoomNorthZ + L4WallT + 0.25f),
                        new Vector3(xN - 0.4f, 0f, L4RoomNorthZ + L4WallT + 0.25f), new Vector3(xS - 0.4f, 0f, L4RoomSouthZ - L4WallT - 0.25f),
                    };
                    float ry0 = top + 0.45f, ry1 = ry0 + 0.35f;
                    var upO = outline.Select(p => p + Vector3.up * ry1).ToList();
                    mb.Fan(2, (upO[0] + upO[1] + upO[2] + upO[3]) * 0.25f, upO, Vector3.up);
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 a = outline[i], b = outline[(i + 1) % 4];
                        Vector3 nn = Vector3.Cross(Vector3.up, b - a).normalized;
                        mb.QuadFacing(3, a + Vector3.up * ry0, b + Vector3.up * ry0, b + Vector3.up * ry1, a + Vector3.up * ry1, -nn);
                    }
                    // balusters and a rail along the three free edges (the fourth runs into the keep), 0.25 m in from the edge
                    var rail = new List<Vector3>();
                    Vector3 mid = (upO[0] + upO[1] + upO[2] + upO[3]) * 0.25f;
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 a = upO[(i + 3) % 4], b = upO[i];
                        a += (mid - a).normalized * 0.35f; b += (mid - b).normalized * 0.35f;
                        if (i == 0) rail.Add(a + Vector3.up * 0.68f);
                        rail.Add(b + Vector3.up * 0.68f);
                        int nb = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(a, b) / 0.7f));
                        for (int k = (i == 0 ? 0 : 1); k <= nb; k++)
                        {
                            mb.Push(Vector3.Lerp(a, b, k / (float)nb), Quaternion.identity, Vector3.one);
                            mb.Lathe(3, new[] { V2(0.1f, 0f), V2(0.14f, 0.25f), V2(0.08f, 0.62f) }, 6);
                            mb.Pop();
                        }
                    }
                    mb.Tube(3, rail, 0.07f, 5);
                }
                // ceiling (inside) and two cream beams across
                {
                    var ceil = new List<Vector3> { new Vector3(L4RoomEastX, top, L4RoomSouthZ), new Vector3(xS, top, L4RoomSouthZ), new Vector3(L4KeepX(PartyOrigin.z - 3f), top, PartyOrigin.z - 2.98f),
                        new Vector3(L4KeepX(PartyOrigin.z + 3f), top, PartyOrigin.z + 2.98f), new Vector3(xN, top, L4RoomNorthZ), new Vector3(L4RoomEastX, top, L4RoomNorthZ) };
                    mb.Fan(1, new Vector3(L4RoomEastX - 0.01f, top, zA), ceil, Vector3.down);
                    foreach (float bx in new[] { 10.3f, 13.9f })
                        mb.Box(3, new Vector3(bx, top - 0.16f, (L4RoomSouthZ + L4RoomNorthZ) * 0.5f), new Vector3(0.36f, 0.32f, L4RoomNorthZ - L4RoomSouthZ));
                }
                var shell = LevelMesh("L4_PuzzleRoom_Shell", room, mb, true, "M_CastleWall", "M_L4_Plaster", "M_RoofLavender", "M_L4_Sandstone", "M_L_Gold");
            }

            // ---------------------------------------------------------------- floor: podium + inlaid parquet + porch
            {
                var mb = new MeshBuilder(3);   // 0 parquet, 1 walnut border, 2 sandstone
                float half = L4KeepAp * Mathf.Tan(Mathf.PI / 8f);
                var outline = new List<Vector3>
                {
                    new Vector3(L4RoomEastX, fy, L4RoomSouthZ), new Vector3(L4RoomEastX, fy, L4RoomNorthZ), new Vector3(xN, fy, L4RoomNorthZ),
                    new Vector3(PartyOrigin.x + L4KeepAp, fy, PartyOrigin.z + half), new Vector3(PartyOrigin.x + L4KeepAp, fy, PartyOrigin.z - half), new Vector3(xS, fy, L4RoomSouthZ),
                };
                mb.Fan(0, new Vector3(L4RoomEastX, fy, zA), outline, Vector3.up);
                // the doorway's threshold through the keep wall (to the hall's floor at the inner face)
                mb.Box(2, new Vector3(PartyOrigin.x + (HAp + L4KeepAp) * 0.5f, fy - 0.05f, zA), new Vector3(L4KeepAp - HAp + 0.02f, 0.1f, 2f * HallDoorHalfL * CastleScale));
                // walnut border inlay round the room and a rose inlay line in the middle
                foreach (float sg in new[] { -1f, 1f })
                {
                    float z = (sg < 0f ? L4RoomSouthZ : L4RoomNorthZ) - sg * 0.32f;
                    float x0 = (sg < 0f ? xS : xN) + 0.5f;
                    mb.Box(1, new Vector3((x0 + L4RoomEastX - 0.3f) * 0.5f, fy + 0.004f, z), new Vector3(L4RoomEastX - 0.3f - x0, 0.01f, 0.16f));
                }
                mb.Box(1, new Vector3(L4RoomEastX - 0.32f, fy + 0.004f, zA), new Vector3(0.16f, 0.01f, L4RoomNorthZ - L4RoomSouthZ - 0.5f));
                // the podium under the room floor shows nowhere (inside the walls); the porch joins the station platforms:
                // a landing in front of the door and two wings either side of the track's buffer stop (which ends 1.2 m past
                // the last rail sample, gauge + 0.8 wide) up to the platforms (rail gap 0.45, 2 m wide, end 0.5 m past)
                float px0 = L4RoomEastX - 0.02f, px1 = L4TrackEndX - 1.3f, pxW = L4TrackEndX - 0.35f;   // (under the doorway's reveal too)
                mb.Box(2, new Vector3((px0 + px1) * 0.5f, (courtY + fy) * 0.5f, zA), new Vector3(px1 - px0, fy - courtY, 6.0f));
                foreach (float sg in new[] { -1f, 1f })
                    mb.Box(2, new Vector3((px1 + pxW) * 0.5f, (courtY + fy) * 0.5f, zA + sg * 2.0f), new Vector3(pxW - px1, fy - courtY, 2.0f));
                LevelMesh("L4_PuzzleRoom_Floor", room, mb, true, "M_L4_Parquet", "M_L4_Walnut", "M_L4_Sandstone");
            }

            // ---------------------------------------------------------------- Isabel's wall dressing on the three walls
            {
                var mb = new MeshBuilder(6);   // 0 wainscot, 1 gold, 2 sandstone, 3 ivory, 4 glass, 5 opal
                void Dress(Vector3 a, Vector3 b, Vector3 nIn, bool windows, float doorAt)
                {
                    Vector3 along = (b - a).normalized; float len = Vector3.Distance(a, b);
                    Vector3 Pt(float u, float y, float off) { return a + along * u + Vector3.up * (y - fy) + nIn * off; }
                    void Run(float u0, float u1, float y, float h, float d, int s)
                    {
                        if (u1 - u0 < 0.05f) return;
                        Vector3 c = Pt((u0 + u1) * 0.5f, y, d * 0.5f);
                        Vector3 size = new Vector3(Mathf.Abs(along.x) * (u1 - u0) + Mathf.Abs(nIn.x) * d, h, Mathf.Abs(along.z) * (u1 - u0) + Mathf.Abs(nIn.z) * d);
                        mb.Box(s, c, size);
                    }
                    var gaps = new List<(float, float)>();
                    if (doorAt >= 0f) gaps.Add((doorAt - L4DoorHalf - 0.12f, doorAt + L4DoorHalf + 0.12f));
                    void Strip(float y, float h, float d, int s)
                    {
                        float u = 0f;
                        foreach (var g in gaps) { Run(u, g.Item1, y, h, d, s); u = g.Item2; }
                        Run(u, len, y, h, d, s);
                    }
                    Strip(fy + 0.54f, 1.08f, 0.1f, 0);        // wainscot
                    Strip(fy + 1.10f, 0.11f, 0.16f, 1);       // gilt dado rail
                    Strip(fy + 0.13f, 0.26f, 0.15f, 2);       // skirting
                    Strip(top - 0.5f, 0.18f, 0.24f, 2);       // cornice
                    Strip(top - 0.36f, 0.08f, 0.3f, 3);
                    int nP = Mathf.Max(2, Mathf.RoundToInt(len / 3.1f));
                    for (int i = 0; i <= nP; i++)
                    {
                        float u = Mathf.Lerp(0.35f, len - 0.35f, i / (float)nP);
                        if (doorAt >= 0f && Mathf.Abs(u - doorAt) < L4DoorHalf + 0.45f) continue;
                        Vector3 c = Pt(u, fy, 0.15f);
                        Vector3 sz(float w, float d) { return new Vector3(Mathf.Abs(along.x) * w + Mathf.Abs(nIn.x) * d, 0f, Mathf.Abs(along.z) * w + Mathf.Abs(nIn.z) * d); }
                        mb.Box(2, c + Vector3.up * (L4RoomH - 0.6f) * 0.5f, sz(0.34f, 0.28f) + Vector3.up * (L4RoomH - 0.6f));
                        mb.Box(3, c + Vector3.up * (L4RoomH - 0.62f), sz(0.62f, 0.38f) + Vector3.up * 0.22f);
                        mb.Box(2, c + Vector3.up * 0.47f, sz(0.54f, 0.36f) + Vector3.up * 0.94f);
                        if (i < nP)
                        {
                            float um = Mathf.Lerp(0.35f, len - 0.35f, (i + 0.5f) / nP);
                            if (doorAt >= 0f && Mathf.Abs(um - doorAt) < L4DoorHalf + 1.0f)
                                continue;
                            if (windows)
                            {
                                // leaded arched window with a sill and two lozenges, the stone arch round it
                                ArchWindow(mb, 4, 1, Pt(um, fy + 1.5f, 0.02f), along, nIn, 1.7f, 3.0f, true);
                                mb.Box(3, Pt(um, fy + 1.42f, 0.12f), sz(2.0f, 0.24f) + Vector3.up * 0.12f);
                            }
                            else
                            {
                                // opal sconce on a gilt bracket
                                Vector3 sc = Pt(um, fy + 2.6f, 0.42f);
                                mb.Box(1, Pt(um, fy + 2.35f, 0.22f), sz(0.1f, 0.42f) + Vector3.up * 0.12f);
                                mb.Sphere(5, sc, new Vector3(0.15f, 0.22f, 0.15f), 1);
                            }
                        }
                    }
                }
                Dress(new Vector3(xS + 0.2f, fy, L4RoomSouthZ), new Vector3(L4RoomEastX, fy, L4RoomSouthZ), Vector3.forward, true, -1f);
                Dress(new Vector3(L4RoomEastX, fy, L4RoomNorthZ), new Vector3(xN + 0.2f, fy, L4RoomNorthZ), Vector3.back, true, -1f);
                Dress(new Vector3(L4RoomEastX, fy, L4RoomSouthZ), new Vector3(L4RoomEastX, fy, L4RoomNorthZ), Vector3.left, false, zA - L4RoomSouthZ);
                // the keep's face: a sandstone door crown and a gilt fanlight over the hall doorway, sconces either side
                {
                    float hh = HallDoorHalfL * CastleScale, sp = HallDoorSpringL * CastleScale, x = PartyOrigin.x + L4KeepAp + 0.12f;
                    mb.Box(2, new Vector3(x + 0.06f, fy + sp + hh + 0.25f, zA), new Vector3(0.2f, 0.3f, 2f * hh + 0.9f));
                    foreach (float s in new[] { -1f, 1f })
                    {
                        mb.Box(2, new Vector3(x + 0.04f, fy + (sp + hh) * 0.5f, zA + s * (hh + 0.28f)), new Vector3(0.16f, sp + hh, 0.34f));
                        Vector3 sc = new Vector3(x + 0.42f, fy + 2.6f, zA + s * (hh + 0.95f));
                        mb.Box(1, sc + new Vector3(-0.2f, -0.25f, 0f), new Vector3(0.42f, 0.12f, 0.1f));
                        mb.Sphere(5, sc, new Vector3(0.15f, 0.22f, 0.15f), 1);
                    }
                }
                var dress = LevelMesh("L4_PuzzleRoom_Dressing", room, mb, false, "M_L4_Wainscot", "M_L_Gold", "M_L4_Sandstone", "M_L4_Ivory", "M_L4_Glass", "M_L4_Opal");
            }
            AddTrisUnder(room);

            // the room's lamp (one of the 12 point lights: it takes the old foyer lamp's place)
            {
                var l = new GameObject("L4_PuzzleRoomLight").AddComponent<Light>();
                l.transform.SetParent(room, false);
                l.transform.position = new Vector3(12.0f, top - 1.2f, zA);
                l.type = LightType.Point; l.color = new Color(1f, 0.84f, 0.70f); l.range = 9.5f; l.intensity = 2.4f; l.shadows = LightShadows.None;
                levelLights.Add(l);
            }
            Log("  levels L4: puzzle room x " + Mathf.Min(xS, xN).ToString("F2") + " .. " + L4RoomEastX.ToString("F2") + ", z " + L4RoomSouthZ.ToString("F2") + " .. " + L4RoomNorthZ.ToString("F2") + ", floor " + fy.ToString("F2") + ", ceiling " + top.ToString("F2") + "; door axis z " + zA.ToString("F2"));

            // ---------------------------------------------------------------- doors
            float hhK = HallDoorHalfL * CastleScale, spK = HallDoorSpringL * CastleScale;
            // (the room door folds back nearly flat against the wall, out of the way of everyone walking in)
            var roomDoor = BuildStoryDoor("L4_RoomDoor", new Vector3(L4RoomEastX, fy, zA), Vector3.left, L4DoorHalf, L4DoorSpring, 0.1f, 160f, 1.8f, 6, "M_L4_DoorBlue");
            var hallDoor = BuildStoryDoor("L4_HallDoors", new Vector3(PartyOrigin.x + HAp, fy, zA), Vector3.left, hhK, spK, 0.12f, 95f, 2.5f, 8, "M_L_DoorWood");
            // the hall's front doorway (towards the main gate) opens with the hall doors: the team's ending ends on a view in through it
            var frontDoor = BuildStoryDoor("L4_FrontDoors", new Vector3(PartyOrigin.x, fy, PartyOrigin.z - HAp), Vector3.forward, hhK, spK, 0.12f, 95f, 2.5f, 8, "M_L_DoorWood");
            l4RoomDoor = roomDoor; l4HallDoor = hallDoor; l4FrontDoor = frontDoor;

            // ---------------------------------------------------------------- the candle boss inside the room
            var candle = GameObject.Find("Coaster_Bosses/Boss_candle");
            if (candle != null)
            {
                Vector3 cp = candle.transform.position;
                float floor = FloorAt(new Vector3(cp.x, cp.y + 1.5f, cp.z), 2.5f, 4f);
                if (Mathf.Abs(floor - cp.y) < 2f) candle.transform.position = new Vector3(cp.x, floor + 0.01f, cp.z);
                var ba = candle.GetComponent<BossActor>();
                if (ba != null)
                {
                    ba.staysOnFoot = true;                  // after the jigsaw the candle walks into the hall, it never takes a seat
                    PrefabUtility.RecordPrefabInstancePropertyModifications(ba);   // (a prefab instance: or the scene would not keep it)
                }
                Mark(marks, "L4_Mark_CandleBoss", 4, StageMark.Kind.Character, candle.transform.position, candle.transform.eulerAngles.y, 0.8f, "the candle boss waits in the puzzle room in front of the hall doors; it lays out the jigsaw, then opens L4_HallDoors");
                Log("  levels L4: candle boss in the puzzle room at " + candle.transform.position.ToString("F2"));
            }

            // ---------------------------------------------------------------- Isabel's jigsaw, in this room, main camera
            {
                var lgo = new GameObject("L4_PuzzleLayout");
                lgo.transform.SetParent(levelsDyn, false);
                var layout = lgo.AddComponent<ShowcaseStageLayout>();
                layout.stationNumber = 4;
                layout.inWorld = true;
                var po = new GameObject("PlayOrigin").transform; po.SetParent(lgo.transform, false);
                po.SetPositionAndRotation(L4PlayOrigin, Quaternion.LookRotation(Vector3.left));
                var cpos = new GameObject("CameraPosition").transform; cpos.SetParent(lgo.transform, false);
                var ctgt = new GameObject("CameraTarget").transform; ctgt.SetParent(lgo.transform, false);
                cpos.position = L4Stage(.60f, 5.66f, -4.76f);
                ctgt.position = L4Stage(.60f, .16f, -.65f);
                layout.playOrigin = po; layout.cameraPosition = cpos; layout.cameraTarget = ctgt;
                layout.cameraFov = 65f;
                // solved: the camera eases to look through the opening hall doors at the cake
                var opos = new GameObject("OutroPosition").transform; opos.SetParent(lgo.transform, false);
                var otgt = new GameObject("OutroTarget").transform; otgt.SetParent(lgo.transform, false);
                opos.position = new Vector3(12.4f, fy + 2.5f, zA + 1.4f);
                otgt.position = cake + Vector3.up * 3.2f;
                layout.outroPosition = opos; layout.outroTarget = otgt;
                l4Layout = layout;
                Mark(marks, "L4_UI_Puzzle", 4, StageMark.Kind.UIPanel, L4Stage(1.58f, 0.05f, 0f), Quaternion.LookRotation(Vector3.down, Vector3.left), 0.5f,
                    "Isabel's jigsaw board on the room floor (4.3 x 3.0 m, ShowcasePuzzle in-world); the picture is " + Gen + "/Textures/Puzzle_CakePhoto.png", new Vector2(4.3f, 3.0f));
                camLevelSpecs.Add(new CamSpec { name = "Cam38_L4_PuzzleRoom", pos = cpos.position, target = ctgt.position, fov = 65f, near = 0.1f });
                // the riders' places while they play (where the meeting cutscene leaves them)
                foreach (var pl in L4Places)
                {
                    Vector3 p = L4Stage(pl.local.x, 0f, pl.local.z);
                    p.y = FloorAt(p + Vector3.up, 1.5f, 3f);
                    bool tall = pl.id.StartsWith("giraffe");
                    var m = Mark(marks, "L4_Mark_Place_" + pl.id, 4, StageMark.Kind.Character, p, pl.yaw, pl.id == "elephant" ? ElephantR : tall ? GiraffeR : 0.4f,
                        "where " + pl.id + " stands in the puzzle room while the jigsaw is played (end of Cut5_Castle, start of Cut6_Hall)");
                    CheckMark(m, pl.id == "elephant" ? ElephantH : tall ? GiraffeH : 1.0f);
                }
            }

            // ---------------------------------------------------------------- walk paths (platform -> room, room -> hall)
            {
                Vector3 OnF(float x, float z) { var p = new Vector3(x, fy + 0.5f, z); p.y = FloorAt(p, 1f, 3f); return p; }
                var pIn = MakePath(marks, "L4_Path_IntoRoom", 4, new List<Vector3> { OnF(22.2f, zA - 1.7f), OnF(19.85f, zA - 1.75f), OnF(18.75f, zA - 1.72f), OnF(18.42f, zA - 1.2f), OnF(18.4f, zA - 0.4f), OnF(17.85f, zA - 0.05f), OnF(16.3f, zA - 0.05f), OnF(14.6f, zA - 2.2f) }, 0.9f, 0.9f, false,
                    "from the south platform round the train's nose, through the room door, to the riders' places");
                var pHall = MakePath(marks, "L4_Path_IntoHall", 4, new List<Vector3> { OnF(13.2f, zA - 0.2f), OnF(9.4f, zA), OnF(PartyOrigin.x + HAp + 0.2f, zA), OnF(PartyOrigin.x + HAp - 1.6f, zA - 0.3f) }, 1.2f, 0.9f, false,
                    "from the puzzle room through the keep's east doorway into the birthday hall");
                PathClearance(pIn, GiraffeH, ElephantR);
                PathClearance(pHall, GiraffeH, ElephantR);
            }

            // ---------------------------------------------------------------- the cake's four candles (light order)
            {
                var go = new GameObject("L4_CakeCandles");
                go.transform.SetParent(levelsDyn, false);
                var cc = go.AddComponent<CakeCandles>();
                var fl = new List<Transform>(); var ids = new List<string>();
                foreach (var id in PartyLightOrder)
                {
                    Mesh m;
                    if (!partyFireFlames.TryGetValue(id, out m) || m == null) { Log("  WARN levels L4: candle flame '" + id + "' missing"); continue; }
                    var f = new GameObject("Castle_PartyCandleFlame_" + id);
                    f.transform.SetParent(go.transform, false);
                    f.transform.position = PartyWickWorld(id);
                    f.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = f.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = Mat("M_Party_CandleFlame_Four");   // one fire colour each (not the hero flame's material)
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    fl.Add(f.transform); ids.Add(id);
                }
                cc.flames = fl.ToArray(); cc.fires = ids.ToArray();
                l4Candles = cc;
                Log("  levels L4: cake candles " + string.Join(" -> ", ids) + " (" + fl.Count + " flames, lit one by one in the ending)");
            }

            Mark(marks, "L4_Mark_RoomDoor", 4, StageMark.Kind.Exit, new Vector3(L4RoomEastX, fy, zA), -90f, L4DoorHalf, "the puzzle room's door (_LevelsDynamic/L4_RoomDoor, StoryDoors): opens as the train comes close");
            Mark(marks, "L4_Mark_HallDoors", 4, StageMark.Kind.Exit, new Vector3(PartyOrigin.x + HAp, fy, zA), -90f, hhK, "the keep's east doorway into the birthday hall (_LevelsDynamic/L4_HallDoors, StoryDoors): opens after the jigsaw");
            Note("L4: the ride enters the castle through the east gate and stops at the puzzle room's door, which opens by itself as the train comes close (StoryFlowGlue, by track distance). Everyone gets off once (Cut5_Castle), the candle boss in the room asks them to finish its jigsaw first (Isabel's ShowcasePuzzle, in-world on the room floor: L4_PuzzleLayout). Solved: L4_HallDoors open, the hall lights come up (PartyHallMood), everyone walks into the hall (Cut6_Hall), the four candles light one by one (L4_CakeCandles: coal, giant, ghost, candle), then the team's ending plays from its dance (no second getting-off).");

            Vector3 eyeIn = new Vector3(L4RoomEastX - 1.2f, fy + 1.6f, zA - 0.4f);
            camLevelSpecs.Add(new CamSpec { name = "Cam39_L4_Reveal", pos = new Vector3(5.2f, fy + 2.3f, zA + 2.2f), target = cake + Vector3.up * 3.4f, fov = 60f, near = 0.1f });
            camLevelSpecs.Add(new CamSpec { name = "Cam42_L4_SideGate", pos = new Vector3(38.5f, fy + 4.2f, 168.5f), target = new Vector3(23.4f, fy + 2.0f, zA), fov = 58f, near = 0.1f });
            camLevelSpecs.Add(new CamSpec { name = "Cam43_L4_RoomDoor", pos = new Vector3(22.6f, fy + 2.6f, zA - 3.1f), target = new Vector3(L4RoomEastX, fy + 1.6f, zA), fov = 62f, near = 0.1f });
            camLevelSpecs.Add(new CamSpec { name = "Cam44_L4_FromRoom", pos = eyeIn, target = new Vector3(PartyOrigin.x + L4KeepAp, fy + 2.2f, zA), fov = 66f, near = 0.1f });
        }

        static StoryDoors l4RoomDoor, l4HallDoor, l4FrontDoor;
        static ShowcaseStageLayout l4Layout;
        static CakeCandles l4Candles;

        /// <summary>A double door in a doorway: 'center' = floor point in the middle of the hinge line's face, 'into' = the side
        /// the leaves swing to. Each leaf pivots on its hinge (StoryDoors). The hinge line moves into the 'into' side until a
        /// sweep of both leaves to fully open is free of the scene triangles.</summary>
        static StoryDoors BuildStoryDoor(string name, Vector3 center, Vector3 into, float hh, float spring, float leafT, float openAngle, float seconds, int planks, string wood, bool opens = true)
        {
            var frame = Matrix4x4.TRS(center, Quaternion.LookRotation(into), Vector3.one);
            string who = "-"; float minFree = 0f;
            Func<float, float> Sweep = lz =>
            {
                float best = float.MaxValue; string w = "-";
                if (sceneTris == null) return best;
                for (float a = 5f; a <= openAngle + 0.1f; a += 5f)
                    foreach (float sg in new[] { -1f, 1f })
                        for (float r = 0.1f; r <= hh; r += 0.25f)
                            for (float y = 0.3f; y < spring; y += 0.5f)
                                foreach (float face in new[] { -0.5f, 0.5f })
                                {
                                    Quaternion rot = Quaternion.Euler(0f, sg < 0f ? -a : a, 0f);
                                    Vector3 q = frame.MultiplyPoint3x4(new Vector3(sg * hh, y, lz) + rot * new Vector3(-sg * r, 0f, face * leafT));
                                    foreach (int id in TrisNear(q, 0.6f))
                                    {
                                        if (sceneTris.owner[id].StartsWith(name)) continue;
                                        float d = Vector3.Distance(q, ClosestOnTri(q, sceneTris.v[id * 3], sceneTris.v[id * 3 + 1], sceneTris.v[id * 3 + 2]));
                                        if (d < best) { best = d; w = sceneTris.owner[id] + " at " + a.ToString("F0") + " deg, point " + q.ToString("F2"); }
                                    }
                                }
                who = w; return best;
            };
            float leafZ = 0f;
            for (float off = -0.09f; opens && off <= 0.9f; off += 0.06f)
            {
                leafZ = off; minFree = Sweep(leafZ);
                if (minFree >= 0.08f) break;
            }
            var dgo = new GameObject(name);
            dgo.transform.SetParent(levelsDyn, false);
            dgo.transform.SetPositionAndRotation(center, Quaternion.LookRotation(into));
            var doors = opens ? dgo.AddComponent<StoryDoors>() : null;
            if (doors != null) { doors.openAngle = openAngle; doors.defaultSeconds = seconds; }
            foreach (float sg in new[] { -1f, 1f })
            {
                var leaf = new GameObject(sg < 0f ? "Leaf_L" : "Leaf_R").transform;
                leaf.SetParent(dgo.transform, false);
                leaf.localPosition = new Vector3(sg * (hh - 0.02f), 0f, leafZ);
                leaf.localRotation = Quaternion.identity;
                var mb = new MeshBuilder(3);
                float w = (hh - 0.04f) / planks;
                for (int k = 0; k < planks; k++)
                {
                    float x0 = k * w, x1 = x0 + w;
                    float xm = hh - 0.02f - (x0 + x1) * 0.5f;
                    float topY = spring + Mathf.Sqrt(Mathf.Max(0f, hh * hh - xm * xm)) - 0.04f;
                    mb.Box(0, new Vector3(-sg * (x0 + x1) * 0.5f, topY * 0.5f + 0.01f, 0f), new Vector3(w - 0.012f, topY - 0.02f, leafT));
                }
                foreach (float face in new[] { -1f, 1f })
                    foreach (float yb in new[] { Mathf.Min(1.1f, spring * 0.4f), spring - Mathf.Min(1.2f, spring * 0.35f) })
                        mb.Box(1, new Vector3(-sg * (hh - 0.04f) * 0.5f, yb, face * (leafT * 0.5f + 0.015f)), new Vector3(hh - 0.1f, 0.1f, 0.03f));
                float hy = Mathf.Min(1.3f, spring * 0.5f);
                foreach (float face in new[] { -1f, 1f })
                    mb.Sphere(2, new Vector3(-sg * (hh - 0.22f), hy, face * (leafT * 0.5f + 0.05f)), new Vector3(0.09f, 0.09f, 0.05f), 1);
                var lm = LevelMesh(name + "_" + (sg < 0f ? "L" : "R"), leaf, mb, true, wood, "M_L_Gold", "M_L_Gold");
                lm.transform.localPosition = Vector3.zero; lm.transform.localRotation = Quaternion.identity;
                if (doors == null) continue;
                if (sg < 0f) doors.left = leaf; else doors.right = leaf;
            }
            if (doors == null) { Log("  levels L4: " + name + " (shut, no StoryDoors)"); return null; }
            doors.Init();
            Log("  " + (minFree < 0.08f ? "WARN " : "") + "levels L4: " + name + " " + (2f * hh).ToString("F2") + " m wide, spring " + spring.ToString("F2") + " m; swing to " + openAngle + " deg free by " + (minFree == float.MaxValue ? "> 0.6" : minFree.ToString("F2")) + " m (" + who + "), hinge line " + leafZ.ToString("F2") + " m into the far side");
            return doors;
        }
    }
}
