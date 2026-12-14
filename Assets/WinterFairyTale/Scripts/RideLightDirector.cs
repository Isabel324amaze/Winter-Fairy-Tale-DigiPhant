// Winter Fairy Tale - the light changes along the ride (cinematic grade).
// The generator puts one RideLightDirector on "_Lighting" and fills 'keys': the look of the sun, the fog and the
// ambient light at a few points of the ride (t = 0 at the villa, 1 at the castle). In play mode the director reads
// how far the train is (BossDirector.TrainS) and blends between the keys: a cool lonely morning at the start, full
// day in the middle, golden light with a lower sun on the way up to the castle. While the train faces a boss that
// is not beaten yet the daylight dims a little, so the boss's own fire carries the scene; it comes back when the
// fire is put out. Only RenderSettings and the sun are touched (no assets), so everything resets when play stops.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    public class RideLightDirector : MonoBehaviour
    {
        [Serializable]
        public struct Key
        {
            [Tooltip("ride progress, 0 = start of the track, 1 = end")] public float t;
            public Color sunColor;
            public float sunIntensity;
            [Tooltip("sun elevation above the horizon (the light's X rotation), degrees")] public float sunPitch;
            public Color fogColor;
            public float fogDensity;
            public Color ambientSky, ambientEquator, ambientGround;
        }

        public Light sun;
        public BossDirector director;
        public CoasterTrack track;
        [Tooltip("Looks along the ride, sorted by t (filled by the generator)")] public List<Key> keys = new List<Key>();
        [Tooltip("How much the daylight dims while the train faces an unbeaten boss")] [Range(0f, 0.6f)] public float bossDim = 0.25f;
        [Tooltip("Seconds the light takes to follow the train (hides jumps when the ride restarts)")] public float smoothing = 1.5f;

        /// <summary>Smoothed ride progress the light currently shows (0 .. 1).</summary>
        public float Progress { get; private set; }
        /// <summary>0 = open track, 1 = in front of an unbeaten boss.</summary>
        public float Tension { get; private set; }

        float sunYaw, sunRoll;
        bool inited;

        WFT_VillaDaylight villa;

        internal void LightVilla(Camera view, Renderer room)
        {
            if (villa != null || !view || !room) return;
            Init();
            villa = new WFT_VillaDaylight(view, room, sun);
            if (keys.Count > 0) Apply(Progress, Tension);
        }

        void OnDestroy() { villa?.Release(); }

        void Start()
        {
            Init();
            var room = GameObject.Find("PalaceHouse_Interior");
            var ride = FindAnyObjectByType<DigiPhant.DigiPhantLocomotion>();
            if (room && ride) LightVilla(ride.followCamera ? ride.followCamera : Camera.main, room.GetComponentInChildren<MeshRenderer>());
        }

        /// <summary>Remember the sun's heading (Start does this in play mode).</summary>
        public void Init()
        {
            if (inited) return;
            inited = true;
            if (sun == null) sun = RenderSettings.sun;
            if (sun != null) { Vector3 e = sun.transform.eulerAngles; sunYaw = e.y; sunRoll = e.z; }
        }

        void Update() { Tick(Time.deltaTime); }

        /// <summary>Follow the train for dt seconds (Update calls this every frame).</summary>
        public void Tick(float dt)
        {
            Init();
            if (keys.Count == 0 || track == null || director == null) return;
            float total = track.closedLoop ? track.points.Count * track.spacing : (track.points.Count - 1) * track.spacing;
            float target = total > 0f ? Mathf.Clamp01(director.TrainS / total) : 0f;
            Progress = Mathf.Lerp(Progress, target, 1f - Mathf.Exp(-dt / Mathf.Max(0.05f, smoothing)));
            BossActor boss = director.Current;
            bool facing = boss != null && !boss.IsDefeated && director.TrainS >= boss.stationStart - 8f;
            Tension = Mathf.MoveTowards(Tension, facing ? 1f : 0f, dt * 0.6f);
            Apply(Progress, Tension);
        }

        /// <summary>The look at a ride progress (0 .. 1), blended between the two nearest keys.</summary>
        public Key Evaluate(float progress)
        {
            if (keys.Count == 0) return new Key();
            if (progress <= keys[0].t) return keys[0];
            for (int i = 1; i < keys.Count; i++)
            {
                if (progress > keys[i].t) continue;
                Key a = keys[i - 1], b = keys[i];
                float u = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.t, b.t, progress));
                return new Key
                {
                    t = progress,
                    sunColor = Color.Lerp(a.sunColor, b.sunColor, u),
                    sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, u),
                    sunPitch = Mathf.Lerp(a.sunPitch, b.sunPitch, u),
                    fogColor = Color.Lerp(a.fogColor, b.fogColor, u),
                    fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, u),
                    ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, u),
                    ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, u),
                    ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, u),
                };
            }
            return keys[keys.Count - 1];
        }

        /// <summary>Set the scene light for a ride progress and a boss tension (both 0 .. 1).</summary>
        public void Apply(float progress, float tension)
        {
            Init();
            Key k = Evaluate(progress);
            float dim = 1f - bossDim * Mathf.Clamp01(tension);
            if (sun != null)
            {
                sun.color = k.sunColor;
                sun.intensity = k.sunIntensity * dim;
                sun.transform.rotation = Quaternion.Euler(k.sunPitch, sunYaw, sunRoll);
            }
            RenderSettings.fogColor = k.fogColor;
            RenderSettings.fogDensity = k.fogDensity * (1f + 0.2f * tension);
            float amb = 1f - 0.5f * bossDim * Mathf.Clamp01(tension);     // the ambient dims half as much as the sun
            RenderSettings.ambientSkyColor = Scale(k.ambientSky, amb);
            RenderSettings.ambientEquatorColor = Scale(k.ambientEquator, amb);
            RenderSettings.ambientGroundColor = Scale(k.ambientGround, amb);
            villa?.Apply();
        }

        static Color Scale(Color c, float f) { return new Color(c.r * f, c.g * f, c.b * f, 1f); }
    }
}
