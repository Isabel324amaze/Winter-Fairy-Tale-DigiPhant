using UnityEngine;

namespace DigiPhant
{
// TDF: a real 3D clearing around the fight instead of the painted Clearing backdrop. Everything is cloned from the
// generated environment (same pines, mounds and lampposts as the ride), sits on the fight's private layer 30 and is
// owned by the battle root, so it disappears with the fight. If the scene has none of those props (another scene),
// the old painted backdrop is used.
internal sealed partial class BossBattle
{
    Transform set;
    float setTime;
    readonly System.Collections.Generic.List<(Transform t, float phase)> bulbs = new();

    bool BuildKitchen()
    {
        // Keep the west kitchen floor clear of the stairs, island and track.
        // The generated interior's ground-floor surface is 0.60 m above its origin.
        var kitchen = SceneKit.Clone("PalaceHouse_Interior", transform,
            origin + new Vector3(3.60f, -.60f, -.50f), 0, 1, 30);
        if (!kitchen) return false;
        kitchen.name = "Palace kitchen battle set";
        return true;
    }

    bool BuildSet()
    {
        if (!SceneKit.Template("Pine_Tall") && !SceneKit.Template("Pine_Mid")) return false;
        set = new GameObject("3D clearing").transform;
        set.SetParent(transform, false);
        // Stage space: the camera sits at +Z looking towards -Z; the boss stands right-back of the riders.
        Vector3 P(float x, float z) => origin + new Vector3(x, 0, z);

        // snow floor: a gently rolling disc so the horizon is not a hard line
        var ground = new GameObject("Snow floor", typeof(MeshFilter), typeof(MeshRenderer));
        ground.transform.SetParent(set, false);
        ground.transform.position = origin;
        ground.GetComponent<MeshFilter>().sharedMesh = Own(Floor(70, 48, 28));
        var floor = ground.GetComponent<MeshRenderer>();
        floor.sharedMaterial = SceneKit.Snow();
        floor.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        string[] back = { "Pine_Tall", "Pine_Mid", "Pine_Frost", "Pine_Slender", "Pine_Tall", "Pine_Pink", "Tree_Lavender" };
        int n = 0;
        // three rows of forest behind the fight, thinning towards the middle so the boss reads against open snow
        for (int row = 0; row < 3; row++)
        {
            float z = -11 - row * 7.5f;
            for (float x = -26; x <= 26; x += 3.1f - row * .3f)
            {
                float h = SceneKit.Hash(++n * 7 + row);
                if (row == 0 && Mathf.Abs(x - 1.5f) < 5.5f) continue;            // keep a window behind the boss
                float jitterX = (h - .5f) * 2.2f, jitterZ = (SceneKit.Hash(n * 13) - .5f) * 3.4f;
                string kind = back[Mathf.FloorToInt(SceneKit.Hash(n * 31 + row) * back.Length) % back.Length];
                float scale = (row == 0 ? .78f : 1f) * (.85f + .45f * SceneKit.Hash(n * 17));
                SceneKit.Clone(kind, set, P(x + jitterX, z + jitterZ), h * 360, scale, 30);
            }
        }
        // side groves that frame the shot
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 6; i++)
            {
                float h = SceneKit.Hash(400 + i * 3 + side);
                var p = P(side * (8.5f + 2.6f * i * .6f + 2f * h), -1.5f - i * 1.6f + 2 * h);
                SceneKit.Clone(i % 3 == 0 ? "Pine_Pink" : i % 3 == 1 ? "Pine_Mid" : "Pine_Small", set, p, h * 360, .75f + .3f * h, 30);
            }
        // mounds, rocks and frost grass break up the floor
        for (int i = 0; i < 22; i++)
        {
            float a = SceneKit.Hash(600 + i), b = SceneKit.Hash(700 + i);
            var p = P(-15 + 30 * a, -3 - 9 * b);
            if (Mathf.Abs(p.x - origin.x - 1.2f) < 4.5f && p.z - origin.z > -9) continue;   // keep the arena clear
            string kind = i % 4 == 0 ? "Rock_B" : i % 4 == 1 ? "FrostGrass" : "SnowMound";
            SceneKit.Clone(kind, set, p, a * 360, .6f + .5f * b, 30);
        }
        // two lampposts and a string of warm bulbs across the back, like the fairground in the old painting
        var left = P(-6.2f, -8.4f);
        var right = P(8.8f, -9.6f);
        SceneKit.Clone("Lamppost", set, left, 20, 1f, 30);
        SceneKit.Clone("Lamppost", set, right, -15, 1f, 30);
        var warm = Own(SceneKit.Glow(new Color(1f, .78f, .45f), 2.6f));
        var pink = Own(SceneKit.Glow(new Color(1f, .55f, .70f), 2.2f));
        float top = 3.35f;
        for (int i = 0; i <= 22; i++)
        {
            float u = i / 22f;
            var p = Vector3.Lerp(left, right, u) + Vector3.up * (top - 1.15f * 4 * u * (1 - u));
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(bulb.GetComponent<Collider>());
            bulb.transform.SetParent(set, false);
            bulb.transform.position = p;
            bulb.transform.localScale = Vector3.one * .12f;
            var r = bulb.GetComponent<Renderer>();
            r.sharedMaterial = i % 3 == 1 ? pink : warm;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bulbs.Add((bulb.transform, i * 1.7f));
        }
        // the castle far away over the trees, so the fight still feels like part of the kingdom
        var castle = SceneKit.Clone("FairyCastle", set, P(30, -150), 200, .55f, 30);
        if (castle)
            foreach (var r in castle.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        SceneKit.SetLayer(set.gameObject, 30);
        return true;
    }

