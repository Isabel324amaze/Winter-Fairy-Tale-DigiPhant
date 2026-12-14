using UnityEngine;

namespace DigiPhant
{
    // Simulate one shared cloth lattice for the sewn panels, edge binding and embroidery.
    [DefaultExecutionOrder(180), DisallowMultipleComponent]
    public sealed class RoyalCapeMotion : MonoBehaviour
    {
        const int Rows = 9, Columns = 17, Count = Rows * Columns;
        const float Step = 1f / 90f;
        readonly Transform[] joints = new Transform[Count];
        readonly Vector3[] rest = new Vector3[Count], target = new Vector3[Count];
        readonly Vector3[] points = new Vector3[Count], previous = new Vector3[Count];
        readonly Vector3[] tailored = new Vector3[Count];
        readonly Vector3[] localFlow = new Vector3[Count];
        readonly Vector3[] forces = new Vector3[Count];
        Transform coach, body, fieldAnchor;
        CoachSeatSurface surface;
        Quaternion lastRotation;
        Vector3 front, seatUp, lateral, frontSurface, cushionSurface;
        float halfWidth;
        MeshFilter cushion, back, frame;
        Vector3 lastPosition;
        float accumulator, wakeDistance, spacing;
        bool initialized;

        void Start()
        {
            coach = transform.parent;
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                if (t.name == "Body") body = t;
                if (!t.name.StartsWith("Cape_")) continue;
                var parts = t.name.Split('_');
                if (parts.Length == 3 && int.TryParse(parts[1], out int row) &&
                    int.TryParse(parts[2], out int col) && row >= 0 && row < Rows && col >= 0 && col < Columns)
                    joints[row * Columns + col] = t;
            }
            if (!coach || !body || System.Array.Exists(joints, t => !t)) { enabled = false; return; }
            float distance = float.PositiveInfinity;
            foreach (var mesh in coach.GetComponentsInChildren<MeshFilter>())
            {
                if (!mesh.name.StartsWith("Row 2 ") || !mesh.name.EndsWith(" cushion")) continue;
                if (mesh.name == "Row 2 Left cushion") fieldAnchor = mesh.transform;
                float d = (mesh.transform.TransformPoint(mesh.sharedMesh.bounds.center) - body.position).sqrMagnitude;
                if (d < distance) { distance = d; cushion = mesh; }
            }
            var geometry = Resources.Load<TextAsset>("RoyalRiderSeatContact");
            if (fieldAnchor && geometry) surface = new CoachSeatSurface(geometry);
            if (cushion)
            {
                string prefix = cushion.name.Replace(" cushion", "");
                foreach (var mesh in coach.GetComponentsInChildren<MeshFilter>())
                {
                    if (mesh.name == prefix + " padded back") back = mesh;
                    if (mesh.name == prefix + " rose back frame") frame = mesh;
                }
            }
            for (int i = 0; i < Count; i++)
            {
                rest[i] = body.InverseTransformPoint(joints[i].position);
                points[i] = previous[i] = joints[i].position;
            }
            spacing = Vector3.Distance(points[8], points[Count - 9]) / (Rows - 1);
            lastRotation = coach.rotation;
            lastPosition = coach.position;
            initialized = true;
        }

