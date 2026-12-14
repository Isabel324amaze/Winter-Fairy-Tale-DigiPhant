using System.Collections.Generic;
using RoyalRiderModeling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WinterFairyTale;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcaseMaze : ShowcaseChallenge
    {
        // Obstructions mark trail ends physically. Open branches can loop back into the route.
        static readonly string[] DefaultRows =
        {
            "######S######",
            "####L#.######",
            "##.....######",
            "##.#..1..####",
            "#R...#C#.##C#",
            "####.###...##",
            "####..2..#.##",
            "######......#",
            "###C.#.###..#",
            "####...##R3.#",
            "#######C....#",
            "##.5..#L.####",
            "##.L....4C###",
            "#R.#..##.####",
            "##.F#....####",
            "###...#######",
            "#####E#######",
        };
        static readonly Vector2Int CrateCrossing = new(6,4), TimberCrossing = new(3,12);
        static readonly Vector2Int[] Directions =
        {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };

        readonly string[] rows;
        readonly float cell, eyeHeight;
        readonly bool prototype;
        readonly MistwoodBanks banks;
        readonly bool world;   // WFT: the maze stands in the real scene (ShowcaseStageLayout.playInWorld)
        readonly Vector2Int start, goal;
        readonly Transform fire, boardingMarker, elephant;
        readonly EndingSequence.ElephantRig rig;
        readonly Light firelight, fireOnTrail;
        readonly Transform glow;
        readonly Material glowMaterial, forestMist;
        readonly List<Bounds> cameraTrees = new();
        Material driftingBanks;
        Vector3 trailingClearing;
        Material[] canopy;
        readonly Collider[] contacts = new Collider[24];
        readonly Transform[] wisps = new Transform[8];
        readonly Material[] mistMaterials = new Material[8];
        readonly List<Light> daylight = new();
        RideLightDirector rideLighting;
        MistZoneFog rideMist;
        readonly List<ParticleSystemRenderer> rideMistBanks = new();
        CameraClearFlags previousClearFlags;
        Color previousBackground;
        (AmbientMode mode, Color sky, Color equator, Color ground, float intensity, Light sun) previousLight;
        readonly Queue<Vector3> guide = new();
        readonly Queue<Vector2Int> beacons = new();
        readonly Queue<Vector3> flight = new();
        readonly List<(Vector2 a, Vector2 span, float inverseLength)> trail = new();
        Vector2Int beacon;
        const float InputGrace = .42f;
        float forwardUntil = -1f, rightUntil = -1f, leftUntil = -1f;
        readonly Texture2D ember, bearingArrow;
        const float WalkSpeed = 2.65f, TurnSpeed = 92f;
        readonly (bool enabled, FogMode mode, Color colour, float density) previousFog;
        Vector3 group, from, destination, fireGround, lens, lensVelocity;

        float cameraYaw, cameraOffset, cameraBoom, boomVelocity;
        float yaw, turnFrom, turnTo, turnTime, walkTime, travelTime, walked;
        float guideTime = -1, blockedUntil;
        bool guiding, showForestPickup;
        readonly StoryFlowGlue forestFlow;
        Vector3 entryStep;
        const float EntryDuration = 3.2f;
        protected override float IntroLength => world ? EntryDuration : base.IntroLength;

        internal ShowcaseMaze(BossBattle host, Transform stage, ShowcaseStageLayout layout) : base(host, stage, layout)
        {
            bool custom = layout && Valid(layout.mazeRows);
            prototype = !custom;
            world = custom && layout.playInWorld && layout.groundHeights != null && layout.groundRes > 1;
            rows = custom ? layout.mazeRows : DefaultRows;
            cell = custom ? Mathf.Clamp(layout.mazeCellSize, .75f, 6.0f) : 3.45f;
            eyeHeight = layout && layout.mazeEyeHeight > 0 ? layout.mazeEyeHeight : .99f;
            ember = GuideTexture(false);
            bearingArrow = GuideTexture(true);
            start = Find(rows, 'S');
            goal = Find(rows, 'F');
            group = from = destination = Cell(start);
            if (world && layout.treeBlockedRoutes) banks = new MistwoodBanks(rows, cell);
            BuildWalkableTrails();
            if (!custom) BuildPrototype();
            if (world) BuildPackedSnow();

            // Numbered clearings are authored destinations. A legacy map uses spaced stops on its route.
            for (char mark = '1'; mark <= '9'; mark++)
            {
                var point = Find(rows, mark);
                if (point.x < 0 || Route(rows, start, point) == null) continue;
                beacons.Enqueue(point);
            }
            if (beacons.Count == 0)
            {
                var pathToFire = Route(rows, start, goal);
                int stride = Mathf.Max(3, Mathf.RoundToInt(10f / cell));
                for (int i = stride - 1; i < pathToFire.Count - stride / 2; i += stride)
                    beacons.Enqueue(pathToFire[i]);
            }
            beacons.Enqueue(goal);
            beacon = beacons.Dequeue();
            fireGround = Cell(beacon);
            if (world)
            {
                var entryPath = Route(rows, start, beacon);
                if (entryPath != null && entryPath.Count > 0)
                {
                    var delta = Cell(entryPath[0]) - group;
                    delta.y = 0;
                    entryStep = delta.normalized * Mathf.Min(delta.magnitude * .65f, 2.1f);
                    yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                }
            }
            fire = new GameObject("Campfire guide").transform;
            fire.SetParent(stage, false);
            fire.localPosition = fireGround + Vector3.up * 1.11f;
            var wispShader = Resources.Load<Shader>("BossBattle/CampfireGlow");
            glowMaterial = host.Own(new Material(wispShader));
            glow = Shape("Weightless campfire light", PrimitiveType.Quad, fire, Vector3.zero,
                new Vector3(1.83f, 2.02f, 1), glowMaterial);
            for (int i = 0; i < wisps.Length; i++)
            {
                var material = mistMaterials[i] = host.Own(new Material(wispShader));
                material.SetFloat("_Smoke", 1f);
                material.SetFloat("_Phase", i * 3.41f);
                wisps[i] = Shape("Smoke curled around the light", PrimitiveType.Quad, fire,
                    Vector3.zero, Vector3.one, material);
            }
            firelight = new GameObject("Campfire light").AddComponent<Light>();
            firelight.transform.SetParent(fire, false);
            firelight.transform.localPosition = Vector3.up * .09f;
            firelight.type = LightType.Point;
            firelight.color = world ? new Color(1f, .72f, .43f) : new Color(1f, .39f, .14f);
            firelight.range = world ? 5.3f : 8.5f;
            firelight.intensity = 6.8f;
            fireOnTrail = new GameObject("Campfire light on snow").AddComponent<Light>();
            fireOnTrail.transform.SetParent(fire, false);
            fireOnTrail.transform.localPosition = Vector3.up * .24f;
            fireOnTrail.type = LightType.Spot;
            fireOnTrail.color = world ? new Color(1f, .78f, .53f) : new Color(1f, .59f, .26f);
            fireOnTrail.range = world ? 4.4f : 9.2f;
            fireOnTrail.innerSpotAngle = 54f;
            fireOnTrail.spotAngle = 98f;
            fireOnTrail.intensity = 8.4f;
            var standing = Object.FindAnyObjectByType<EndingSequence>();
            elephant = Model(standing ? standing.standingElephantPrefab : null, "Phanny following the Campfire",
                stage, group, 1.38f);
            if (elephant.childCount != 0) rig = new EndingSequence.ElephantRig(elephant.GetChild(0));

            CreateSearchers();

            var exit = Find(rows, 'E');
            var finish = Cell(goal);
            if (exit.x >= 0 && Route(rows, goal, exit) is List<Vector2Int> path)
            {
                foreach (var point in path) guide.Enqueue(Cell(point));
                finish = Cell(exit);
            }
            // The station film owns the final approach and boarding. In scenes without
            // that film the playable guide takes the party all the way onto the platform.
            var flow = world ? Object.FindAnyObjectByType<StoryFlowGlue>() : null;
            if (flow && flow.WillPlayForestBoarding)
            {
                forestFlow=flow;
                flow.ParkTrainForForestWalk();
                WFT_CutscenePlayer.Preload("Cut4_Forest");
                showForestPickup = true;
            }
            if (layout && layout.guideWaypoints != null && !(flow && flow.WillPlayForestBoarding))
                foreach (var point in layout.guideWaypoints)
                    if (point) guide.Enqueue(finish = stage.InverseTransformPoint(point.position));
            if (!custom)
                guide.Enqueue(finish = Surface(finish + Vector3.forward * (cell * 1.20f)));
            boardingMarker = Shape("Boarding point", PrimitiveType.Cylinder, stage, finish + Vector3.up * .055f,
                new Vector3(1.6f, .026f, 1.6f), Material(new Color(.99f, .70f, .25f), true));
            boardingMarker.gameObject.SetActive(false);
            host.cam.fieldOfView = world ? 59f : 56f;
            if (world) host.cam.farClipPlane = Mathf.Min(host.cam.farClipPlane, 52f);
            host.cam.nearClipPlane = .07f;
            if (prototype)
            {
                host.cam.cullingMask = 1 << 30;
                host.cam.clearFlags = CameraClearFlags.SolidColor;
                host.cam.backgroundColor = new Color(.040f, .062f, .107f);
            }
            if (prototype || world) SetForestLighting();
            previousFog = (RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogColor, RenderSettings.fogDensity);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.066f, .096f, .149f);
            // A light distance haze leaves nearby branches and both lost walkers legible.
            // The two denser stretches are sampled in world space by the forest materials.
            RenderSettings.fogDensity = .052f;
            if (world)
            {
                // WFT: the real misty forest keeps the scene's lilac dusk (the stage's moonlit navy would turn the
                // pastel world black); the canopy of the built forest gets the walker's clearing
                RenderSettings.fogColor = new Color(.35f, .40f, .50f);
                RenderSettings.fogDensity = .021f;
                previousClearFlags = host.cam.clearFlags;
                previousBackground = host.cam.backgroundColor;
                host.cam.clearFlags = CameraClearFlags.SolidColor;
                host.cam.backgroundColor = RenderSettings.fogColor;
                if (banks != null) CacheCameraTrees();
                if (layout.canopyMaterials != null && layout.canopyMaterials.Length > 0) canopy = layout.canopyMaterials;
            }
            var fogShader = Resources.Load<Shader>("BossBattle/ForestMist");
            if (fogShader && fogShader.isSupported)
            {
                host.cam.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
                forestMist = host.Own(new Material(fogShader));
                if (world) WorldMistColours(forestMist);
                ConfigureFogPockets();
                var veil = Shape("Drifting forest mist", PrimitiveType.Quad, host.cam.transform,
                    Vector3.forward * .5f, Vector3.one, forestMist);
                veil.GetComponent<Renderer>().receiveShadows = false;
                host.cam.farClipPlane = prototype ? 34f : host.cam.farClipPlane;
                trailingClearing = group;
                UpdateMist(0);
            }
            FrameFollow(0);
            AnimateFire();
        }

        void BuildPrototype()
        {
            var snow = Material(new Color(.13f, .17f, .27f));
            var needles = Material(new Color(.065f, .19f, .14f));
            var snowOnTrees = Material(new Color(.32f, .40f, .47f));
            var wood = Material(new Color(.22f, .14f, .14f));
            var endGrain = Material(new Color(.49f, .31f, .20f));
            var stone = Material(new Color(.24f, .28f, .37f));
            var glow = Material(new Color(1f, .55f, .19f), true);
            foreach (var matte in new[] { snow, needles, snowOnTrees, wood, endGrain, stone })
                matte.SetFloat("_Smoothness", .16f);
            var firs = new Mesh[5];
            var youngFirs = new Mesh[5];
            for (int i = 0; i < firs.Length; i++) firs[i] = host.Own(new ShowcaseFir().Build(116 + i * 37, birch: i == 3));
            for (int i = 0; i < youngFirs.Length; i++) youngFirs[i] = host.Own(new ShowcaseFir().Build(730 + i * 41, true, i == 4));
            var source = new[] { wood, needles, snowOnTrees };
            var shader = Resources.Load<Shader>("BossBattle/ForestCanopy");
            canopy = new Material[source.Length];
            for (int i=0; i<source.Length; i++)
            {
                canopy[i]=host.Own(new Material(shader){enableInstancing=true});
                canopy[i].SetColor("_BaseColor", source[i].color);
            }
            var spray = Resources.Load<Texture2D>("BossBattle/FrostedSpruce");
            canopy[1].SetTexture("_Needles", spray);
            canopy[1].SetColor("_BaseColor", Color.white);
            canopy[1].SetFloat("_Cutout", .29f);
            canopy[1].SetFloat("_Cull", 0f);
            GroundMesh(snow);

            for (int z = 0; z < rows.Length; z++)
                for (int x = 0; x < rows[z].Length; x++)
                {
                    var grid = new Vector2Int(x, z);
                    var p = Cell(grid);
                    if (Open(rows, grid)) continue;
                    char tile = rows[z][x];
                    if (tile != '#')
                    {
                        BuildObstacle(grid, p, tile, wood, endGrain, stone, snowOnTrees);
                        continue;
                    }

                    int seed = x * 73 + z * 47;
                    float variant = SceneKit.Hash(seed + 5);
                    var treePoint = Surface(p + new Vector3(.43f * (variant - .5f), 0, .35f * (SceneKit.Hash(seed + 9) - .5f)));
                    if (InCrossing(treePoint) || TrailDistance(XZ(treePoint)) < 1.48f) continue;
                    PlantFir(treePoint, variant * 360f, 1.24f + variant * .38f, .98f + variant * .48f,
                        firs[seed % firs.Length], canopy, true);
                    if (variant < .62f)
                        Shape("Drift at spruce roots", PrimitiveType.Sphere, stage,
                            Surface(p + new Vector3(.43f, 0, -.29f)) + Vector3.up * .12f,
                            new Vector3(1.24f, .39f + variant * .35f, .84f), snowOnTrees);
                    if (variant > .65f)
                    {
                        var rock = Shape("Forest rock", PrimitiveType.Sphere, stage, Surface(p + new Vector3(.55f, 0, -.57f)),
                            new Vector3(.84f, .55f, .68f), stone);
                        rock.localRotation = Quaternion.Euler(12, variant * 360f, 18);
                        rock.gameObject.AddComponent<SphereCollider>();
                    }
                }

            var gate = Cell(Find(rows, 'E')) + Vector3.forward * (cell * 1.2f);
            // Plant younger trees between the large trunks, with an extra belt outside the playable clearing.
            var random = new System.Random(11628);
            for (int z = -2; z < rows.Length + 2; z++)
                for (int x = -2; x < rows[0].Length + 2; x++)
                    for (int n = 0; n < 2; n++)
                    {
                        var p = Cell(new Vector2Int(x, z));
                        float v = (float)random.NextDouble();
                        var offset = new Vector3((float)random.NextDouble() - .5f, 0, (float)random.NextDouble() - .5f);
                        p = Surface(p + offset * cell);
                        Vector3 atStation = p - gate;
                        if (TrailDistance(XZ(p)) < 1.62f || (Mathf.Abs(atStation.x) < 4.9f && atStation.z > -1.8f && atStation.z < 7.4f)) continue;
                        float scale = .52f + v * .84f;
                        PlantFir(p, (float)random.NextDouble() * 360f, scale, scale * (1f + .21f*v),
                            youngFirs[random.Next(youngFirs.Length)], canopy, false);
                    }
            for (int side = -1; side <= 1; side += 2)
                Lantern(Surface(gate + Vector3.right * (side * 1.03f)), wood, glow, 1.52f);
            // Keep the station in the woods even beyond the playable northern boundary.
            for (int i=0; i<33; i++)
            {
                float n=SceneKit.Hash(451+i*17);
                var offset = new Vector3((i%11-5)*1.86f+n-.5f,0,6.9f+(i/11)*2.1f+1.42f*n);
                PlantFir(Surface(gate+offset),n*360f,.98f+n*.40f,1.02f+n*.52f,firs[i%5],canopy,true);
            }
            BuildForestHalt(gate, wood, snowOnTrees, glow);
            CreateDriftingBanks();
            PlantStumps(wood, endGrain, snowOnTrees);
            Physics.SyncTransforms();
        }

        void PlantFir(Vector3 p, float yawDegrees, float width, float height, Mesh mesh, Material[] materials, bool mature)
        {
            if (InCrossing(p)) return;
            var entry = Cell(start);
            Vector2 offset = XZ(p - entry);
            if (offset.y < .4f && offset.y > -5.4f && Mathf.Abs(offset.x + .5f) < 2.2f*width)
                return;
            var tree = new GameObject(mature ? "Frosted spruce" : "Forest understory spruce", typeof(MeshFilter), typeof(MeshRenderer));
            tree.layer = 30;
            tree.transform.SetParent(stage, false);
            tree.transform.SetLocalPositionAndRotation(p, Quaternion.Euler(0, yawDegrees, 0));
            tree.transform.localScale = new Vector3(width, height, width);
            tree.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = tree.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = mature ? ShadowCastingMode.On : ShadowCastingMode.Off;
            var trunk = tree.AddComponent<CapsuleCollider>();
            trunk.radius = mature ? .46f : .32f;
            trunk.height = 3.2f;
            trunk.center = Vector3.up * 1.6f;
        }

        bool InCrossing(Vector3 p)
        {
            // Reserve the approach and snowy shoulders so a trunk can't hide the barrier or close a detour.
            bool Inside(Vector2Int crossing)
            {
                Vector3 delta = p - Cell(crossing);
                return Mathf.Abs(delta.x)<5.15f && Mathf.Abs(delta.z)<4.15f;
            }
            return Inside(CrateCrossing) || Inside(TimberCrossing);
        }

        void BuildObstacle(Vector2Int grid, Vector3 position, char tile, Material wood,
            Material grain, Material stone, Material snow)
        {
            var barrier = new GameObject(tile == 'L' ? "Fallen spruce across the trail" :
                tile == 'C' ? "Snow-buried crates" : "Boulders at the fork").transform;
            barrier.gameObject.layer = 30;
            barrier.SetParent(stage, false);
            barrier.localPosition = position;
            barrier.localScale = new Vector3(1.30f, 1.17f, 1.20f);
            foreach (var direction in Directions)
                if (Open(rows, grid + direction))
                {
                    barrier.localRotation = Quaternion.LookRotation(new Vector3(direction.x, 0, direction.y));
                    break;
                }

            bool crossing = grid == CrateCrossing || grid == TimberCrossing;
            if (crossing)
            {
                // Both direct approaches run north. Lay the whole obstruction across the snow.
                barrier.localRotation = Quaternion.Euler(0, grid == TimberCrossing ? -4f : 3f, 0);
                if (tile == 'L') barrier.localScale = new Vector3(2.32f,1.47f,1.45f);
            }
            var collider = barrier.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, .37f, crossing && tile == 'C' ? -.05f : 0f);
            collider.size = new Vector3(crossing && tile=='C' ? 3.60f : 2.14f, .92f, tile=='L' ? .80f : 1.05f);
            if (tile == 'L')
            {
                var cut = Quaternion.Euler(0f, 0f, 86f);
                Shape("Bark", PrimitiveType.Cylinder, barrier, new Vector3(0, .35f, 0),
                    new Vector3(.51f, 1.06f, .51f), wood).localRotation = cut;
                for (int side = -1; side <= 1; side += 2)
                {
                    var cap = new Vector3(side * 1.048f, .35f - .073f * side, 0);
                    Shape("Exposed end grain", PrimitiveType.Cylinder, barrier, cap,
                        new Vector3(.442f, .022f, .442f), grain).localRotation = cut;
                    Shape("Growth rings", PrimitiveType.Cylinder, barrier, cap + Vector3.right * (.024f * side),
                        new Vector3(.21f, .011f, .21f), wood).localRotation = cut;
                }
                if (crossing)
                    for (int k=0;k<3;k++)
                    {
                        var snag=Shape("Snapped limb",PrimitiveType.Cylinder,barrier,
                            new Vector3(-.69f+k*.61f,.59f,.03f),new Vector3(.067f,.22f,.088f),wood);
                        snag.localRotation=Quaternion.Euler(32f,k*39f,24f-20f*k);
                    }
                Shape("Scattered snow on the log", PrimitiveType.Sphere, barrier, new Vector3(.06f, .58f, .04f),
                    new Vector3(1.72f, .20f, .40f), snow);
            }
            else if (tile == 'C')
            {
                int count = crossing ? 4 : 2;
                for (int i = 0; i < count; i++)
                {
                    var crate = new GameObject("Wooden crate").transform;
                    crate.SetParent(barrier, false);
                    crate.localPosition = new Vector3((i-(count-1)*.5f)*.88f, -.03f+.052f*(i%2), -.09f*(i%2));
                    crate.localRotation = Quaternion.Euler(0, -8f+15f*(i%2), 2f-4f*(i%2));
                    Shape("Plank sides", PrimitiveType.Cube, crate, new Vector3(0, .32f, 0),
                        new Vector3(.82f, .69f, .75f), wood);
                    foreach (float offset in new[] { -.24f, .24f })
                        Shape("Crate brace", PrimitiveType.Cube, crate, new Vector3(offset, .32f, -.385f),
                            new Vector3(.10f, .70f, .045f), grain);
                    for(int face=-1;face<=1;face+=2)
                        Shape("Diagonal packing slat",PrimitiveType.Cube,crate,
                            new Vector3(0,.32f,face*.407f),new Vector3(.078f,.89f,.038f),grain)
                            .localRotation=Quaternion.Euler(0,0,45f);
                    Shape("Snow on wooden lid", PrimitiveType.Sphere, crate, new Vector3(0, .68f, 0),
                        new Vector3(.72f, .19f, .66f), snow);
                }
            }
            else
            {
                for (int i = 0; i < 3; i++)
                {
                    var foot = new Vector3((i - 1) * .56f, .22f + .11f * (i % 2), i == 1 ? .05f : -.19f);
                    var rock = new GameObject("Weathered granite", typeof(MeshFilter), typeof(MeshRenderer));
                    rock.layer = 30;
                    rock.transform.SetParent(barrier,false);
                    rock.transform.localPosition = foot - Vector3.up*.20f;
                    rock.transform.localRotation = Quaternion.Euler(0, i*53f, 0);
                    rock.transform.localScale = new Vector3(1.09f,.63f+.19f*(i%2),.87f);
                    rock.GetComponent<MeshFilter>().sharedMesh = BoulderMesh(grid.x*11 + grid.y*71 + i*19);
                    rock.GetComponent<MeshRenderer>().sharedMaterials = new[]{stone,snow};
                }
            }
        }

        Mesh BoulderMesh(int seed)
        {
            // The snow uses the upper facets of the same stone surface.
            const int sides=9, rings=4;
            var vertices=new Vector3[sides*rings+1];
            var granite=new List<int>();
            var frost=new List<int>();
            for(int i=0; i<sides; i++)
            {
                float angle=(i+.22f*SceneKit.Hash(seed+i))*Mathf.PI*2f/sides;
                float width=.43f+.14f*SceneKit.Hash(seed+37*i);
                for(int r=0; r<rings; r++)
                {
                    float radius=width*(r==0?.81f:r==1?1f:r==2?.86f:.51f);
                    float y=(r==0?-.19f:r==1?.28f:r==2?.64f:.85f)+.12f*SceneKit.Hash(seed+i*31+r);
                    vertices[r*sides+i]=new Vector3(Mathf.Cos(angle)*radius+.11f*y,y,Mathf.Sin(angle)*radius-.08f*y);
                }
            }
            vertices[vertices.Length-1]=new Vector3(.06f,.99f,-.05f);
            for(int i=0; i<sides; i++)
            {
                int next=(i+1)%sides;
                for(int r=0; r<rings-1; r++)
                {
                    int a=r*sides+i, b=r*sides+next;
                    var faces=r==2 && SceneKit.Hash(seed+i*13)>.28f ? frost : granite;
                    faces.Add(a); faces.Add(a+sides); faces.Add(b);
                    faces.Add(b); faces.Add(a+sides); faces.Add(b+sides);
                }
                frost.Add(3*sides+i); frost.Add(vertices.Length-1); frost.Add(3*sides+next);
            }
            var mesh=host.Own(new Mesh {name="Snow on fractured granite",vertices=vertices,subMeshCount=2});
            mesh.SetTriangles(granite,0);
            mesh.SetTriangles(frost,1);
            mesh.RecalculateNormals();
            return mesh;
        }

        void SetForestLighting()
        {
            previousLight = (RenderSettings.ambientMode, RenderSettings.ambientSkyColor,
                RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor,
                RenderSettings.ambientIntensity, RenderSettings.sun);
            rideLighting = Object.FindAnyObjectByType<RideLightDirector>();
            if (rideLighting && rideLighting.enabled) rideLighting.enabled = false;
            else rideLighting = null;
            if (world)
            {
                // The rail camera has its own per-camera sunlight and white particle fog.
                // While on foot the depth-tested drifting mist supplies those banks.
                foreach (var zone in Object.FindObjectsByType<MistZoneFog>())
                {
                    if (!zone.enabled || zone.gameObject.scene != stage.gameObject.scene ||
                        zone.Amount(stage.position) <= 0f) continue;
                    rideMist = zone;
                    zone.enabled = false;
                    foreach (var bank in zone.GetComponentsInChildren<ParticleSystemRenderer>())
                        if (bank.enabled) { rideMistBanks.Add(bank); bank.enabled = false; }
                    break;
                }
            }
            foreach (var light in Object.FindObjectsByType<Light>())
            {
                if (!light.enabled || light.transform.IsChildOf(stage)) continue;
                if (world && (light.type != LightType.Directional || light.gameObject.scene != stage.gameObject.scene)) continue;
                daylight.Add(light);
                light.enabled = false;
            }
            if (world)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(.63f, .69f, .79f);
                RenderSettings.ambientEquatorColor = new Color(.47f, .52f, .62f);
                RenderSettings.ambientGroundColor = new Color(.40f, .45f, .53f);
                RenderSettings.ambientIntensity = 1f;
            }
            else
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.224f, .278f, .39f);
                RenderSettings.ambientIntensity = .59f;
            }
            var moon = new GameObject("Blue forest moonlight").AddComponent<Light>();
            moon.transform.SetParent(stage, false);
            moon.transform.localRotation = world ? Quaternion.Euler(43f, 33f, 0) : Quaternion.Euler(34f, 59f, 0);
            moon.type = LightType.Directional;
            moon.color = world ? new Color(.84f, .90f, 1f) : new Color(.54f, .69f, 1f);
            moon.intensity = world ? 1.05f : .61f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = world ? .42f : .66f;
            moon.cullingMask = world ? ~0 : 1 << 30;
            RenderSettings.sun = moon;
        }

        void Lantern(Vector3 p, Material wood, Material glow, float height)
        {
            var post = Shape("Lantern post", PrimitiveType.Cylinder, stage, p + Vector3.up * height * .5f,
                new Vector3(.11f, height * .5f, .11f), wood);
            post.gameObject.AddComponent<CapsuleCollider>();
            var lamp = Shape("Warm lantern", PrimitiveType.Sphere, stage, p + Vector3.up * (height + .10f),
                new Vector3(.28f, .29f, .28f), glow);
            Shape("Lantern cap", PrimitiveType.Cylinder, stage, p + Vector3.up * (height + .25f),
                new Vector3(.34f, .042f, .34f), wood);
            var light = lamp.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = height > 1f ? 4.8f : 2.9f;
            light.intensity = 2.3f;
            light.color = new Color(1f, .56f, .26f);
        }

        float[,] snowHeights;
        float GroundHalfWidth => (Mathf.Max(rows.Length, rows[0].Length) * .5f + 2.4f) * cell;

        void GroundMesh(Material material)
        {
            int resolution = Mathf.Max(rows.Length, rows[0].Length) * 4 + 1;
            float half = GroundHalfWidth;
            var vertices = new Vector3[resolution * resolution];
            snowHeights = new float[resolution,resolution];
            var uv = new Vector2[vertices.Length];
            var indices = new int[(resolution - 1) * (resolution - 1) * 6];
            int index = 0;
            for (int z = 0; z < resolution; z++)
                for (int x = 0; x < resolution; x++)
                {
                    int v = z * resolution + x;
                    vertices[v] = Surface(new Vector3((2f * x / (resolution - 1) - 1f) * half, 0,
                        (2f * z / (resolution - 1) - 1f) * half));
                    snowHeights[x,z] = vertices[v].y;
                    uv[v] = new Vector2(x, z) / (resolution - 1f);
                    if (x == resolution - 1 || z == resolution - 1) continue;
                    indices[index++] = v;
                    indices[index++] = v + resolution;
                    indices[index++] = v + 1;
                    indices[index++] = v + 1;
                    indices[index++] = v + resolution;
                    indices[index++] = v + resolution + 1;
                }
            var ground = new GameObject("Footworn forest trails", typeof(MeshFilter), typeof(MeshRenderer));
            ground.layer = 30;
            ground.transform.SetParent(stage, false);
            var mesh = host.Own(new Mesh { vertices = vertices, triangles = indices, uv = uv });
            mesh.RecalculateNormals();
            ground.GetComponent<MeshFilter>().sharedMesh = mesh;
            material.color = Color.white;
            material.mainTexture = TrailTexture();
            ground.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        Texture2D TrailTexture()
        {
            const int size = 768;
            float half = GroundHalfWidth;
            float pixelsPerMetre = (size-1) / (2f*half);
            var distances = new float[size*size];
            System.Array.Fill(distances, 5f);
            // Rasterise only each segment's bounds. Shared distances make a single smooth fork at junctions.
            // Show traces at the trailheads only. The internal walk graph still leaves the snow traversable.
            Vector2 entry = XZ(Cell(start)), exit = XZ(Cell(Find(rows, 'E')));
            foreach (var edge in trail)
            {
                Vector2 middle = edge.a + edge.span * .5f;
                if (Vector2.Distance(middle, entry) > 5.8f && Vector2.Distance(middle, exit) > 6.2f) continue;
                var a = (edge.a + Vector2.one*half) * pixelsPerMetre;
                var b = a + edge.span * pixelsPerMetre;
                float margin = 2.3f*pixelsPerMetre;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x,b.x)-margin));
                int x1 = Mathf.Min(size-1, Mathf.CeilToInt(Mathf.Max(a.x,b.x)+margin));
                int z0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y,b.y)-margin));
                int z1 = Mathf.Min(size-1, Mathf.CeilToInt(Mathf.Max(a.y,b.y)+margin));
                for (int z=z0; z<=z1; z++)
                    for (int x=x0; x<=x1; x++)
                    {
                        var offset = (new Vector2(x,z) - a) / pixelsPerMetre;
                        float t = Mathf.Clamp01(Vector2.Dot(offset,edge.span)*edge.inverseLength);
                        int index=z*size+x;
                        distances[index] = Mathf.Min(distances[index], (offset-t*edge.span).magnitude);
                    }
            }
            var pixels = new Color32[distances.Length];
            for(int z=0; z<size; z++)
                for(int x=0; x<size; x++)
                {
                    int i=z*size+x;
                    float broad=Mathf.PerlinNoise(x*.032f+8.1f,z*.032f+20.5f);
                    float flecks=Mathf.PerlinNoise(x*.58f,z*.58f);
                    float d=distances[i]+.58f*(broad-.5f)+.14f*(flecks-.5f);
                    Color snow=Color.Lerp(new Color(.32f,.42f,.47f),new Color(.58f,.65f,.68f),broad);
                    Color earth=Color.Lerp(new Color(.27f,.30f,.33f),new Color(.44f,.46f,.46f),.58f*broad+.42f*flecks);
                    float worn=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,1.08f,d));
                    float rim=Mathf.Max(0,1f-Mathf.Abs(d-.96f)/.30f);
                    pixels[i]=Color.Lerp(snow,earth,worn*.65f)+new Color(.026f,.027f,.027f,0)*rim;
                }
            var texture = host.Own(new Texture2D(size,size,TextureFormat.RGBA32,true){name="Forest floor and worn forks",wrapMode=TextureWrapMode.Clamp});
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        Vector3 Surface(Vector3 point)
        {
            if (prototype)
                point.y = .22f * Mathf.Sin(point.x * .37f) + .29f * Mathf.Sin(point.z * .29f) +
                    .11f * Mathf.Cos(point.x * .46f + point.z * .41f);
            else if (world) point.y = WorldGround(point);
            return point;
        }

        // WFT: the ground under a stage-local point, from the layout's height grid (world heights, stage-local XZ)
        float WorldGround(Vector3 point)
        {
            int res = layout.groundRes;
            float half = Mathf.Max(.01f, layout.groundHalf);
            float gx = Mathf.Clamp01((point.x + half) / (2f * half)) * (res - 1);
            float gz = Mathf.Clamp01((point.z + half) / (2f * half)) * (res - 1);
            int x = Mathf.Min(Mathf.FloorToInt(gx), res - 2), z = Mathf.Min(Mathf.FloorToInt(gz), res - 2);
            float u = gx - x, v = gz - z;
            var g = layout.groundHeights;
            float h = Mathf.Lerp(Mathf.Lerp(g[z * res + x], g[z * res + x + 1], u), Mathf.Lerp(g[(z + 1) * res + x], g[(z + 1) * res + x + 1], u), v);
            return h - stage.position.y + SnowRelief(point);
        }

        float GroundHeight(Vector3 point) => world ? WorldGround(point) : SnowHeight(point);

        static void WorldMistColours(Material mist)
        {
            // WFT: the stage's navy mist in the scene's lilac (ForestMist.shader reads these; its defaults are the navy)
            mist.SetVector("_MistDeep", new Vector4(.048f, .067f, .102f, 1f));
            mist.SetVector("_MistLit", new Vector4(.15f, .19f, .265f, 1f));
            mist.SetVector("_MistSilverLow", new Vector4(.15f, .18f, .24f, 1f));
            mist.SetVector("_MistSilverHigh", new Vector4(.31f, .37f, .46f, 1f));
        }

        // Sample the two triangles actually displayed in this snow cell.
        float SnowHeight(Vector3 point)
        {
            int last = snowHeights.GetLength(0)-1;
            float half = GroundHalfWidth;
            float gx = Mathf.Clamp01((point.x+half)/(2f*half))*last;
            float gz = Mathf.Clamp01((point.z+half)/(2f*half))*last;
            int x=Mathf.Min(Mathf.FloorToInt(gx),last-1), z=Mathf.Min(Mathf.FloorToInt(gz),last-1);
            float u=gx-x, v=gz-z, x1=snowHeights[x+1,z], z1=snowHeights[x,z+1];
            if (u+v<=1f) return (1f-u-v)*snowHeights[x,z]+u*x1+v*z1;
            return (u+v-1f)*snowHeights[x+1,z+1]+(1f-v)*x1+(1f-u)*z1;
        }

        void PlantFeet(Transform actor, Vector3 point, float soleClearance = .008f)
        {
            if (!prototype && !world) return;   // WFT: the real ground too
            const float sole = .19f;
            float dx=GroundHeight(point+Vector3.right*sole)-GroundHeight(point-Vector3.right*sole);
            float dz=GroundHeight(point+Vector3.forward*sole)-GroundHeight(point-Vector3.forward*sole);
            var normal=stage.TransformDirection(new Vector3(-dx,2f*sole,-dz).normalized);
            var tilt=Quaternion.FromToRotation(stage.up,normal);
            var offset=actor.position-stage.TransformPoint(point);
            point.y=GroundHeight(point)+soleClearance;
            actor.SetPositionAndRotation(stage.TransformPoint(point)+tilt*offset,tilt*actor.rotation);
        }

        static bool Valid(string[] map)
        {
            if (map == null || map.Length < 3 || map.Length > 31 || string.IsNullOrEmpty(map[0]) ||
                map[0].Length < 3 || map[0].Length > 31) return false;
            foreach (string row in map)
                if (row == null || row.Length != map[0].Length) return false;
            return Route(map, Find(map, 'S'), Find(map, 'F')) != null;
        }

        static Vector2Int Find(string[] map, char mark)
        {
            for (int z = 0; z < map.Length; z++)
            {
                int x = map[z].IndexOf(mark);
                if (x >= 0) return new Vector2Int(x, z);
            }
            return new Vector2Int(-1, -1);
        }

        static bool Open(string[] map, Vector2Int point) => point.y >= 0 && point.y < map.Length &&
            point.x >= 0 && point.x < map[0].Length && map[point.y][point.x] is not ('#' or 'L' or 'C' or 'R');

        Vector3 Cell(Vector2Int pos)
        {
            var p = new Vector3((pos.x - (rows[0].Length - 1) * .5f) * cell, 0, (pos.y - (rows.Length - 1) * .5f) * cell);
            if (prototype)
            {
                int seed = pos.x * 51 + pos.y * 119;
                p.x += (SceneKit.Hash(seed + 15) - .5f) * .65f;
                p.z += (SceneKit.Hash(seed + 42) - .5f) * .54f;
            }
            return Surface(p);
        }

        static Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);

        void BuildWalkableTrails()
        {
            for (int z = 0; z < rows.Length; z++)
                for (int x = 0; x < rows[z].Length; x++)
                {
                    var grid = new Vector2Int(x, z);
                    if (!Open(rows, grid)) continue;
                    Vector2 a = XZ(Cell(grid));
                    foreach (var direction in Directions)
                    {
                        var next = grid + direction;
                        bool clear = Open(rows, next);
                        if (clear && (direction.x < 0 || direction.y < 0)) continue;
                        if (!clear && (next.y < 0 || next.y >= rows.Length || next.x < 0 ||
                            next.x >= rows[0].Length || rows[next.y][next.x] == '#')) continue;
                        Vector2 span = XZ(Cell(next)) - a;
                        // The round walkable cap leaves clearance for the body at logs and boulders.
                        if (!clear) span *= world ? .21f : .32f;
                        trail.Add((a, span, 1f / span.sqrMagnitude));
                    }
                }
            if (prototype)
            {
                AddBypasses(CrateCrossing);
                AddBypasses(TimberCrossing);
                var exit = XZ(Cell(Find(rows,'E')));
                AddTrail(exit, exit + Vector2.up * (1.2f*cell));
            }
        }

        void AddBypasses(Vector2Int obstruction)
        {
            Vector2 center = XZ(Cell(obstruction));
            foreach (int side in new[] { -1, 1 })
            {
                Vector2 previous = center - Vector2.up * cell;
                for (int i=1; i<=10; i++)
                {
                    float angle = i*Mathf.PI/10f;
                    var point=center + new Vector2(side*3.70f*Mathf.Sin(angle),-cell*Mathf.Cos(angle));
                    AddTrail(previous, point);
                    previous=point;
                }
                AddTrail(previous, XZ(Cell(obstruction+2*Vector2Int.up)));
            }
        }

        void AddTrail(Vector2 a, Vector2 b)
        {
            var span = b-a;
            if (span.sqrMagnitude > .0001f) trail.Add((a,span,1f/span.sqrMagnitude));
        }

        float TrailDistance(Vector2 p)
        {
            float best = float.PositiveInfinity;
            foreach (var edge in trail)
            {
                Vector2 offset = p - edge.a;
                float t = Mathf.Clamp01(Vector2.Dot(offset, edge.span) * edge.inverseLength);
                best = Mathf.Min(best, (offset-t*edge.span).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }

        // The elephant can turn on the spot. Reserve room for the swinging trunk,
        // tail and ears even when the player is facing away from an obstacle.
        const float ElephantRadius = .78f, SearcherRadius = .64f, ActorSeparation = 1.44f;
        bool CanWalk(Vector3 point) => FitsScenery(point, ElephantRadius, 1.52f);

        bool FitsScenery(Vector3 point, float radius, float height)
        {
            if (banks != null) return banks.Allows(XZ(point), radius);
            // WFT: in the real forest the lost giraffes keep to the verges beside the trail, clear of the elephant's band
            if (world)
            {
                if (TrailDistance(XZ(point)) > (radius == SearcherRadius ? cell*.54f : WorldTrailHalfWidth)) return false;
                float cx=point.x/cell+(rows[0].Length-1)*.5f, cz=point.z/cell+(rows.Length-1)*.5f;
                int col=Mathf.RoundToInt(cx), row=Mathf.RoundToInt(cz);
                for(int z=Mathf.Max(0,row-1);z<=Mathf.Min(rows.Length-1,row+1);z++)
                    for(int x=Mathf.Max(0,col-1);x<=Mathf.Min(rows[z].Length-1,col+1);x++)
                    {
                        char tile=rows[z][x];
                        if (tile!='L' && tile!='C' && tile!='R') continue;
                        // World obstacle clusters span a full trail. Respect their footprint
                        // when picking an NPC patrol point as well as when steering the elephant.
                        float dx=Mathf.Max(0f,Mathf.Abs(cx-x)*cell-1.38f);
                        float dz=Mathf.Max(0f,Mathf.Abs(cz-z)*cell-1.38f);
                        if (dx*dx+dz*dz < radius*radius) return false;
                    }
                return true;
            }
            if (!prototype) return TrailDistance(XZ(point)) <= cell*.31f;
            if (Mathf.Abs(point.x) > rows[0].Length*cell*.5f || Mathf.Abs(point.z)> rows.Length*cell*.5f)
                return false;
            Vector3 foot = Surface(point);
            // Sweep down to ankle height to include the ends of low, snow-covered obstacles.
            var lower = stage.TransformPoint(foot + Vector3.up*.27f);
            var upper = stage.TransformPoint(foot + Vector3.up*Mathf.Max(.27f,height-radius));
            int count = Physics.OverlapCapsuleNonAlloc(lower, upper, stage.TransformVector(Vector3.right*radius).magnitude,
                contacts, 1 << 30, QueryTriggerInteraction.Ignore);
            for (int i=0; i<count; i++)
                if (contacts[i].transform.IsChildOf(stage)) return false;
            return true;
        }

        bool Moving => turnTime > 0 || walkTime < travelTime;
        internal StoryFlowGlue BoardingFlow => showForestPickup ? forestFlow : null;
        // Leave the last part of the card over the first walking frames at the platform.
        protected override float OutroDuration => showForestPickup ? BossRideNotice.ForestCardSeconds - .36f : base.OutroDuration;
        protected override bool AcceptInput => base.AcceptInput && !guiding;
        protected override string Status => Completed ? "Boarding point reached!" : guiding
            ? "Phew, we made it out! Follow the light to the platform."
            : age < IntroTime ? "A light is waiting beyond the trees."
            : age < blockedUntil ? "The way is blocked. Look for a path around it."
            : "Explore the trails. Walk up to the light and it will lead you on.";
        protected override string Instructions => guiding ? "The little flame leads the way." :
            "P3  Left arm: steer left     ·     P1  Both arms: walk     ·     P2  Right arm: steer right";

        internal override void Observe(int poses, int visible)
        {
            if (!AcceptInput) return;
            // Briefly retain the last direction when a player is lost. A visible release stops immediately.
            if ((visible & 1) != 0) forwardUntil = (poses & 7) == Both ? age + InputGrace : -1f;
            if ((visible & 2) != 0) rightUntil = ((poses >> 3) & 7) == Right ? age + InputGrace : -1f;
            if ((visible & 4) != 0) leftUntil = ((poses >> 6) & 7) == Left ? age + InputGrace : -1f;
        }

        protected override void Act(int gesture) { }

        bool ApproachesSearcher(Vector3 next)
        {
            foreach (var s in searchers)
            {
                if (s.met) continue; // A companion already walking with the party yields the route.
                var separation = XZ(next - s.position).sqrMagnitude;
                float keep = world ? .95f : ActorSeparation;   // WFT: on the verge they only block a walker heading right into them
                if (separation < keep*keep && separation <= XZ(group-s.position).sqrMagnitude)
                    return true;
            }
            return false;
        }

        void Explore(float dt)
        {
            int steering = (age <= rightUntil ? 1 : 0) - (age <= leftUntil ? 1 : 0);
            yaw = Mathf.Repeat(yaw + steering * TurnSpeed * dt, 360f);
            if (age > forwardUntil) return;
            var forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float distance = WalkSpeed * dt;
            while (distance > 0f)
            {
                float stride = Mathf.Min(.20f, distance);
                var candidate = group + forward * stride;
                if (!CanWalk(candidate) || ApproachesSearcher(candidate))
                {
                    blockedUntil = age + .75f;
                    break;
                }
                group = Surface(candidate);
                distance -= stride;
            }
        }

        void BeginStep(Vector3 target, float targetYaw)
        {
            from = group;
            destination = target;
            walkTime = 0;
            travelTime = Vector3.Distance(from, target) / 2.30f;
            turnFrom = yaw;
            turnTo = yaw + Mathf.DeltaAngle(yaw, targetYaw);
            turnTime = Mathf.Abs(turnTo - turnFrom) < 4f ? 0 : .54f;
            if (turnTime == 0) yaw = turnTo;
        }

        protected override void Step(float dt)
        {
            Vector3 last = group;
            if (world && age - dt < EntryDuration)
            {
                float progress = Mathf.SmoothStep(0f, 1f, (age - .42f) / (EntryDuration - .42f));
                var next = Surface(Cell(start) + entryStep * progress);
                if (CanWalk(next) && !ApproachesSearcher(next)) group = next;
            }
            else if (!guiding) Explore(dt);
            else if (turnTime > 0)
            {
                turnTime = Mathf.Max(0, turnTime - dt);
                yaw = Mathf.Lerp(turnFrom, turnTo, S(1f - turnTime / .54f));
            }
            else if (walkTime < travelTime)
            {
                walkTime = Mathf.Min(travelTime, walkTime + dt);
                group = Surface(Vector3.Lerp(from, destination, S(walkTime / travelTime)));
            }

            AdvanceLight(dt);
            if (guiding) Guide(dt);

            fire.localPosition = Surface(fireGround) + Vector3.up * (1.11f + .10f * Mathf.Sin(age * 3.8f));
            firelight.intensity = (world ? 4.1f : 8.9f) * (1f + .095f * Mathf.Sin(age * 12.1f));
            fireOnTrail.intensity = (world ? 2.6f : 9.2f) * (1f + .037f * Mathf.Sin(age * 8.7f));
            if (world && snowSurface)
            {
                snowSurface.SetVector("_Feet",stage.TransformPoint(group));
                if (searchers.Count == 2)
                {
                    snowSurface.SetVector("_HoovesA",stage.TransformPoint(searchers[0].position));
                    snowSurface.SetVector("_HoovesB",stage.TransformPoint(searchers[1].position));
                }
                snowSurface.SetVector("_Beacon",fire.position);
                vergeSurface.SetVector("_Beacon",fire.position);
            }
            var warmAim = world ? Surface(fireGround) : Surface(Vector3.Lerp(fireGround, group, .72f));
            warmAim += Vector3.up * .07f;
            Vector3 trailTarget = stage.TransformPoint(warmAim) - fireOnTrail.transform.position;
            if (trailTarget.sqrMagnitude > .05f)
                fireOnTrail.transform.rotation = Quaternion.LookRotation(trailTarget);
            float distance = Vector3.Distance(last, group);
            walked += distance;
            elephant.SetLocalPositionAndRotation(group, Quaternion.Euler(0, yaw, 0));
            rig?.Apply(age, Mathf.Min(1.9f, distance / Mathf.Max(.001f, dt)), walked * 11f, 0, 0, dt);
            PlantFeet(elephant,group);
            FrameFollow(dt);
            UpdateSearchers(dt);
            UpdateMist(dt);
            AnimateFire();
        }

        void ConfigureFogPockets()
        {
            // Use the complete authored light route, so the banks stay in the same woods
            // when players turn, backtrack or approach them from open snow.
            var route = new List<Vector2Int> { start };
            route.AddRange(Route(rows, start, beacon));
            foreach (var next in beacons)
                route.AddRange(Route(rows, route[route.Count - 1], next));

            Vector4 Pocket(float along)
            {
                if (route.Count < 5) return Vector4.zero;
                var centre = stage.TransformPoint(Cell(route[Mathf.RoundToInt((route.Count - 1) * along)]));
                float radius = stage.TransformVector(Vector3.right * cell).magnitude *
                    Mathf.Min(2f, (route.Count - 1) * .075f);
                return new Vector4(centre.x, centre.z, 1f / (radius * radius), 1f);
            }

            var first = Pocket(world ? .31f : .30f);
            var second = Pocket(world ? .73f : .75f);
            if (world && banks != null) CreatePocketDrift(first, second);
            forestMist.SetVector("_FogPocketA", first);
            forestMist.SetVector("_FogPocketB", second);
            if (driftingBanks)
            {
                driftingBanks.SetVector("_FogPocketA", first);
                driftingBanks.SetVector("_FogPocketB", second);
            }
        }

        void UpdateMist(float dt)
        {
            if (canopy != null)
                foreach (var material in canopy)
                {
                    material.SetVector("_Walker", stage.TransformPoint(group+Vector3.up*.87f));
                    material.SetVector("_Beacon", fire.position);
                    if (searchers.Count == 2)
                    {
                        material.SetVector("_SearcherA", stage.TransformPoint(searchers[0].position));
                        material.SetVector("_SearcherB", stage.TransformPoint(searchers[1].position));
                    }
                }
            if (!forestMist) return;
            trailingClearing = Vector3.Lerp(trailingClearing, group, 1f-Mathf.Exp(-dt*.85f));
            forestMist.SetVector("_Walker",stage.TransformPoint(group));
            forestMist.SetVector("_Wake",stage.TransformPoint(trailingClearing));
            forestMist.SetFloat("_DriftTime", age);
            forestMist.SetVector("_Beacon",fire.position);
            if (driftingBanks)
            {
                driftingBanks.SetVector("_Walker",stage.TransformPoint(group));
                driftingBanks.SetVector("_Wake",stage.TransformPoint(trailingClearing));
                driftingBanks.SetFloat("_DriftTime",age);
            }
        }

        void CreatePocketDrift(Vector4 first, Vector4 second)
        {
            var shader = Resources.Load<Shader>("BossBattle/ForestDrift");
            if (!shader || !shader.isSupported) return;
            driftingBanks = host.Own(new Material(shader));
            foreach (var pocket in new[] { first, second })
            {
                Vector3 centre = stage.InverseTransformPoint(new Vector3(pocket.x, stage.position.y, pocket.y));
                for (int i = 0; i < 9; i++)
                {
                    float angle = i * 2.4f;
                    float radius = .65f + Mathf.Sqrt(i) * 1.1f;
                    var offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
                    var foot = Surface(centre + offset);
                    var wisp = Shape("Mist between spruces", PrimitiveType.Quad, stage,
                        foot + Vector3.up * (.85f + .25f * Mathf.Sin(angle)),
                        new Vector3(6.5f, 1.6f, 1f), driftingBanks);
                    wisp.localRotation = Quaternion.Euler(0, i * 57f, 0);
                    wisp.GetComponent<Renderer>().receiveShadows = false;
                }
            }
        }

        void CreateDriftingBanks()
        {
            var shader=Resources.Load<Shader>("BossBattle/ForestDrift");
            if (!shader || !shader.isSupported) return;
            driftingBanks=host.Own(new Material(shader));
            for(int z=0;z<rows.Length+1;z+=2)
                for(int x=0;x<rows[0].Length;x+=2)
                {
                    int seed=133+x*81+z*143;
                    float phase=SceneKit.Hash(seed);
                    Vector3 p=Surface(Cell(new Vector2Int(x,z))+new Vector3((phase-.5f)*3,0,(SceneKit.Hash(seed+13)-.5f)*4));
                    var bank=Shape("Wind between the trunks",PrimitiveType.Quad,stage,
                        p+Vector3.up*(.64f+phase*.98f),new Vector3(7.2f+phase*3.5f,1.45f+phase*.65f,1),driftingBanks);
                    bank.localRotation=Quaternion.Euler(0,17f+phase*136f,0);
                    bank.GetComponent<Renderer>().receiveShadows=false;
                }
        }

        // The flame itself stays in the woods. A soft ember guarantees a bearing when a solid
        // silhouette masks it; the pointer slides along the safe edge as the camera turns away.
        Texture2D GuideTexture(bool arrow)
        {
            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = (new Vector2(x + .5f, y + .5f) / size) * 2f - Vector2.one;
                    if (arrow)
                    {
                        float stroke = Mathf.Abs(p.x - (.46f - Mathf.Abs(p.y) * .94f));
                        float alpha = (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.085f, .19f, stroke))) *
                            (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.52f, .65f, Mathf.Abs(p.y))));
                        pixels[y*size+x] = new Color(1f,.84f,.48f,alpha);
                    }
                    else
                    {
                        float core = Mathf.Exp(-p.sqrMagnitude * 22f);
                        float bloom = Mathf.Exp(-p.sqrMagnitude * 4.8f);
                        var tint = Color.Lerp(new Color(1f,.48f,.12f),new Color(1f,.97f,.78f),core);
                        tint.a = Mathf.Clamp01(core + .53f*bloom) * Mathf.Clamp01((1f-p.magnitude)*6f);
                        pixels[y*size+x] = tint;
                    }
                }
            var texture = host.Own(new Texture2D(size,size,TextureFormat.RGBA32,false) {
                name = arrow ? "Campfire bearing" : "Campfire ember", wrapMode = TextureWrapMode.Clamp
            });
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            return texture;
        }

        Vector2 GuideBearing(out bool atEdge, out float angle)
        {
            var cam = host.cam;
            Vector3 view = cam.WorldToViewportPoint(fire.position);
            var pixel = new Vector2(view.x * W, (1f-view.y) * H);
            var safe = Rect.MinMaxRect(49f, 106f, W-49f, H-137f);
            atEdge = view.z <= cam.nearClipPlane || !safe.Contains(pixel);
            angle = 0f;
            if (!atEdge) return pixel;
            var local = cam.transform.InverseTransformPoint(fire.position);
            float focal = H * .5f / Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
            float front = Mathf.Max(.001f, local.z);
            // Use the unprojected bearing behind the lens so left and right never invert.
            var dir = new Vector2(local.x*focal, -local.y*focal + Mathf.Max(0,-local.z)*H*.75f)
                + (new Vector2(W*.5f,H*.5f)-safe.center)*front;
            if (dir.sqrMagnitude < .00001f) dir = Vector2.up;
            angle = Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg;
            float extent = Mathf.Max(Mathf.Abs(dir.x)/(safe.width*.5f), Mathf.Abs(dir.y)/(safe.height*.5f));
            return safe.center + dir / extent;
        }

        internal override void Draw()
        {
            if (showForestPickup && Completed) BossRideNotice.ForestFollowed(age-completeAt);
            else if (!world || age >= EntryDuration) base.Draw();
        }

        protected override void DrawGame()
        {
            DrawSearchers();
            if (Completed) return;
            Vector2 bearing = GuideBearing(out bool atEdge, out float angle);
            float size = (atEdge ? 47f : 32f) * (1f+.035f*Mathf.Sin(age*3.8f));
            GUI.DrawTexture(new Rect(bearing.x-size*.5f,bearing.y-size*.5f,size,size), ember);
            if (!atEdge) return;
            var matrix = GUI.matrix;
            GUI.matrix = matrix * Matrix4x4.TRS(bearing, Quaternion.Euler(0,0,angle), Vector3.one);
            GUI.DrawTexture(new Rect(6f,-15f,30f,30f), bearingArrow);
            GUI.matrix = matrix;
        }

        void AnimateFire()
        {
            var cameraRotation = host.cam.transform.rotation;
            glow.rotation = cameraRotation;
            glowMaterial.SetFloat("_Clock", age);
            for (int i = 0; i < wisps.Length; i++)
            {
                float phase = i / (float)wisps.Length * Mathf.PI * 2f;
                float angle = age * .91f + phase;
                float radius = .59f + .13f * Mathf.Sin(age * .74f + phase);
                wisps[i].localPosition = new Vector3(Mathf.Cos(angle) * radius,
                    .11f + .28f * Mathf.Sin(angle * 1.18f + phase), Mathf.Sin(angle) * radius);
                wisps[i].rotation = cameraRotation * Quaternion.Euler(0, 0, Mathf.Sin(angle + phase) * 34f);
                wisps[i].localScale = new Vector3(1.42f, .86f, 1f) * (.86f + .12f * Mathf.Sin(angle));
                mistMaterials[i].SetFloat("_Clock", age);
            }
        }

        void AdvanceLight(float dt)
        {
            if (flight.Count > 0)
            {
                float budget = 6.6f * dt;
                while (budget > 0f && flight.Count > 0)
                {
                    var next = flight.Peek();
                    float distance = Vector3.Distance(fireGround, next);
                    fireGround = Vector3.MoveTowards(fireGround, next, budget);
                    budget -= distance;
                    if (budget >= 0f) flight.Dequeue();
                }
                return;
            }
            float touch = Mathf.Min(cell * .39f, 1.25f);
            if (guiding || age < IntroTime || (XZ(fireGround) - XZ(group)).sqrMagnitude > touch * touch) return;
            if (beacons.Count > 0)
            {
                var next = beacons.Dequeue();
                SendLightAlong(Route(rows, beacon, next).ConvertAll(Cell));
                beacon = next;
                return;
            }
            guiding = true;
            guideTime = age;
            boardingMarker.gameObject.SetActive(!prototype);
            var toStation=new List<Vector3>(guide);
            if (prototype) toStation.Add(Surface(boardingMarker.localPosition+new Vector3(1.12f,0,.55f)));
            SendLightAlong(toStation);
            BeginStep(Cell(goal), yaw);
        }

        void Guide(float dt)
        {
            if (Moving || Completed || age - guideTime < .8f) return;
            if (guide.Count == 0)
            {
                if (flight.Count == 0)
                {
                    Complete();
                }
                return;
            }
            var next = guide.Dequeue();
            var direction = next - group;
            if (direction.sqrMagnitude > .001f)
                BeginStep(next, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg);
        }

        void CacheCameraTrees()
        {
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var bounds = renderer.bounds;
                var local = stage.InverseTransformPoint(bounds.center);
                if (renderer.forceRenderingOff || Mathf.Abs(local.x) > rows[0].Length * cell * .5f + 12f ||
                    Mathf.Abs(local.z) > rows.Length * cell * .5f + 12f) continue;
                for (var t = renderer.transform; t; t = t.parent)
                {
                    string name = t.name.ToLowerInvariant();
                    if (!(name.Contains("tree") || name.Contains("spruce") || name.Contains("pine") ||
                        name.Contains("fir_") || name.Contains("canopy") || name.Contains("grove") ||
                        name.Contains("undergrowth") || name.Contains("understory"))) continue;
                    bounds.Expand(.28f);
                    cameraTrees.Add(bounds);
                    break;
                }
            }
        }

        float TreeClearance(Vector3 pivot, Vector3 direction, float distance)
        {
            var ray = new Ray(pivot, direction);
            foreach (var bounds in cameraTrees)
            {
                // The canopy box can enclose empty space under the branches.
                // Trees beside the walker must not pin the camera to its pivot.
                if (bounds.Contains(pivot)) continue;
                if (bounds.IntersectRay(ray, out float hit)) distance = Mathf.Min(distance, hit);
            }
            return distance;
        }

        void FrameFollow(float dt)
        {
            var facing = Quaternion.Euler(0, yaw, 0);
            var follow = group + Vector3.up * .96f;
            var desired = group + facing * new Vector3(-.76f, eyeHeight + 1.13f, -3.68f);
            Vector3 aim = group + facing * new Vector3(.08f, .91f, 1.80f);
            if (world)
            {
                cameraYaw = dt <= 0 ? yaw : Mathf.LerpAngle(cameraYaw, yaw, 1f - Mathf.Exp(-5f * dt));
                var heading = Quaternion.Euler(0, cameraYaw, 0);
                var pivot = group + Vector3.up * (eyeHeight + .55f);
                const float fullDistance = 5.25f;
                Vector3 BoomDirection(float angle) =>
                    (Quaternion.Euler(0, cameraYaw + angle, 0) * Vector3.back + Vector3.up * .40f).normalized;
                float Clearance(float angle) => TreeClearance(stage.TransformPoint(pivot),
                    stage.TransformDirection(BoomDirection(angle)), fullDistance);

                // At a bend, favour a clear rear-quarter angle before shortening the shot.
                float bestAngle = 0f, bestScore = float.NegativeInfinity;
                for (int angle = -36; angle <= 36; angle += 12)
                {
                    float score = Clearance(angle) - .014f * Mathf.Abs(angle) - .016f * Mathf.Abs(cameraOffset - angle);
                    if (score > bestScore) { bestScore = score; bestAngle = angle; }
                }
                cameraOffset = dt <= 0 ? bestAngle : Mathf.MoveTowards(cameraOffset, bestAngle, 48f * dt);
                float target = Mathf.Clamp(Clearance(cameraOffset) - .12f, 3.75f, fullDistance);
                cameraBoom = dt <= 0 ? target : Mathf.SmoothDamp(cameraBoom, target, ref boomVelocity, .38f, 5f, dt);
                desired = pivot + BoomDirection(cameraOffset) * cameraBoom;
                desired.y = Mathf.Max(desired.y, Surface(desired).y + .75f);
                aim = group + heading * Vector3.forward * 1.45f + Vector3.up * .75f;
            }
            var smooth = dt > 0f ? Vector3.SmoothDamp(lens, desired, ref lensVelocity,
                world ? .10f : .15f, 12f, dt) : desired;
            lens = world && banks != null ? desired : smooth;
            if (prototype)
            {
                float Available(Vector3 candidate, out Vector3 clear)
                {
                    var offset = stage.TransformVector(candidate-follow);
                    float length = offset.magnitude;
                    if (length > .001f && Physics.SphereCast(stage.TransformPoint(follow), .25f,
                        offset/length, out var hit, length, 1 << 30, QueryTriggerInteraction.Ignore))
                        length = Mathf.Max(0f,hit.distance-.08f);
                    clear = follow + stage.InverseTransformVector(offset.normalized*length);
                    return length;
                }
                // A tree behind the player can leave no room for a horizontal boom.
                // Test higher rear angles before the near plane can reach the elephant.
                float best = Available(smooth,out lens);
                if (best < 2.15f)
                {
                    Vector3 rear = facing * Vector3.back;
                    Vector3 side = facing * Vector3.right;
                    for (int i=0; i<6 && best<2.45f; i++)
                    {
                        float offset = i==1 ? .97f : i==2 ? -.97f : 0f;
                        float back = i<3 ? 2.2f : i==3 ? 1.25f : i==4 ? .6f : .1f;
                        var candidate = follow + rear*back + side*offset + Vector3.up*(i<3 ? 2f : 3.4f);
                        float available = Available(candidate,out var safe);
                        if (available>best) {best=available;lens=safe;}
                    }
                }
            }
            var eye = stage.TransformPoint(lens);
            host.cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(stage.TransformPoint(aim) - eye));
        }

        internal override void Restore()
        {
            base.Restore();
            if (world && canopy != null)
                foreach (var material in canopy)
                    if (material)
                    {
                        // WFT: the built forest's canopy goes back to its resting state (no clearing anywhere)
                        material.SetVector("_Walker", new Vector4(0f, 10000f, 0f, 0f));
                        material.SetVector("_Beacon", new Vector4(0f, -10000f, 0f, 0f));
                        material.SetVector("_SearcherA", new Vector4(0f, -10000f, 0f, 0f));
                        material.SetVector("_SearcherB", new Vector4(0f, -10000f, 0f, 0f));
                    }
            RenderSettings.fog = previousFog.enabled;
            RenderSettings.fogMode = previousFog.mode;
            RenderSettings.fogColor = previousFog.colour;
            RenderSettings.fogDensity = previousFog.density;
            if (world)
            {
                if (host.cam)
                {
                    host.cam.clearFlags = previousClearFlags;
                    host.cam.backgroundColor = previousBackground;
                }
                foreach (var bank in rideMistBanks) if (bank) bank.enabled = true;
                if (rideMist) rideMist.enabled = true;
            }
            if (!prototype && !world) return;
            RenderSettings.ambientMode = previousLight.mode;
            RenderSettings.ambientSkyColor = previousLight.sky;
            RenderSettings.ambientEquatorColor = previousLight.equator;
            RenderSettings.ambientGroundColor = previousLight.ground;
            RenderSettings.ambientIntensity = previousLight.intensity;
            RenderSettings.sun = previousLight.sun;
            foreach (var light in daylight)
                if (light) light.enabled = true;
            if (rideLighting) rideLighting.enabled = true;
        }

        static List<Vector2Int> Route(string[] map, Vector2Int from, Vector2Int to)
        {
            if (!Open(map, from) || !Open(map, to)) return null;
            var open = new Queue<Vector2Int>();
            var parents = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            open.Enqueue(from);
            while (open.Count > 0)
            {
                var point = open.Dequeue();
                if (point == to)
                {
                    var route = new List<Vector2Int>();
                    for (var step = to; step != from; step = parents[step]) route.Add(step);
                    route.Reverse();
                    return route;
                }
                foreach (var step in Directions)
                {
                    var next = point + step;
                    if (Open(map, next) && parents.TryAdd(next, point)) open.Enqueue(next);
                }
            }
            return null;
        }

