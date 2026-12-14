using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WinterFairyTale;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    ShowcaseChallenge challenge;

    void SetupChallenge()
    {
        var layout = FindObjectsByType<ShowcaseStageLayout>()
            .FirstOrDefault(x => x.stationNumber == enemy.order && x.gameObject.scene == gameObject.scene);
        // WFT: the mine is played in the real ore hall with the ride's own camera (BossBattle.World.cs)
        if (layout && layout.playInWorld && enemy.order == 3 && SetupWorldChallenge(layout)) return;
        var stage = new GameObject("Showcase gameplay").transform;
        stage.SetParent(transform, false);
        var anchor = layout && layout.playOrigin ? layout.playOrigin : enemy.transform;
        var forward = Vector3.ProjectOnPlane(anchor.forward, Vector3.up);
        stage.SetPositionAndRotation(anchor.position + Vector3.up * .025f, Quaternion.LookRotation(forward));
        // WFT: a layout that plays in the world uses the scene's main camera (BossBattle.WorldView.cs)
        if (UseWorldCamera(layout))
        {
            title = enemy.order switch { 2 => "Follow the Little Flame", 3 => "Amethyst Hunt", _ => "Candler's Puzzle" };
            challenge = enemy.order switch
            {
                2 => new ShowcaseMaze(this, stage, layout),
                3 => new ShowcaseMining(this, stage, layout),
                _ => new ShowcasePuzzle(this, stage, layout)
            };
            challenge.HideStationBoss(enemy);
            foreach (var t in stage.GetComponentsInChildren<Transform>(true))
                if (t.gameObject.layer == 30) t.gameObject.layer = 0;
            foreach (var t in cam.GetComponentsInChildren<Transform>(true))
                if (t.gameObject.layer == 30) t.gameObject.layer = 0;
            RecordWorldPose();
            return;
        }
        // WFT: the castle's puzzle room (ShowcaseStageLayout.inWorld) uses the ride's follow camera (UseGameCamera below)
        if (layout && layout.inWorld) UseGameCamera();   // WFT: in-world, the main game camera (no second camera, no overlay)
        else
        {
        cam = new GameObject("Showcase camera").AddComponent<Camera>();
        cam.transform.SetParent(transform, false);
        cam.targetTexture = screen;
        cam.nearClipPlane = .08f;
        cam.farClipPlane = 260f;
        cam.fieldOfView = 43f;
        cam.allowMSAA = true;
        cam.clearFlags = RenderSettings.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.37f, .29f, .49f);
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        }
        title = enemy.order switch { 2 => "Follow the Little Flame", 3 => "Amethyst Hunt", _ => "Candler's Puzzle" };
        challenge = enemy.order switch
        {
            2 => new ShowcaseMaze(this, stage, layout),
            3 => new ShowcaseMining(this, stage, layout),
            _ => new ShowcasePuzzle(this, stage, layout)
        };
        challenge.HideStationBoss(enemy);
    }

    // WFT: in-world encounters (ShowcaseStageLayout.inWorld) play in the real scene through the game's own camera: the ride's
    // follow camera stops following for the encounter and the challenge frames it (View); nothing is drawn over the screen
    // except the HUD. Afterwards the camera stays where the challenge left it (the castle's story glue takes over).
    Camera gameCamera;
    DigiPhantLocomotion gameRide;
    float gameFov, gameNear;
    internal bool OnGameCamera => gameCamera;   // WFT: part of PlaysInWorld (BossBattle.World.cs)

    void UseGameCamera()
    {
        gameRide = FindAnyObjectByType<DigiPhantLocomotion>();
        gameCamera = gameRide && gameRide.followCamera ? gameRide.followCamera : Camera.main;
        if (!gameCamera)
        {
            gameCamera = new GameObject("Showcase camera").AddComponent<Camera>();
            gameCamera.transform.SetParent(transform, false);
        }
        cam = gameCamera;
        gameFov = cam.fieldOfView; gameNear = cam.nearClipPlane;
        cam.nearClipPlane = .08f;
        if (gameRide) gameRide.followElephant = false;
    }

    void ReleaseGameCamera()
    {
        if (!gameCamera) return;
        gameCamera.nearClipPlane = gameNear;
        if (enemy == null || !enemy.staysOnFoot) gameCamera.fieldOfView = gameFov;
        gameCamera = null;
    }

    abstract class ShowcaseChallenge
    {
        protected const int Left = 1, Right = 2, Both = 4;
        protected readonly BossBattle host;
        protected readonly Transform stage;
        protected readonly ShowcaseStageLayout layout;
        readonly bool[] ready = new bool[3];
        readonly List<(Renderer item, bool wasHidden)> hidden = new();
        protected const float IntroTime = 2.6f;
        protected float age, completeAt = float.PositiveInfinity;
        int waitingAction;

        protected ShowcaseChallenge(BossBattle host, Transform stage, ShowcaseStageLayout layout)
        {
            this.host = host;
            this.stage = stage;
            this.layout = layout;
        }

        protected virtual int Players => 7;
        internal bool Completed => age >= completeAt;
        protected virtual float OutroDuration => 2f;
        internal bool Finished => age >= completeAt + OutroDuration;
        internal bool ScoreEnding => Completed && age >= completeAt + OutroDuration - 2f;
        // WFT: a challenge played in the real scene has a longer opening (the boss's lines) before input is taken
        protected virtual float IntroLength => IntroTime;
        internal string State => Completed ? "outro" : age < IntroLength ? "intro" : "challenge";
        protected virtual bool AcceptInput => !Completed && age >= IntroLength;
        protected abstract string Instructions { get; }
        protected abstract string Status { get; }
        protected abstract void Step(float dt);
        protected abstract void Act(int gesture);

        internal float PlayableSeconds { get; private set; }

        internal void Tick(float dt)
        {
            age += dt;
            if (AcceptInput) PlayableSeconds += Mathf.Min(dt, age - IntroLength);
            if (waitingAction != 0 && AcceptInput)
                Act(waitingAction);
            waitingAction = 0;
            Step(dt);
        }

        // Only rising actions from the existing, visible and assigned players enter the game.
        // A lowered, visible frame re-arms each player after the shop or after their last action.
        internal virtual void Observe(int poses, int visible)
        {
            int players = Players;
            int sample = 0;
            for (int i = 0; i < ready.Length; i++)
            {
                if ((players & visible & (1 << i)) == 0)
                {
                    ready[i] = false;
                    continue;
                }
                int gesture = (poses >> (3 * i)) & 7;
                if (gesture == 0)
                {
                    ready[i] = true;
                    continue;
                }
                if (ready[i] && (gesture == Left || gesture == Right || gesture == Both)) sample |= gesture;
                ready[i] = false;
            }
            if (AcceptInput) waitingAction |= sample;
            if (waitingAction != Left && waitingAction != Right && waitingAction != Both) waitingAction = 0;
        }

        internal void HideStationBoss(BossActor boss)
        {
            if (boss.bossForm)
                foreach (var renderer in boss.bossForm.GetComponentsInChildren<Renderer>(true))
                {
                    hidden.Add((renderer, renderer.forceRenderingOff));
                    renderer.forceRenderingOff = true;
                }
            if (boss.StageFire)
                foreach (var renderer in boss.StageFire.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.forceRenderingOff) continue;
                    hidden.Add((renderer, false));
                    renderer.forceRenderingOff = true;
                }
        }

        internal virtual void Restore()
        {
            foreach (var (item, wasHidden) in hidden)
                if (item) item.forceRenderingOff = wasHidden;
        }

        internal virtual void Draw()
        {
            host.label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            GUI.contentColor = Color.white;
            var heading = new Rect(18, 9, 380, 81);
            GUI.DrawTexture(heading, host.plate);
            host.Text(InsidePlate(heading), host.title, 23);
            DrawGame();
            Fill(new Rect(0, H - 93, W, 93), new Color(.15f, .09f, .22f, .91f));
            host.Text(new Rect(35, H - 88, W - 70, 35), Status, 25);
            host.Text(new Rect(35, H - 48, W - 70, 27), Instructions, 18);
        }

        protected virtual void DrawGame() {}
        protected void Complete() => completeAt = age;
        protected void View(Vector3 lens, Vector3 aim, float fov)
        {
            var eye = layout && layout.cameraPosition ? layout.cameraPosition.position : stage.TransformPoint(lens);
            var target = layout && layout.cameraTarget ? layout.cameraTarget.position : stage.TransformPoint(aim);
            host.cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, Vector3.up));
            host.cam.fieldOfView = fov;
        }

        protected Material Material(Color color, bool glowing = false)
        {
            if (glowing) return host.Own(SceneKit.Glow(color, 1.25f));
            return host.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color });
        }

        protected Transform Shape(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.layer = 30;
            var primitiveCollider = obj.GetComponent<Collider>();
            primitiveCollider.enabled = false;
            Destroy(primitiveCollider);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            var renderer = obj.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return obj.transform;
        }

        protected Transform Model(GameObject prefab, string name, Transform parent, Vector3 localPosition, float height)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = localPosition;
            if (!prefab) return holder;
            var obj = Instantiate(prefab, holder, false);
            obj.SetActive(true);
            obj.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            obj.transform.localScale = Vector3.one;
            foreach (var behaviour in obj.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            foreach (var collider in obj.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var bounds = host.Actual(obj);
            if (height > 0 && bounds.size.y > .01f)
                obj.transform.localScale *= height / bounds.size.y;
            bounds = host.Actual(obj);
            obj.transform.position += holder.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            SceneKit.SetLayer(holder.gameObject, 30);
            return holder;
        }

#if UNITY_EDITOR
        protected abstract int SolveNext();
        float nextTestAction;
        internal virtual void TestInput()
        {
            if (!AcceptInput || waitingAction != 0 || age < nextTestAction) return;
            int action = SolveNext();
            if (action != 0)
            {
                Observe(0, 7);
                Observe(action, 7);
                nextTestAction = age + .36f;
            }
        }
#endif
    }
}
}
