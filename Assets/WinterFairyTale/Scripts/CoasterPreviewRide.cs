// Winter Fairy Tale - simple preview ride for testing the track, the boss stations and the diamonds without the
// real train (the team's DigiPhant train has its own controller; this component switches itself off when it finds one).
// Press Play, then click "Boss preview ride" (or press B): the placeholder cars follow the track, wait at every boss
// station until the boss is defeated (BossDirector.autoDefeatAfter), collect diamonds, and stop at the castle.
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    public class CoasterPreviewRide : MonoBehaviour
    {
        public CoasterTrack track;
        public BossDirector director;
        [Tooltip("Car transforms, front car first")] public List<Transform> cars = new List<Transform>();
        [Tooltip("Distance of each car's centre behind the front of the train (m)")] public List<float> carOffsets = new List<float>();
        [Tooltip("Height of the car origin above the track centre line (m)")] public float carLift = 0.62f;
        [Tooltip("Arc length of the front of the train at the start (m)")] public float startS = 9f;
        [Tooltip("Multiplier on the generator's estimated speeds")] public float speedScale = 1f;
        public float minSpeed = 3f;
        [Tooltip("Chase camera created at runtime while the preview ride is running")] public bool useRideCamera = true;
        [Tooltip("Seconds the boss needs to be 'fought' in the demo before it gives up")] public float demoFightSeconds = 5f;
        public bool autoStart = false;
        public bool showButton = true;

        public bool Running { get; private set; }
        public bool Finished { get; private set; }
        public float S { get; private set; }

        Camera rideCam;
        float prevS;

        void Start()
        {
            if (track == null) track = GetComponentInParent<CoasterTrack>();
            if (director == null) director = GetComponentInParent<BossDirector>();
            Park();
            // the real train project drives the ride itself
            foreach (var mb in FindObjectsByType<MonoBehaviour>())
                if (mb != null && mb.GetType().Name.Contains("DigiPhant")) { showButton = false; autoStart = false; enabled = false; return; }
            if (autoStart) Begin();
        }

        /// <summary>Put the train at its start position in the first station (the generator calls this too).</summary>
        public void Park()
        {
            S = prevS = startS;
            PlaceCars();
        }

        public void Begin()
        {
            if (track == null || cars.Count == 0) return;
            S = prevS = startS; Running = true; Finished = false;
            DiamondCollection.ResetAll();
            if (director != null)
            {
                director.ResetAll();
                director.train = null;
                if (director.autoDefeatAfter <= 0f) director.autoDefeatAfter = demoFightSeconds;
            }
            if (useRideCamera && rideCam == null)
            {
                var go = new GameObject("RideCam_Preview");
                rideCam = go.AddComponent<Camera>();
                rideCam.fieldOfView = 62f; rideCam.nearClipPlane = 0.2f; rideCam.farClipPlane = 1600f; rideCam.depth = 10f;
            }
            if (rideCam != null) rideCam.enabled = true;
        }

        public void StopRide()
        {
            Running = false;
            if (rideCam != null) rideCam.enabled = false;
        }

        void Update() { if (Running) Tick(Time.deltaTime); }

        /// <summary>Advance the ride by dt seconds (Update calls this every frame while the ride is running).</summary>
        public void Tick(float dt)
        {
            if (!Running || track == null) return;
            float total = track.closedLoop ? track.points.Count * track.spacing : (track.points.Count - 1) * track.spacing;
            float stop = director != null ? director.NextStop(S) : float.PositiveInfinity;   // wait here for the next boss
            float v = Mathf.Max(minSpeed, track.SpeedAt(S) * speedScale);
            S = Mathf.Min(S + v * dt, stop);
            if (S >= total - 0.5f) { S = total - 0.5f; Finished = true; Running = false; }
            if (director != null) director.ReportTrainS(S, dt);
            DiamondCollection.CollectAlongTrack(prevS - 1f, S + 1f);
            prevS = S;
            PlaceCars();
            if (rideCam != null && cars.Count > 0)
            {
                Vector3 p; Quaternion r;
                track.Evaluate(S - 2f, out p, out r);
                Vector3 want = p + r * new Vector3(0f, 3.2f, -7.5f);
                rideCam.transform.position = Vector3.Lerp(rideCam.transform.position, want, 1f - Mathf.Exp(-6f * dt));
                Vector3 look = p + r * new Vector3(0f, 1.2f, 6f);
                rideCam.transform.rotation = Quaternion.Slerp(rideCam.transform.rotation, Quaternion.LookRotation(look - rideCam.transform.position, Vector3.up), 1f - Mathf.Exp(-6f * dt));
                if (Finished) rideCam.enabled = true;
            }
        }

        /// <summary>Pose the cars for the current S (also called by the editor to park the train in the first station).</summary>
        public void PlaceCars()
        {
            if (track == null) return;
            for (int i = 0; i < cars.Count; i++)
            {
                if (cars[i] == null) continue;
                Vector3 p; Quaternion r;
                track.Evaluate(Mathf.Max(0f, S - (i < carOffsets.Count ? carOffsets[i] : 0f)), out p, out r);
                cars[i].SetPositionAndRotation(p + r * Vector3.up * carLift, r);
            }
        }

        void OnGUI()
        {
            if (!showButton || Running) return;
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.B) { Begin(); return; }   // works with either input system
            if (GUI.Button(new Rect(12, 12, 220, 34), Finished ? "Boss preview ride again (B)" : "Boss preview ride (B)")) Begin();
        }
    }
}