#if UNITY_EDITOR
        Queue<Vector2Int> testTrail = new();
        Vector2Int testBeacon = new(-1, -1);
        internal override void TestInput()
        {
            if (!AcceptInput) return;
            Observe(SolveNext(), 7);
        }

        protected override int SolveNext()
        {
            if (testBeacon != beacon)
            {
                var previous = testBeacon.x < 0 ? start : testBeacon;
                testTrail.Clear();
                if (!world || testBeacon.x >= 0) testTrail.Enqueue(previous);
                foreach (var point in Route(rows, previous, beacon)) testTrail.Enqueue(point);
                testBeacon = beacon;
            }
            while (testTrail.Count > 0 && (XZ(Cell(testTrail.Peek())) - XZ(group)).sqrMagnitude < .12f)
                testTrail.Dequeue();
            var target = testTrail.Count > 0 ? testTrail.Peek() : beacon;
            var delta = Cell(target) - group;
            if (XZ(delta).sqrMagnitude < .04f) return 0;
            float angle = Mathf.DeltaAngle(yaw, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
            int steeringPose = angle < 0 ? Left << 6 : Right << 3;
            if (Mathf.Abs(angle) <= 4.5f) return Both;
            return Mathf.Abs(angle) < 22f ? Both | steeringPose : steeringPose;
        }
#endif
    }
}
}
