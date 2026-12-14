using UnityEngine;

namespace WinterFairyTale
{
    // Applies only to the hostile form. The station anchor stays fixed for boarding.
    internal sealed class CoalAgitation
    {
        readonly Transform form;
        readonly Vector3 origin;
        readonly Quaternion facing;
        readonly ParticleSystem jet;
        float emberCredit;

        public CoalAgitation(Transform hostileForm)
        {
            form = hostileForm;
            origin = form.localPosition;
            facing = form.localRotation;
            var crack = form.Find("Body/CheekL/Crack");
            if (!crack) return;
            MeshFilter spark = null;
            foreach (var part in form.GetComponentsInChildren<MeshFilter>(true))
                if (part.name == "Spark0") { spark = part; break; }

            if (!spark || !spark.sharedMesh) return;
            var nozzle = new GameObject("Ember jet");
            nozzle.transform.SetParent(crack, false);
            nozzle.transform.localPosition = Vector3.forward * .025f;
            nozzle.transform.localRotation = Quaternion.Euler(-21f, 0, 0);
            jet = nozzle.AddComponent<ParticleSystem>();
            jet.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = jet.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.15f, .30f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.3f);
            main.maxParticles = 64;
            var emission = jet.emission;
            emission.enabled = false;
            var shape = jet.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = .018f;
            shape.angle = 13f;
            var size = jet.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, .02f));
            var renderer = jet.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = spark.sharedMesh;
            renderer.sharedMaterial = crack.GetComponent<MeshRenderer>().sharedMaterials[0];
            // The spark asset has its own authored dimensions; normalize to a 10 cm flamelet.
            main.startSize = .10f / Mathf.Max(.001f, spark.sharedMesh.bounds.size.magnitude);
            jet.Play();
        }

        static float Pulse(float time, float from, float to)
        {
            return Mathf.Sin(Mathf.PI * Mathf.Clamp01((time - from) / (to - from)));
        }

        public void Advance(float time, float dt)
        {
            float angle = 2.65f * time + .53f * Mathf.Sin(3.1f * time);
            form.localPosition = origin + new Vector3(.22f * Mathf.Cos(angle),
                .035f * Mathf.Abs(Mathf.Sin(3 * angle)), .21f * Mathf.Sin(angle));
            form.localRotation = facing * Quaternion.Euler(4 * Mathf.Sin(3 * angle),
                angle * Mathf.Rad2Deg, 4 * Mathf.Cos(3 * angle));
            if (!jet) return;
            if (!jet.isPlaying) jet.Play();
            float t = Mathf.Repeat(time, 3.9f);
            float strength = Mathf.Max(Pulse(t, .08f, .62f), .7f * Pulse(t, .71f, 1f), Pulse(t, 2f, 2.78f));
            emberCredit += strength * dt * 95f;
            int count = Mathf.FloorToInt(emberCredit);
            if (count > 0) { jet.Emit(count); emberCredit -= count; }
        }

        public void Reset()
        {
            form.localPosition = origin;
            form.localRotation = facing;
            emberCredit = 0;
            if (jet) jet.Clear();
        }
    }
}