        void LateUpdate()
        {
            if (!initialized || Time.deltaTime <= 0) return;
            float dt = Time.deltaTime;
            Vector3 travel = coach.position - lastPosition;
            Quaternion rotation = coach.rotation * Quaternion.Inverse(lastRotation);
            Vector3 origin = lastPosition;
            lastPosition = coach.position;
            lastRotation = coach.rotation;
            UpdateSeat();
            if (surface != null) surface.Follow(fieldAnchor);
            bool reset = dt > .12f || travel.magnitude > 1f + 60f * dt;
            float response = 1f - Mathf.Exp(-12f * dt);
            if (!reset) wakeDistance = Mathf.Repeat(wakeDistance + travel.magnitude, 128f);
            for (int i = 0; i < Count; i++)
            {
                // Air at a moving panel includes coach translation and rotation about its pivot.
                Vector3 attachment = body.TransformPoint(rest[i]);
                if (reset) localFlow[i] = Vector3.zero;
                else if (tailored[i] != Vector3.zero)
                    localFlow[i] = Vector3.Lerp(localFlow[i], (tailored[i] - attachment) / dt, response);
                tailored[i] = attachment;
                target[i] = tailored[i];
                if (back && cushion && i >= Columns)
                {
                    // Preserve a broad crease at the seat, fading smoothly toward the free side hems.
                    float load = ContactLoad(target[i]);
                    float depth = (i / Columns) / (Rows - 1f);
                    float pleat = Mathf.Sin(depth * 14f + (i % Columns) * .43f);
                    target[i] += load * ((.28f + .22f * pleat) * seatUp +
                        (.13f + .13f * pleat) * front + .18f * Mathf.Sin((i % Columns - 8) * .33f) * lateral);
                    Contact(ref target[i]);
                }
                if (reset) points[i] = previous[i] = target[i];
                else
                {
                    points[i] = coach.position + rotation * (points[i] - origin);
                    previous[i] = coach.position + rotation * (previous[i] - origin);
                }
            }
            accumulator += Mathf.Min(dt, .065f);
            while (accumulator >= Step) { Simulate(); accumulator -= Step; }
            for (int i = 0; i < Count; i++) joints[i].position = i < Columns ? target[i] : points[i];
        }

        void Simulate()
        {
            Vector3 crossSeat = (target[Columns - 1] - target[0]).normalized;
            Vector3 up = (target[8] - target[Count - 9]).normalized;
            for (int i = Columns; i < Count; i++)
            {
                int c = i % Columns;
                float depth = (i / Columns) / (Rows - 1f);
                float edge = Mathf.Abs(2f * c / (Columns - 1f) - 1f);
                Vector3 width = points[c == Columns - 1 ? i : i + 1] - points[c == 0 ? i : i - 1];
                Vector3 normal = Vector3.Cross(width, points[i] - points[i - Columns]).normalized;
                Vector3 velocity = (points[i] - previous[i]) / Step;
                // Spatially coherent wake behind the rider. Eddies advect with the train and die away at rest.
                float phase = wakeDistance * (2f * Mathf.PI / 3.2f) - depth * 3.4f + c * .24f;
                float gust = Mathf.Sin(phase) + .32f * Mathf.Sin(phase * 1.5f + c * .19f);
                Vector3 flow = localFlow[i];
                float freeHem = depth * depth * edge;
                flow += flow.magnitude * ((.24f + .24f * freeHem) * gust * crossSeat +
                    (.18f + (.21f + .18f * freeHem) * Mathf.Cos(phase)) * up);
                flow -= velocity;
                float speed = flow.magnitude;
                float incident = Vector3.Dot(flow, normal);
                // Normal pressure changes sign with the exposed face. Tangential drag carries the folds downstream.
                Vector3 aero = .32f * incident * Mathf.Abs(incident) * normal + .075f * speed * flow;
                float exposure = Mathf.Lerp(.35f, 1f, edge) * Mathf.Lerp(.25f, 1f, depth);
                Vector3 recovery = target[i] - points[i];
                float stretch = Mathf.InverseLerp(spacing, spacing * 3.4f, recovery.magnitude);
                forces[i] = Vector3.ClampMagnitude(aero * exposure * (1f + .72f * freeHem), 24f + 19f * freeHem) +
                    Physics.gravity * Mathf.Lerp(.35f, .83f, depth) +
                    recovery * (Mathf.Lerp(55f, 14f, depth * (.5f + .5f * edge)) + Mathf.Lerp(155f, 78f, freeHem) * stretch * stretch);
            }
            for (int i = 0; i < Count; i++)
            {
                if (i < Columns) { points[i] = previous[i] = target[i]; continue; }
                Vector3 next = points[i] + (points[i] - previous[i]) * .968f + Step * Step * forces[i];
                previous[i] = points[i]; points[i] = next;
            }
            for (int pass = 0; pass < 4; pass++)
            {
                for (int i = Columns; i < Count; i++)
                {
                    Link(i, i - Columns, .91f);
                    if (i % Columns != 0) { Link(i, i - 1, .82f); Link(i, i - Columns - 1, .36f); }
                    if (i % Columns != Columns - 1) Link(i, i - Columns + 1, .36f);
                    if (i >= Columns * 2) Link(i, i - Columns * 2, .065f);
                }
                for (int i = Columns; i < Count; i++)
                {
                    // Keep the inner face of the drape outside its tailored body silhouette.
                    Vector3 radial = Vector3.ProjectOnPlane(target[i] - body.position,
                        (target[8] - target[Count - 9]).normalized).normalized;
                    float inward = Vector3.Dot(points[i] - target[i], radial);
                    if (inward < -spacing * .12f) points[i] -= radial * (inward + spacing * .12f);
                    if (back && cushion) Contact(ref points[i]);
                    if (surface != null) ResolveSurface(i, pass == 3);
                }
            }
        }