    // ---- light for the fight ----
    // The fight covers the whole screen, so for its duration the scene's ambient light is lowered for deeper shading
    // (put back in OnDestroy). The fight camera also runs post-processing so the game's grade, bloom and vignette
    // reach it (a camera added from code has post-processing off by default), and a cool rim light from behind
    // outlines the characters against the snow.
    bool ambientSaved;
    Color savedSky, savedEquator, savedGround;
    float savedAmbient;

    void LightFight()
    {
        var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
        data.renderPostProcessing = true;
        data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var rim = new GameObject("Rim").AddComponent<Light>();
        rim.transform.SetParent(transform);
        rim.cullingMask = 1 << 30;
        rim.type = LightType.Directional;
        rim.intensity = .65f;
        rim.color = new Color(.66f, .72f, 1f);
        rim.transform.rotation = Quaternion.Euler(18, -20, 0);       // from behind the boss, toward the camera
        if (!ambientSaved)
        {
            ambientSaved = true;
            savedSky = RenderSettings.ambientSkyColor; savedEquator = RenderSettings.ambientEquatorColor;
            savedGround = RenderSettings.ambientGroundColor; savedAmbient = RenderSettings.ambientIntensity;
            RenderSettings.ambientSkyColor = savedSky * .78f;
            RenderSettings.ambientEquatorColor = savedEquator * .74f;
            RenderSettings.ambientGroundColor = savedGround * .70f;
        }
    }

    void RestoreAmbient()
    {
        if (!ambientSaved) return;
        ambientSaved = false;
        RenderSettings.ambientSkyColor = savedSky; RenderSettings.ambientEquatorColor = savedEquator;
        RenderSettings.ambientGroundColor = savedGround; RenderSettings.ambientIntensity = savedAmbient;
    }

    void AnimateSet(float t)
    {
        if (!set) return;
        foreach (var (b, phase) in bulbs)
            if (b) b.localScale = Vector3.one * (.10f + .035f * (.5f + .5f * Mathf.Sin(t * 2.1f + phase)));
    }

    // ---- big form -> little friend, inside the fight ----
    GameObject cute;
    Vector3 bigScale, cuteScale, cuteBase;
    readonly System.Collections.Generic.List<GameObject> puffs = new();

