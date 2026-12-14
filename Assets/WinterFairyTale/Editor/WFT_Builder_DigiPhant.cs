// Winter Fairy Tale - puts the teammates' DigiPhant train (felt elephant, two circus giraffes with the royal cape, the
// four-coach Winter Circus Train and the DigiPhant controls) on OUR generated coaster, instead of the placeholder cars.
//
// Source: Assets/DigiPhant/WFT_Extracted/DigiPhant_Coach_Riders.prefab (made by WFT_DigiPhantExtract from the teammates'
// scene; request file "digiphant-extract" refreshes it after a teammate update). Nothing in Assets/DigiPhant is edited:
//   - the prefab is instantiated and unpacked into the generated scene as "Train_DigiPhant" (scale 0.44 like the teammates'
//     scene, which was tuned on a copy of this same track: 1.55 m wide coaches on our 1.1 m gauge);
//   - Seat_1..Seat_4 are added to the empty seats of coaches 3 and 4 for the BossDirector (friendly forms ride there);
//   - DigiPhantLocomotion drives on "DigiPhant_RailView", a copy of our track whose stop sections are the boss stop points
//     and the castle finish (4 stretches x 10 rhythm steps = the 40 Christmas Rap cues);
//   - DigiPhantTrackBridge (our runtime glue) reports the train to the BossDirector, collects diamonds, holds the train at
//     the boss stops and ends the ride in the castle party hall;
//   - a clearance sweep moves the train boxes (coaches + riders + friends) along the whole track and tests them against
//     the scene triangles (villa door, castle gate, party hall door, loops, supports); results in the build log.
// Without the prefab the old placeholder train (WFT_Builder_Coaster.BuildPlaceholderTrain) stays as a fallback.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using DigiPhant;
using UnityEditor;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        public const string DigiPhantPrefabPath = "Assets/DigiPhant/WFT_Extracted/DigiPhant_Coach_Riders.prefab";
        public const string DigiPhantTrainName = "Train_DigiPhant";
        const float DigiPhantFriendScaleMax = 1f;

        static DigiPhantTrackBridge digiBridge;
        static readonly List<DigiBox> digiBoxes = new List<DigiBox>();
        static float digiStartCenter, digiEndCenter;
        static int digiWalkSpans;

        /// <summary>A box that rides with one coach: centre / half size in the coach frame (origin = the coach's rail point
        /// lifted by railClearance, axes = track heading), 'offset' = the coach's arc length relative to the elephant coach.</summary>
        struct DigiBox { public string name; public int coach; public float offset; public Vector3 center, half; }

        static bool IsUnder(Transform t, Transform root) { return root != null && (t == root || t.IsChildOf(root)); }

        // ------------------------------------------------------------------ build (called from BuildCoaster after PlaceBosses)
        static DigiPhantTrackBridge BuildDigiPhantTrain(CoasterData c, Transform coasterRoot, CoasterTrack data)
        {
            digiBridge = null; digiBoxes.Clear();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DigiPhantPrefabPath);
            if (prefab == null) { Log("  digiphant: no " + DigiPhantPrefabPath + " (run the request 'digiphant-extract') - keeping the placeholder train"); return null; }
            var director = coasterRoot.GetComponent<BossDirector>();

            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, coasterRoot);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = DigiPhantTrainName;
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            var travel = root.transform.Find("Elephant Travel");
            var controls = root.transform.Find("DigiPhant Controls");
            var loco = controls != null ? controls.GetComponent<DigiPhantLocomotion>() : null;
            var ctrl = controls != null ? controls.GetComponent<DigiPhantController>() : null;
            if (travel == null || loco == null || ctrl == null) { Log("  FAIL digiphant: the prefab has no 'Elephant Travel' / DigiPhant Controls"); UnityEngine.Object.DestroyImmediate(root); return null; }
            travel.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);   // rest pose for measuring: straight train at the origin, forward = +Z
            Physics.SyncTransforms();
            float clr = loco.railClearance;

            // ---- coaches (1 = elephant coach = travel root; 2..4 = the track pivots the locomotion moves on their own)
            var train = travel.Find("Winter Circus Train");
            var pivots = new Transform[5];
            var origin = new Vector3[5];
            var offset = new float[5];
            origin[1] = travel.position;
            for (int k = 2; k <= 4; k++)
            {
                pivots[k] = train != null ? train.Find("Coach " + k + " Track Pivot") : null;
                if (pivots[k] == null) { Log("  FAIL digiphant: 'Coach " + k + " Track Pivot' missing"); continue; }
                origin[k] = pivots[k].position;
                offset[k] = Vector3.Dot(origin[k] - travel.position, travel.forward);
            }
            var body = new Bounds[5]; var riders = new Bounds[5]; var hasBody = new bool[5]; var hasRiders = new bool[5];
            int shown = 0, skinned = 0;
            float bakedTop = float.MinValue;
            foreach (var r in travel.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.forceRenderingOff) continue;
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                shown++;
                int k = 1;
                for (int j = 2; j <= 4; j++) if (pivots[j] != null && r.transform.IsChildOf(pivots[j])) k = j;
                bool rider = r.GetComponentInParent<GiraffeSeatedIdle>() != null || r.GetComponentInParent<DigiPhantCostumeRig>() != null;
                Bounds b = r.bounds;
                b.center -= origin[k];
                var smr = r as SkinnedMeshRenderer;
                if (smr != null && rider)
                {
                    skinned++;
                    var tmp = new Mesh();
                    smr.BakeMesh(tmp, true);
                    var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    float top = float.MinValue;
                    foreach (var v in tmp.vertices) top = Mathf.Max(top, m.MultiplyPoint3x4(v).y);
                    UnityEngine.Object.DestroyImmediate(tmp);
                    if (top > float.MinValue && Mathf.Abs(top - r.bounds.max.y) < 0.6f) bakedTop = Mathf.Max(bakedTop, top - origin[k].y);
                }
                if (rider) { if (hasRiders[k]) riders[k].Encapsulate(b); else { riders[k] = b; hasRiders[k] = true; } }
                else { if (hasBody[k]) body[k].Encapsulate(b); else { body[k] = b; hasBody[k] = true; } }
            }
            float front = hasBody[1] ? body[1].max.z : 0.6f;
            float rear = hasBody[4] ? offset[4] + body[4].min.z : -4.5f;
            float riderTop = Mathf.Max(hasRiders[1] ? riders[1].max.y : 0f, hasRiders[2] ? riders[2].max.y : 0f);
            Log("  digiphant: " + shown + " visible renderers (" + skinned + " skinned rider meshes), scale " + travel.localScale.x.ToString("F2") +
                ", train " + (front - rear).ToString("F2") + " m long (front +" + front.ToString("F2") + ", rear " + rear.ToString("F2") + " from the elephant coach), coach offsets " +
                offset[2].ToString("F2") + " / " + offset[3].ToString("F2") + " / " + offset[4].ToString("F2") + " m, rail clearance " + clr.ToString("F2"));
            for (int k = 1; k <= 4; k++)
                Log("    coach " + k + ": body " + (hasBody[k] ? BoxText(body[k], clr) : "-") + (hasRiders[k] ? ", riders " + BoxText(riders[k], clr) : ""));

            // ---- the riders move: the boxes for the clearance sweep are their motion envelopes, not the rest pose
            //  giraffes: GiraffeSeatedIdle posed at the strongest ride loads CoasterRiderMotion allows (pitch 38, yaw 13,
            //            roll 35 degrees, all corners) plus full head-attention noise, ride gestures and idle channels;
            //  elephant: its costume follows a source skeleton at runtime (ElephantSeatedIdle), so a measured margin from
            //            its joint limits instead: ears (26 degrees at the root, ~0.3 m) and head (~30 degrees, ~0.3 m).
            var swept = new Bounds[5];
            for (int k = 1; k <= 4; k++) swept[k] = riders[k];
            if (hasRiders[2])
            {
                string envInfo;
                Bounds env;
                if (GiraffeMotionEnvelope(travel, origin[2], out env, out envInfo))
                {
                    swept[2].Encapsulate(env);
                    Log("    giraffes in motion: " + envInfo + "; envelope " + BoxText(swept[2], clr) + " (top " + (swept[2].max.y + clr).ToString("F2") + " m above the centre line, " +
                        "sideways " + swept[2].min.x.ToString("F2") + ".." + swept[2].max.x.ToString("F2") + " m)");
                }
                else
                {
                    // estimate: the rest pose + 0.5 m sideways / fore-aft and 0.2 m up, but only above the coach rim (below it
                    // the giraffes sit inside the coach body, whose own box covers them; they cannot swing out through its sides)
                    var est = swept[2]; est.Expand(new Vector3(1.0f, 0.4f, 1.0f));
                    float floorY = hasBody[2] ? Mathf.Max(est.min.y, body[2].max.y - 0.05f) : est.min.y;
                    est.SetMinMax(new Vector3(est.min.x, floorY, est.min.z), est.max);
                    swept[2] = est;
                    Log("  digiphant: giraffe motion envelope estimated, not measured (" + envInfo + "): rest pose + 0.5 m sideways / fore-aft, 0.2 m up, above the coach rim (y >= " + floorY.ToString("F2") + ")");
                }
            }
            if (hasRiders[1])
            {
                swept[1].Expand(new Vector3(0.3f, 0.24f, 0.4f));
                Log("    elephant in motion (margin from its joint limits): " + BoxText(swept[1], clr));
            }
            Log("    rider tops above the track centre line: elephant " + (hasRiders[1] ? (riders[1].max.y + clr).ToString("F2") : "-") + " m, giraffes " +
                (hasRiders[2] ? (riders[2].max.y + clr).ToString("F2") : "-") + " m (skinned-vertex check " + (bakedTop > float.MinValue ? (bakedTop + clr).ToString("F2") : "n/a") + " m); villa front door top 2.85 m above the rail");

            // ---- seats for the four friends: the empty seats of coaches 3 and 4
            var seats = new List<Transform>();
            var seatInfo = new StringBuilder();
            float friendScale = DigiPhantFriendScaleMax;
            for (int k = 3; k <= 4; k++)
            {
                if (pivots[k] == null) continue;
                var row = new List<(float x, Transform seat)>();
                foreach (string side in new[] { "Left", "Right" })
                {
                    var cushion = FindRenderer(pivots[k], "Row " + k + " " + side + " cushion");
                    var back = FindRenderer(pivots[k], "Row " + k + " " + side + " padded back");
                    var bar = FindRenderer(pivots[k], "Row " + k + " " + side + " lap restraint");
                    if (cushion == null) { Log("  WARN digiphant: no 'Row " + k + " " + side + " cushion'"); continue; }
                    Bounds cb = cushion.bounds;
                    float width = cb.size.x;
                    friendScale = Mathf.Min(friendScale, Mathf.Clamp(width * 1.08f / 0.58f, 0.7f, DigiPhantFriendScaleMax));
                    // frame under the (non-uniformly scaled, rotated) pivot that cancels its scale, then the seat in travel axes
                    var frame = pivots[k].Find("WFT_SeatFrame");
                    if (frame == null)
                    {
                        frame = new GameObject("WFT_SeatFrame").transform;
                        frame.SetParent(pivots[k], false);
                        Vector3 ls = pivots[k].lossyScale;
                        frame.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
                    }
                    var seat = new GameObject("Seat").transform;
                    seat.SetParent(frame, false);
                    float backFront = back != null ? back.bounds.max.z : cb.min.z;
                    Vector3 p = new Vector3(cb.center.x, cb.max.y - 0.01f, Mathf.Max(cb.center.z, backFront));
                    seat.SetPositionAndRotation(p, travel.rotation);
                    row.Add((p.x, seat));
                    seatInfo.Append("    row " + k + " " + side + ": cushion top " + (cb.max.y + clr).ToString("F2") + " m above the centre line, " + cb.size.x.ToString("F2") + " x " + cb.size.z.ToString("F2") +
                        " m, back front z " + (backFront - origin[k].z).ToString("F2") + (bar != null ? ", lap restraint centre " + (bar.bounds.center - origin[k]).ToString("F2") + " size " + bar.bounds.size.ToString("F2") : "") + "\n");
                }
                row.Sort((a, b) => a.x.CompareTo(b.x));                                   // left seat (-x) first, like the placeholder
                foreach (var e in row) seats.Add(e.seat);
            }
            // the friends sit with their backs against the backrest, scaled to the coach seats
            for (int i = 0; i < seats.Count; i++)
            {
                var s = seats[i];
                s.name = "Seat_" + (i + 1);
                s.localScale = Vector3.one * friendScale;
                s.position += travel.forward * (0.23f * friendScale);
                int k = i < 2 ? 3 : 4;
                Vector3 lp = s.position - origin[k];
                digiBoxes.Add(new DigiBox { name = "friend on " + s.name, coach = k, offset = offset[k],
                    center = lp + new Vector3(0f, 0.53f, 0.15f) * friendScale, half = new Vector3(0.29f, 0.53f, 0.41f) * friendScale });
            }
            Log("  digiphant seats: " + seats.Count + " (friend scale " + friendScale.ToString("F2") + ", seat lossy scale " + (seats.Count > 0 ? seats[0].lossyScale.ToString("F3") : "-") + ")\n" + seatInfo.ToString().TrimEnd('\n'));
            for (int i = 0; i < seats.Count; i++)
            {
                var s = seats[i];
                int k = i < 2 ? 3 : 4;
                Vector3 hands = s.TransformPoint(new Vector3(0f, 0.35f, 0.32f)) - origin[k];
                Log("    " + s.name + " seat point " + (s.position - origin[k]).ToString("F2") + " (coach " + k + "), friend's hands at " + hands.ToString("F2"));
            }
            if (director != null && seats.Count == 4) { director.seats.Clear(); director.seats.AddRange(seats); }
            else Log("  WARN digiphant: " + seats.Count + " seats found, the director keeps " + (director != null ? director.seats.Count : 0));

            // ---- boxes for the clearance sweep
            for (int k = 1; k <= 4; k++)
            {
                if (hasBody[k]) digiBoxes.Add(new DigiBox { name = "coach " + k, coach = k, offset = offset[k], center = body[k].center, half = body[k].extents });
                if (hasRiders[k]) digiBoxes.Add(new DigiBox { name = k == 1 ? "elephant" : "giraffes", coach = k, offset = offset[k], center = swept[k].center, half = swept[k].extents });
            }

            // ---- start, finish and the rhythm stretches (all arc lengths: the locomotion's rail distance = elephant coach)
            float total = data.SampledLength;
            var bosses = director != null ? director.bosses : new List<BossActor>();
            // the whole train starts inside the first station (the villa kitchen, Boss 1), its last coach 0.3 m from the
            // station start, and fights the first boss right there (the bridge treats the start as that boss's stop)
            var first = bosses.Count > 0 ? bosses[0] : null;
            float stop1 = first != null ? first.StopS : data.stationEnd - 1f;
            float stationStart1 = first != null ? first.stationStart : data.stationStart;
            float startCenter = Mathf.Min(stop1 - front, Mathf.Max(stationStart1, 0f) - rear + 0.3f);
            float finishFront = total - 0.5f;
            const float holdBack = 0.1f;
            var view = new GameObject("DigiPhant_RailView");
            view.transform.SetParent(coasterRoot, false);
            var rv = view.AddComponent<CoasterTrack>();
            rv.sourceFile = data.sourceFile + " (DigiPhant rail view: stop sections = boss stops + castle finish)";
            rv.closedLoop = data.closedLoop; rv.spacing = data.spacing; rv.length = data.length;
            rv.points = new List<Vector3>(data.points); rv.ups = new List<Vector3>(data.ups); rv.speeds = new List<float>(data.speeds);
            rv.stationStart = data.stationStart; rv.stationEnd = data.stationEnd; rv.liftStart = data.liftStart; rv.liftEnd = data.liftEnd;
            rv.brakeStart = data.brakeStart; rv.brakeEnd = data.brakeEnd;
            var bounds = new List<float>();
            foreach (var b in bosses)
            {
                if (b == null) continue;
                float at = b.StopS - front - holdBack;
                if (startCenter + front >= b.stationStart - 0.01f && startCenter + front < b.StopS) continue;   // the boss at the start (kitchen) is fought there
                if (at <= startCenter + 1f) continue;
                if (b.StopS > finishFront - 2f) continue;           // a boss at the end of the track (castle candle): the finish segment ends there
                bounds.Add(at);
                rv.sections.Add(new CoasterTrack.Section { kind = "stop", label = "Rhythm_Boss" + b.order + "_" + b.bossId, boss = b.bossId, start = at, end = at + 0.5f });
            }
            // walk spans (forest maze): the bridge moves the train to the pickup station; a rhythm stop right behind that point
            // starts the next 10 cues there (the stretch from the drop-off to the pickup is never driven)
            int walkSpans = 0;
            foreach (var hs in data.sections)
            {
                if (hs.kind != "hidden") continue;
                int pk = -1;   // Section is a struct: index instead of null
                for (int k = 0; k < data.sections.Count; k++) { var ps = data.sections[k]; if ((ps.kind == "station" || ps.kind == "stop") && ps.start >= hs.end - 0.01f && (pk < 0 || ps.start < data.sections[pk].start)) pk = k; }
                if (pk < 0) { Log("  WARN digiphant: hidden span at " + hs.start.ToString("F0") + " m has no pickup station after it"); continue; }
                var pick = data.sections[pk];
                float pickFront = Mathf.Min(pick.end - 0.5f, pick.start + (front - rear) + 0.3f);   // same as DigiPhantTrackBridge.PickupFront
                float at = pickFront - front - 0.05f;
                bounds.Add(at);
                rv.sections.Add(new CoasterTrack.Section { kind = "stop", label = "Rhythm_Walk_" + pick.label, start = at, end = at + 0.5f });
                walkSpans++;
            }
            bounds.Sort();
            rv.sections.Sort((x, y) => x.start.CompareTo(y.start));
            digiWalkSpans = walkSpans;
            float endAt = finishFront - front - holdBack;
            bounds.Add(endAt);
            rv.sections.Add(new CoasterTrack.Section { kind = "stop", label = "Rhythm_Finish", start = endAt, end = Mathf.Min(total, endAt + 0.5f) });
            var stepInfo = new StringBuilder();
            float prev = startCenter;
            int inverted = 0, inLoop = 0;
            for (int i = 0; i < bounds.Count; i++)
            {
                float len = bounds[i] - prev;
                stepInfo.Append(" " + (i + 1) + ": " + prev.ToString("F0") + " -> " + bounds[i].ToString("F0") + " m (" + (len / 10f).ToString("F1") + " m per cue)");
                for (int st = 1; st < 10; st++)
                {
                    float s = prev + len * st / 10f;
                    int idx = Mathf.Clamp(Mathf.RoundToInt(s / c.sp), 0, c.n - 1);
                    if (c.N[idx].y < 0f) inverted++;
                    if (c.tag[idx] == "loop") inLoop++;
                }
                prev = bounds[i];
            }
            Log("  digiphant rhythm: " + (bounds.Count - walkSpans) + " stretches x 10 cues = " + (bounds.Count - walkSpans) * 10 + " cues" + (walkSpans > 0 ? " (+" + walkSpans + " walk span(s) the train is moved across, not driven)" : "") +
                " (Christmas Rap chart: 40, it loops);" + stepInfo +
                "; rhythm stops inside a loop: " + inLoop + " (upside down: " + inverted + ")");
            foreach (var b in bosses)
            {
                if (b == null) continue;
                float sf = startCenter + front;
                float stopAt = sf >= b.stationStart - 0.01f && sf < b.StopS ? sf : b.StopS > finishFront - 2f ? finishFront : b.StopS;   // same rule as DigiPhantTrackBridge.StopOf
                data.Evaluate(stopAt - front, out Vector3 bp, out Quaternion bq);
                float grade = (bq * Vector3.forward).y;
                Log("    boss " + b.order + " '" + b.bossId + "' stop: train front at " + stopAt.ToString("F1") + " m (station " + b.stationStart.ToString("F0") + "-" + b.stationEnd.ToString("F0") +
                    "), grade " + (grade * 100f).ToString("F1") + "%" + (grade > 0.02f ? " (uphill: DigiPhantTrackBridge parks the train with StopMotion, the locomotion's lift assist would creep)" : ""));
            }

            // ---- wiring
            loco.railTrack = rv;
            loco.railStartDistance = startCenter;
            loco.followCamera = null;                      // Cam01 (main camera) after BuildCameras
            var bridge = root.AddComponent<DigiPhantTrackBridge>();
            root.AddComponent<DigiPhantTrackBridgeLate>().bridge = bridge;      // the attack in the same frame as the matched cue
            bridge.track = data; bridge.railView = rv; bridge.director = director; bridge.locomotion = loco; bridge.controller = ctrl;
            bridge.frontOffset = front; bridge.trainLength = front - rear; bridge.finishFront = finishFront; bridge.holdBack = holdBack;
            bridge.startFront = startCenter + front;
            if (director != null) { director.train = null; director.autoDefeatAfter = 0f; }

            // ---- park the train at the start (only the travel root: the rear coaches stay in their straight rest pose,
            //      DigiPhantLocomotion measures their offsets from it when it first places them on the rail)
            data.Evaluate(startCenter, out Vector3 sp, out Quaternion sq);
            travel.SetPositionAndRotation(sp + sq * Vector3.up * clr, sq);
            digiStartCenter = startCenter; digiEndCenter = endAt;
            var ph = coasterRoot.Find("Train_Placeholder");
            if (ph != null) UnityEngine.Object.DestroyImmediate(ph.gameObject);
            Log("  digiphant train: start (front) " + (startCenter + front).ToString("F1") + " m, finish (front) " + finishFront.ToString("F1") + " m of " + total.ToString("F0") +
                " m; placeholder train removed; director seats " + (director != null ? director.seats.Count : 0));

            // ---- preview camera: the riders at the start, seen from in front of the train
            if (camSpecs != null)
            {
                Vector3 fwd = sq * Vector3.forward, up = sq * Vector3.up, right = sq * Vector3.right;
                Vector3 frontPt = sp + fwd * front;
                Vector3 look = sp + fwd * (offset[2] * 0.55f) + up * 1.25f;
                camSpecs.Add(new CamSpec { name = "Cam26_Riders_Start", pos = frontPt + fwd * 2.6f + right * 0.9f + up * 1.75f, target = look, fov = 58f, near = 0.05f });
            }
            digiBridge = bridge;
            return bridge;
        }

        /// <summary>Union of the giraffes' skinned meshes over the extreme poses of GiraffeSeatedIdle (teammates' script, driven by
        /// reflection exactly like its LateUpdate does: ride load * the per-joint gains, attention noise, ride gesture, idle
        /// channels). Bounds relative to 'origin', world axes (the train stands straight at the origin while measuring).
        /// Every transform is restored afterwards.</summary>
        static bool GiraffeMotionEnvelope(Transform travel, Vector3 origin, out Bounds env, out string info)
        {
            env = default; info = "";
            var idles = travel.GetComponentsInChildren<GiraffeSeatedIdle>(true);
            if (idles.Length == 0) { info = "no GiraffeSeatedIdle"; return false; }
            var T = typeof(GiraffeSeatedIdle);
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            var onEnable = T.GetMethod("OnEnable", F);
            var apply = T.GetMethod("Apply", F, null, new[] { typeof(Vector4) }, null);
            var boundF = T.GetField("bound", F);
            var weightF = T.GetField("weight", F);
            var attWF = T.GetField("attentionWeight", F);
            var attPF = T.GetField("attentionPhase", F);
            var poseF = T.GetField("pose", F);
            string[] motionNames = { "torsoMotion", "headMotion", "earMotion", "shoulderMotion", "armMotion" };
            float[] gains = { .16f, 1.08f, .94f, .31f, .49f };                                   // GiraffeSeatedIdle.LateUpdate
            var motionF = new FieldInfo[5];
            for (int i = 0; i < 5; i++) motionF[i] = T.GetField(motionNames[i], F);
            Type jrType = motionF[0] != null ? motionF[0].FieldType : null;
            var angleSet = jrType != null ? jrType.GetProperty("Angle", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetSetMethod(true) : null;
            if (onEnable == null || apply == null || boundF == null || weightF == null || attWF == null || attPF == null || poseF == null || angleSet == null || Array.Exists(motionF, f => f == null))
            { info = "GiraffeSeatedIdle fields changed (reflection)"; return false; }

            var snap = new List<(Transform t, Vector3 p, Quaternion r, Vector3 s)>();
            var smrs = new List<SkinnedMeshRenderer>();
            foreach (var g in idles)
            {
                foreach (var t in g.GetComponentsInChildren<Transform>(true)) snap.Add((t, t.localPosition, t.localRotation, t.localScale));
                foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>())
                    if (r.enabled && r.gameObject.activeInHierarchy && !r.forceRenderingOff && r.sharedMesh != null) smrs.Add(r);
            }
            // the giraffe meshes are not readable (no bone weights from script): bake each one once in the rest pose and let every
            // vertex follow its nearest joint rigidly (the neck has nine joints, so this is close to the real skinning)
            var bonesAll = new List<Transform>();
            foreach (var g in idles)
                foreach (var t in g.GetComponentsInChildren<Transform>(true))
                    if (t != g.transform && t.GetComponent<Renderer>() == null) bonesAll.Add(t);
            var restInv = new Matrix4x4[bonesAll.Count];
            var bonePos = new Vector3[bonesAll.Count];
            for (int bi = 0; bi < bonesAll.Count; bi++) { restInv[bi] = bonesAll[bi].worldToLocalMatrix; bonePos[bi] = bonesAll[bi].position; }
            var restVerts = new List<Vector3>();
            var vertBone = new List<int>();
            {
                var tmp = new Mesh();
                foreach (var r in smrs)
                {
                    r.BakeMesh(tmp, true);
                    var m = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
                    var vs = tmp.vertices;
                    for (int vi = 0; vi < vs.Length; vi += 2)
                    {
                        Vector3 w = m.MultiplyPoint3x4(vs[vi]);
                        int best = 0; float bd = float.MaxValue;
                        for (int bi = 0; bi < bonePos.Length; bi++) { float d = (bonePos[bi] - w).sqrMagnitude; if (d < bd) { bd = d; best = bi; } }
                        restVerts.Add(w); vertBone.Add(best);
                    }
                }
                UnityEngine.Object.DestroyImmediate(tmp);
            }
            var delta = new Matrix4x4[bonesAll.Count];
            var t0 = DateTime.Now;
            bool any = false;
            int poses = 0;
            Bounds restB = default, poseB = default;
            bool anyRest = false, anyPose = false;
            var headRest = new Dictionary<GiraffeSeatedIdle, Vector3>();
            float headMove = 0f;
            Bounds headB = default;
            try
            {
                foreach (var g in idles)
                {
                    onEnable.Invoke(g, null);
                    if (!(bool)boundF.GetValue(g)) { info = "GiraffeSeatedIdle could not bind its joints on " + g.name; return false; }
                }
                var loads = new List<Vector3> { Vector3.zero };
                foreach (float p in new[] { -38f, 38f }) foreach (float y in new[] { -13f, 13f }) foreach (float r in new[] { -35f, 0f, 35f }) loads.Add(new Vector3(p, y, r));
                foreach (float r in new[] { -35f, 35f }) loads.Add(new Vector3(0f, 0f, r));
                for (int li = 0; li < loads.Count; li++)
                    for (int variant = 0; variant < 3; variant++)
                    {
                        // variant 0: riding, no extras; 1: riding with full attention noise and a ride gesture; 2: waiting at a
                        // station with the idle channels at their limits (amplitude 1.5)
                        float sign = (li + variant) % 2 == 0 ? 1f : -1f;
                        foreach (var g in idles)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                object jr = Activator.CreateInstance(jrType);
                                angleSet.Invoke(jr, new object[] { loads[li] * gains[i] });
                                motionF[i].SetValue(g, jr);
                            }
                            weightF.SetValue(g, variant == 2 ? 1f : 0f);
                            attWF.SetValue(g, variant == 1 ? 1f : 0f);
                            attPF.SetValue(g, 3.7f * li + 1.3f * variant);
                            var pose = (Vector3[])poseF.GetValue(g);
                            for (int i = 0; i < pose.Length; i++) pose[i] = variant == 2 ? Vector3.one * (1.5f * sign) : Vector3.zero;
                            apply.Invoke(g, new object[] { variant == 1 ? new Vector4(sign, sign, sign, sign) : Vector4.zero });
                        }
                        poses++;
                        foreach (var g in idles)
                        {
                            Transform hb = null;
                            foreach (var t in g.GetComponentsInChildren<Transform>(true)) if (t.name == "Head") { hb = t; break; }
                            if (hb != null)
                            {
                                if (li == 0 && variant == 0) headRest[g] = hb.position;
                                else if (headRest.TryGetValue(g, out var hr)) headMove = Mathf.Max(headMove, (hb.position - hr).magnitude);
                                Vector3 hp = hb.position - origin;
                                if (headB.size == Vector3.zero && headB.center == Vector3.zero) headB = new Bounds(hp, Vector3.zero); else headB.Encapsulate(hp);
                            }
                        }
                        // every vertex follows its nearest joint (pose matrix * rest inverse)
                        for (int bi = 0; bi < bonesAll.Count; bi++) delta[bi] = bonesAll[bi].localToWorldMatrix * restInv[bi];
                        for (int vi = 0; vi < restVerts.Count; vi++)
                        {
                            Vector3 w = delta[vertBone[vi]].MultiplyPoint3x4(restVerts[vi]) - origin;
                            if (!any) { env = new Bounds(w, Vector3.zero); any = true; } else env.Encapsulate(w);
                            if (li == 0 && variant == 0) { if (!anyRest) { restB = new Bounds(w, Vector3.zero); anyRest = true; } else restB.Encapsulate(w); }
                            else { if (!anyPose) { poseB = new Bounds(w, Vector3.zero); anyPose = true; } else poseB.Encapsulate(w); }
                        }
                    }
            }
            catch (Exception e) { info = "posing failed: " + (e.InnerException != null ? e.InnerException.Message : e.Message); return false; }
            finally
            {
                foreach (var e in snap) if (e.t != null) { e.t.localPosition = e.p; e.t.localRotation = e.r; e.t.localScale = e.s; }
                foreach (var g in idles) boundF.SetValue(g, false);
            }
            info = idles.Length + " giraffes x " + poses + " poses (" + smrs.Count + " skinned meshes, " + restVerts.Count + " vertices on " + bonesAll.Count + " joints, " + (DateTime.Now - t0).TotalSeconds.ToString("F1") + " s): skinned vertices at rest x " +
                restB.min.x.ToString("F2") + ".." + restB.max.x.ToString("F2") + " top " + restB.max.y.ToString("F2") + " z " + restB.min.z.ToString("F2") + ".." + restB.max.z.ToString("F2") +
                ", over all poses x " + poseB.min.x.ToString("F2") + ".." + poseB.max.x.ToString("F2") + " top " + poseB.max.y.ToString("F2") + " z " + poseB.min.z.ToString("F2") + ".." + poseB.max.z.ToString("F2") + " (coach origin), head joints move up to " + headMove.ToString("F2") + " m (head joints of both giraffes within x " + headB.min.x.ToString("F2") + ".." + headB.max.x.ToString("F2") + " y " + headB.min.y.ToString("F2") + ".." + headB.max.y.ToString("F2") + " z " + headB.min.z.ToString("F2") + ".." + headB.max.z.ToString("F2") + ")";
            return any;
        }

        static string BoxText(Bounds b, float clr)
        {
            return "x " + b.min.x.ToString("F2") + ".." + b.max.x.ToString("F2") + " y " + (b.min.y + clr).ToString("F2") + ".." + (b.max.y + clr).ToString("F2") +
                " z " + b.min.z.ToString("F2") + ".." + b.max.z.ToString("F2");
        }

        static Renderer FindRenderer(Transform root, string name)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (r.name == name) return r;
            return null;
        }

        // ------------------------------------------------------------------ after the cameras exist (BuildScene)
        static void FinishDigiPhantTrain()
        {
            if (digiBridge == null) return;
            var camRoot = GameObject.Find("_PreviewCameras");
            var main = camRoot != null && camRoot.transform.childCount > 0 ? camRoot.transform.GetChild(0).GetComponent<Camera>() : null;
            if (digiBridge.locomotion != null && main != null) digiBridge.locomotion.followCamera = main;
            Log("  digiphant follow camera: " + (main != null ? main.name : "none (Camera.main at runtime)"));
            try { DigiPhantClearanceSweep(); }
            catch (Exception e) { Log("  WARN digiphant clearance sweep failed: " + e.Message); }
        }

        // ------------------------------------------------------------------ clearance: train boxes vs scene triangles
        /// <summary>True when any part of [s0, s1] lies in a hidden walk span of the track.</summary>
        static bool TrackHiddenAt(CoasterTrack t, float s0, float s1)
        {
            foreach (var sec in t.sections) if (sec.kind == "hidden" && s1 >= sec.start && s0 <= sec.end) return true;
            return false;
        }

        static void DigiPhantClearanceSweep()
        {
            var track = digiBridge.track;
            float clr = digiBridge.locomotion.railClearance;
            const float cell = 2f, reach = 5f, maxMargin = 1.5f;
            var exclude = new List<Transform> { digiBridge.transform };
            foreach (var nm in new[] { "Coaster_Diamonds", "_PreviewCameras" }) { var g = GameObject.Find(nm); if (g != null) exclude.Add(g.transform); }
            var bossRoot = GameObject.Find("Coaster_Bosses");
            // corridor cells around the stretch the train travels
            var corridor = new HashSet<long>();
            float sFrom = digiStartCenter - 6f, sTo = digiEndCenter + 2f;
            for (float s = Mathf.Max(0f, sFrom); s <= Mathf.Min(track.SampledLength, sTo); s += 1f)
            {
                if (TrackHiddenAt(track, s, s)) continue;
                track.Evaluate(s, out Vector3 p, out Quaternion q);
                int r = Mathf.CeilToInt(reach / cell);
                Vector3Int c0 = CellOf(p, cell);
                for (int dx = -r; dx <= r; dx++) for (int dy = -r; dy <= r; dy++) for (int dz = -r; dz <= r; dz++)
                            corridor.Add(CellKey(c0.x + dx, c0.y + dy, c0.z + dz));
            }
            var tris = new List<Vector3>();
            var triOwner = new List<int>();
            var owners = new List<string>();
            var ownerKind = new List<string>();
            var ownerGroupName = new List<string>();
            var grid = new Dictionary<long, List<int>>();
            int unreadable = 0, meshes = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (!mr.enabled || mr.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;   // invisible shadow casters (the mine's sun plug)
                bool skip = false;
                foreach (var ex in exclude) if (IsUnder(mr.transform, ex)) { skip = true; break; }
                if (skip || mr.name.StartsWith("Coaster_Track_")) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                // quick reject: renderer bounds against the corridor cells (sampled on its bounding box corners and centre)
                Bounds wb = mr.bounds;
                Vector3Int a = CellOf(wb.min, cell), b = CellOf(wb.max, cell);
                long span = (long)(b.x - a.x + 1) * (b.y - a.y + 1) * (b.z - a.z + 1);
                bool near = false;
                if (span < 200000)
                {
                    for (int x = a.x; x <= b.x && !near; x++) for (int y = a.y; y <= b.y && !near; y++) for (int z = a.z; z <= b.z && !near; z++)
                                if (corridor.Contains(CellKey(x, y, z))) near = true;
                }
                else near = true;
                if (!near) continue;
                var mesh = mf.sharedMesh;
                if (!mesh.isReadable) { unreadable++; continue; }
                meshes++;
                int owner = owners.Count;
                owners.Add(PathShort(mr.transform));
                string kindName = bossRoot != null && IsUnder(mr.transform, bossRoot.transform) ? "boss" : mr.name.StartsWith("Coaster_Supports") ? "support" : mr.name.StartsWith("Coaster_") ? "platform" : "scene";
                ownerKind.Add(kindName);
                ownerGroupName.Add(ClearanceGroup(mr.transform, kindName));
                var verts = mesh.vertices;
                var m = mr.transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length; i++) verts[i] = m.MultiplyPoint3x4(verts[i]);
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                    var idx = mesh.GetTriangles(sub);
                    for (int t = 0; t + 2 < idx.Length; t += 3)
                    {
                        Vector3 v0 = verts[idx[t]], v1 = verts[idx[t + 1]], v2 = verts[idx[t + 2]];
                        Vector3Int ca = CellOf(Vector3.Min(v0, Vector3.Min(v1, v2)), cell), cb = CellOf(Vector3.Max(v0, Vector3.Max(v1, v2)), cell);
                        if ((long)(cb.x - ca.x + 1) * (cb.y - ca.y + 1) * (cb.z - ca.z + 1) > 20000) continue;   // huge sky / skirt triangles
                        int id = -1;
                        for (int x = ca.x; x <= cb.x; x++) for (int y = ca.y; y <= cb.y; y++) for (int z = ca.z; z <= cb.z; z++)
                                {
                                    long key = CellKey(x, y, z);
                                    if (!corridor.Contains(key)) continue;
                                    if (id < 0) { id = triOwner.Count; tris.Add(v0); tris.Add(v1); tris.Add(v2); triOwner.Add(owner); }
                                    if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>();
                                    list.Add(id);
                                }
                    }
                }
            }
            // sweep the train from the start to the finish; per object group the smallest gap (box-to-triangle distance
            // along the box axes, 1 cm steps, searched up to maxMargin)
            var stamp = new int[triOwner.Count];
            int pass = 0, tests = 0;
            var groupBest = new Dictionary<string, (float d, float s, string box, string owner, string kind, Vector3 at)>();
            var groupTri = new Dictionary<string, int>();
            var ownerGroup = new string[owners.Count];
            for (int i = 0; i < owners.Count; i++) ownerGroup[i] = ownerGroupName[i];
            var touches = new Dictionary<string, (float s, string kind)>();
            for (float d = digiStartCenter; d <= digiEndCenter + 0.01f; d += 0.5f)
            {
                if (TrackHiddenAt(track, d - 6f, d + 2f)) continue;   // walk span: the game moves the train across
                foreach (var bx in digiBoxes)
                {
                    float s = d + bx.offset;
                    track.Evaluate(s, out Vector3 p, out Quaternion q);
                    if (s < 0f) p += q * Vector3.forward * s;                     // rear coaches behind the start of a one-way track
                    Vector3 o = p + q * Vector3.up * clr;
                    Quaternion inv = Quaternion.Inverse(q);
                    Vector3 h = bx.half + Vector3.one * maxMargin;
                    Vector3 wc = o + q * bx.center;
                    Vector3 ext = new Vector3(
                        Mathf.Abs((q * Vector3.right).x) * h.x + Mathf.Abs((q * Vector3.up).x) * h.y + Mathf.Abs((q * Vector3.forward).x) * h.z,
                        Mathf.Abs((q * Vector3.right).y) * h.x + Mathf.Abs((q * Vector3.up).y) * h.y + Mathf.Abs((q * Vector3.forward).y) * h.z,
                        Mathf.Abs((q * Vector3.right).z) * h.x + Mathf.Abs((q * Vector3.up).z) * h.y + Mathf.Abs((q * Vector3.forward).z) * h.z);
                    Vector3Int ca = CellOf(wc - ext, cell), cb = CellOf(wc + ext, cell);
                    pass++;
                    for (int x = ca.x; x <= cb.x; x++) for (int y = ca.y; y <= cb.y; y++) for (int z = ca.z; z <= cb.z; z++)
                            {
                                if (!grid.TryGetValue(CellKey(x, y, z), out var list)) continue;
                                foreach (int id in list)
                                {
                                    if (stamp[id] == pass) continue;
                                    stamp[id] = pass;
                                    tests++;
                                    int ow = triOwner[id];
                                    string grp = ownerGroup[ow];
                                    float best = groupBest.TryGetValue(grp, out var gb) ? gb.d : maxMargin;
                                    Vector3 a0 = inv * (tris[3 * id] - o) - bx.center, a1 = inv * (tris[3 * id + 1] - o) - bx.center, a2 = inv * (tris[3 * id + 2] - o) - bx.center;
                                    if (!TriBoxOverlap(a0, a1, a2, bx.half + Vector3.one * best)) continue;
                                    float dist;
                                    if (TriBoxOverlap(a0, a1, a2, bx.half))
                                    {
                                        dist = 0f;
                                        string tk = owners[ow] + " | " + bx.name;
                                        if (!touches.ContainsKey(tk)) touches[tk] = (s, ownerKind[ow]);
                                    }
                                    else
                                    {
                                        float lo = 0f, hi = best;
                                        while (hi - lo > 0.01f) { float mid = 0.5f * (lo + hi); if (TriBoxOverlap(a0, a1, a2, bx.half + Vector3.one * mid)) hi = mid; else lo = mid; }
                                        dist = hi;
                                    }
                                    if (dist < best || !groupBest.ContainsKey(grp))
                                    {
                                        // the triangle's point nearest to the box, in the box frame relative to the box centre (x right, y up, z forward)
                                        Vector3 near = (a0 + a1 + a2) / 3f;
                                        const int G = 24;
                                        for (int u = 0; u <= G; u++) for (int w = 0; u + w <= G; w++)
                                            {
                                                Vector3 v = a0 + (a1 - a0) * (u / (float)G) + (a2 - a0) * (w / (float)G);
                                                if (BoxGap(v, bx.half) < BoxGap(near, bx.half)) near = v;
                                            }
                                        groupBest[grp] = (dist, s, bx.name, owners[ow], ownerKind[ow], near);
                                        groupTri[grp] = id;
                                    }
                                }
                            }
                }
            }
            var sb = new StringBuilder();
            sb.Append("  digiphant clearance: " + digiBoxes.Count + " boxes (coaches, elephant + giraffes in their motion envelopes, 4 friends) swept " + digiStartCenter.ToString("F0") + "-" + digiEndCenter.ToString("F0") +
                " m every 0.5 m against " + triOwner.Count + " triangles of " + meshes + " meshes (" + unreadable + " unreadable skipped), " + tests + " triangle tests: ");
            int touchScene = 0;
            foreach (var tv in touches.Values) if (tv.kind != "boss") touchScene++;
            sb.Append(touches.Count == 0 ? "no contact" : touchScene + " contacts (+" + (touches.Count - touchScene) + " with boss forms, which leave before the train moves on)");
            sb.Append("; smallest gap per object group (up to " + maxMargin.ToString("F1") + " m):");
            Log(sb.ToString());
            var glist = new List<KeyValuePair<string, (float d, float s, string box, string owner, string kind, Vector3 at)>>(groupBest);
            glist.Sort((x, y) => x.Value.d.CompareTo(y.Value.d));
            int shownG = 0;
            foreach (var kv in glist)
            {
                if (shownG++ >= 30) break;
                DigiBox bxx = digiBoxes.Find(x => x.name == kv.Value.box);
                Vector3 at = kv.Value.at, hh = bxx.half;
                string where = (at.y > hh.y ? "above" : at.y < -hh.y ? "below" : "") + (Mathf.Abs(at.x) > hh.x ? (at.x > 0 ? " right" : " left") : "") + (Mathf.Abs(at.z) > hh.z ? (at.z > 0 ? " ahead" : " behind") : "");
                Vector3 rel = bxx.center + at;
                Log("    " + (kv.Value.d <= 0f && kv.Value.kind != "boss" ? "WARN " : "") + kv.Value.d.ToString("F2") + " m  " + kv.Key + "  (" + kv.Value.owner + " | " + kv.Value.box + ", s=" + kv.Value.s.ToString("F1") + " m, " +
                    (where.Trim().Length > 0 ? where.Trim() : "inside") + ": nearest point x " + rel.x.ToString("F2") + " y " + (rel.y + clr).ToString("F2") + " z " + rel.z.ToString("F2") + " in the coach frame" +
                    (shownG <= 6 ? ", world " + WorldOfCoachPoint(track, kv.Value.s, clr, rel).ToString("F2") : "") + ")" +
                    (shownG <= 2 && groupTri.TryGetValue(kv.Key, out int gt) ? " triangle " + tris[3 * gt].ToString("F2") + " " + tris[3 * gt + 1].ToString("F2") + " " + tris[3 * gt + 2].ToString("F2") : ""));
            }
            if (glist.Count > 30) Log("    ... " + (glist.Count - 30) + " more groups farther away");
            int shownT = 0;
            foreach (var kv in touches)
            {
                if (shownT++ >= 12) break;
                Log("    " + (kv.Value.kind != "boss" ? "WARN " : "") + "touches: " + kv.Key + " (" + kv.Value.kind + ") at s=" + kv.Value.s.ToString("F1") + " m");
            }
        }

        static Vector3 WorldOfCoachPoint(CoasterTrack track, float s, float clr, Vector3 local)
        {
            track.Evaluate(s, out Vector3 p, out Quaternion q);
            if (s < 0f) p += q * Vector3.forward * s;
            return p + q * (Vector3.up * clr + local);
        }

        static float BoxGap(Vector3 v, Vector3 h)
        {
            return Mathf.Max(Mathf.Max(Mathf.Abs(v.x) - h.x, Mathf.Abs(v.y) - h.y), Mathf.Abs(v.z) - h.z);
        }

        static Vector3Int CellOf(Vector3 p, float cell) { return new Vector3Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell)); }
        static long CellKey(int x, int y, int z) { return ((long)(x + 100000) << 42) | ((long)(y + 100000) << 21) | (long)(z + 100000); }
        static string PathShort(Transform t)
        {
            string p = t.name; var a = t.parent;
            for (int k = 0; k < 2 && a != null; k++, a = a.parent) p = a.name + "/" + p;
            return p;
        }

        /// <summary>Clearance report group: the scene object two levels below its zone root (e.g. Zone7_RollerCoaster/Supports,
        /// Zone1_.../PalaceHouse), boss forms by boss, coaster pieces by name.</summary>
        static string ClearanceGroup(Transform t, string kind)
        {
            var chain = new List<Transform>();
            for (var a = t; a != null; a = a.parent) chain.Add(a);
            chain.Reverse();
            if (chain.Count > 2 && chain[0].name == "WinterFairyTale_Environment") chain.RemoveAt(0);
            if (kind == "boss" || kind == "platform") return chain[0].name + "/" + (chain.Count > 2 ? chain[1].name + "/" + chain[2].name : t.name);
            return chain[0].name + (chain.Count > 1 ? "/" + chain[1].name : "") + (chain.Count > 2 && chain[0].name.StartsWith("Zone7") ? "/" + chain[2].name : "");
        }

        // triangle vs axis-aligned box centred at the origin (Akenine-Moeller separating axis test, no allocations)
        static bool TriBoxOverlap(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 h)
        {
            if (Mathf.Max(v0.x, Mathf.Max(v1.x, v2.x)) < -h.x || Mathf.Min(v0.x, Mathf.Min(v1.x, v2.x)) > h.x) return false;
            if (Mathf.Max(v0.y, Mathf.Max(v1.y, v2.y)) < -h.y || Mathf.Min(v0.y, Mathf.Min(v1.y, v2.y)) > h.y) return false;
            if (Mathf.Max(v0.z, Mathf.Max(v1.z, v2.z)) < -h.z || Mathf.Min(v0.z, Mathf.Min(v1.z, v2.z)) > h.z) return false;
            Vector3 e0 = v1 - v0, e1 = v2 - v1, e2 = v0 - v2;
            Vector3 n = Vector3.Cross(e0, e1);
            float rN = h.x * Mathf.Abs(n.x) + h.y * Mathf.Abs(n.y) + h.z * Mathf.Abs(n.z);
            if (Mathf.Abs(Vector3.Dot(n, v0)) > rN) return false;
            return EdgeAxesOverlap(e0, v0, v1, v2, h) && EdgeAxesOverlap(e1, v0, v1, v2, h) && EdgeAxesOverlap(e2, v0, v1, v2, h);
        }

        static bool EdgeAxesOverlap(Vector3 e, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 h)
        {
            return AxisOverlap(new Vector3(0f, -e.z, e.y), v0, v1, v2, h) && AxisOverlap(new Vector3(e.z, 0f, -e.x), v0, v1, v2, h) && AxisOverlap(new Vector3(-e.y, e.x, 0f), v0, v1, v2, h);
        }

        static bool AxisOverlap(Vector3 a, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 h)
        {
            if (a.sqrMagnitude < 1e-12f) return true;
            float p0 = Vector3.Dot(a, v0), p1 = Vector3.Dot(a, v1), p2 = Vector3.Dot(a, v2);
            float r = h.x * Mathf.Abs(a.x) + h.y * Mathf.Abs(a.y) + h.z * Mathf.Abs(a.z);
            return !(Mathf.Min(p0, Mathf.Min(p1, p2)) > r || Mathf.Max(p0, Mathf.Max(p1, p2)) < -r);
        }
    }
}