        void ResolveSurface(int i, bool applyFriction)
        {
            Vector3 before = points[i];
            surface.SupportHem(ref points[i], spacing * .79f);
            // A support correction carries no bounce velocity into the next integration step.
            previous[i] += points[i] - before;
            float distance = surface.Distance(points[i], out Vector3 normal);
            // Reserve clearance for the curved fabric and embroidered piping between lattice joints.
            float clearance = spacing * .83f;
            if (distance >= clearance || normal.sqrMagnitude < .5f) return;
            Vector3 movement = points[i] - previous[i];
            float correction = clearance - distance;
            points[i] += correction * normal;
            Vector3 slide = Vector3.ProjectOnPlane(movement, normal);
            if (applyFriction && slide.sqrMagnitude > 1e-10f)
                slide *= Mathf.Max(0f, 1f - .30f * correction / slide.magnitude);
            previous[i] = points[i] - slide - normal * Mathf.Max(0, Vector3.Dot(movement, normal));
        }

        void Link(int a, int b, float stiffness)
        {
            Vector3 delta = points[b] - points[a];
            float length = delta.magnitude;
            if (length < .00001f) return;
            // Contact can shorten the distance between anchors without shortening the fabric.
            float span = Mathf.Lerp(Vector3.Distance(target[a], target[b]),
                Vector3.Distance(tailored[a], tailored[b]), .65f);
            if (length < span) stiffness *= .63f; // Woven cloth buckles readily in compression.
            Vector3 correction = delta * ((length - span) / length * stiffness);
            if (b < Columns) points[a] += correction;
            else { points[a] += correction * .5f; points[b] -= correction * .5f; }
        }

        void UpdateSeat()
        {
            if (!back || !cushion) return;
            Vector3 center = back.transform.TransformPoint(back.sharedMesh.bounds.center);
            Vector3 bottom = cushion.transform.TransformPoint(cushion.sharedMesh.bounds.center);
            // The signed support planes stay on the passenger side even through a bank or inversion.
            seatUp = FaceNormal(cushion, body.position - bottom, out cushionSurface, true);
            front = FaceNormal(back, Vector3.ProjectOnPlane(bottom - center, seatUp), out frontSurface, false);
            lateral = Vector3.Cross(seatUp, front).normalized;
            halfWidth = Mathf.Abs(Vector3.Dot(back.transform.TransformVector(Vector3.right * back.sharedMesh.bounds.extents.x), lateral));
        }

        static Vector3 FaceNormal(MeshFilter part, Vector3 toward, out Vector3 face, bool thinAxis)
        {
            var t = part.transform;
            var box = part.sharedMesh.bounds;
            Vector3 bestVector = Vector3.zero;
            float best = float.NegativeInfinity;
            for (int a = 0; a < 3; a++)
            {
                Vector3 local = Vector3.zero;
                local[a] = box.extents[a];
                Vector3 edge = t.TransformVector(local);
                float dot = Vector3.Dot(edge.normalized, toward.normalized);
                float score = thinAxis ? -edge.magnitude : Mathf.Abs(dot);
                if (score <= best) continue;
                best = score;
                bestVector = edge * Mathf.Sign(dot);
            }
            face = t.TransformPoint(box.center) + bestVector;
            return bestVector.normalized;
        }

        float ContactLoad(Vector3 p) =>
            Mathf.Max(0, spacing * .46f - Vector3.Dot(p - frontSurface, front));

        void Contact(ref Vector3 p)
        {
            float side = Mathf.Abs(Vector3.Dot(p - frontSurface, lateral));
            float support = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(halfWidth + spacing, halfWidth + 3f * spacing, side));
            p += front * (ContactLoad(p) * support);
            float below = spacing * .5f - Vector3.Dot(p - cushionSurface, seatUp);
            if (below > 0) p += seatUp * below;
        }
    }
}