    void TransformFrame(float t)
    {
        if (t < transformAt || !actors[0]) return;
        float k = (t - transformAt) / TransformTime;
        if (!cute)
        {
            bigScale = actors[0].transform.localScale;
            if (enemy.cuteForm)
            {
                cute = Instantiate(enemy.cuteForm.gameObject, transform);
                cute.name = "Little friend";
                foreach (var b in cute.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(b);
                cute.SetActive(true);
                cute.transform.localScale = enemy.cuteForm.lossyScale;
                cute.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(cam.transform.position - feet[0], Vector3.up));
                var box = Actual(cute);
                var friendModel = cute.transform.Find(FriendRemodel.ModelName);
                var spec = FriendRemodel.For(enemy.bossId);
                if (World && friendModel && spec != null)
                {
                    // WFT: exactly the size it walks to the train at (the boarding cutscene's walker: CoalBoardingWalk.WalkScale x
                    // the model's walk scale), standing in its Idle pose with its feet where the coal imp stood. (Measuring
                    // the rigged model's box made it about 0.3 m tall.)
                    cute.transform.localScale = Vector3.one * (CoalBoardingWalk.WalkScale * spec.walkScale / spec.seatScale);
                    var anim = friendModel.GetComponent<Animation>();
                    var idle = anim ? anim.GetClip("Idle") : null;
                    if (idle) { idle.SampleAnimation(friendModel.gameObject, 0); anim.Play("Idle"); }
                    cute.transform.position += feet[0] - friendModel.position;
                }
                else
                {
                    if (box.size.y > .01f) cute.transform.localScale *= 1.15f / box.size.y;
                    box = Actual(cute);
                    cute.transform.position += feet[0] - new Vector3(box.center.x, box.min.y, box.center.z);
                }
                cuteScale = cute.transform.localScale;
                cuteBase = cute.transform.position;
                cute.transform.localScale = Vector3.zero;
                if (!World) SceneKit.SetLayer(cute, 30);
            }
            var puff = Soft(new Color(1f, .97f, 1f, .85f));
            for (int i = 0; i < 12; i++) puffs.Add(Quad(puff));
            if (!World) foreach (var p in puffs) p.layer = 30;
            if (World) kitchenFx.Victory();                           // WFT: the stove fire, the smoke and the embers go out
        }
        // the fire squashes and pops away...
        float shrink = S(k / .38f);
        float wobble = Mathf.Sin(k * 40) * (1 - shrink) * .08f;
        actors[0].transform.localScale = bigScale * Mathf.Max(0, 1 - shrink) * (1 + wobble);
        actors[0].SetActive(shrink < .999f);
        // ...in a puff of steam...
        for (int i = 0; i < puffs.Count; i++)
        {
            float u = Mathf.Clamp01((k - .18f - .015f * i) / .7f);
            var o = puffs[i];
            o.SetActive(u > 0 && u < 1);
            if (u <= 0 || u >= 1) continue;
            float a = i * 2.39996f;
            o.transform.position = feet[0] + new Vector3(Mathf.Cos(a) * .9f * u, .5f + 1.4f * u + .3f * Mathf.Sin(a), Mathf.Sin(a) * .5f * u);
            o.transform.rotation = cam.transform.rotation;
            o.transform.localScale = Vector3.one * (.5f + 1.3f * u) * Mathf.Sin(Mathf.PI * u);
        }
        // ...and the little friend bounces out
        if (!cute) return;
        float grow = S((k - .32f) / .42f);
        float bounce = 1 + .22f * Mathf.Sin(Mathf.Clamp01((k - .32f) / .7f) * Mathf.PI * 2.5f) * (1 - Mathf.Clamp01((k - .32f) / .9f));
        cute.transform.localScale = cuteScale * grow * bounce;
        float hop = Mathf.Max(0, Mathf.Sin((t - transformAt) * 5.2f)) * .06f * Mathf.Clamp01(k - .8f);
        cute.transform.position = cuteBase + Vector3.up * hop;
    }

    static Mesh Floor(float radius, int rings, int sectors)
    {
        var verts = new System.Collections.Generic.List<Vector3>();
        var tris = new System.Collections.Generic.List<int>();
        verts.Add(Vector3.zero);
        for (int r = 1; r <= rings; r++)
        {
            float rad = radius * Mathf.Pow(r / (float)rings, 1.6f);
            for (int s = 0; s < sectors * 2; s++)
            {
                float a = s * Mathf.PI / sectors;
                var p = new Vector3(Mathf.Cos(a) * rad, 0, Mathf.Sin(a) * rad);
                float far = Mathf.Clamp01((rad - 9) / 25);
                p.y = far * (.55f * Mathf.PerlinNoise(p.x * .07f + 3, p.z * .07f + 9) + .25f * Mathf.PerlinNoise(p.x * .2f, p.z * .2f)) - .02f;
                verts.Add(p);
            }
        }
        int ring = sectors * 2;
        for (int s = 0; s < ring; s++) { tris.Add(0); tris.Add(1 + (s + 1) % ring); tris.Add(1 + s); }
        for (int r = 1; r < rings; r++)
            for (int s = 0; s < ring; s++)
            {
                int a = 1 + (r - 1) * ring + s, b = 1 + (r - 1) * ring + (s + 1) % ring, c = a + ring, d = b + ring;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        var mesh = new Mesh { name = "Battle snow floor" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
}
