using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DigiPhant
{
// TDF: pixel-art fire for the fights. Separate fire piles burn on the snow AROUND the boss (outside its outline,
// never between it and the camera or the riders), each a camera-facing quad drawn by Resources/TDF/PixelFire:
// a classic flame shape snapped to a coarse pixel grid, four hard colour bands and a stepped retro frame rate.
// Each boss burns in its own colour (coal coral, candle gold, giant ice-cyan, spirit girl pastel dream). Smoke is
// round cloud puffs. Falls back to the original RisingFire quads if the shader is missing.
internal sealed partial class BossBattle
{
    sealed class Tongue
    {
        public Transform t;
        public Renderer r;
        public float height, width, radius, angle, phase;
    }
    readonly List<Tongue> tongues = new();
    MaterialPropertyBlock fireBlock;
    const float PixelSize = .045f;                    // metres per fire pixel

    static Color[] FireColours(string id) => id switch
    {
        "coal" => new[] { new Color(.72f, .14f, .12f), new Color(.98f, .38f, .18f), new Color(1f, .66f, .26f), new Color(1f, .93f, .70f) },
        "candle" => new[] { new Color(.86f, .36f, .08f), new Color(1f, .62f, .12f), new Color(1f, .84f, .30f), new Color(1f, .98f, .82f) },
        "ghost" => new[] { new Color(.52f, .30f, .86f), new Color(.86f, .46f, .96f), new Color(1f, .66f, .90f), new Color(1f, .93f, 1f) },
        _ => new[] { new Color(.10f, .40f, .78f), new Color(.22f, .66f, .96f), new Color(.52f, .88f, 1f), new Color(.90f, 1f, 1f) },
    };

    bool BuildToonFire()
    {
        // smooth storybook flames (no pixel grid); the pixel-art shader is only a fallback if StoryFire is missing
        var shader = Resources.Load<Shader>("TDF/StoryFire");
        bool smooth = shader && shader.isSupported;
        if (!smooth) shader = Resources.Load<Shader>("TDF/PixelFire");
        if (!shader || !shader.isSupported) return false;
        var colours = FireColours(enemy.bossId);
        var m = Own(new Material(shader) { name = smooth ? "Battle story fire" : "Battle pixel fire" });
        if (smooth) m.SetFloat("_Pixelate", 0);
        float widen = smooth ? 1.25f : 1f;            // the storybook flame fills about 75 % of its quad's width
        m.SetColor("_C0", colours[0]); m.SetColor("_C1", colours[1]); m.SetColor("_C2", colours[2]); m.SetColor("_C3", colours[3]);
        m.SetFloat("_Fps", 10);
        m.SetFloat("_Glow", 1.45f);                   // a little over 1 so the hottest pixels pick up bloom
        glow.color = colours[1];
        fireBlock = new MaterialPropertyBlock();

        // keep clear of the boss's own outline, of the camera side and of the riders' side
        var body = Actual(actors[0]);
        float clear = Mathf.Clamp(Mathf.Max(body.extents.x, body.extents.z), .45f, 1.5f);
        var toCam = Vector3.ProjectOnPlane(fightLens - feet[0], Vector3.up).normalized;
        var toRiders = Vector3.ProjectOnPlane((feet[1] + feet[2] + feet[3]) / 3 - feet[0], Vector3.up).normalized;
        int n = 0;
        void Pile(float angle, float radius, float height)
        {
            var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            if (Vector3.Dot(dir, toCam) > .45f || Vector3.Dot(dir, toRiders) > .55f) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Pixel fire";
            q.transform.SetParent(transform, false);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            tongues.Add(new Tongue { t = q.transform, r = r, angle = angle, radius = radius, height = height,
                                     width = height * (.82f + .16f * Hash(n + 7)) * widen, phase = Hash(n + 77) * 100 });
            n++;
        }
        for (int i = 0; i < 14; i++)                  // the main ring of campfire-sized piles
            Pile(i * Mathf.PI * 2 / 14 + .2f * Hash(i + 3), clear + .30f + .25f * Hash(i + 30), .85f + .55f * Hash(i + 11));
        for (int i = 0; i < 12; i++)                  // smaller ones further out
            Pile(i * Mathf.PI * 2 / 12 + .26f, clear + .95f + .35f * Hash(i + 60), .45f + .35f * Hash(i + 41));
        return true;
    }

    void UpdateToonFire(float t, float hp, float quench)
    {
        if (tongues.Count == 0) return;
        foreach (var g in tongues)
        {
            var radial = new Vector3(Mathf.Cos(g.angle), 0, Mathf.Sin(g.angle));
            float front = Mathf.Max(0, Vector3.Dot(radial, -heading));
            float f = Mathf.Pow(hp, .64f) * (1 - .80f * quench * front);
            float s = f * (.9f + .15f * Mathf.PerlinNoise(g.phase, Mathf.Floor(t * 10) * .1f));
            bool on = s > .05f;
            g.t.gameObject.SetActive(on);
            if (!on) continue;
            float h = g.height * s, w = g.width * Mathf.Lerp(.6f, 1f, s);
            var pos = feet[0] + radial * g.radius;
            g.t.position = pos + Vector3.up * (h * .5f - .02f);
            var face = Vector3.ProjectOnPlane(g.t.position - cam.transform.position, Vector3.up);
            g.t.rotation = Quaternion.LookRotation(face.sqrMagnitude > .001f ? face : Vector3.forward, Vector3.up);
            g.t.localScale = new Vector3(w, h, 1);
            fireBlock.SetVector("_Pixels", new Vector4(Mathf.Round(w / PixelSize), Mathf.Round(h / PixelSize), 0, 0));
            fireBlock.SetFloat("_Seed", g.phase);
            g.r.SetPropertyBlock(fireBlock);
        }
    }

    // ---- cartoon smoke: round low-poly puffs instead of soft sprites ----
    GameObject Puff(Material m)
    {
        var o = new GameObject("Smoke puff", typeof(MeshFilter), typeof(MeshRenderer));
        o.transform.SetParent(transform, false);
        o.GetComponent<MeshFilter>().sharedMesh = puffMesh ??= Own(PuffMesh());
        var r = o.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return o;
    }
    Mesh puffMesh;

    Material PuffMaterial()
    {
        bool dreamy = enemy.bossId == "ghost";
        var shader = Shader.Find("WinterFairyTale/SoftSatin") ?? Shader.Find("Universal Render Pipeline/Lit");
        var m = Own(new Material(shader) { name = "Battle smoke puff" });
        m.SetColor("_BaseColor", dreamy ? new Color(1f, .86f, .97f) : new Color(.82f, .77f, .88f));
        if (m.HasProperty("_Sheen")) m.SetFloat("_Sheen", .15f);
        return m;
    }

    static Mesh PuffMesh()
    {
        // a soft round cloud ball: icosahedron subdivided twice, smooth normals, a little lumpy, ~0.22 m radius
        float g = (1 + Mathf.Sqrt(5)) / 2;
        var v = new List<Vector3> { new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g),
                                    new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1) };
        var f = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        for (int level = 0; level < 2; level++)
        {
            var mid = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (mid.TryGetValue(key, out int i)) return i;
                v.Add((v[a] + v[b]) * .5f);
                return mid[key] = v.Count - 1;
            }
            var next = new List<int>();
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            f = next;
        }
        for (int i = 0; i < v.Count; i++)
        {
            var d = v[i].normalized;
            float lump = 1 + .10f * Mathf.Sin(d.x * 5.1f + 1) * Mathf.Sin(d.y * 4.3f + 2) + .06f * Mathf.Sin(d.z * 7.7f);
            v[i] = d * .22f * lump;
        }
        // keep the winding facing outward
        for (int i = 0; i < f.Count; i += 3)
        {
            var n = Vector3.Cross(v[f[i + 1]] - v[f[i]], v[f[i + 2]] - v[f[i]]);
            if (Vector3.Dot(n, v[f[i]] + v[f[i + 1]] + v[f[i + 2]]) < 0) (f[i + 1], f[i + 2]) = (f[i + 2], f[i + 1]);
        }
        var mesh = new Mesh { name = "Smoke puff" };
        mesh.SetVertices(v); mesh.SetTriangles(f, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
}
