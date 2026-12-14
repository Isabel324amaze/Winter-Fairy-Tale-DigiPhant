// Reference export for the four Blender-baked transition cutscenes (BlenderModels/Cutscenes):
//   Ref/env_house.glb    palace house (foyer, stairs, kitchen) + the front-door station, static, world coordinates
//   Ref/env_forest.glb   the misty forest from the TRACK CLOSED sign to the forest pickup station (LOD0 only)
//   Ref/train_<cut>.glb  the train parked where each cutscene needs it (start / mist / pickup), riders included
//   Ref/giant_boss.glb   the campfire giant's boss form in its own space (it rises behind the sign)
//   Ref/markers.json     everything the Blender scripts place things by (seats, stops, paths, scales, lap bars)
// Edit mode, on the team scene (not saved). glTF: Unity (x, y, z) -> (x, y, -z), so Blender (x, y, z) = Unity (x, z, y).
// Batch: Unity -batchmode -projectPath . -executeMethod WinterFairyTale.EditorTools.WFT_CutsceneRef.BatchExport -quit
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DigiPhant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    public static class WFT_CutsceneRef
    {
        public const string OutDir = "BlenderModels/Cutscenes/Ref";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        // the team's internal PalaceStation (another assembly): its numbers by reflection
        static Type Station => typeof(DigiPhantLocomotion).Assembly.GetType("DigiPhant.PalaceStation");
        static float Threshold => Convert.ToSingle(Station.GetField("Threshold", Any).GetValue(null));
        static float Ground(Vector3 p) => (float)Station.GetMethod("Ground", Any).Invoke(null, new object[] { p });
        static readonly StringBuilder log = new StringBuilder();
        const float CoalWalk = .9f;   // = DigiPhant.CoalBoardingWalk.WalkScale (Little Ember walking; was 0.65)
        static void L(string s) { log.AppendLine(s); Debug.Log("[WFT cutscene ref] " + s); }

        public static void BatchExport()
        {
            int code = 0;
            try { Export(); }
            catch (Exception e) { L("FAIL " + e); code = 1; }
            File.WriteAllText(Path.Combine(OutDir, "export_log.txt"), log.ToString());
            EditorApplication.Exit(code);
        }

        [MenuItem("Tools/Winter Fairy Tale/Story: export cutscene references for Blender", false, 73)]
        public static void Export()
        {
            log.Clear();
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.OpenScene(WFT_StoryScene.TeamScene, OpenSceneMode.Single);
            var loco = UnityEngine.Object.FindAnyObjectByType<DigiPhantLocomotion>();
            var director = UnityEngine.Object.FindAnyObjectByType<BossDirector>();
            if (loco == null || director == null) throw new Exception("no locomotion / director in the team scene");
            if (!loco.Initialise()) throw new Exception("locomotion did not initialise: " + loco.CurrentAction);
            var track = loco.railTrack;
            var railField = typeof(DigiPhantLocomotion).GetField("railDistance", Any);
            var place = typeof(DigiPhantLocomotion).GetMethod("PlaceOnRail", Any);
            float startS = (float)railField.GetValue(loco);
            BossActor B(string id) => director.bosses.FirstOrDefault(b => b != null && b.bossId == id);
            var coal = B("coal"); var giant = B("giant");
            // the glue's spans: hidden walk span after the mist stop, then the pickup station
            float hiddenStart = -1, hiddenEnd = -1, pickupStart = -1, pickupEnd = -1;
            var secs = track.sections;
            for (int i = 0; i < secs.Count; i++)
            {
                if (secs[i].kind != "hidden") continue;
                hiddenStart = secs[i].start; hiddenEnd = secs[i].end;
                float best = float.MaxValue;
                foreach (var k in secs) if (k.kind == "station" && k.start >= hiddenEnd - 0.01f && k.start < best) { best = k.start; pickupStart = k.start; pickupEnd = k.end; }
                break;
            }
            var glue = UnityEngine.Object.FindAnyObjectByType<StoryFlowGlue>();
            float trainBehind = glue != null ? glue.trainBehind : 0f, pickupMargin = glue != null ? glue.pickupMargin : 0f;
            float pickupS = Mathf.Min(pickupEnd - 0.6f, pickupStart + trainBehind + pickupMargin);
            float giantStop = giant.StopS;
            var shopStopField = typeof(BossActor).GetField("vendingEncounterStop", Any);
            L($"track {track.SampledLength:F1} m, start s {startS:F2}, giant stop {giantStop:F2} (station {giant.stationStart:F1}-{giant.stationEnd:F1}), hidden {hiddenStart:F1}-{hiddenEnd:F1}, pickup {pickupStart:F1}-{pickupEnd:F1} -> s {pickupS:F2}");

            var J = new Json();
            J.Num("unityToBlender", 0); J.Str("note", "Blender (x, y, z) = Unity (x, z, y); markers are Unity world coordinates");
            J.Num("startS", startS); J.Num("giantStop", giantStop); J.Num("giantStationStart", giant.stationStart); J.Num("giantStationEnd", giant.stationEnd);
            J.Num("hiddenStart", hiddenStart); J.Num("hiddenEnd", hiddenEnd); J.Num("pickupStart", pickupStart); J.Num("pickupEnd", pickupEnd); J.Num("pickupS", pickupS);
            // the track centre line through the forest and the house (for camera rails and walk paths)
            var line = new List<Vector3>();
            for (float s = 0; s <= track.SampledLength; s += 1f) { track.Evaluate(s, out var c, out _); line.Add(c); }
            J.Vs("trackPerMetre", line);

            // ---------------------------------------------------------------- house + station (scene 1 and 2)
            bool hasPlatform = KitchenFight.HasBoardingPlatform(loco.gameObject.scene);
            var station = hasPlatform ? null : Resources.Load<GameObject>("PalaceHalt/Station");
            GameObject stationGo = station != null ? (GameObject)PrefabUtility.InstantiatePrefab(station) : null;
            if (stationGo == null && station != null) stationGo = UnityEngine.Object.Instantiate(station);
            var houseBounds = BoundsOfNamed("PalaceHouse");
            if (hasPlatform) houseBounds.Encapsulate(BoundsOfNamed("L1_BoardingSteps"));
            if (stationGo != null) foreach (var r in stationGo.GetComponentsInChildren<Renderer>()) houseBounds.Encapsulate(r.bounds);
            houseBounds.Expand(new Vector3(6f, 2f, 6f));
            L("house region " + houseBounds);
            var trainRoot = loco.travelRoot;
            ExportRegion(Path.Combine(OutDir, "env_house.glb"), houseBounds, trainRoot, director);
            J.Box("houseRegion", houseBounds);
            J.Num("stationThreshold", Threshold);
            J.V("coalBoss", coal.transform.position); J.Num("coalBossYaw", coal.transform.eulerAngles.y);
            // the boarding cut's own numbers (ElephantBoarding.BeginIn / CoalBoardingWalk)
            J.V("fightElephantStart", coal.transform.position + new Vector3(.40f, 0, 2.04f));
            J.V("platformStopElephant", new Vector3(-.74f, coal.transform.position.y, Threshold + .68f));
            J.V("platformStopCoal", new Vector3(.94f, coal.transform.position.y, Threshold + .75f));
            // the coal fight in the real kitchen (KitchenFight: the L1 marks + Cam30): cutscene 1 ends on it, cutscene 2 starts on it.
            // p2 / p3 = the giraffes as BossBattle places them (P2 giraffe3 "Pip" on the fight camera's right, P3 giraffe6 "Rosie" on its left)
            var kf = UnityEngine.Object.FindAnyObjectByType<KitchenFight>();
            if (kf != null && kf.hasLayout)
            {
                var k = new Json();
                k.V("coal", kf.coalFoot); k.V("elephant", kf.elephantFoot); k.V("giraffeL", kf.giraffeLFoot); k.V("giraffeR", kf.giraffeRFoot);
                k.V("p2", kf.Foot(2)); k.V("p3", kf.Foot(3));
                k.V("cameraPos", kf.cameraPos); k.V("cameraTarget", kf.cameraTarget); k.Num("cameraFov", kf.cameraFov); k.Num("giraffeScale", kf.giraffeScale);
                J.Raw("kitchenFight", k.ToString());
                L($"kitchen fight: coal {kf.coalFoot}, elephant {kf.elephantFoot}, P2 {kf.Foot(2)}, P3 {kf.Foot(3)}, camera {kf.cameraPos} -> {kf.cameraTarget} fov {kf.cameraFov}");
            }
            else L("WARN no KitchenFight layout in the team scene (rebuild + story-scene merge)");
            // the coal imp itself (hidden until it jumps out; for the stills and the framing of the last shot of cutscene 1)
            if (coal.bossForm != null)
            {
                bool was = coal.bossForm.gameObject.activeSelf; coal.bossForm.gameObject.SetActive(true);
                var parts = new List<GlbPart>();
                foreach (var r in coal.bossForm.GetComponentsInChildren<Renderer>())
                { var p = PartOf(r, Matrix4x4.identity, "CoalBoss/" + r.name); if (p != null) parts.Add(p); }
                WriteGlb(Path.Combine(OutDir, "coal_boss.glb"), parts);
                coal.bossForm.gameObject.SetActive(was);
                L($"coal_boss.glb: {parts.Count} parts");
            }
            var walkway = new List<float[]>();
            for (float x = -2f; x <= 2.01f; x += .5f) for (float z = Threshold - 1f; z <= Threshold + 6f; z += .5f) walkway.Add(new[] { x, z, Ground(new Vector3(x, 0, z)) });
            J.Raw("stationGroundSamples", "[" + string.Join(",", walkway.Select(w => Json.Arr(w))) + "]");
            Stairs(J);

            // ---------------------------------------------------------------- trains
            ExportTrain(J, "start", startS, loco, railField, place, director);
            ExportTrain(J, "mist", giantStop, loco, railField, place, director);
            ExportTrain(J, "pickup", pickupS, loco, railField, place, director);
            ExportCastle(J, loco, railField, place, director, glue);
            railField.SetValue(loco, startS); place.Invoke(loco, null);

            // ---------------------------------------------------------------- forest (scene 3 and 4)
            var fb = new Bounds();
            bool first = true;
            for (float s = giantStop - 30f; s <= pickupEnd + 15f; s += 1f)
            {
                track.Evaluate(track.ConstrainDistance(s), out var c, out _);
                if (first) { fb = new Bounds(c, Vector3.zero); first = false; } else fb.Encapsulate(c);
            }
            foreach (var p in UnityEngine.Object.FindObjectsByType<StagePath>(FindObjectsSortMode.None))
                if (p.level == 2) foreach (var q in p.points) fb.Encapsulate(q);
            fb.Expand(new Vector3(24f, 14f, 24f));
            L("forest region " + fb);
            ExportRegion(Path.Combine(OutDir, "env_forest.glb"), fb, trainRoot, director);
            J.Box("forestRegion", fb);
            // the giant: boss form in its own space, plus where it stands
            if (giant.bossForm != null)
            {
                bool was = giant.bossForm.gameObject.activeSelf; giant.bossForm.gameObject.SetActive(true);
                var parts = new List<GlbPart>();
                foreach (var r in giant.bossForm.GetComponentsInChildren<Renderer>(true))
                { var p = PartOf(r, giant.transform.worldToLocalMatrix, "GiantBoss/" + r.name); if (p != null) parts.Add(p); }
                WriteGlb(Path.Combine(OutDir, "giant_boss.glb"), parts);
                giant.bossForm.gameObject.SetActive(was);
                L($"giant_boss.glb: {parts.Count} parts");
            }
            J.V("giantBoss", giant.transform.position); J.Num("giantBossYaw", giant.transform.eulerAngles.y);
            J.V("giantBossFormLocal", giant.bossForm != null ? giant.bossForm.localPosition : Vector3.zero);
            // the forest sign (the train stops in front of it)
            foreach (var n in new[] { "L2_TrackBarrier", "L2_Sign_Face", "L2_Sign_Posts" })
            { var g = GameObject.Find(n); if (g != null) J.Box("sign_" + n, BoundsOf(g)); }
            // the stage paths of the forest level (walk routes, platforms) as built
            var paths = new StringBuilder("{");
            foreach (var p in UnityEngine.Object.FindObjectsByType<StagePath>(FindObjectsSortMode.None).OrderBy(p => p.name))
                paths.Append((paths.Length > 1 ? "," : "") + "\"" + p.name + "\":{\"level\":" + p.level + ",\"width\":" + Json.F(p.width) + ",\"points\":[" + string.Join(",", p.points.Select(Json.Vec)) + "]}");
            J.Raw("stagePaths", paths.Append("}").ToString());
            foreach (var m in UnityEngine.Object.FindObjectsByType<StageMark>(FindObjectsSortMode.None).OrderBy(m => m.name))
                J.V("mark_" + m.name, m.transform.position);

            // ---------------------------------------------------------------- characters and scales
            var ending = UnityEngine.Object.FindAnyObjectByType<RoyalRiderModeling.EndingSequence>(FindObjectsInactive.Include);
            J.Num("elephantScale", ending != null ? ending.elephantScale : .55f);
            J.Str("standingElephantPrefab", ending != null && ending.standingElephantPrefab ? AssetDatabase.GetAssetPath(ending.standingElephantPrefab) : "");
            // walker scales the team uses in the world (EndingSequence.Parade / CoalBoardingWalk)
            J.Num("walkerScaleFriend", .70f); J.Num("walkerScaleCoalBoarding", CoalWalk); J.Num("walkerScaleGiraffe", .84f);
            foreach (var id in new[] { "coal", "giant", "giraffe3", "giraffe6" })
            {
                var pf = FriendRemodel.Prefab(id);
                string path = pf != null ? AssetDatabase.GetAssetPath(pf) : AssetDatabase.GetAssetPath(Resources.Load<GameObject>("CompanionWalks/" + id));
                J.Str("walker_" + id, path);
                if (pf != null) J.Num("walkerInnerScale_" + id, FriendRemodel.For(id).walkScale);
            }
            // the walkers exactly as CompanionStride poses them: one cycle in 24 phases + the still pose, in the frame where
            // Place(foot = origin, direction = +z) puts them (Blender swaps the phase mesh by the distance walked)
            var walkers = new StringBuilder("{");
            foreach (var (id, scale) in new[] { ("coal", CoalWalk), ("giant", .70f), ("giraffe3", .84f), ("giraffe6", .84f) })
            {
                var parts = new List<GlbPart>();
                var stride = new CompanionStride(id, scale, null);
                var t = typeof(CompanionStride);
                float speed = (float)t.GetField("speed", Any).GetValue(stride), cycle = (float)t.GetField("cycle", Any).GetValue(stride);
                float period = speed * scale * cycle;
                const int K = 24;
                for (int k = 0; k <= K; k++)
                {
                    bool still = k == K;
                    stride.Place(Vector3.zero, Vector3.forward, still ? 0f : period * k / K, still);
                    foreach (var r in stride.Anchor.GetComponentsInChildren<Renderer>())
                    { var p = PartOf(r, Matrix4x4.identity, id + "/" + (still ? "still" : k.ToString("D2")) + "/" + r.name); if (p != null) parts.Add(p); }
                }
                var bb = new Bounds(); bool f0 = true;
                foreach (var p in parts) foreach (var v in p.v) { if (f0) { bb = new Bounds(v, Vector3.zero); f0 = false; } else bb.Encapsulate(v); }
                WriteGlb(Path.Combine(OutDir, "walker_" + id + ".glb"), parts);
                UnityEngine.Object.DestroyImmediate(stride.Anchor.gameObject);
                walkers.Append((walkers.Length > 1 ? "," : "") + $"\"{id}\":{{\"scale\":{Json.F(scale)},\"period\":{Json.F(period)},\"phases\":{K},\"bounds\":{BoxJ(bb)}}}");
                L($"walker_{id}.glb: scale {scale}, {period:F3} m per cycle, {parts.Count} parts, bounds {bb}");
            }
            J.Raw("walkers", walkers.Append("}").ToString());
            if (stationGo != null) UnityEngine.Object.DestroyImmediate(stationGo);
            File.WriteAllText(Path.Combine(OutDir, "markers.json"), J.ToString());
            L("markers.json written");
        }

        // ---------------------------------------------------------------- L4 castle (Cut5_Castle / Cut6_Hall)
        //   Ref/env_castle.glb    the east courtyard, the puzzle room, the porch and platforms, the birthday hall; both L4 doors
        //                         open; the cake and the hall props narrowed for the parade like the team's ending does it
        //                         (CakeParadeAisle: x 0.8 in x / z round the cake axis, props within 3.91 m and below 2.3 m)
        //   Ref/train_castle.glb  the train held at the puzzle room door (candle stop - StoryFlowGlue.meetHold)
        //   Ref/candle_boss.glb   the candle boss form in its own space
        //   Ref/walker_<id>_party.glb  the walkers at the ending parade's scales (friends 0.70, giraffes 0.84)
        static void ExportCastle(Json J, DigiPhantLocomotion loco, FieldInfo railField, MethodInfo place, BossDirector director, StoryFlowGlue glue)
        {
            var candle = director.bosses.FirstOrDefault(b => b != null && b.bossId == "candle");
            if (candle == null) { L("WARN castle: no candle boss"); return; }
            // in play the showcase stop is the boss projected onto the track (RideWaterShop.StationProjection: the nearest point
            // within the station - 12 m .. + 5 m); in edit mode StopS falls back to the station's end - 1 m: use the projection
            var track = loco.railTrack;
            float stopS = candle.StopS, bestD = float.MaxValue;
            for (float q = Mathf.Max(0f, candle.stationStart - 12f); q <= Mathf.Min(track.SampledLength, candle.stationEnd + 5f); q += 0.05f)
            {
                track.Evaluate(track.ConstrainDistance(q), out var c, out _);
                float d = (c - candle.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; stopS = q; }
            }
            float hold = stopS - (glue != null ? glue.meetHold : 0.8f);
            J.Num("candleStop", stopS); J.Num("castleHoldS", hold);
            J.Num("candleStationStart", candle.stationStart); J.Num("candleStationEnd", candle.stationEnd);
            foreach (var d in UnityEngine.Object.FindObjectsByType<StoryDoors>(FindObjectsSortMode.None)) { d.Init(); d.Open(0f); }
            ExportTrain(J, "castle", hold, loco, railField, place, director);
            var region = new Bounds(new Vector3(9f, 32f, 183f), new Vector3(38f, 12f, 26f));
            Vector3 cake = new Vector3(0f, 29.87f, 183.4f);
            ExportRegion(Path.Combine(OutDir, "env_castle.glb"), region, loco.travelRoot, director, (name, v) =>
            {
                bool isCake = name.Contains("Castle_BirthdayCake"), props = name.Contains("Castle_PartyProps");
                if (!isCake && !props) return v;
                Vector3 q = v - cake;
                if (props && (q.y > 2.3f || q.x * q.x + q.z * q.z > 3.91f * 3.91f)) return v;
                return cake + new Vector3(q.x * 0.8f, q.y, q.z * 0.8f);
            });
            J.Box("castleRegion", region);
            if (candle.bossForm != null)
            {
                bool was = candle.bossForm.gameObject.activeSelf; candle.bossForm.gameObject.SetActive(true);
                var parts = new List<GlbPart>();
                foreach (var r in candle.bossForm.GetComponentsInChildren<Renderer>(true))
                { var sh = r.sharedMaterial != null ? r.sharedMaterial.shader.name : ""; if (sh.Contains("Particle")) continue; var p = PartOf(r, candle.transform.worldToLocalMatrix, "CandleBoss/" + r.name); if (p != null) parts.Add(p); }
                WriteGlb(Path.Combine(OutDir, "candle_boss.glb"), parts);
                candle.bossForm.gameObject.SetActive(was);
                L($"candle_boss.glb: {parts.Count} parts");
            }
            J.V("candleBoss", candle.transform.position); J.Num("candleBossYaw", candle.transform.eulerAngles.y);
            J.V("cakeCentre", cake); J.Num("paradeRadius", 3.59f); J.Num("paradeSlot", 0.42f);
            var layout = UnityEngine.Object.FindObjectsByType<ShowcaseStageLayout>(FindObjectsSortMode.None).FirstOrDefault(x => x.inWorld);
            if (layout != null && layout.cameraPosition != null && layout.cameraTarget != null)
            { J.V("puzzleCam", layout.cameraPosition.position); J.V("puzzleCamTarget", layout.cameraTarget.position); J.Num("puzzleCamFov", layout.cameraFov); J.V("puzzleOrigin", layout.playOrigin.position); }
            var hall = GameObject.Find("L4_HallDoors"); if (hall != null) J.V("hallDoors", hall.transform.position);
            var room = GameObject.Find("L4_RoomDoor"); if (room != null) J.V("roomDoor", room.transform.position);
            // the walkers at the parade's scales
            var walkers = new StringBuilder("{");
            foreach (var (id, scale) in new[] { ("coal", .70f), ("candle", .70f), ("ghost", .70f), ("giant", .70f), ("giraffe3", .84f), ("giraffe6", .84f) })
            {
                var parts = new List<GlbPart>();
                var stride = new CompanionStride(id, scale, null);
                var t = typeof(CompanionStride);
                float speed = (float)t.GetField("speed", Any).GetValue(stride), cycle = (float)t.GetField("cycle", Any).GetValue(stride);
                float period = speed * scale * cycle;
                const int K = 24;
                for (int k = 0; k <= K; k++)
                {
                    bool still = k == K;
                    stride.Place(Vector3.zero, Vector3.forward, still ? 0f : period * k / K, still);
                    foreach (var r in stride.Anchor.GetComponentsInChildren<Renderer>())
                    { var p = PartOf(r, Matrix4x4.identity, id + "/" + (still ? "still" : k.ToString("D2")) + "/" + r.name); if (p != null) parts.Add(p); }
                }
                var bb = new Bounds(); bool f0 = true;
                foreach (var p in parts) foreach (var v in p.v) { if (f0) { bb = new Bounds(v, Vector3.zero); f0 = false; } else bb.Encapsulate(v); }
                WriteGlb(Path.Combine(OutDir, "walker_" + id + "_party.glb"), parts);
                UnityEngine.Object.DestroyImmediate(stride.Anchor.gameObject);
                walkers.Append((walkers.Length > 1 ? "," : "") + $"\"{id}\":{{\"scale\":{Json.F(scale)},\"period\":{Json.F(period)},\"phases\":{K},\"bounds\":{BoxJ(bb)}}}");
                L($"walker_{id}_party.glb: scale {scale}, {period:F3} m per cycle, {parts.Count} parts, bounds {bb}");
            }
            J.Raw("partyWalkers", walkers.Append("}").ToString());
            foreach (var d in UnityEngine.Object.FindObjectsByType<StoryDoors>(FindObjectsSortMode.None)) d.Close();
            L($"castle: candle stop {stopS:F2} (edit-mode StopS {candle.StopS:F2}), hold {hold:F2}, candle at {candle.transform.position}");
        }

        // ---------------------------------------------------------------- pieces
        static void Stairs(Json J)
        {
            // the interior's stair run: the lowest and highest step tops (by name), the foyer floor next to it
            var steps = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                .Where(r => r.name.IndexOf("Stair", StringComparison.OrdinalIgnoreCase) >= 0 || r.name.IndexOf("Step", StringComparison.OrdinalIgnoreCase) >= 0)
                .Where(r => r.transform.root.name.Contains("PalaceHouse") || PathOf(r.transform).Contains("Interior")).ToList();
            if (steps.Count == 0) { L("WARN no stair renderers found"); return; }
            var b = steps[0].bounds; foreach (var r in steps) b.Encapsulate(r.bounds);
            J.Box("stairs", b);
            J.Raw("stairParts", "[" + string.Join(",", steps.Select(r => "{\"name\":\"" + Esc(PathOf(r.transform)) + "\",\"min\":" + Json.Vec(r.bounds.min) + ",\"max\":" + Json.Vec(r.bounds.max) + "}")) + "]");
            L($"stairs: {steps.Count} renderers, {b}");
        }

        static void ExportTrain(Json J, string cut, float s, DigiPhantLocomotion loco, FieldInfo railField, MethodInfo place, BossDirector director)
        {
            railField.SetValue(loco, s); place.Invoke(loco, null);
            var parts = new List<GlbPart>(); int tris = 0;
            var root = loco.travelRoot;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                string path = PathOf(r.transform);
                if (path.Contains("collective puppet") || path.Contains("Seated Elephant Preview") || path.Contains("Six Seat Coaster Car")) continue;
                var p = PartOf(r, Matrix4x4.identity, path);
                if (p == null) continue;
                parts.Add(p); foreach (var sm in p.subs) tris += sm.Length / 3;
            }
            WriteGlb(Path.Combine(OutDir, "train_" + cut + ".glb"), parts);
            L($"train_{cut}.glb at s {s:F2}: {parts.Count} parts, {tris} triangles");
            var o = new Json();
            o.Num("s", s);
            o.V("root", root.position); o.Q("rootRot", root.rotation);
            var rider = root.Find("Circus Elephant");
            if (rider != null) { o.V("rider", rider.position); o.Q("riderRot", rider.rotation); o.Box("riderBounds", BoundsOf(rider.gameObject)); }
            var giraffes = UnityEngine.Object.FindObjectsByType<GiraffeSeatedIdle>(FindObjectsSortMode.None).OrderBy(g => g.name).ToList();
            o.Raw("giraffes", "[" + string.Join(",", giraffes.Select(g => "{\"name\":\"" + Esc(g.name) + "\",\"pos\":" + Json.Vec(g.transform.position) + ",\"rot\":" + Json.Quat(g.transform.rotation) + ",\"bounds\":" + BoxJ(BoundsOf(g.gameObject)) + "}")) + "]");
            o.Raw("seats", "[" + string.Join(",", director.seats.Select(t => t == null ? "null" : "{\"name\":\"" + Esc(PathOf(t)) + "\",\"pos\":" + Json.Vec(t.position) + ",\"rot\":" + Json.Quat(t.rotation) + "}")) + "]");
            // coaches: each top-level child of the circus train with its bounds (rows, walls) and the lap bars
            var wct = root.Find("Winter Circus Train");
            var coaches = new List<string>();
            if (wct != null)
                foreach (Transform c in wct)
                {
                    var rs = c.GetComponentsInChildren<Renderer>();
                    if (rs.Length == 0) continue;
                    coaches.Add("{\"name\":\"" + Esc(c.name) + "\",\"pos\":" + Json.Vec(c.position) + ",\"rot\":" + Json.Quat(c.rotation) + ",\"bounds\":" + BoxJ(BoundsOf(c.gameObject)) + "}");
                }
            o.Raw("coaches", "[" + string.Join(",", coaches) + "]");
            var bars = root.GetComponentsInChildren<Transform>().Where(t => t.name.IndexOf("restraint", StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("lap bar", StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("lapbar", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            o.Raw("bars", "[" + string.Join(",", bars.Select(t => "{\"name\":\"" + Esc(PathOf(t)) + "\",\"pos\":" + Json.Vec(t.position) + ",\"rot\":" + Json.Quat(t.rotation) + "}")) + "]");
            track(o, loco.railTrack, s);
            J.Raw("train_" + cut, o.ToString());
        }

        static void track(Json o, CoasterTrack t, float s)
        {
            t.Evaluate(t.ConstrainDistance(s), out var c, out var q);
            o.V("trackCentre", c); o.Q("trackHeading", q);
        }

        static Bounds BoundsOfNamed(string part)
        {
            var b = new Bounds(); bool first = true;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!PathOf(r.transform).Contains(part)) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            if (first) throw new Exception("nothing named " + part);
            return b;
        }

        static Bounds BoundsOf(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        static string BoxJ(Bounds b) => "{\"min\":" + Json.Vec(b.min) + ",\"max\":" + Json.Vec(b.max) + "}";

        /// <summary>Static renderers in a region, triangles clipped to it, LOD0 only, the train and the bosses left out.</summary>
        static void ExportRegion(string file, Bounds region, Transform train, BossDirector director, Func<string, Vector3, Vector3> warp = null)
        {
            var skip = new HashSet<Transform>();
            if (train != null) skip.Add(train);
            foreach (var b in director.bosses) if (b != null) skip.Add(b.transform);
            var lodSkip = new HashSet<Renderer>();
            foreach (var g in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                var lods = g.GetLODs();
                for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r != null) lodSkip.Add(r);
            }
            var parts = new List<GlbPart>(); int tris = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (!r.enabled || !r.gameObject.activeInHierarchy || lodSkip.Contains(r) || !r.bounds.Intersects(region)) continue;
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                bool moving = false;
                for (var t = r.transform; t != null; t = t.parent) if (skip.Contains(t)) { moving = true; break; }
                if (moving) continue;
                var sh = r.sharedMaterial != null ? r.sharedMaterial.shader.name : "";
                if (sh.Contains("Particle") || sh.Contains("Sky") || sh.Contains("GhostFire") || sh.Contains("CandleFlame")) continue;
                var p = PartOf(r, Matrix4x4.identity, PathOf(r.transform));
                if (p == null) continue;
                if (warp != null) for (int i = 0; i < p.v.Length; i++) p.v[i] = warp(p.name, p.v[i]);
                Clip(p, region);
                int n = p.subs.Sum(sm => sm.Length / 3);
                if (n == 0) continue;
                parts.Add(p); tris += n;
            }
            WriteGlb(file, parts);
            L($"{Path.GetFileName(file)}: {parts.Count} objects, {tris} triangles");
        }

        static void Clip(GlbPart p, Bounds region)
        {
            for (int s = 0; s < p.subs.Count; s++)
            {
                var src = p.subs[s]; var keep = new List<int>(src.Length);
                for (int i = 0; i + 2 < src.Length; i += 3)
                {
                    var c = (p.v[src[i]] + p.v[src[i + 1]] + p.v[src[i + 2]]) / 3f;
                    var a = p.v[src[i]]; var b = p.v[src[i + 1]]; var d = p.v[src[i + 2]];
                    if (region.Contains(c) || region.Contains(a) || region.Contains(b) || region.Contains(d)) { keep.Add(src[i]); keep.Add(src[i + 1]); keep.Add(src[i + 2]); }
                }
                p.subs[s] = keep.ToArray();
            }
        }

        // ---------------------------------------------------------------- minimal glb writer (flat base colours)
        class GlbPart { public string name; public Vector3[] v; public List<int[]> subs = new List<int[]>(); public List<Color> cols = new List<Color>(); }

        static Color BaseColorOf(Material m)
        {
            if (m == null) return Color.gray;
            foreach (var p in new[] { "_BaseColor", "_Color", "_Tint", "_Base" })
                if (m.HasProperty(p)) { var c = m.GetColor(p); return new Color(c.r, c.g, c.b, 1f); }
            return Color.gray;
        }

        static GlbPart PartOf(Renderer r, Matrix4x4 toSpace, string name)
        {
            Mesh m = null, tmp = null; Matrix4x4 M = toSpace * r.transform.localToWorldMatrix;
            if (r is SkinnedMeshRenderer smr)
            {
                tmp = new Mesh(); smr.BakeMesh(tmp, false); m = tmp;      // world-size vertices already (see RRM_EndingExport)
                M = toSpace * Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
            }
            else if (r.TryGetComponent<MeshFilter>(out var mf)) m = mf.sharedMesh;
            if (m == null) return null;
            Vector3[] vs; var subs = new List<int[]>();
            using (var arr = Mesh.AcquireReadOnlyMeshData(m))
            {
                var d = arr[0];
                var va = new Unity.Collections.NativeArray<Vector3>(d.vertexCount, Unity.Collections.Allocator.Temp);
                d.GetVertices(va); vs = va.ToArray(); va.Dispose();
                for (int s = 0; s < d.subMeshCount; s++)
                {
                    var sm = d.GetSubMesh(s);
                    if (sm.topology != MeshTopology.Triangles) { subs.Add(new int[0]); continue; }
                    var idx = new Unity.Collections.NativeArray<int>(sm.indexCount, Unity.Collections.Allocator.Temp);
                    d.GetIndices(idx, s); subs.Add(idx.ToArray()); idx.Dispose();
                }
            }
            var part = new GlbPart { name = name, v = new Vector3[vs.Length], subs = subs };
            for (int i = 0; i < vs.Length; i++) part.v[i] = M.MultiplyPoint3x4(vs[i]);
            var mats = r.sharedMaterials;
            for (int s = 0; s < subs.Count; s++) part.cols.Add(BaseColorOf(s < mats.Length ? mats[s] : null));
            if (tmp) UnityEngine.Object.DestroyImmediate(tmp);
            return part;
        }

        static void WriteGlb(string path, List<GlbPart> parts)
        {
            var bin = new MemoryStream(); var views = new List<string>(); var acc = new List<string>(); var meshes = new List<string>(); var nodes = new List<string>();
            var mats = new List<string>(); var matIdx = new Dictionary<string, int>();
            int View(byte[] data, int target)
            {
                while (bin.Length % 4 != 0) bin.WriteByte(0);
                long off = bin.Length; bin.Write(data, 0, data.Length);
                views.Add($"{{\"buffer\":0,\"byteOffset\":{off},\"byteLength\":{data.Length},\"target\":{target}}}");
                return views.Count - 1;
            }
            int Mat(Color c)
            {
                var l = c.linear; string key = $"{l.r:F3},{l.g:F3},{l.b:F3}";
                if (matIdx.TryGetValue(key, out int i)) return i;
                mats.Add($"{{\"name\":\"ref_{mats.Count}\",\"pbrMetallicRoughness\":{{\"baseColorFactor\":[{Json.F(l.r)},{Json.F(l.g)},{Json.F(l.b)},1],\"metallicFactor\":0,\"roughnessFactor\":0.8}}}}");
                matIdx[key] = mats.Count - 1; return mats.Count - 1;
            }
            foreach (var p in parts)
            {
                // compact: only the vertices the kept triangles use
                var used = new Dictionary<int, int>(); var vlist = new List<Vector3>();
                var remapped = new List<int[]>();
                foreach (var sm in p.subs)
                {
                    var o = new int[sm.Length];
                    for (int i = 0; i < sm.Length; i++)
                    {
                        if (!used.TryGetValue(sm[i], out int k)) { k = vlist.Count; used[sm[i]] = k; vlist.Add(p.v[sm[i]]); }
                        o[i] = k;
                    }
                    remapped.Add(o);
                }
                if (vlist.Count == 0) continue;
                var pos = new byte[vlist.Count * 12];
                Vector3 mn = Vector3.positiveInfinity, mx = Vector3.negativeInfinity;
                for (int i = 0; i < vlist.Count; i++)
                {
                    var g = new Vector3(vlist[i].x, vlist[i].y, -vlist[i].z);
                    mn = Vector3.Min(mn, g); mx = Vector3.Max(mx, g);
                    Buffer.BlockCopy(new[] { g.x, g.y, g.z }, 0, pos, i * 12, 12);
                }
                int vp = View(pos, 34962);
                acc.Add($"{{\"bufferView\":{vp},\"componentType\":5126,\"count\":{vlist.Count},\"type\":\"VEC3\",\"min\":[{Json.F(mn.x)},{Json.F(mn.y)},{Json.F(mn.z)}],\"max\":[{Json.F(mx.x)},{Json.F(mx.y)},{Json.F(mx.z)}]}}");
                int ap = acc.Count - 1;
                var prims = new List<string>();
                for (int s = 0; s < remapped.Count; s++)
                {
                    var tri = remapped[s]; if (tri.Length < 3) continue;
                    int n = tri.Length - tri.Length % 3;
                    var idx = new byte[n * 4];
                    for (int i = 0; i + 2 < n; i += 3) Buffer.BlockCopy(new[] { (uint)tri[i], (uint)tri[i + 2], (uint)tri[i + 1] }, 0, idx, i * 4, 12);
                    int vi = View(idx, 34963);
                    acc.Add($"{{\"bufferView\":{vi},\"componentType\":5125,\"count\":{n},\"type\":\"SCALAR\"}}");
                    prims.Add($"{{\"attributes\":{{\"POSITION\":{ap}}},\"indices\":{acc.Count - 1},\"material\":{Mat(p.cols[s])}}}");
                }
                if (prims.Count == 0) continue;
                meshes.Add($"{{\"name\":\"{Esc(p.name)}\",\"primitives\":[{string.Join(",", prims)}]}}");
                nodes.Add($"{{\"name\":\"{Esc(p.name)}\",\"mesh\":{meshes.Count - 1}}}");
            }
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            var rootNodes = Enumerable.Range(0, nodes.Count).Select(i => i.ToString());
            string json = "{\"asset\":{\"version\":\"2.0\",\"generator\":\"WFT_CutsceneRef\"},\"scene\":0,\"scenes\":[{\"nodes\":[" + string.Join(",", rootNodes) + "]}]," +
                          $"\"nodes\":[{string.Join(",", nodes)}],\"meshes\":[{string.Join(",", meshes)}],\"materials\":[{string.Join(",", mats)}],\"accessors\":[{string.Join(",", acc)}]," +
                          $"\"bufferViews\":[{string.Join(",", views)}],\"buffers\":[{{\"byteLength\":{bin.Length}}}]}}";
            var jb = Encoding.UTF8.GetBytes(json); int pad = (4 - jb.Length % 4) % 4;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                w.Write(0x46546C67u); w.Write(2u); w.Write((uint)(12 + 8 + jb.Length + pad + 8 + bin.Length));
                w.Write((uint)(jb.Length + pad)); w.Write(0x4E4F534Au); w.Write(jb); for (int i = 0; i < pad; i++) w.Write((byte)0x20);
                w.Write((uint)bin.Length); w.Write(0x004E4942u); w.Write(bin.ToArray());
            }
        }

        static string Esc(string s) => s.Replace("\\", "/").Replace("\"", "'");
        static string PathOf(Transform t) { var s = t.name; for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s; return s; }

        sealed class Json
        {
            readonly List<string> items = new List<string>();
            public static string F(float x) => float.IsNaN(x) || float.IsInfinity(x) ? "0" : x.ToString("0.#####", CultureInfo.InvariantCulture);
            public static string Vec(Vector3 v) => "[" + F(v.x) + "," + F(v.y) + "," + F(v.z) + "]";
            public static string Quat(Quaternion q) => "[" + F(q.x) + "," + F(q.y) + "," + F(q.z) + "," + F(q.w) + "]";
            public static string Arr(float[] a) => "[" + string.Join(",", a.Select(F)) + "]";
            public void Num(string k, float v) => items.Add("\"" + k + "\":" + F(v));
            public void Str(string k, string v) => items.Add("\"" + k + "\":\"" + Esc(v) + "\"");
            public void V(string k, Vector3 v) => items.Add("\"" + k + "\":" + Vec(v));
            public void Q(string k, Quaternion q) => items.Add("\"" + k + "\":" + Quat(q));
            public void Vs(string k, List<Vector3> vs) => items.Add("\"" + k + "\":[" + string.Join(",", vs.Select(Vec)) + "]");
            public void Box(string k, Bounds b) => items.Add("\"" + k + "\":" + BoxJ(b));
            public void Raw(string k, string json) => items.Add("\"" + k + "\":" + json);
            public override string ToString() => "{\n" + string.Join(",\n", items) + "\n}\n";
        }
    }
}
