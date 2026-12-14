// Winter Fairy Tale - boss "ghost" (station 3): the ghost lady. Her fire is GHOST FIRE (wisp fire, will-o'-the-wisp).
// Boss form: a tall, long-limbed glass figure floating above the ground. The body is one translucent, glitter-dusted
// shell (WinterFairyTale/GhostVeil: fresnel rim, twinkling specks, only the nearest surface is drawn) with a softly
// glowing cream skeleton inside; a small glass head with a serene face (closed eyes) that is drawn before the hair
// (MeshRenderer.sortingOrder -1), so no hair shows through the face; a huge billowing mass of semi-transparent
// organza hair (wide thin sheets lofted along S-curves, dark plum near the head and see-through mauve toward the
// curled tips); long transparent ribbon veils with warm edges spiral round her legs.
// She burns with PURPLE spectral flames (WinterFairyTale/GhostFire: camera-facing flame tongues, electric violet with
// a lilac-white core, royal purple licking tips and a dark violet outline): a soul flame inside her chest, an aura behind her back, flames on her shoulders,
// forearms and feet, on the ends of the hair locks (whose tips also turn to flame in the veil shader), three
// will-o'-the-wisps circling her hands and head, and a pool of violet light on the ground. No particles, no lights.
// Friendly form: a tiny lilac ghost girl with two cloud buns, hands shyly raised to her mouth, one tiny ghost flame
// dancing on her head.
// Every moving piece is its own part (BossPart); meshes that use the veil shader carry uv0 = (along, across,
// opacity, shade) which is written after the part is created (MeshBuilder itself has no UVs).
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        const string GhostMatBody = "M_Boss_Ghost_Body", GhostMatBodyZ = "M_Boss_Ghost_BodyDepth", GhostMatBone = "M_Boss_Ghost_Bone",
            GhostMatSkin = "M_Boss_Ghost_Skin", GhostMatHair = "M_Boss_Ghost_Hair", GhostMatLock = "M_Boss_Ghost_HairSheet",
            GhostMatWisp = "M_Boss_Ghost_HairWisp", GhostMatInk = "M_Boss_Ghost_Ink", GhostMatBlush = "M_Boss_Ghost_Blush",
            GhostMatVeil = "M_Boss_Ghost_Veil", GhostMatHead = "M_Boss_Ghost_Head", GhostMatCap = "M_Boss_Ghost_HairCap",
            GhostMatFire = "M_Boss_Ghost_Fire";
        const float GhostLegK = 1.17f;                    // thigh and shin are this much longer than the first version (the foot keeps its size)
        const float GhostKneeY = -0.74f * GhostLegK, GhostAnkleY = -0.79f, GhostToeY = -1.15f - 0.79f * (GhostLegK - 1f);

        delegate Vector4 GhostCurveFn(float t);
        const float GhostLockTipWiden = 1.75f;

        static Shader ghostVeilShader, ghostFireShader;
        static bool ghostVeilOk, ghostFireOk;
        // ghost fire colours (linear HDR), all purple: lilac-white core, bright lilac inner flame, electric violet body
        // (x GhostFireRise higher up: deeper), royal purple licking tips, dark violet outline. The fire has to stay
        // clearly more saturated than her pink-lilac glass body and far lighter than her plum hair.
        static readonly Color GhostFireCore = new Color(2.6f, 1.9f, 3.2f, 1f), GhostFireInner = new Color(0.62f, 0.24f, 2.0f, 1f),
            GhostFireMid = new Color(0.42f, 0.045f, 1.6f, 1f), GhostFireRise = new Color(0.72f, 0.70f, 0.95f, 1f),
            GhostFireTip = new Color(0.24f, 0.018f, 0.9f, 1f), GhostFireEdge = new Color(0.12f, 0.012f, 0.40f, 1f);
        // tip sway and width pulse of the fire shader (material values; the flame mesh bounds are sized with them)
        const float GhostFireSway = 0.07f, GhostFireBreath = 0.12f;
        static readonly Dictionary<MeshBuilder, List<Vector4>> ghostUv = new Dictionary<MeshBuilder, List<Vector4>>();
        static readonly Vector4 GhostUvDefault = new Vector4(0f, 0.5f, 1f, 0f);

        // NOTE: every property of a ghost material is set BEFORE the .mat asset is created. Values set after
        // AssetDatabase.CreateAsset were lost (back to the shader defaults) whenever a rebuild produced a file identical
        // to the previous build's, in spite of SetDirty + SaveAssets.

        /// <summary>Unsaved soft satin material (same set-up as Satin()); null when the satin shader is missing.</summary>
        static Material GhostSatinNew(string name, Color c, float sheen, float rim, float coat, float wrap)
        {
            if (satinShader == null) return null;
            var m = new Material(satinShader) { name = name };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Sheen", sheen);
            m.SetFloat("_Metal", 0f);
            m.SetFloat("_RimStrength", rim);
            m.SetFloat("_Coat", coat);
            m.SetFloat("_Wrap", wrap);
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Unsaved material with the ghost veil shader (root colour -> tip colour, alpha = opacity).</summary>
        static Material GhostVeilNew(string n, Color root, Color tip, int queue)
        {
            var m = new Material(ghostVeilShader) { name = n };
            m.SetColor("_BaseColor", root);
            m.SetColor("_TipColor", tip);
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_ZPass", 0f);
            m.SetShaderPassEnabled("SRPDefaultUnlit", false);          // no depth pre-pass (only the body depth material has one)
            m.renderQueue = queue;
            m.enableInstancing = true;
            return m;
        }

        static void GhostSaveMat(Material m)
        {
            AssetDatabase.CreateAsset(m, Gen + "/Materials/" + m.name + ".mat");
            mats[m.name] = m;
        }

        /// <summary>Fallback when the veil shader is missing: flat unlit colour, alpha blended, two-sided.</summary>
        static Material GhostSmokeMat(string n, Color c, int queue)
        {
            var smoke = Glow(n, c);
            smoke.SetFloat("_Surface", 1f); smoke.SetFloat("_Blend", 0f);
            smoke.SetFloat("_SrcBlend", 5f); smoke.SetFloat("_DstBlend", 10f);                 // SrcAlpha, OneMinusSrcAlpha
            smoke.SetFloat("_SrcBlendAlpha", 1f); smoke.SetFloat("_DstBlendAlpha", 10f);
            smoke.SetFloat("_ZWrite", 0f); smoke.SetFloat("_Cull", 0f);
            smoke.SetOverrideTag("RenderType", "Transparent");
            smoke.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            smoke.renderQueue = queue;
            return smoke;
        }

        static void BossGhostMaterials()
        {
            ghostVeilShader = Shader.Find("WinterFairyTale/GhostVeil");
            ghostVeilOk = ghostVeilShader != null && !ShaderUtil.ShaderHasError(ghostVeilShader);
            if (!ghostVeilOk) Log("  WARN GhostVeil shader missing/error: the ghost boss falls back to Glass / unlit smoke materials");

            // (colours of non-HDR properties are sRGB)
            Glow(GhostMatBone, new Color(1.58f, 1.38f, 1.06f));                                // glowing warm cream skeleton (seen through the body)
            var skin = GhostSatinNew(GhostMatSkin, new Color(0.88f, 0.79f, 0.97f), 0.25f, 0.55f, 0.15f, 0.6f);
            if (skin != null)
            {
                skin.SetColor("_RimColor", new Color(1.0f, 0.84f, 0.96f));
                skin.SetColor("_ShadowTint", new Color(0.82f, 0.72f, 0.98f));
                skin.SetFloat("_Glitter", 0.3f); skin.SetFloat("_GlitterDensity", 50f);
                GhostSaveMat(skin);
            }
            else Lit(GhostMatSkin, new Color(0.88f, 0.79f, 0.97f), 0.25f);
            var hair = GhostSatinNew(GhostMatHair, new Color(0.30f, 0.175f, 0.255f), 0.05f, 0.6f, 0f, 0.7f);    // hair cap and fringe: warm plum-brown (the root colour of the sheets), never black
            if (hair != null)
            {
                hair.SetColor("_RimColor", new Color(0.74f, 0.52f, 0.70f));
                hair.SetColor("_ShadowTint", new Color(0.74f, 0.60f, 0.82f));
                hair.SetFloat("_RimPower", 2.0f);
                GhostSaveMat(hair);
            }
            else Lit(GhostMatHair, new Color(0.33f, 0.19f, 0.27f), 0.06f);
            Glow(GhostMatInk, new Color(0.115f, 0.06f, 0.15f));                                // lashes, brows, mouth (flat dark aubergine)
            Glow(GhostMatBlush, new Color(0.98f, 0.60f, 0.74f));

            ghostFireShader = Shader.Find("WinterFairyTale/GhostFire");
            ghostFireOk = ghostFireShader != null && !ShaderUtil.ShaderHasError(ghostFireShader);
            if (ghostFireOk)
            {
                // ghost fire: drawn after the hair (3000 / 3001) and before the body (3004 / 3005); the flame parts in
                // front of the body are moved behind everything else with MeshRenderer.sortingOrder = 1
                var fire = new Material(ghostFireShader) { name = GhostMatFire };
                fire.SetColor("_CoreColor", GhostFireCore); fire.SetColor("_MidColor", GhostFireMid);
                fire.SetColor("_InnerColor", GhostFireInner); fire.SetVector("_RiseTint", GhostFireRise);
                fire.SetColor("_TipColor", GhostFireTip); fire.SetColor("_EdgeColor", GhostFireEdge);
                fire.SetFloat("_Cover", 0.96f); fire.SetFloat("_EdgeCover", 0.95f); fire.SetFloat("_EdgeWidth", 0.1f);
                fire.SetFloat("_Erode", 0.95f); fire.SetFloat("_TipBreak", 0.15f); fire.SetFloat("_Wobble", 1.0f);
                fire.SetVector("_NoiseScale", new Vector4(1.6f, 3.2f, 0f, 0f)); fire.SetFloat("_Speed", 1.1f);
                fire.SetFloat("_Sway", GhostFireSway); fire.SetFloat("_SwayFreq", 2.6f); fire.SetFloat("_Breath", GhostFireBreath);
                fire.SetFloat("_CoreSize", 0.46f); fire.SetFloat("_CoreWidth", 0.42f); fire.SetFloat("_PlainCover", 0.3f);
                fire.SetFloat("_TipStart", 0.6f);
                fire.renderQueue = 3003;
                GhostSaveMat(fire);
            }
            else
            {
                Log("  WARN GhostFire shader missing/error: the ghost fire falls back to flat unlit sheets");
                GhostSmokeMat(GhostMatFire, new Color(0.80f, 0.32f, 1.5f, 0.55f), 3003);
            }

            if (ghostVeilOk)
            {
                // body: luminous pink-lilac glass, brighter denser rim, warm inner light, glitter dust; extremities pale out
                var body = GhostVeilNew(GhostMatBody, new Color(0.68f, 0.30f, 0.90f, 0.57f), new Color(0.90f, 0.60f, 1.0f, 0.46f), 3005);
                body.SetFloat("_Cull", 2f);
                body.SetFloat("_GradPower", 1.3f);
                body.SetColor("_ShadowTint", new Color(0.78f, 0.68f, 0.99f)); body.SetFloat("_Wrap", 0.7f); body.SetFloat("_Glow", 0.12f);
                body.SetColor("_RimColor", new Color(1.0f, 0.62f, 0.92f)); body.SetFloat("_RimPower", 1.6f);
                body.SetFloat("_RimStrength", 1.2f); body.SetFloat("_RimHot", 1.7f); body.SetFloat("_RimAlpha", 0.95f);
                body.SetColor("_InnerColor", new Color(1.0f, 0.72f, 0.80f)); body.SetFloat("_InnerGlow", 0.07f);
                body.SetFloat("_Gloss", 0.8f);
                body.SetColor("_GlitterColor", new Color(1.0f, 0.90f, 0.72f));
                body.SetFloat("_Glitter", 6f); body.SetFloat("_GlitterDensity", 30f); body.SetFloat("_GlitterAmount", 0.8f);
                body.SetFloat("_GlitterSize", 0.23f); body.SetFloat("_Twinkle", 2.6f); body.SetFloat("_GlitterStar", 2.4f);
                // depth of the whole figure, drawn just before the body colour (same shader, depth pass only)
                var bz = GhostVeilNew(GhostMatBodyZ, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f), 3004);
                bz.SetFloat("_ZPass", 1f); bz.SetFloat("_Cull", 2f);
                bz.SetShaderPassEnabled("SRPDefaultUnlit", true);
                bz.SetShaderPassEnabled("UniversalForward", false);

                // hair sheets: deep plum-brown near the head, translucent mauve tips, fine strand lines and a light edge line
                // (warm plum-brown, not grey-violet; every sheet is denser along its middle and pales toward its edges,
                // so stacked locks read as separate soft layers; broad silky folds instead of scratchy strand lines)
                var sheet = GhostVeilNew(GhostMatLock, new Color(0.285f, 0.15f, 0.23f, 0.97f), new Color(0.72f, 0.48f, 0.64f, 0.40f), 3001);
                sheet.SetFloat("_GradPower", 2.1f);
                sheet.SetColor("_ShadowTint", new Color(0.82f, 0.70f, 0.90f)); sheet.SetFloat("_Wrap", 0.8f);
                sheet.SetColor("_RimColor", new Color(0.66f, 0.46f, 0.64f)); sheet.SetFloat("_RimPower", 2.0f);
                sheet.SetFloat("_RimStrength", 0.4f); sheet.SetFloat("_RimAlpha", 0.1f);
                sheet.SetColor("_EdgeColor", new Color(0.94f, 0.78f, 0.88f)); sheet.SetFloat("_EdgeLine", 0.34f);
                sheet.SetFloat("_EdgeWidth", 0.02f); sheet.SetFloat("_EdgeSoft", 0.04f); sheet.SetFloat("_EdgeRootFade", 1f);
                sheet.SetFloat("_EdgeBand", 0.4f); sheet.SetFloat("_EdgeTint", 0.32f); sheet.SetFloat("_EdgeAlpha", 0.8f);
                sheet.SetFloat("_Strands", 11f); sheet.SetFloat("_StrandLight", 0.16f); sheet.SetFloat("_StrandVar", 0.24f);
                sheet.SetFloat("_StrandWave", 1.1f); sheet.SetFloat("_Sheen", 0.5f);
                sheet.SetColor("_GlitterColor", new Color(1.0f, 0.86f, 0.66f));
                sheet.SetFloat("_Glitter", 3.5f); sheet.SetFloat("_GlitterDensity", 16f); sheet.SetFloat("_GlitterAmount", 0.05f);
                sheet.SetFloat("_GlitterSize", 0.2f); sheet.SetFloat("_GlitterStar", 2.2f);
                // the ends of the locks are on ghost fire
                sheet.SetFloat("_Fire", 1f); sheet.SetFloat("_FireStart", 0.66f); sheet.SetVector("_FireNoise", new Vector4(5f, 9f, 0f, 0f));
                sheet.SetColor("_FireColor", GhostFireMid); sheet.SetColor("_FireTipColor", GhostFireTip); sheet.SetFloat("_FireAlpha", 0.85f);
                sheet.SetColor("_FireHotColor", GhostFireInner);
                // outer wisps: the same, lighter and far more transparent (drawn first: they lie behind)
                var wisp = GhostVeilNew(GhostMatWisp, new Color(0.54f, 0.35f, 0.50f, 0.46f), new Color(0.86f, 0.68f, 0.84f, 0.16f), 3000);
                wisp.SetFloat("_GradPower", 1.2f);
                wisp.SetColor("_ShadowTint", new Color(0.84f, 0.74f, 0.94f)); wisp.SetFloat("_Wrap", 0.8f);
                wisp.SetColor("_RimColor", new Color(0.88f, 0.72f, 0.90f)); wisp.SetFloat("_RimStrength", 0.4f); wisp.SetFloat("_RimAlpha", 0.1f);
                wisp.SetColor("_EdgeColor", new Color(1.0f, 0.90f, 0.96f)); wisp.SetFloat("_EdgeLine", 0.42f);
                wisp.SetFloat("_EdgeWidth", 0.02f); wisp.SetFloat("_EdgeSoft", 0.04f); wisp.SetFloat("_EdgeRootFade", 0.7f);
                wisp.SetFloat("_EdgeBand", 0.6f); wisp.SetFloat("_EdgeTint", 0.4f); wisp.SetFloat("_EdgeAlpha", 0.7f);
                wisp.SetFloat("_Strands", 9f); wisp.SetFloat("_StrandLight", 0.2f); wisp.SetFloat("_StrandVar", 0.36f);
                wisp.SetFloat("_StrandWave", 1.1f); wisp.SetFloat("_Sheen", 0.4f);
                wisp.SetColor("_GlitterColor", new Color(1.0f, 0.88f, 0.70f));
                wisp.SetFloat("_Glitter", 3.5f); wisp.SetFloat("_GlitterDensity", 16f); wisp.SetFloat("_GlitterAmount", 0.05f);
                wisp.SetFloat("_GlitterStar", 2.2f);
                wisp.SetFloat("_Fire", 0.9f); wisp.SetFloat("_FireStart", 0.62f); wisp.SetVector("_FireNoise", new Vector4(5f, 9f, 0f, 0f));
                wisp.SetColor("_FireColor", GhostFireMid); wisp.SetColor("_FireTipColor", GhostFireTip); wisp.SetFloat("_FireAlpha", 0.7f);
                wisp.SetColor("_FireHotColor", GhostFireInner);
                // veils: long slim ribbons, almost clear, with a bright warm edge line and a little glitter
                // (the shader ignores the pink scene light, so a neutral white would look grey-green in the scene: keep it pink)
                var veil = GhostVeilNew(GhostMatVeil, new Color(1.0f, 0.70f, 0.92f, 0.42f), new Color(0.90f, 0.72f, 1.0f, 0.28f), 3006);
                veil.SetColor("_ShadowTint", new Color(0.90f, 0.80f, 1.0f)); veil.SetFloat("_Wrap", 0.9f); veil.SetFloat("_Glow", 0.3f);
                veil.SetColor("_RimColor", new Color(1.0f, 0.68f, 0.92f)); veil.SetFloat("_RimPower", 1.5f);
                veil.SetFloat("_RimStrength", 0.9f); veil.SetFloat("_RimHot", 0.5f); veil.SetFloat("_RimAlpha", 0.35f);
                veil.SetColor("_EdgeColor", new Color(1.0f, 0.84f, 0.76f)); veil.SetFloat("_EdgeLine", 1.25f);
                veil.SetFloat("_EdgeWidth", 0.03f); veil.SetFloat("_EdgeSoft", 0.0f);
                veil.SetFloat("_EdgeBand", 0.45f); veil.SetFloat("_EdgeTint", 0f); veil.SetFloat("_EdgeAlpha", 1f);
                veil.SetFloat("_Gloss", 0.22f);
                veil.SetColor("_GlitterColor", new Color(1.0f, 0.92f, 0.76f));
                veil.SetFloat("_Glitter", 4f); veil.SetFloat("_GlitterDensity", 26f); veil.SetFloat("_GlitterAmount", 0.3f);
                veil.SetFloat("_GlitterStar", 2.2f);
                veil.SetFloat("_Fire", 0.9f); veil.SetFloat("_FireStart", 0.70f); veil.SetVector("_FireNoise", new Vector4(3f, 12f, 0f, 0f));
                veil.SetColor("_FireColor", GhostFireMid); veil.SetColor("_FireTipColor", GhostFireTip); veil.SetFloat("_FireAlpha", 0.8f);
                veil.SetColor("_FireHotColor", GhostFireInner);
                // boss head: the same glass as the body, a little paler and denser so the face stays readable; less glitter
                var hd = GhostVeilNew(GhostMatHead, new Color(0.80f, 0.56f, 0.97f, 0.66f), new Color(0.90f, 0.66f, 1.0f, 0.60f), 3005);
                hd.SetFloat("_Cull", 2f);
                hd.SetColor("_ShadowTint", new Color(0.82f, 0.72f, 0.99f)); hd.SetFloat("_Wrap", 0.8f); hd.SetFloat("_Glow", 0.16f);
                hd.SetColor("_RimColor", new Color(1.0f, 0.62f, 0.92f)); hd.SetFloat("_RimPower", 1.9f);
                hd.SetFloat("_RimStrength", 1.1f); hd.SetFloat("_RimHot", 1.4f); hd.SetFloat("_RimAlpha", 0.95f);
                hd.SetColor("_InnerColor", new Color(1.0f, 0.78f, 0.86f)); hd.SetFloat("_InnerGlow", 0.08f);
                hd.SetFloat("_Gloss", 0.6f);
                hd.SetColor("_GlitterColor", new Color(1.0f, 0.90f, 0.72f));
                hd.SetFloat("_Glitter", 5f); hd.SetFloat("_GlitterDensity", 34f); hd.SetFloat("_GlitterAmount", 0.35f);
                hd.SetFloat("_GlitterSize", 0.2f); hd.SetFloat("_Twinkle", 2.6f); hd.SetFloat("_GlitterStar", 2.0f);
                // hair cap and fringe of the boss: the SAME hair as the hair sheets (same colours, root-to-tip gradient, silky
                // strand folds and sheen: GhostHeadMesh gives the cap and the fringe hair-sheet UVs), drawn over the glass head
                var cap = GhostVeilNew(GhostMatCap, new Color(0.285f, 0.15f, 0.23f, 0.97f), new Color(0.72f, 0.48f, 0.64f, 0.40f), 3006);
                cap.SetFloat("_Cull", 2f);
                cap.SetFloat("_GradPower", 2.1f);
                cap.SetColor("_ShadowTint", new Color(0.82f, 0.70f, 0.90f)); cap.SetFloat("_Wrap", 0.8f);
                cap.SetColor("_RimColor", new Color(0.66f, 0.46f, 0.64f)); cap.SetFloat("_RimPower", 2.0f);
                cap.SetFloat("_RimStrength", 0.4f); cap.SetFloat("_RimAlpha", 0.1f);
                cap.SetFloat("_EdgeBand", 0.4f); cap.SetFloat("_EdgeTint", 0.32f); cap.SetFloat("_EdgeAlpha", 1f);
                cap.SetFloat("_Strands", 11f); cap.SetFloat("_StrandLight", 0.16f); cap.SetFloat("_StrandVar", 0.24f);
                cap.SetFloat("_StrandWave", 1.1f); cap.SetFloat("_Sheen", 0.5f);
                cap.SetColor("_GlitterColor", new Color(1.0f, 0.86f, 0.66f));
                cap.SetFloat("_Glitter", 3.5f); cap.SetFloat("_GlitterDensity", 16f); cap.SetFloat("_GlitterAmount", 0.05f);
                cap.SetFloat("_GlitterSize", 0.2f); cap.SetFloat("_GlitterStar", 2.2f);
                foreach (var m in new[] { body, bz, sheet, wisp, veil, hd, cap }) GhostSaveMat(m);
            }
            else
            {
                var glass = Glass(GhostMatBody, new Color(0.79f, 0.55f, 0.93f, 0.58f));
                glass.SetColor("_EdgeColor", new Color(1.1f, 0.90f, 1.04f, 1f));
                glass.SetFloat("_Fresnel", 1.6f); glass.SetFloat("_Rainbow", 0.22f); glass.SetFloat("_EnvFake", 0.7f);
                GhostSmokeMat(GhostMatLock, new Color(0.25f, 0.155f, 0.24f, 0.8f), 3001);
                GhostSmokeMat(GhostMatWisp, new Color(0.47f, 0.34f, 0.55f, 0.4f), 3000);
                var veil = Glass(GhostMatVeil, new Color(1.14f, 1.0f, 0.92f, 0.33f));
                veil.SetColor("_EdgeColor", new Color(1.12f, 0.98f, 0.88f, 1f));
                veil.SetFloat("_Fresnel", 1.5f); veil.SetFloat("_Rainbow", 0.55f); veil.SetFloat("_EnvFake", 0.6f);
                var hd = Glass(GhostMatHead, new Color(0.84f, 0.66f, 0.96f, 0.7f));
                hd.SetColor("_EdgeColor", new Color(1.1f, 0.90f, 1.04f, 1f));
                GhostSmokeMat(GhostMatCap, new Color(0.285f, 0.15f, 0.23f, 0.9f), 3006);
            }
        }

        static void BuildBossGhost()
        {
            ghostUv.Clear();
            ghostVeilOk = mats.ContainsKey(GhostMatBodyZ);                             // the veil-shader materials exist
            GhostBuildBoss();
            GhostBuildCute();
            ghostUv.Clear();
            Log("  ghost: boss form " + GhostTris(BossForm) + " triangles " + GhostBounds(BossForm) + ", friendly form " + GhostTris(CuteForm) + " triangles " + GhostBounds(CuteForm));
        }

        // ------------------------------------------------------------------ helpers
        static int GhostTris(Transform root)
        {
            int n = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null) n += mf.sharedMesh.triangles.Length / 3;
            return n;
        }

        static Vector4 GhostP(float x, float y, float z, float r) { return new Vector4(x, y, z, r); }
        static Vector4 GhostP(Vector3 p, float r) { return new Vector4(p.x, p.y, p.z, r); }
        /// <summary>Hair point given in "picture" coordinates: ix = toward the viewer's right (her left, -X), iy = up.</summary>
        static Vector4 GhostH(float ix, float iy, float z, float w) { return new Vector4(-ix, iy, z, w); }

        static string GhostBounds(Transform root)
        {
            var rs = root.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return "";
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return "x " + b.min.x.ToString("0.00") + ".." + b.max.x.ToString("0.00") + " y " + b.min.y.ToString("0.00") + ".." + b.max.y.ToString("0.00")
                + " z " + b.min.z.ToString("0.00") + ".." + b.max.z.ToString("0.00");
        }

        static float GhostRnd(ref int seed)
        {
            seed = unchecked(seed * 1103515245 + 12345);
            return ((seed >> 8) & 0xFFFF) / 65535f;
        }

        /// <summary>Adds a vertex with its veil-shader data (uv = along, across, opacity, shade).</summary>
        static int GhostV(MeshBuilder mb, Vector3 p, Vector4 uv)
        {
            int i = mb.V(p);
            List<Vector4> l;
            if (!ghostUv.TryGetValue(mb, out l)) { l = new List<Vector4>(); ghostUv[mb] = l; }
            while (l.Count < i) l.Add(GhostUvDefault);
            l.Add(uv);
            return i;
        }

        /// <summary>Sets the veil data of a vertex that was added without GhostV (hm.Sphere, GhostLoft).</summary>
        static void GhostSetUv(MeshBuilder mb, int i, Vector4 uv)
        {
            List<Vector4> l;
            if (!ghostUv.TryGetValue(mb, out l)) { l = new List<Vector4>(); ghostUv[mb] = l; }
            while (l.Count <= i) l.Add(GhostUvDefault);
            l[i] = uv;
        }

        /// <summary>BossPart + the per-vertex veil data. A part whose LAST submesh is the body glass also gets the
        /// body depth material (Unity draws the last submesh again with every extra material), so the depth of the
        /// whole figure is laid down before any body colour.</summary>
        static Transform GhostPart(Transform parent, string name, MeshBuilder mb, Vector3 localPos, params string[] matNames)
        {
            var t = BossPart(parent, name, mb, localPos, matNames);
            var mesh = t.GetComponent<MeshFilter>().sharedMesh;
            List<Vector4> l;
            if (!ghostUv.TryGetValue(mb, out l)) l = new List<Vector4>();
            while (l.Count < mb.verts.Count) l.Add(GhostUvDefault);
            mesh.SetUVs(0, l);
            EditorUtility.SetDirty(mesh);
            ghostUv.Remove(mb);
            if (ghostVeilOk && (matNames[matNames.Length - 1] == GhostMatBody || matNames[matNames.Length - 1] == GhostMatHead))
            {
                var mr = t.GetComponent<MeshRenderer>();
                var ms = new List<Material>(mr.sharedMaterials);
                ms.Add(Mat(GhostMatBodyZ));
                mr.sharedMaterials = ms.ToArray();
            }
            return t;
        }

        /// <summary>Catmull-Rom resample of control points (xyz = position, w = radius / half width).</summary>
        static List<Vector4> GhostSpline(IList<Vector4> cp, int sub)
        {
            var o = new List<Vector4>();
            int n = cp.Count;
            for (int i = 0; i < n - 1; i++)
            {
                Vector4 p0 = cp[Mathf.Max(i - 1, 0)], p1 = cp[i], p2 = cp[i + 1], p3 = cp[Mathf.Min(i + 2, n - 1)];
                for (int k = 0; k < sub; k++)
                {
                    float t = k / (float)sub, t2 = t * t, t3 = t2 * t;
                    Vector4 q = 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
                    q.w = Mathf.Max(q.w, 0.003f);
                    o.Add(q);
                }
            }
            o.Add(cp[n - 1]);
            return o;
        }

        static float GhostCR(float[] v, int i, float t)
        {
            int n = v.Length;
            float p0 = v[Mathf.Max(i - 1, 0)], p1 = v[i], p2 = v[Mathf.Min(i + 1, n - 1)], p3 = v[Mathf.Min(i + 2, n - 1)];
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        /// <summary>Linear lookup in a table sorted by x (ascending or descending).</summary>
        static float GhostLerpTable(float[] xs, float[] ys, float x)
        {
            int n = xs.Length;
            bool asc = xs[n - 1] > xs[0];
            for (int i = 0; i < n - 1; i++)
            {
                float a = xs[i], b = xs[i + 1];
                if (asc ? (x <= b || i == n - 2) : (x >= b || i == n - 2))
                    return Mathf.Lerp(ys[i], ys[i + 1], Mathf.Clamp01(Mathf.InverseLerp(a, b, x)));
            }
            return ys[n - 1];
        }

        /// <summary>Tube with a radius per point (xyz = centre, w = radius), closed with end fans. 'wide' stretches the
        /// section along 'wideAxis' (projected onto the section plane). Used for bones and the opaque head details.</summary>
        static void GhostLoft(MeshBuilder mb, int s, IList<Vector4> pts, int sides, float wide = 1f, Vector3 wideAxis = default(Vector3), Vector3 thinAxis = default(Vector3), IList<float> wides = null)
        {
            int n = pts.Count;
            if (n < 2) return;
            var start = new int[n];
            bool fixedAxis = wideAxis != Vector3.zero;
            Vector3 prevN = Vector3.zero, t0 = Vector3.up, t1 = Vector3.up;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = pts[i];
                Vector3 t = ((Vector3)(i == 0 ? pts[1] - pts[0] : i == n - 1 ? pts[n - 1] - pts[n - 2] : pts[i + 1] - pts[i - 1])).normalized;
                if (i == 0) t0 = t;
                if (i == n - 1) t1 = t;
                Vector3 refv = fixedAxis ? wideAxis : i == 0 ? (Mathf.Abs(t.y) > 0.9f ? Vector3.right : Vector3.up) : prevN;
                Vector3 N = refv - t * Vector3.Dot(refv, t);
                if (N.sqrMagnitude < 1e-6f) N = prevN.sqrMagnitude > 0.5f ? prevN : Vector3.Cross(t, Mathf.Abs(t.z) > 0.9f ? Vector3.up : Vector3.forward);
                N.Normalize();
                Vector3 B = Vector3.Cross(N, t);
                if (thinAxis != Vector3.zero)                       // flat band: the thin direction stays along thinAxis
                {
                    Vector3 b2 = thinAxis - t * Vector3.Dot(thinAxis, t);
                    if (b2.sqrMagnitude > 1e-6f) { B = b2.normalized; N = Vector3.Cross(t, B); }
                }
                prevN = N;
                start[i] = mb.verts.Count;
                float r = pts[i].w, wd = wides != null ? wides[i] : wide;
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    mb.V(p + (Mathf.Cos(a) * wd * N + Mathf.Sin(a) * B) * r);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int j1 = (j + 1) % sides;
                    mb.Quad(s, start[i] + j, start[i] + j1, start[i + 1] + j1, start[i + 1] + j);
                }
            int c0 = mb.V(pts[0]), c1 = mb.V(pts[n - 1]);
            for (int j = 0; j < sides; j++)
            {
                int j1 = (j + 1) % sides;
                mb.TriFacing(s, c0, start[0] + j, start[0] + j1, -t0);
                mb.TriFacing(s, c1, start[n - 1] + j, start[n - 1] + j1, t1);
            }
        }

        // ---- body shell sections: centre + two radii (a along the wide axis, b across it)
        struct GhostSec { public Vector3 p; public float a, b; }
        static GhostSec GhostS(float x, float y, float z, float a, float b) { return new GhostSec { p = new Vector3(x, y, z), a = a, b = b }; }
        static GhostSec GhostS(Vector3 p, float a, float b) { return new GhostSec { p = p, a = a, b = b }; }

        static List<GhostSec> GhostSecSpline(IList<GhostSec> cp, int sub)
        {
            var o = new List<GhostSec>();
            int n = cp.Count;
            for (int i = 0; i < n - 1; i++)
            {
                GhostSec s0 = cp[Mathf.Max(i - 1, 0)], s1 = cp[i], s2 = cp[i + 1], s3 = cp[Mathf.Min(i + 2, n - 1)];
                for (int k = 0; k < sub; k++)
                {
                    float t = k / (float)sub, t2 = t * t, t3 = t2 * t;
                    float w0 = -t + 2f * t2 - t3, w1 = 2f - 5f * t2 + 3f * t3, w2 = t + 4f * t2 - 3f * t3, w3 = -t2 + t3;
                    o.Add(new GhostSec
                    {
                        p = 0.5f * (s0.p * w0 + s1.p * w1 + s2.p * w2 + s3.p * w3),
                        a = Mathf.Max(0.003f, 0.5f * (s0.a * w0 + s1.a * w1 + s2.a * w2 + s3.a * w3)),
                        b = Mathf.Max(0.003f, 0.5f * (s0.b * w0 + s1.b * w1 + s2.b * w2 + s3.b * w3))
                    });
                }
            }
            o.Add(cp[n - 1]);
            return o;
        }

        /// <summary>Smooth limb: elliptical sections along a curve (a = radius along wideAxis, b = radius across),
        /// closed at both ends. uv.x runs from u0 to u1 (0 = torso, 1 = finger tips / toes: the body pales out).</summary>
        static void GhostTube(MeshBuilder mb, int s, IList<GhostSec> secs, int sides, Vector3 wideAxis, float u0 = 0f, float u1 = 0f)
        {
            int n = secs.Count;
            if (n < 2) return;
            var start = new int[n];
            Vector3 prevN = Vector3.zero, t0 = Vector3.up, t1 = Vector3.up;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = secs[i].p;
                Vector3 t = (i == 0 ? secs[1].p - secs[0].p : i == n - 1 ? secs[n - 1].p - secs[n - 2].p : secs[i + 1].p - secs[i - 1].p).normalized;
                if (i == 0) t0 = t;
                if (i == n - 1) t1 = t;
                Vector3 N = wideAxis - t * Vector3.Dot(wideAxis, t);
                if (N.sqrMagnitude < 1e-6f) N = prevN.sqrMagnitude > 0.5f ? prevN : Vector3.Cross(t, Mathf.Abs(t.z) > 0.9f ? Vector3.up : Vector3.forward);
                N.Normalize();
                Vector3 B = Vector3.Cross(N, t);
                prevN = N;
                var uv = new Vector4(Mathf.Lerp(u0, u1, i / (float)(n - 1)), 0.5f, 1f, 0f);
                start[i] = mb.verts.Count;
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    GhostV(mb, p + N * (Mathf.Cos(a) * secs[i].a) + B * (Mathf.Sin(a) * secs[i].b), uv);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int j1 = (j + 1) % sides;
                    mb.Quad(s, start[i] + j, start[i] + j1, start[i + 1] + j1, start[i + 1] + j);
                }
            int c0 = GhostV(mb, secs[0].p, new Vector4(u0, 0.5f, 1f, 0f)), c1 = GhostV(mb, secs[n - 1].p, new Vector4(u1, 0.5f, 1f, 0f));
            for (int j = 0; j < sides; j++)
            {
                int j1 = (j + 1) % sides;
                mb.TriFacing(s, c0, start[0] + j, start[0] + j1, -t0);
                mb.TriFacing(s, c1, start[n - 1] + j, start[n - 1] + j1, t1);
            }
        }

        /// <summary>Thin sheet along a curve: centre c[k], unit width direction wdir[k], half width hw[k]; the section
        /// is gently bowed (camber) and rippled (wave). uv = (arc length 0..1, across 0..1, opacity, shade).</summary>
        static void GhostSheet(MeshBuilder mb, int s, IList<Vector3> c, IList<Vector3> wdir, IList<float> hw, int across,
            float camber, float wave, float opacity, float shade, int seed, IList<float> opacities = null, float rootFade = 0f)
        {
            int n = c.Count;
            if (n < 2) return;
            var len = new float[n];
            for (int k = 1; k < n; k++) len[k] = len[k - 1] + Vector3.Distance(c[k], c[k - 1]);
            float total = Mathf.Max(len[n - 1], 1e-4f);
            var start = new int[n];
            for (int k = 0; k < n; k++)
            {
                Vector3 t = (k == 0 ? c[1] - c[0] : k == n - 1 ? c[n - 1] - c[n - 2] : c[k + 1] - c[k - 1]).normalized;
                Vector3 nrm = Vector3.Cross(t, wdir[k]);
                nrm = nrm.sqrMagnitude < 1e-8f ? Vector3.forward : nrm.normalized;
                float u = len[k] / total, op = opacities != null ? opacities[k] : opacity;
                if (rootFade > 0f) op *= Mathf.SmoothStep(0f, 1f, u / rootFade);       // the lock grows out of the mass without a visible start
                start[k] = mb.verts.Count;
                for (int j = 0; j <= across; j++)
                {
                    float v = j / (float)across, sg = v * 2f - 1f;
                    float bow = camber * (1f - sg * sg) + wave * Mathf.Sin(sg * 2.6f + u * 7f + seed * 1.7f);
                    GhostV(mb, c[k] + wdir[k] * (sg * hw[k]) + nrm * (bow * hw[k]), new Vector4(u, v, op, shade));
                }
            }
            for (int k = 0; k < n - 1; k++)
                for (int j = 0; j < across; j++)
                    mb.Quad(s, start[k] + j, start[k] + j + 1, start[k + 1] + j + 1, start[k + 1] + j);
        }

        /// <summary>One lock of organza hair added to 'mb' (vertices relative to 'pivot'): a wide thin sheet along the
        /// control curve (xyz in the hair root frame, w = half width), lying mostly in the picture plane and tilted by
        /// tilt0..tilt1 degrees about its own length, that narrows into a hook curl at the tip
        /// (curlSign +1 = turns left / counter-clockwise seen from the front, -1 = clockwise).</summary>
        static void GhostLockMesh(MeshBuilder mb, int s, Vector3 pivot, Vector4[] ctrl, int sub, int across, float tilt0, float tilt1, float camber,
            float curlR, float curlTurns, float curlSign, float opacity, float shade, int seed, float rootFade = 0f)
        {
            var pts = GhostSpline(ctrl, sub);
            int main = pts.Count;
            if (curlR > 0.001f)
            {
                Vector3 end = pts[main - 1], dir = pts[main - 1] - pts[main - 2];
                float zEnd = end.z;
                dir.z = 0f;
                dir = dir.sqrMagnitude < 1e-8f ? Vector3.right : dir.normalized;
                Vector3 side = new Vector3(-dir.y, dir.x, 0f) * curlSign;
                float wEnd = pts[main - 1].w;
                Vector3 cc = end + side * curlR;
                int nC = Mathf.Max(5, Mathf.RoundToInt(curlTurns * 12f));
                for (int k = 1; k <= nC; k++)
                {
                    float uu = k / (float)nC, a = uu * curlTurns * Mathf.PI * 2f, R = curlR * (1f - 0.6f * uu);
                    Vector3 p = cc + (-side * Mathf.Cos(a) + dir * Mathf.Sin(a)) * R;
                    p.z = zEnd + 0.04f * uu;
                    pts.Add(GhostP(p, Mathf.Max(0.003f, Mathf.Min(wEnd * Mathf.Pow(1f - uu, 0.85f), R * 0.72f))));
                }
            }
            var c = new List<Vector3>();
            var wd = new List<Vector3>();
            var hw = new List<float>();
            int n = pts.Count;
            Vector3 prevW = Vector3.right;
            for (int i = 0; i < n; i++)
            {
                Vector3 t = ((Vector3)(i == 0 ? pts[1] - pts[0] : i == n - 1 ? pts[n - 1] - pts[n - 2] : pts[i + 1] - pts[i - 1])).normalized;
                Vector3 w0 = Vector3.Cross(Vector3.forward, t);
                w0 = w0.sqrMagnitude < 1e-4f ? prevW : w0.normalized;
                prevW = w0;
                Vector3 n0 = Vector3.Cross(t, w0).normalized;
                float f = i / (float)(n - 1), tilt = Mathf.Lerp(tilt0, tilt1, f) * Mathf.Deg2Rad + 0.22f * Mathf.Sin(f * 5f + seed);
                c.Add((Vector3)pts[i] - pivot);
                wd.Add((w0 * Mathf.Cos(tilt) + n0 * Mathf.Sin(tilt)).normalized);
                // wide locks get a softly scalloped outline (the width swells and narrows along the lock)
                float scallop = across >= 3 && i < main ? 1f + 0.13f * Mathf.Sin(f * 10.5f + seed * 2.1f) * Mathf.SmoothStep(0f, 1f, f * 4f) : 1f;
                hw.Add(pts[i].w * scallop);
            }
            // the inner edge of a tight bend would fold over itself (dark slivers): limit the half width on the inside
            // of the curve and shift the centre line outward by the same amount
            var kap = new float[n];
            for (int i = 1; i < n - 1; i++)
            {
                Vector3 a = c[i] - c[i - 1], b = c[i + 1] - c[i];
                float la = a.magnitude, lb = b.magnitude;
                if (la < 1e-5f || lb < 1e-5f) continue;
                kap[i] = Vector3.Dot((b / lb - a / la) / (0.5f * (la + lb)), wd[i]);
            }
            if (n > 2) { kap[0] = kap[1]; kap[n - 1] = kap[n - 2]; }
            for (int i = 0; i < n; i++)
            {
                float k = (kap[Mathf.Max(i - 1, 0)] + 2f * kap[i] + kap[Mathf.Min(i + 1, n - 1)]) * 0.25f;
                if (Mathf.Abs(k) < 0.01f) continue;
                float inner = Mathf.Min(hw[i], 0.78f / Mathf.Abs(k));
                c[i] -= wd[i] * ((hw[i] - inner) * 0.5f * Mathf.Sign(k));
                hw[i] = (hw[i] + inner) * 0.5f;
            }
            GhostSheet(mb, s, c, wd, hw, across, camber, 0.05f, opacity, shade, seed, null, rootFade);
        }

        /// <summary>A lock as its own part, pivoted at its root (first control point) so it can sway and billow.</summary>
        static Transform GhostLock(Transform parent, string name, string mat, Vector4[] ctrl, float tilt0, float tilt1, float camber,
            float curlR, float curlTurns, float curlSign, float opacity, float shade, int seed, float rootFade = 0f, float fire = 0f)
        {
            var mb = new MeshBuilder(fire > 0f ? 2 : 1);
            Vector3 pivot = ctrl[0];
            // a lock is a broad petal that stays wide to its end and then rolls over in one soft hook (not a tapering tentacle)
            var wide = (Vector4[])ctrl.Clone();
            for (int i = 0; i < wide.Length; i++)
            {
                float f = i / (float)(wide.Length - 1);
                wide[i].w *= Mathf.Lerp(1f, GhostLockTipWiden, f * f);
            }
            ctrl = wide;
            curlR *= 1.3f;
            curlTurns *= 0.6f + 0.25f * ((seed * 7) % 5) / 4f;          // open hooks of different lengths, no rows of identical snails
            GhostLockMesh(mb, 0, pivot, ctrl, 4, 6, tilt0, tilt1, camber, curlR, curlTurns, curlSign, opacity, shade, seed, rootFade);
            if (fire <= 0f) return GhostPart(parent, name, mb, pivot, mat);
            // the end of the lock is on fire: one forked flame rises from the curl (it lives in the lock's mesh and
            // sways with it); 'fire' = its height in hair units
            Vector3 tip = Vector3.zero, mid = Vector3.zero;
            int nv = mb.verts.Count;
            for (int j = 0; j < 7; j++) { tip += mb.verts[nv - 1 - j] / 7f; mid += mb.verts[nv - 1 - j - 7 * 7] / 7f; }
            var fl = new GhostFire(parent, 900 + seed * 13, mb, 1);
            float sg = seed % 2 == 0 ? 1f : -1f;
            GhostFlames(fl, Vector3.Lerp(mid, tip, 0.35f) - fl.up * (fire * 0.12f), 3, fire, fire * 0.17f, new Vector2(sg * 0.10f - 0.14f, 0f), fire * 0.05f);
            var lockPart = GhostPart(parent, name, mb, pivot, mat, GhostMatFire);
            GhostFireData(lockPart, fl);
            return lockPart;
        }

        /// <summary>Smooth ellipsoid (lathe), nicer silhouette than a low icosphere.</summary>
        static void GhostBall(MeshBuilder mb, int s, Vector3 c, Vector3 r, int seg, int rings)
        {
            var prof = new List<Vector2>();
            for (int i = 0; i <= rings; i++)
            {
                float a = Mathf.Lerp(-90f, 90f, i / (float)rings) * Mathf.Deg2Rad;
                prof.Add(new Vector2(Mathf.Max(0.0005f, Mathf.Cos(a)), Mathf.Sin(a)));
            }
            mb.Push(c, Quaternion.identity, r);
            mb.Lathe(s, prof, seg);
            mb.Pop();
        }

        /// <summary>Elegant long bone from a to b: slim waisted shaft, flared rounded ends.</summary>
        static void GhostBone(MeshBuilder mb, int s, Vector3 a, Vector3 b, float shaft, float endA, float endB, int sides = 6)
        {
            Vector3 d = b - a;
            float[] ts = { 0f, 0.03f, 0.085f, 0.19f, 0.5f, 0.81f, 0.915f, 0.97f, 1f };
            float[] rs = { endA * 0.45f, endA * 0.9f, endA, shaft * 1.15f, shaft * 0.88f, shaft * 1.15f, endB, endB * 0.9f, endB * 0.45f };
            var p = new List<Vector4>();
            for (int i = 0; i < ts.Length; i++) p.Add(GhostP(a + d * ts[i], rs[i]));
            GhostLoft(mb, s, p, sides);
        }

        /// <summary>Rib of one side: from the spine round the flank to the front (angles from +X toward +Z, 90 = the
        /// breast bone). It hangs lowest at the flank; 'hook' lifts the free front end of the lower ribs.</summary>
        static void GhostRib(MeshBuilder mb, int s, float sx, float y0, float rx, float rz, float cz, float aEnd, float droop, float hook, float tube, int seg, int sides)
        {
            var p = new List<Vector4>();
            for (int k = 0; k <= seg; k++)
            {
                float f = k / (float)seg, ang = Mathf.Lerp(-72f, aEnd, f), a = ang * Mathf.Deg2Rad;
                float y = y0 - droop * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 1.4f) + hook * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(aEnd - 30f, aEnd, ang));
                float taper = Mathf.Min(1f, 0.5f + 2.6f * Mathf.Min(f, 1f - f));
                p.Add(GhostP(sx * Mathf.Cos(a) * rx, y, cz + Mathf.Sin(a) * rz, tube * taper));
            }
            GhostLoft(mb, s, p, sides);
        }

        // The boss's head: an ellipsoid down to the eye line; below it a V-shaped jaw line that tapers to a small,
        // softly rounded chin (a heart-shaped fashion-illustration face; the cheeks keep the ellipsoid's width). The
        // lower face is a little longer than the ellipsoid, narrower from side to side than from front to back, and
        // its sections slide forward, so the chin sits in front of the neck instead of on top of it.
        // ghostJaw is true only while the boss head is built: the friendly form keeps its plain round face.
        static bool ghostJaw;
        const float GhostJawLen = 1.08f, GhostJawStart = 0.42f, GhostJawTaperX = 0.46f, GhostJawTaperZ = 0.25f, GhostJawFwd = 0.40f;

        /// <summary>Horizontal section of the head at height y above its centre: half width a, half depth b and how
        /// far its centre lies in front of the head centre.</summary>
        static void GhostHeadSection(Vector3 r, float y, out float a, out float b, out float zc)
        {
            if (y >= 0f || !ghostJaw)
            {
                float e = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y / (r.y * r.y)));
                a = r.x * e; b = r.z * e; zc = 0f;
                return;
            }
            float t = Mathf.Min(1f, -y / (r.y * GhostJawLen)), el = Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
            float taper = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GhostJawStart, 1f, t));
            a = r.x * el * (1f - GhostJawTaperX * taper);
            b = r.z * el * (1f - GhostJawTaperZ * taper);
            zc = r.z * GhostJawFwd * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, t));
        }

        /// <summary>Front (+Z) surface of the boss head at offset (x, y) from its centre (z relative to the centre).</summary>
        static float GhostHeadZ(Vector3 r, float x, float y)
        {
            float a, b, zc;
            GhostHeadSection(r, y, out a, out b, out zc);
            float k = a > 1e-5f ? 1f - x * x / (a * a) : 0f;
            return zc + b * Mathf.Sqrt(Mathf.Max(0.0004f, k));
        }

        /// <summary>The glass head of the boss (GhostHeadSection): a lathe whose rings follow the jaw line.</summary>
        static void GhostHeadBall(MeshBuilder mb, int s, Vector3 c, Vector3 r, int seg, int rings)
        {
            var prof = new List<Vector2>();
            for (int i = 0; i <= rings; i++)
            {
                float lat = Mathf.Lerp(-90f, 90f, i / (float)rings) * Mathf.Deg2Rad;
                prof.Add(new Vector2(Mathf.Cos(lat), Mathf.Sin(lat)));
            }
            mb.Push(c, Quaternion.identity, Vector3.one);
            mb.Lathe(s, prof, seg, false, false, (ring, th, p) =>
            {
                float y = prof[ring].y * (prof[ring].y < 0f ? r.y * GhostJawLen : r.y), a, b, zc;
                GhostHeadSection(r, y, out a, out b, out zc);
                a = Mathf.Max(a, 0.0005f); b = Mathf.Max(b, 0.0005f);
                return new Vector3(a * Mathf.Cos(th), y, zc + b * Mathf.Sin(th));
            });
            mb.Pop();
        }

        /// <summary>Point on the front (+Z) half of an ellipsoid at offset (x, y) from its centre, lifted along the normal.
        /// While the boss head is built (ghostJaw) the surface is the head with the V-shaped jaw instead.</summary>
        static Vector3 GhostEll(Vector3 c, Vector3 r, float x, float y, float lift, out Vector3 n)
        {
            if (ghostJaw)
            {
                const float e = 0.003f;
                float hz = GhostHeadZ(r, x, y);
                n = new Vector3(-(GhostHeadZ(r, x + e, y) - GhostHeadZ(r, x - e, y)) / (2f * e), -(GhostHeadZ(r, x, y + e) - GhostHeadZ(r, x, y - e)) / (2f * e), 1f).normalized;
                return c + new Vector3(x, y, hz) + n * lift;
            }
            float k = 1f - x * x / (r.x * r.x) - y * y / (r.y * r.y);
            float z = r.z * Mathf.Sqrt(Mathf.Max(0.0004f, k));
            n = new Vector3(x / (r.x * r.x), y / (r.y * r.y), z / (r.z * r.z)).normalized;
            return c + new Vector3(x, y, z) + n * lift;
        }
        static Vector3 GhostEll(Vector3 c, Vector3 r, float x, float y, float lift)
        {
            Vector3 n;
            return GhostEll(c, r, x, y, lift, out n);
        }

        /// <summary>Curved line drawn on an ellipsoid face from x0 to x1 (sag > 0 = smile "U", sag below 0 = arch).</summary>
        static void GhostFaceArc(MeshBuilder mb, int s, Vector3 c, Vector3 r, float x0, float x1, float y, float sag, float tube, int seg, float slant = 0f)
        {
            var p = new List<Vector4>();
            for (int k = 0; k <= seg; k++)
            {
                float u = k / (float)seg * 2f - 1f;
                float x = Mathf.Lerp(x0, x1, k / (float)seg);
                float yy = y - sag * (1f - u * u) + slant * u;
                float rr = tube * (0.45f + 0.55f * Mathf.Sqrt(Mathf.Max(0f, 1f - u * u)));
                p.Add(GhostP(GhostEll(c, r, x, yy, tube * 0.35f), rr));
            }
            GhostLoft(mb, s, p, 5);
        }

        /// <summary>Flat blob (eye dot, blush) lying on an ellipsoid face.</summary>
        static void GhostFaceDot(MeshBuilder mb, int s, Vector3 c, Vector3 r, float x, float y, Vector3 radii, int subdiv, float lift = 0f)
        {
            Vector3 n;
            Vector3 p = GhostEll(c, r, x, y, lift, out n);
            mb.Push(p, Quaternion.LookRotation(n, Vector3.up), Vector3.one);
            mb.Sphere(s, Vector3.zero, radii, subdiv);
            mb.Pop();
        }

        /// <summary>Veil ribbon along a curve given in the leg frame (xyz = centre, w = half width); the band stands
        /// upright and twists along its length; it fades out toward both ends.</summary>
        static MeshBuilder GhostVeilRibbon(int seg, float twist, float opacity, int seed, GhostCurveFn f)
        {
            var mb = new MeshBuilder(1);
            var c = new List<Vector3>();
            var wd = new List<Vector3>();
            var hw = new List<float>();
            var op = new List<float>();
            for (int k = 0; k <= seg; k++)
            {
                float t = k / (float)seg;
                Vector4 q = f(t);
                Vector3 p = q;
                Vector3 radial = new Vector3(p.x, 0f, p.z);
                radial = radial.sqrMagnitude < 1e-6f ? Vector3.right : radial.normalized;
                float tw = 0.15f + twist * Mathf.Sin(t * Mathf.PI * 3f + seed);           // the band stands upright and leans to and fro
                c.Add(p);
                wd.Add((Vector3.up * Mathf.Cos(tw) + radial * Mathf.Sin(tw)).normalized);
                hw.Add(q.w);
                op.Add(opacity * Mathf.Lerp(0.25f, 1f, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * t)), 0.5f)));
            }
            GhostSheet(mb, 0, c, wd, hw, 4, 0.3f, 0.05f, opacity, 0f, seed, op);
            return mb;
        }

        // ------------------------------------------------------------------ ghost fire
        /// <summary>Flame geometry collected in a MeshBuilder (its own, or the last submesh of a hair lock). Every
        /// tongue is a strip of 3 vertices per ring that the fire shader turns toward the camera; uv0 = (along, across,
        /// opacity / heat boost, seed) goes through GhostV like the veil data, uv1 = (centre, half width) and
        /// uv2 = (tangent, length) are kept here. up / right / fwd = the boss's axes in the local frame of the part's
        /// parent, so flames rise straight up whatever the limb they sit on is doing.</summary>
        sealed class GhostFire
        {
            public readonly MeshBuilder mb;
            public readonly int sub;
            public readonly List<Vector4> uv1 = new List<Vector4>(), uv2 = new List<Vector4>();
            public Vector3 up, right, fwd;
            public int seed, tongues;
            // box around everything the shader can draw of the tongues (in the space of the mesh vertices)
            public Vector3 reachMin = Vector3.one * float.MaxValue, reachMax = Vector3.one * float.MinValue;
            public GhostFire(Transform parent, int seed, MeshBuilder into = null, int sub = 0)
            {
                mb = into ?? new MeshBuilder(1);
                this.sub = sub;
                this.seed = seed;
                up = GhostDirIn(parent, new Vector3(-0.06f, 1f, 0f));           // a breath of the wind that carries her hair
                right = GhostDirIn(parent, Vector3.right);
                right = (right - up * Vector3.Dot(right, up)).normalized;
                fwd = Vector3.Cross(right, up).normalized;
            }
            /// <summary>Vertices added with plain MeshBuilder calls (hair, a glow core) get neutral fire data.</summary>
            public void Pad()
            {
                while (uv1.Count < mb.verts.Count) { uv1.Add(Vector4.zero); uv2.Add(new Vector4(0f, 1f, 0f, 0f)); }
            }
            /// <summary>The shader can draw up to r away from p (in any direction: the strip faces the camera).</summary>
            public void Reach(Vector3 p, float r)
            {
                reachMin = Vector3.Min(reachMin, p - Vector3.one * r);
                reachMax = Vector3.Max(reachMax, p + Vector3.one * r);
            }
        }

        /// <summary>Direction given in the boss's frame (+Z = toward the track), expressed in 'parent's local frame.</summary>
        static Vector3 GhostDirIn(Transform parent, Vector3 bossDir)
        {
            return parent.InverseTransformDirection(BossForm.TransformDirection(bossDir.normalized)).normalized;
        }

        /// <summary>One flame tongue: it rises from 'root' along 'dir' for 'len' and bends in an S toward lean
        /// (x = the boss's right, y = forward; its length = sideways drift of the tip as a fraction of len);
        /// curl = how far it bows the other way first. width = largest half width of the strip (the visible flame is
        /// narrower, see the shader). baseW = width at the root: 0 = round bottom (a fireball), 0.7 = a flame cut
        /// off flat (only where the cut is hidden inside her). Default: a rounded bottom, so a flame in mid-air
        /// never looks like a paper cut-out standing on a shelf.</summary>
        static void GhostTongue(GhostFire f, Vector3 root, Vector3 dir, float len, float width, Vector2 lean, float curl, float opacity = 1f, int seg = 12, float baseW = 0.16f)
        {
            f.Pad();
            Vector3 side = f.right * lean.x + f.fwd * lean.y;
            float lm = side.magnitude;
            side = lm < 1e-4f ? f.right : side / lm;
            side = side - dir * Vector3.Dot(side, dir);
            side = side.sqrMagnitude < 1e-6f ? f.right : side.normalized;
            float seedV = GhostRnd(ref f.seed);
            var c = new Vector3[seg + 1];
            float L = 0f;
            for (int k = 0; k <= seg; k++)
            {
                float u = k / (float)seg;
                c[k] = root + dir * (len * u) + side * (len * (lm * u * u - curl * Mathf.Sin(u * Mathf.PI * 1.3f)));
                if (k > 0) L += Vector3.Distance(c[k], c[k - 1]);
            }
            const float bulb = 0.22f;
            int first = f.mb.verts.Count;
            for (int k = 0; k <= seg; k++)
            {
                float u = k / (float)seg;
                Vector3 t = (k == 0 ? c[1] - c[0] : k == seg ? c[seg] - c[seg - 1] : c[k + 1] - c[k - 1]).normalized;
                float rise = Mathf.Min(1f, u / bulb);
                float hw = width * Mathf.Lerp(baseW, 1f, Mathf.Sqrt(Mathf.Max(0f, 1f - (1f - rise) * (1f - rise))))
                    * (u < bulb ? 1f : Mathf.Pow(Mathf.Max(0f, (1f - u) / (1f - bulb)), 0.8f));
                hw = Mathf.Max(hw, width * 0.04f);
                // (as in the vertex shader: width pulse, tip sway of up to 1.5 x _Sway x length, 8 % stretch)
                f.Reach(c[k], hw * (1f + GhostFireBreath) + L * (1.5f * GhostFireSway * u * Mathf.Sqrt(u) + 0.08f * u));
                Vector3 wd = Vector3.Cross(t, Vector3.Cross(side, t)).normalized;       // flat fallback sheet: in the plane of the S-bend
                for (int j = 0; j < 3; j++)
                {
                    GhostV(f.mb, c[k] + wd * ((j - 1) * hw), new Vector4(u, j * 0.5f, opacity, seedV));
                    f.uv1.Add(new Vector4(c[k].x, c[k].y, c[k].z, hw));
                    f.uv2.Add(new Vector4(t.x, t.y, t.z, L));
                }
            }
            for (int k = 0; k < seg; k++)
                for (int j = 0; j < 2; j++)
                {
                    int a = first + k * 3 + j;
                    f.mb.Quad(f.sub, a, a + 1, a + 4, a + 3);
                }
            f.tongues++;
        }

        /// <summary>One fire: a tall tongue and n-1 shorter ones that grow out of (nearly) the same root and fork away to
        /// both sides, so the whole reads as ONE flame with several licking tips, not as a row of little cones. The side
        /// tongues are added first (the tall one, with the hot core, is drawn over their roots) and are a little
        /// dimmer. 'lean' as in GhostTongue (the common drift of the whole fire); spread = distance between the roots.
        /// loose > 0: a slim comma of flame that has come loose above the tall tongue (only on big fires: tiny round
        /// ones read as water drops).</summary>
        static void GhostFlames(GhostFire f, Vector3 root, int n, float len, float width, Vector2 lean, float spread, float opacity = 1f, float loose = 0f)
        {
            for (int k = 1; k < n; k++)
            {
                float r1 = GhostRnd(ref f.seed), r2 = GhostRnd(ref f.seed), r3 = GhostRnd(ref f.seed);
                float sgn = k % 2 == 1 ? 1f : -1f, ring = (k + 1) / 2;
                float kk = Mathf.Lerp(0.72f, 0.42f, Mathf.Clamp01((ring - 1f) * 0.45f + 0.35f * r2));
                Vector3 off = f.right * (sgn * spread * (0.6f + 0.4f * r3) * ring) + f.fwd * (spread * (r1 - 0.5f)) + f.up * (len * 0.02f * ring);
                GhostTongue(f, root + off, f.up, len * kk, width * Mathf.Lerp(0.8f, 0.62f, r2),
                    lean + new Vector2(sgn * (0.36f + 0.26f * r3) * Mathf.Sqrt(ring), (r1 - 0.5f) * 0.2f), -sgn * (0.08f + 0.08f * r1), opacity * 0.82f, 10);
            }
            float q1 = GhostRnd(ref f.seed), q2 = GhostRnd(ref f.seed), q3 = GhostRnd(ref f.seed);
            float cs = q1 > 0.5f ? 1f : -1f;
            GhostTongue(f, root, f.up, len, width, lean, 0.13f + 0.06f * q2, opacity, 14);      // always an S: it bows away from its lean first
            if (loose > 0f)
            {
                float h = 0.80f + 0.08f * q3, sx = lean.x * h * h - cs * 0.05f;
                GhostTongue(f, root + f.up * (len * h) + f.right * (len * sx), f.up, len * 0.30f * loose, width * 0.30f,
                    new Vector2(cs * 0.55f, 0f), cs * 0.16f, opacity, 8, 0f);
            }
        }

        /// <summary>Creates the part for collected flames (plus optional extra submeshes), pivoted at 'pivot'.
        /// order: MeshRenderer.sortingOrder. 0 = drawn between the hair and the glass body (seen THROUGH the body:
        /// the soul flame, the aura behind her back); 1 = drawn after everything of hers and hidden by the body's depth
        /// where it is behind her (flames on her shoulders, arms, feet; the will-o'-the-wisps).</summary>
        static Transform GhostFirePart(Transform parent, string name, GhostFire f, Vector3 pivot, int order, params string[] matNames)
        {
            f.Pad();
            for (int i = 0; i < f.mb.verts.Count; i++)
            {
                f.mb.verts[i] -= pivot;
                Vector4 q = f.uv1[i];
                f.uv1[i] = new Vector4(q.x - pivot.x, q.y - pivot.y, q.z - pivot.z, q.w);
            }
            if (f.tongues > 0) { f.reachMin -= pivot; f.reachMax -= pivot; }
            var t = GhostPart(parent, name, f.mb, pivot, matNames);
            GhostFireData(t, f);
            t.GetComponent<MeshRenderer>().sortingOrder = order;
            return t;
        }

        /// <summary>Writes the flame data (uv1, uv2) of 'f' into the mesh of an existing part.</summary>
        static void GhostFireData(Transform part, GhostFire f)
        {
            f.Pad();
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            mesh.SetUVs(1, f.uv1); mesh.SetUVs(2, f.uv2);
            if (f.tongues > 0)
            {
                // the shader turns the strips toward the camera, sways and stretches them: the bounds must hold all of
                // that, or a flame at the edge of the screen is culled while part of it is still in view
                var b = mesh.bounds;
                b.Encapsulate(f.reachMin); b.Encapsulate(f.reachMax);
                mesh.bounds = b;
            }
            EditorUtility.SetDirty(mesh);
        }

        /// <summary>Flames flicker: quick noisy stretch and lean (on top of the shader's own burning).</summary>
        static void GhostFlicker(Transform part, float phase, float amount = 1f)
        {
            BossMotion(part, Vector3.zero, 1f, new Vector3(0f, 0f, 3.5f * amount), 3.2f, new Vector3(0.05f, 0.13f, 0.05f) * amount, 6.5f, phase: phase, flicker: true);
        }

        /// <summary>A will-o'-the-wisp: a fireball (round flame with a glowing core) whose tail licks upward. It circles
        /// slowly round 'centre' (in 'parent') and bobs.</summary>
        static void GhostWisp(Transform parent, string name, Vector3 centre, float size, float orbit, float spinDeg, float phase, int seed)
        {
            var pivot = BossGroup(parent, name + "_Orbit", centre);
            BossMotion(pivot, new Vector3(0f, 0.07f, 0f), 1.3f, new Vector3(0f, 0f, 4f), 0.9f, phase: phase, spin: new Vector3(0f, spinDeg, 0f));
            var mb = new MeshBuilder(2);
            var f = new GhostFire(pivot, seed, mb, 0);
            Vector3 o = Vector3.zero;
            // four shorter tongues fork away from the tall one, to all four sides: the wisp turns as it circles, and
            // from every side at least two of them show (a lone round tongue would read as a water drop)
            float[] wl = { 0.82f, 0.70f, 0.76f, 0.64f };
            for (int k = 0; k < 4; k++)
            {
                Vector2 d = k == 0 ? new Vector2(1f, 0.15f) : k == 1 ? new Vector2(-1f, -0.15f) : k == 2 ? new Vector2(0.15f, 1f) : new Vector2(-0.15f, -1f);
                GhostTongue(f, o - f.up * (0.2f * size) + (f.right * d.x + f.fwd * d.y) * (0.10f * size), f.up, wl[k] * size, 0.2f * size, d * 0.55f, k % 2 == 0 ? -0.13f : 0.13f, 1f, 10, 0f);
            }
            GhostTongue(f, o - f.up * (0.26f * size), f.up, 1.3f * size, 0.36f * size, new Vector2(0.14f, 0f), 0.16f, 1.15f, 16, 0f);
            mb.Sphere(1, o, Vector3.one * (0.10f * size), 1);                       // glowing core
            var w = GhostFirePart(pivot, name, f, Vector3.zero, 1, GhostMatFire, GhostMatBone);
            w.localPosition = new Vector3(orbit, 0f, 0f);
            GhostFlicker(w, phase * 1.7f + 0.5f, 0.8f);
        }

        // ------------------------------------------------------------------ boss form: the ghost lady
        /// <summary>Forward lean of the torso centre line (m) at height y above the hip joints.</summary>
        static float GhostTorsoCz(float y)
        {
            return 0.028f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.8f, y)) - 0.012f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.95f, 1.15f, y));
        }

        /// <summary>Sideways S-bend of the torso (m) at height y: hips swing to her left, the rib cage to her right.</summary>
        static float GhostTorsoBend(float y)
        {
            return 0.05f * Mathf.Sin(Mathf.PI * (Mathf.Clamp(y, -0.2f, 1.45f) - 0.4f) / 0.9f);
        }

        // rib cage: height of the breast-bone end, half width
        static readonly float[] GhostRibY = { 0.965f, 0.915f, 0.86f, 0.805f, 0.75f, 0.70f, 0.652f, 0.61f };
        static readonly float[] GhostRibRx = { 0.106f, 0.150f, 0.180f, 0.196f, 0.200f, 0.190f, 0.174f, 0.152f };
        static readonly float[] GhostRibEnd = { 80f, 81f, 81f, 79f, 74f, 60f, 46f, 30f };

        /// <summary>The torso: one smooth glass shell from the hips to the neck (submesh 1) and the bones (submesh 0).</summary>
        static MeshBuilder GhostTorsoMesh()
        {
            var tm = new MeshBuilder(2);                 // bone, body glass (the glass must be the last submesh)
            // ---- shell: horizontal sections (height, half width, half depth front, half depth back)
            float[] ky = { -0.175f, -0.13f, -0.05f, 0.04f, 0.14f, 0.26f, 0.39f, 0.52f, 0.65f, 0.78f, 0.90f, 0.985f, 1.045f, 1.10f, 1.19f, 1.30f, 1.39f, 1.42f };
            // (an hourglass: rounded hips, a narrow waist, a soft rib cage, sloping shoulders, a long neck)
            float[] kw = { 0.03f, 0.19f, 0.305f, 0.345f, 0.335f, 0.262f, 0.178f, 0.186f, 0.226f, 0.256f, 0.268f, 0.258f, 0.180f, 0.104f, 0.080f, 0.074f, 0.064f, 0.02f };
            float[] kf = { 0.02f, 0.11f, 0.165f, 0.172f, 0.152f, 0.126f, 0.110f, 0.118f, 0.138f, 0.158f, 0.150f, 0.124f, 0.098f, 0.080f, 0.072f, 0.070f, 0.060f, 0.02f };
            float[] kb = { 0.02f, 0.125f, 0.200f, 0.228f, 0.210f, 0.150f, 0.108f, 0.112f, 0.130f, 0.144f, 0.142f, 0.126f, 0.104f, 0.084f, 0.072f, 0.070f, 0.060f, 0.02f };
            const int sub = 2, sides = 24;
            var ry = new List<float>(); var rw = new List<float>(); var rf = new List<float>(); var rb = new List<float>();
            for (int i = 0; i < ky.Length - 1; i++)
                for (int k = 0; k < sub; k++)
                {
                    float t = k / (float)sub;
                    ry.Add(GhostCR(ky, i, t)); rw.Add(Mathf.Max(0.01f, GhostCR(kw, i, t))); rf.Add(Mathf.Max(0.01f, GhostCR(kf, i, t))); rb.Add(Mathf.Max(0.01f, GhostCR(kb, i, t)));
                }
            ry.Add(ky[ky.Length - 1]); rw.Add(kw[kw.Length - 1]); rf.Add(kf[kf.Length - 1]); rb.Add(kb[kb.Length - 1]);
            var prof = new List<Vector2>();
            for (int i = 0; i < ry.Count; i++) prof.Add(new Vector2(1f, ry[i]));
            tm.Lathe(1, prof, sides, true, true, (ring, th, p) =>
            {
                float y = ry[ring], ca = Mathf.Cos(th), sa = Mathf.Sin(th);
                float z = (sa >= 0f ? rf[ring] : rb[ring]) * sa;
                if (sa > 0f)                                                              // soft chest contour (stylised mannequin)
                {
                    float dy = (y - 0.79f) / 0.085f, d1 = (th - 1.10f) / 0.40f, d2 = (th - 2.04f) / 0.40f;
                    z += 0.064f * Mathf.Exp(-dy * dy) * (Mathf.Exp(-d1 * d1) + Mathf.Exp(-d2 * d2)) * sa;
                }
                return new Vector3(rw[ring] * ca, y, GhostTorsoCz(y) + z);
            });

            // ---- spine: a chain of little vertebrae, S-curved, from the sacrum into the skull
            var spine = new List<Vector4>();
            const int nv = 38;                           // (it ends inside the neck, level with the tip of the chin: seen through the glass face it would draw a white line down the chin)
            for (int i = 0; i <= nv; i++)
            {
                float f = i / (float)nv, y = Mathf.Lerp(0.10f, 1.216f, f);
                float back = Mathf.Lerp(0.05f, 0.082f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.78f, y)));
                back = Mathf.Lerp(back, 0.008f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.95f, 1.14f, y)));
                float r = Mathf.Lerp(0.034f, 0.021f, i / 40f) * (i % 2 == 0 ? 1.2f : 0.7f);
                spine.Add(GhostP(0f, y, GhostTorsoCz(y) - back, r));
            }
            GhostLoft(tm, 0, spine, 5);

            // ---- ribs (the lower ones stop short of the breast bone and curl up), breast bone, collar bones
            for (int i = 0; i < GhostRibY.Length; i++)
                foreach (float sx in new[] { 1f, -1f })
                    GhostRib(tm, 0, sx, GhostRibY[i], GhostRibRx[i], GhostRibRx[i] * 0.62f, GhostTorsoCz(GhostRibY[i]), GhostRibEnd[i], 0.05f,
                        i >= 5 ? 0.035f : 0.008f, i == 0 ? 0.021f : 0.026f, 11, 4);
            var st = new List<Vector4>();
            float[] sty = { 1.0f, 0.975f, 0.93f, 0.86f, 0.79f, 0.735f, 0.70f };
            float[] str = { 0.014f, 0.032f, 0.027f, 0.024f, 0.024f, 0.017f, 0.007f };
            for (int i = 0; i < sty.Length; i++)
                st.Add(GhostP(0f, sty[i], GhostTorsoCz(sty[i]) + GhostLerpTable(GhostRibY, GhostRibRx, sty[i] - 0.01f) * 0.62f * 0.985f, str[i]));
            GhostLoft(tm, 0, st, 6, 1.5f, Vector3.right);
            foreach (float sx in new[] { 1f, -1f })
            {
                float zs = st[1].z;
                GhostLoft(tm, 0, GhostSpline(new[] { GhostP(sx * 0.022f, 0.985f, zs, 0.022f), GhostP(sx * 0.10f, 0.998f, zs * 0.95f + 0.008f, 0.016f),
                    GhostP(sx * 0.185f, 1.006f, zs * 0.55f, 0.015f), GhostP(sx * 0.258f, 0.994f, 0.006f, 0.022f) }, 3), 5);
                // hip bone: an egg-shaped ring with a thick crest (two of them + the sacrum read as a butterfly)
                Vector3 hcn = new Vector3(sx * 0.126f, 0.062f, -0.004f);
                Vector3 U = new Vector3(sx * Mathf.Cos(24f * Mathf.Deg2Rad), 0f, -Mathf.Sin(24f * Mathf.Deg2Rad));
                Vector3 Vv = new Vector3(sx * 0.2f, 1f, 0.04f).normalized;
                var ring = new List<Vector4>();
                const int rs = 16;
                for (int k = 0; k <= rs; k++)
                {
                    float a = k * Mathf.PI * 2f / rs, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    ring.Add(GhostP(hcn + U * (ca * 0.108f * (1f + 0.14f * sa)) + Vv * (sa * 0.126f),
                        0.026f + 0.018f * Mathf.Max(0f, sa) + 0.008f * Mathf.Max(0f, ca)));
                }
                GhostLoft(tm, 0, ring, 5);
                GhostLoft(tm, 0, new[] { GhostP(sx * 0.012f, -0.068f, 0.03f, 0.016f), GhostP(sx * 0.055f, -0.062f, 0.022f, 0.02f), GhostP(sx * 0.098f, -0.05f, 0.008f, 0.018f) }, 4);
            }
            GhostLoft(tm, 0, new[] { GhostP(0f, 0.17f, -0.058f, 0.03f), GhostP(0f, 0.11f, -0.062f, 0.058f), GhostP(0f, 0.02f, -0.055f, 0.042f),
                GhostP(0f, -0.06f, -0.04f, 0.02f), GhostP(0f, -0.1f, -0.025f, 0.008f) }, 6, 1.25f, Vector3.right);
            for (int i = 0; i < tm.verts.Count; i++)
            {
                Vector3 v = tm.verts[i];
                v.x += GhostTorsoBend(v.y);
                tm.verts[i] = v;
            }
            return tm;
        }

        static MeshBuilder GhostHandMesh(float side)
        {
            var mb = new MeshBuilder(2);                 // bone, body glass
            GhostTube(mb, 1, GhostSecSpline(new[] { GhostS(0f, 0.04f, 0f, 0.02f, 0.017f), GhostS(0f, -0.015f, 0f, 0.029f, 0.018f),
                GhostS(0f, -0.075f, 0f, 0.041f, 0.0155f), GhostS(0f, -0.125f, 0f, 0.040f, 0.013f), GhostS(0f, -0.152f, 0f, 0.028f, 0.009f) }, 2), 8, Vector3.right, 0.45f, 0.62f);
            mb.Sphere(0, new Vector3(0f, -0.028f, 0f), new Vector3(0.021f, 0.019f, 0.009f), 0);            // wrist bones
            float[] len = { 0.14f, 0.16f, 0.148f, 0.112f };
            for (int f = 0; f < 5; f++)
            {
                Vector3 root, dir; float L, r0;
                if (f < 4)
                {
                    float a = side * (-17f + 10.5f * f) * Mathf.Deg2Rad;
                    root = new Vector3(side * (-0.031f + 0.0205f * f), -0.128f, 0f);
                    dir = new Vector3(Mathf.Sin(a), -Mathf.Cos(a), 0f);
                    L = len[f]; r0 = 0.0145f;
                }
                else
                {
                    float a = -side * 44f * Mathf.Deg2Rad;                    // thumb on the body side
                    root = new Vector3(-side * 0.033f, -0.045f, 0.004f);
                    dir = new Vector3(Mathf.Sin(a), -Mathf.Cos(a), 0f);
                    L = 0.105f; r0 = 0.016f;
                }
                // relaxed: the finger curls a little toward the palm
                Vector3 k1 = root + dir * (L * 0.36f) + new Vector3(0f, 0f, 0.004f), k2 = root + dir * (L * 0.7f) + new Vector3(0f, 0f, -0.006f);
                Vector3 end = root + dir * L + new Vector3(0f, 0f, -0.03f);
                GhostTube(mb, 1, new[] { GhostS(root - dir * 0.014f, r0 * 0.8f, r0 * 0.8f), GhostS(root + dir * 0.012f, r0, r0), GhostS(k1, r0 * 0.9f, r0 * 0.9f),
                    GhostS(k2, r0 * 0.76f, r0 * 0.76f), GhostS(Vector3.Lerp(k2, end, 0.75f), r0 * 0.58f, r0 * 0.58f), GhostS(end, r0 * 0.26f, r0 * 0.26f) }, 5, Vector3.right, 0.62f, 1f);
                GhostLoft(mb, 0, new[] { GhostP(0f, -0.03f, 0f, 0.008f), GhostP(root, 0.0085f), GhostP(k1, 0.0075f), GhostP(k2, 0.006f), GhostP(Vector3.Lerp(k2, end, 0.8f), 0.0035f) }, 3);
            }
            return mb;
        }

        static MeshBuilder GhostHeadMesh(Vector3 hc, Vector3 hr, float hs)
        {
            var hm = new MeshBuilder(4);                                                 // ink, blush, hair cap, glass head (last)
            const int sInk = 0, sBlush = 1, sCap = 2, sSkin = 3;
            hm.Push(Vector3.zero, Quaternion.identity, Vector3.one * hs);
            ghostJaw = true;                                                             // V-shaped jaw, small pointed chin: GhostEll follows it
            GhostHeadBall(hm, sSkin, hc, hr, 28, 20);
            // small ears
            foreach (float side in new[] { 1f, -1f })
                hm.Sphere(sSkin, hc + new Vector3(side * (hr.x - 0.006f), -0.035f, -0.035f), new Vector3(0.022f, 0.058f, 0.04f), 1);
            // hair cap: the same translucent hair as the big hair sheets. Its strands run from the parting (front-top, on
            // her left) over the skull to the nape: uv.x = along (lighter toward the back, where it meets the hair mass),
            // uv.y = across, folded so that there is no seam and no sheet edge
            {
                Vector3 cc = hc + new Vector3(0f, 0.05f, -0.055f), cr = new Vector3(0.247f, 0.312f, 0.264f);
                int v0 = hm.verts.Count;
                hm.Sphere(sCap, cc, cr, 2, 0.03f, 2f, 11);
                Vector3 pole = new Vector3(-0.22f, 0.78f, 0.58f).normalized;
                Vector3 e1 = Vector3.Cross(pole, Vector3.forward).normalized, e2 = Vector3.Cross(pole, e1);
                for (int k = v0; k < hm.verts.Count; k++)
                {
                    Vector3 q = hm.verts[k] / hs - cc;
                    Vector3 d = new Vector3(q.x / cr.x, q.y / cr.y, q.z / cr.z);
                    if (d.sqrMagnitude < 1e-8f) d = Vector3.up;
                    d.Normalize();
                    float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(d, pole), -1f, 1f)) / Mathf.PI;          // 0 at the parting .. 1 at the nape
                    float az = Mathf.Atan2(Vector3.Dot(d, e2), Vector3.Dot(d, e1)) / Mathf.PI;               // -1 .. 1 around the parting
                    GhostSetUv(hm, k, new Vector4(0.05f + 0.40f * ang, 0.16f + 0.68f * Mathf.Abs(az), 1f, 0.05f));
                }
            }
            // fringe: parted on her left, sweeping across the forehead and down her right temple; a short tuft on the other side
            // (strands run along each lock, which gets a little lighter and thinner toward its end, like the hair sheets)
            var fringeA = GhostSpline(new[] { GhostP(GhostEll(hc, hr, -0.115f, 0.225f, -0.01f), 0.045f), GhostP(GhostEll(hc, hr, -0.02f, 0.205f, -0.012f), 0.07f),
                GhostP(GhostEll(hc, hr, 0.09f, 0.16f, -0.012f), 0.074f), GhostP(GhostEll(hc, hr, 0.17f, 0.06f, -0.01f), 0.058f),
                GhostP(GhostEll(hc, hr, 0.208f, -0.07f, -0.004f), 0.03f) }, 3);
            var fringeB = GhostSpline(new[] { GhostP(GhostEll(hc, hr, -0.10f, 0.235f, -0.012f), 0.05f), GhostP(GhostEll(hc, hr, -0.175f, 0.13f, -0.012f), 0.056f),
                GhostP(GhostEll(hc, hr, -0.213f, 0.0f, -0.004f), 0.028f) }, 3);
            int fi = 0;
            foreach (var fr in new[] { fringeA, fringeB })
            {
                const int fs = 6;
                int v0 = hm.verts.Count, n = fr.Count;
                GhostLoft(hm, sCap, fr, fs);
                float shade = fi == 0 ? 0.02f : 0.09f;
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < fs; j++)
                        GhostSetUv(hm, v0 + i * fs + j, new Vector4(0.04f + 0.44f * i / (n - 1f), 0.2f + 0.6f * Mathf.Abs(2f * j / fs - 1f), 1f, shade));
                GhostSetUv(hm, v0 + n * fs, new Vector4(0.04f, 0.5f, 1f, shade));
                GhostSetUv(hm, v0 + n * fs + 1, new Vector4(0.48f, 0.5f, 1f, shade));
                fi++;
            }
            foreach (float side in new[] { 1f, -1f })
            {
                // small, dainty closed eyes: a short arc with three fine lashes at the outer corner, a thin brow above
                const float ew = 0.047f, es = 0.024f;                                                                    // half width and sag of the arc
                float ex = side * 0.088f, ey = -0.035f;
                GhostFaceArc(hm, sInk, hc, hr, ex - side * ew, ex + side * ew, ey, es, 0.0142f, 8);                      // closed eye
                for (int l = 0; l < 3; l++)                                                                              // lashes at the outer corner
                {
                    float u = 1f - l * 0.3f, lx = ex + side * ew * u, ly = ey - es * (1f - u * u);
                    GhostLoft(hm, sInk, new[] { GhostP(GhostEll(hc, hr, lx, ly, 0.004f), 0.009f),
                        GhostP(GhostEll(hc, hr, lx + side * (0.027f - l * 0.0045f), ly - 0.027f - l * 0.003f, 0.005f), 0.0032f) }, 4);
                }
                GhostFaceArc(hm, sInk, hc, hr, ex - side * 0.040f, ex + side * 0.052f, ey + 0.064f, -0.012f, 0.0072f, 6, -0.003f); // brow
                GhostFaceDot(hm, sBlush, hc, hr, side * 0.142f, -0.11f, new Vector3(0.046f, 0.03f, 0.006f), 1, 0.001f);   // blush
            }
            GhostFaceArc(hm, sInk, hc, hr, -0.039f, 0.039f, -0.155f, 0.020f, 0.0105f, 6);                                // small smile
            ghostJaw = false;
            hm.Pop();
            return hm;
        }

        static void GhostBuildBoss()
        {
            const float S = 0.93f;                // overall size of the figure
            const float legTilt = 15f;
            const float GhostHairScale = 0.84f;   // the hair is authored a little large and scaled as a whole            // legs trail toward her right, torso nearly upright: a soft S-curve
            Quaternion bodyRot = Quaternion.Euler(0f, -15f, -3f), headRot = Quaternion.Euler(13f, 28f, -15f);
            Vector3 X = Vector3.right;

            var flo = BossGroup(BossForm, "Float", Vector3.zero);
            BossMotion(flo, new Vector3(0f, 0.12f, 0f), 1.1f, new Vector3(0f, 6f, 1.2f), 0.6f);
            var body = BossGroup(flo, "Body", new Vector3(-0.32f, 2.46f, 0f));       // pivot = between the hip joints
            body.localRotation = bodyRot; body.localScale = Vector3.one * S;
            BossMotion(body, new Vector3(0.03f, 0f, 0f), 0.8f, new Vector3(1.5f, 0f, 2.5f), 0.85f, phase: 0.7f);

            // ---- torso
            var torso = GhostPart(body, "Torso", GhostTorsoMesh(), Vector3.zero, GhostMatBone, GhostMatBody);
            BossMotion(torso, Vector3.zero, 1f, new Vector3(0f, 3f, 0f), 0.75f, new Vector3(0.016f, 0.005f, 0.03f), 1.7f, phase: 0.3f);

            // ---- arms: upper arm > forearm > hand (her right arm drifts out to the side, the left one hangs)
            Transform foreR = null, foreL = null, handR = null, handL = null;
            foreach (float side in new[] { 1f, -1f })
            {
                string sn = side > 0f ? "R" : "L";
                var um = new MeshBuilder(2);
                GhostTube(um, 1, GhostSecSpline(new[] { GhostS(-side * 0.12f, 0.10f, 0f, 0.04f, 0.06f), GhostS(-side * 0.046f, 0.066f, 0f, 0.07f, 0.086f),
                    GhostS(-side * 0.006f, 0.0f, 0f, 0.097f, 0.10f), GhostS(0f, -0.1f, 0f, 0.10f, 0.103f),
                    GhostS(0f, -0.26f, 0f, 0.089f, 0.092f), GhostS(0f, -0.44f, 0f, 0.077f, 0.079f), GhostS(0f, -0.60f, 0f, 0.072f, 0.073f), GhostS(0f, -0.66f, 0f, 0.062f, 0.062f) }, 2), 12, X, 0f, 0.18f);
                um.Sphere(0, new Vector3(-side * 0.012f, 0.0f, 0f), Vector3.one * 0.04f, 1);                                 // head of the humerus
                GhostBone(um, 0, new Vector3(0f, -0.005f, 0f), new Vector3(0f, -0.585f, 0f), 0.028f, 0.038f, 0.037f);
                var upper = GhostPart(torso, "Arm" + sn + "_Upper", um, new Vector3(side * 0.262f + GhostTorsoBend(0.965f), 0.965f, 0f), GhostMatBone, GhostMatBody);
                upper.localRotation = Quaternion.Euler(-4f, 0f, side > 0f ? 23f : -19f);
                BossMotion(upper, Vector3.zero, 1f, new Vector3(3f, 0f, side * 5f), 0.95f, phase: side > 0f ? 0f : 1.9f);

                var fm = new MeshBuilder(2);
                GhostTube(fm, 1, GhostSecSpline(new[] { GhostS(0f, 0.058f, 0f, 0.062f, 0.062f), GhostS(0f, 0f, 0f, 0.072f, 0.073f), GhostS(0f, -0.13f, 0f, 0.073f, 0.074f),
                    GhostS(0f, -0.3f, 0f, 0.060f, 0.057f), GhostS(0f, -0.45f, 0f, 0.045f, 0.039f), GhostS(0f, -0.52f, 0f, 0.038f, 0.031f), GhostS(0f, -0.58f, 0f, 0.025f, 0.021f) }, 2), 12, X, 0.18f, 0.45f);
                GhostBone(fm, 0, new Vector3(0.016f, -0.012f, 0f), new Vector3(0.0125f, -0.51f, 0f), 0.014f, 0.019f, 0.015f, 5);
                GhostBone(fm, 0, new Vector3(-0.016f, -0.012f, 0f), new Vector3(-0.0125f, -0.51f, 0f), 0.014f, 0.019f, 0.015f, 5);
                var fore = GhostPart(upper, "Arm" + sn + "_Fore", fm, new Vector3(0f, -0.60f, 0f), GhostMatBone, GhostMatBody);
                if (side > 0f) foreR = fore; else foreL = fore;
                fore.localRotation = Quaternion.Euler(side > 0f ? -16f : -12f, 0f, side > 0f ? 27f : 13f);
                BossMotion(fore, Vector3.zero, 1f, new Vector3(5f, 0f, side * 3f), 1.25f, phase: side > 0f ? 0.8f : 2.6f);

                var hand = GhostPart(fore, "Hand" + sn, GhostHandMesh(side), new Vector3(0f, -0.535f, 0f), GhostMatBone, GhostMatBody);
                hand.localRotation = Quaternion.Euler(-8f, side * -22f, side > 0f ? -44f : 4f);
                hand.localScale = Vector3.one * 1.3f;                                    // long delicate hands, big enough to read
                BossMotion(hand, Vector3.zero, 1f, new Vector3(8f, 0f, side * 9f), 1.6f, phase: side > 0f ? 1.5f : 3.4f);
                if (side > 0f) handR = hand; else handL = hand;
            }

            // ---- legs: thigh > shin with a pointed foot (held together, toes meeting; her left knee a little forward)
            Transform toeShin = null;
            foreach (float side in new[] { 1f, -1f })
            {
                string sn = side > 0f ? "R" : "L";
                var hm2 = new MeshBuilder(2);
                GhostTube(hm2, 1, GhostSecSpline(new[] { GhostS(0f, 0.09f, -0.01f, 0.11f, 0.12f), GhostS(0f, 0.0f, -0.012f, 0.182f, 0.176f), GhostS(0f, -0.14f, -0.006f, 0.188f, 0.192f),
                    GhostS(0f, -0.33f, 0f, 0.162f, 0.170f), GhostS(0f, -0.52f, 0f, 0.126f, 0.136f), GhostS(0f, -0.68f, 0.002f, 0.098f, 0.106f),
                    GhostS(0f, -0.76f, 0.002f, 0.089f, 0.095f), GhostS(0f, -0.83f, 0f, 0.064f, 0.068f) }, 2), 14, X, 0f, 0.1f);
                hm2.Sphere(0, new Vector3(-side * 0.036f, 0.012f, 0f), Vector3.one * 0.05f, 1);                              // head of the femur
                GhostLoft(hm2, 0, new[] { GhostP(-side * 0.03f, 0.008f, 0f, 0.032f), GhostP(side * 0.012f, -0.022f, 0f, 0.032f), GhostP(side * 0.03f, -0.05f, 0f, 0.04f) }, 5);
                GhostBone(hm2, 0, new Vector3(side * 0.028f, -0.03f, 0f), new Vector3(0f, -0.725f, 0f), 0.042f, 0.052f, 0.054f);
                hm2.Sphere(0, new Vector3(0.026f, -0.735f, -0.004f), new Vector3(0.033f, 0.036f, 0.036f), 0);                 // knee knuckles
                hm2.Sphere(0, new Vector3(-0.026f, -0.735f, -0.004f), new Vector3(0.033f, 0.036f, 0.036f), 0);
                for (int vi = 0; vi < hm2.verts.Count; vi++)                               // longer thigh (everything below the hip joint)
                {
                    Vector3 v = hm2.verts[vi];
                    if (v.y < 0f) { v.y *= GhostLegK; hm2.verts[vi] = v; }
                }
                var thigh = GhostPart(body, "Leg" + sn + "_Thigh", hm2, new Vector3(side * 0.158f + GhostTorsoBend(-0.02f), -0.02f, 0f), GhostMatBone, GhostMatBody);
                thigh.localRotation = Quaternion.Euler(side > 0f ? 2f : -12f, 0f, legTilt - 1f - side * 7f);
                BossMotion(thigh, Vector3.zero, 1f, new Vector3(2.5f, 0f, 1.5f), 0.9f, phase: side > 0f ? 0.4f : 2.2f);

                var sm = new MeshBuilder(2);
                GhostTube(sm, 1, GhostSecSpline(new[] { GhostS(0f, 0.07f, 0f, 0.068f, 0.074f), GhostS(0f, 0.0f, 0.002f, 0.090f, 0.096f), GhostS(0f, -0.13f, -0.016f, 0.094f, 0.108f),
                    GhostS(0f, -0.28f, -0.028f, 0.092f, 0.112f), GhostS(0f, -0.46f, -0.014f, 0.071f, 0.083f), GhostS(0f, -0.62f, -0.002f, 0.051f, 0.057f),
                    GhostS(0f, -0.74f, 0.0f, 0.043f, 0.048f), GhostS(0f, -0.84f, 0.02f, 0.046f, 0.048f), GhostS(0f, -0.96f, 0.05f, 0.043f, 0.036f),
                    GhostS(0f, -1.07f, 0.078f, 0.032f, 0.024f), GhostS(0f, -1.15f, 0.098f, 0.012f, 0.009f) }, 2), 12, X, 0.1f, 1f);
                sm.Sphere(0, new Vector3(0f, -0.008f, 0.05f), new Vector3(0.026f, 0.031f, 0.017f), 0);                       // kneecap
                GhostBone(sm, 0, new Vector3(0.008f, -0.035f, 0f), new Vector3(0.004f, -0.735f, 0f), 0.032f, 0.048f, 0.032f);   // shin bone
                GhostBone(sm, 0, new Vector3(side * 0.046f, -0.06f, -0.012f), new Vector3(side * 0.03f, -0.74f, -0.002f), 0.0105f, 0.017f, 0.015f, 4);  // calf bone
                sm.Sphere(0, new Vector3(0f, -0.79f, 0.004f), new Vector3(0.026f, 0.034f, 0.028f), 0);                       // ankle / heel
                for (int ray = -1; ray <= 1; ray++)                                                                           // foot bones fanning to the toes
                    GhostLoft(sm, 0, new[] { GhostP(ray * 0.010f, -0.815f, 0.012f, 0.013f), GhostP(ray * 0.017f, -0.93f, 0.04f, 0.0105f),
                        GhostP(ray * 0.018f, -1.04f, 0.068f, 0.0085f), GhostP(ray * 0.012f, -1.115f, 0.088f, 0.004f) }, 4);
                for (int vi = 0; vi < sm.verts.Count; vi++)                                // longer shin; the foot keeps its size
                {
                    Vector3 v = sm.verts[vi];
                    if (v.y < 0f) { v.y = v.y > GhostAnkleY ? v.y * GhostLegK : v.y + GhostAnkleY * (GhostLegK - 1f); sm.verts[vi] = v; }
                }
                var shin = GhostPart(thigh, "Leg" + sn + "_Shin", sm, new Vector3(0f, GhostKneeY, 0f), GhostMatBone, GhostMatBody);
                shin.localRotation = Quaternion.Euler(side > 0f ? 5f : 19f, 0f, 8f + side * 2.5f);
                BossMotion(shin, Vector3.zero, 1f, new Vector3(4f, 0f, 0f), 1.2f, phase: side > 0f ? 1.3f : 3.0f);
                if (side > 0f) toeShin = shin;
            }

            // ---- head: small oval glass head, serene face, slightly see-through hair cap with a side-swept fringe
            Vector3 hc = new Vector3(0f, 0.24f, 0.03f), hr = new Vector3(0.23f, 0.29f, 0.245f);
            const float hs = 0.87f;               // small head, fashion-illustration proportions
            var head = GhostPart(torso, "Head", GhostHeadMesh(hc, hr, hs), new Vector3(GhostTorsoBend(1.285f), 1.285f, 0.012f), GhostMatInk, GhostMatBlush, GhostMatCap, GhostMatHead);
            head.localRotation = headRot;
            // the head is drawn (depth, glass, cap) BEFORE the hair: the hair behind it is hidden by its depth instead of
            // showing through the face as dark patches, and the locks in front of it are blended over it correctly
            head.GetComponent<MeshRenderer>().sortingOrder = -1;
            BossMotion(head, Vector3.zero, 1f, new Vector3(2.5f, 5f, 3.5f), 0.8f, phase: 1.1f);

            // ---- hair: a huge billowing mass of thin translucent sheets, modelled in world-aligned metres around the
            // head centre (GhostH: picture coordinates, +ix = the viewer's right = her left). It sweeps up and out to her
            // left in long S-curves; more of it falls behind both shoulders. Dense dark locks near the head, lighter and
            // more transparent ones further back and further out.
            var hairRoot = BossGroup(head, "HairRoot", hc * hs);
            hairRoot.localRotation = Quaternion.Inverse(bodyRot * headRot);
            hairRoot.localScale = new Vector3(1f, 1f, 1.3f) * (GhostHairScale / S);      // deeper front to back: the mass keeps its volume from the side
            var locks = new List<Transform>();
            // dense masses right behind the head (name, material, control points, tilt at root / tip, camber, curl radius, turns, sign, opacity, shade, seed, root fade)
            locks.Add(GhostLock(hairRoot, "Hair_MassBack", GhostMatLock, new[] { GhostH(0.0f, 0.30f, -0.30f, 0.34f), GhostH(0.10f, 0.0f, -0.32f, 0.44f),
                GhostH(0.20f, -0.40f, -0.32f, 0.42f), GhostH(0.25f, -0.75f, -0.30f, 0.25f), GhostH(0.30f, -0.98f, -0.28f, 0.07f) }, 4f, -8f, 0.08f, 0.13f, 0.7f, 1f, 1f, 0f, 1, 0.12f));
            locks.Add(GhostLock(hairRoot, "Hair_MassTop", GhostMatLock, new[] { GhostH(-0.15f, 0.05f, -0.20f, 0.32f), GhostH(0.05f, 0.45f, -0.22f, 0.46f),
                GhostH(0.50f, 0.78f, -0.22f, 0.46f), GhostH(1.0f, 0.80f, -0.22f, 0.36f), GhostH(1.40f, 0.60f, -0.20f, 0.22f), GhostH(1.58f, 0.32f, -0.18f, 0.11f) },
                -6f, 10f, 0.10f, 0.20f, 0.85f, -1f, 1f, 0f, 2, 0.12f));
            locks.Add(GhostLock(hairRoot, "Hair_MassRight", GhostMatLock, new[] { GhostH(0.0f, -0.05f, -0.14f, 0.26f), GhostH(0.45f, 0.12f, -0.15f, 0.36f),
                GhostH(0.90f, 0.10f, -0.15f, 0.34f), GhostH(1.22f, -0.12f, -0.14f, 0.25f), GhostH(1.30f, -0.45f, -0.13f, 0.15f), GhostH(1.12f, -0.68f, -0.12f, 0.10f) },
                6f, -10f, 0.10f, 0.18f, 0.85f, -1f, 1f, 0f, 3, 0.12f));
            locks.Add(GhostLock(hairRoot, "Hair_MassLeft", GhostMatLock, new[] { GhostH(0.05f, 0.20f, -0.16f, 0.24f), GhostH(-0.30f, 0.34f, -0.18f, 0.30f),
                GhostH(-0.60f, 0.14f, -0.19f, 0.30f), GhostH(-0.66f, -0.20f, -0.20f, 0.25f), GhostH(-0.50f, -0.50f, -0.21f, 0.19f), GhostH(-0.60f, -0.80f, -0.21f, 0.10f) },
                8f, -10f, 0.10f, 0.17f, 0.85f, -1f, 1f, 0f, 4, 0.12f));
            locks.Add(GhostLock(hairRoot, "Hair_MassMid", GhostMatLock, new[] { GhostH(-0.05f, 0.12f, -0.26f, 0.26f), GhostH(0.45f, 0.36f, -0.27f, 0.34f),
                GhostH(0.98f, 0.42f, -0.27f, 0.32f), GhostH(1.40f, 0.22f, -0.26f, 0.22f), GhostH(1.58f, -0.06f, -0.25f, 0.10f) },
                -4f, 8f, 0.10f, 0.17f, 0.85f, -1f, 1f, 0f, 21, 0.12f));
            locks.Add(GhostLock(hairRoot, "Hair_MassUnder", GhostMatLock, new[] { GhostH(0.0f, -0.05f, -0.20f, 0.22f), GhostH(0.40f, -0.20f, -0.21f, 0.30f),
                GhostH(0.80f, -0.30f, -0.21f, 0.28f), GhostH(1.10f, -0.52f, -0.20f, 0.18f), GhostH(1.12f, -0.80f, -0.19f, 0.09f) },
                6f, -8f, 0.10f, 0.15f, 0.85f, -1f, 1f, 0f, 22, 0.12f));
            // locks flowing out of the mass (they share its direction, then peel off into S-curves and curls)
            locks.Add(GhostLock(hairRoot, "Hair_TopCurl", GhostMatLock, new[] { GhostH(0.25f, 0.45f, -0.12f, 0.20f), GhostH(0.50f, 0.85f, -0.13f, 0.24f),
                GhostH(0.82f, 1.08f, -0.13f, 0.17f), GhostH(1.10f, 1.06f, -0.12f, 0.10f) }, 8f, -12f, 0.14f, 0.18f, 1.0f, -1f, 0.96f, 0.03f, 5, 0.22f));
            locks.Add(GhostLock(hairRoot, "Hair_BigLoop", GhostMatLock, new[] { GhostH(0.50f, 0.60f, -0.26f, 0.24f), GhostH(1.10f, 0.86f, -0.27f, 0.30f),
                GhostH(1.60f, 0.72f, -0.27f, 0.28f), GhostH(1.84f, 0.32f, -0.26f, 0.22f), GhostH(1.74f, -0.10f, -0.25f, 0.15f), GhostH(1.50f, -0.32f, -0.24f, 0.105f) },
                -10f, 14f, 0.19f, 0.14f, 0.9f, -1f, 0.92f, 0.06f, 6, 0.18f));
            locks.Add(GhostLock(hairRoot, "Hair_RightFall", GhostMatLock, new[] { GhostH(0.25f, -0.15f, -0.22f, 0.20f), GhostH(0.55f, -0.40f, -0.24f, 0.24f),
                GhostH(0.82f, -0.62f, -0.25f, 0.20f), GhostH(0.90f, -0.92f, -0.25f, 0.13f), GhostH(0.78f, -1.12f, -0.24f, 0.085f) },
                -6f, 10f, 0.12f, 0.15f, 0.85f, 1f, 0.95f, 0.03f, 7, 0.18f));
            locks.Add(GhostLock(hairRoot, "Hair_LeftFall", GhostMatLock, new[] { GhostH(-0.20f, -0.10f, -0.24f, 0.20f), GhostH(-0.38f, -0.42f, -0.26f, 0.22f),
                GhostH(-0.40f, -0.74f, -0.27f, 0.19f), GhostH(-0.54f, -1.0f, -0.27f, 0.12f), GhostH(-0.46f, -1.18f, -0.26f, 0.08f) },
                -8f, 10f, 0.12f, 0.14f, 0.85f, -1f, 0.95f, 0.03f, 8, 0.18f));
            locks.Add(GhostLock(hairRoot, "Hair_CrownOver", GhostMatLock, new[] { GhostH(-0.30f, 0.30f, -0.10f, 0.18f), GhostH(-0.20f, 0.60f, -0.11f, 0.24f),
                GhostH(0.15f, 0.80f, -0.12f, 0.26f), GhostH(0.55f, 0.78f, -0.12f, 0.20f), GhostH(0.80f, 0.62f, -0.11f, 0.075f) },
                10f, -8f, 0.14f, 0.12f, 0.85f, -1f, 0.95f, 0.02f, 9, 0.2f));
            locks.Add(GhostLock(hairRoot, "Hair_InnerSwirl", GhostMatLock, new[] { GhostH(0.50f, 0.30f, -0.08f, 0.18f), GhostH(0.95f, 0.42f, -0.09f, 0.22f),
                GhostH(1.30f, 0.25f, -0.09f, 0.18f), GhostH(1.40f, -0.02f, -0.08f, 0.075f) }, -8f, 10f, 0.14f, 0.13f, 1.1f, -1f, 0.9f, 0.05f, 10, 0.25f));
            // two dense locks that leave the hair cap at the temples and melt into the mass (they break the cap's outline)
            locks.Add(GhostLock(hairRoot, "Hair_SweepLeft", GhostMatLock, new[] { GhostH(0.04f, 0.30f, 0.0f, 0.15f), GhostH(0.32f, 0.44f, -0.03f, 0.20f),
                GhostH(0.64f, 0.36f, -0.06f, 0.21f), GhostH(0.88f, 0.12f, -0.08f, 0.16f), GhostH(0.94f, -0.18f, -0.08f, 0.08f) },
                6f, -10f, 0.16f, 0.12f, 0.9f, -1f, 1f, 0f, 23, 0.0f));
            locks.Add(GhostLock(hairRoot, "Hair_SweepRight", GhostMatLock, new[] { GhostH(-0.04f, 0.30f, 0.0f, 0.12f), GhostH(-0.28f, 0.32f, -0.03f, 0.16f),
                GhostH(-0.49f, 0.12f, -0.06f, 0.17f), GhostH(-0.55f, -0.18f, -0.08f, 0.15f), GhostH(-0.46f, -0.48f, -0.08f, 0.08f) },
                -6f, 10f, 0.16f, 0.11f, 0.9f, 1f, 1f, 0f, 24, 0.0f));
            int ghostFirstMid = locks.Count;
            // middle layer: a little lighter and thinner
            locks.Add(GhostLock(hairRoot, "Hair_TopOuter", GhostMatLock, new[] { GhostH(0.20f, 0.70f, -0.34f, 0.278f), GhostH(0.70f, 1.10f, -0.36f, 0.348f),
                GhostH(1.25f, 1.12f, -0.36f, 0.313f), GhostH(1.65f, 0.90f, -0.34f, 0.209f), GhostH(1.90f, 0.92f, -0.33f, 0.116f) },
                -10f, 14f, 0.16f, 0.18f, 0.9f, 1f, 0.72f, 0.22f, 11, 0.2f));
            locks.Add(GhostLock(hairRoot, "Hair_RightLow", GhostMatLock, new[] { GhostH(0.70f, -0.20f, -0.34f, 0.278f), GhostH(1.20f, -0.40f, -0.36f, 0.325f),
                GhostH(1.50f, -0.75f, -0.36f, 0.232f), GhostH(1.36f, -1.05f, -0.34f, 0.116f) }, 12f, -12f, 0.14f, 0.18f, 0.9f, -1f, 0.7f, 0.24f, 12, 0.2f));
            locks.Add(GhostLock(hairRoot, "Hair_LeftOut", GhostMatLock, new[] { GhostH(-0.35f, 0.20f, -0.34f, 0.24f), GhostH(-0.72f, 0.12f, -0.36f, 0.29f),
                GhostH(-0.92f, -0.22f, -0.36f, 0.27f), GhostH(-0.80f, -0.58f, -0.36f, 0.22f), GhostH(-0.94f, -0.90f, -0.35f, 0.15f), GhostH(-1.14f, -1.04f, -0.34f, 0.085f) },
                -10f, 12f, 0.14f, 0.16f, 0.85f, 1f, 0.7f, 0.24f, 13, 0.2f));
            locks.Add(GhostLock(hairRoot, "Hair_LeftLow", GhostMatLock, new[] { GhostH(-0.35f, -0.40f, -0.36f, 0.232f), GhostH(-0.62f, -0.70f, -0.38f, 0.255f),
                GhostH(-0.90f, -0.80f, -0.38f, 0.186f), GhostH(-1.05f, -0.62f, -0.36f, 0.070f) }, 8f, -12f, 0.12f, 0.10f, 0.85f, -1f, 0.7f, 0.26f, 14, 0.2f));
            int ghostFirstWisp = locks.Count;
            // outer wisps: big, pale, see-through
            locks.Add(GhostLock(hairRoot, "Hair_WispTop", GhostMatWisp, new[] { GhostH(0.60f, 0.80f, -0.44f, 0.302f), GhostH(1.20f, 1.18f, -0.46f, 0.371f),
                GhostH(1.80f, 1.08f, -0.46f, 0.348f), GhostH(2.05f, 0.70f, -0.44f, 0.255f), GhostH(1.98f, 0.35f, -0.42f, 0.128f) },
                -12f, 16f, 0.18f, 0.20f, 0.85f, -1f, 1f, 0f, 15, 0.2f));
            locks.Add(GhostLock(hairRoot, "Hair_WispRight", GhostMatWisp, new[] { GhostH(1.0f, 0.0f, -0.44f, 0.302f), GhostH(1.60f, -0.10f, -0.46f, 0.348f),
                GhostH(1.95f, -0.45f, -0.46f, 0.255f), GhostH(1.85f, -0.82f, -0.44f, 0.116f) }, 12f, -16f, 0.18f, 0.18f, 0.85f, -1f, 1f, 0.05f, 16, 0.2f));
            locks.Add(GhostLock(hairRoot, "Hair_WispLeft", GhostMatWisp, new[] { GhostH(-0.45f, 0.25f, -0.44f, 0.24f), GhostH(-0.88f, 0.26f, -0.46f, 0.30f),
                GhostH(-1.12f, -0.08f, -0.46f, 0.28f), GhostH(-1.06f, -0.46f, -0.45f, 0.20f), GhostH(-1.26f, -0.74f, -0.44f, 0.09f) }, -12f, 16f, 0.18f, 0.14f, 0.85f, 1f, 1f, 0f, 17, 0.2f));
            locks.Add(GhostLock(hairRoot, "Hair_WispLowL", GhostMatWisp, new[] { GhostH(-0.50f, -0.60f, -0.44f, 0.232f), GhostH(-0.85f, -0.98f, -0.46f, 0.255f),
                GhostH(-1.18f, -0.92f, -0.46f, 0.197f), GhostH(-1.26f, -0.66f, -0.44f, 0.070f) }, 10f, -14f, 0.16f, 0.10f, 0.85f, 1f, 1f, 0.05f, 18, 0.2f));
            locks.Add(GhostLock(hairRoot, "Hair_WispLowR", GhostMatWisp, new[] { GhostH(0.60f, -0.60f, -0.44f, 0.232f), GhostH(0.98f, -0.92f, -0.46f, 0.278f),
                GhostH(1.20f, -1.20f, -0.46f, 0.197f), GhostH(1.05f, -1.40f, -0.44f, 0.070f) }, -10f, 14f, 0.16f, 0.10f, 0.85f, -1f, 1f, 0f, 19, 0.2f));
            locks.Add(GhostLock(hairRoot, "Hair_WispUp", GhostMatWisp, new[] { GhostH(0.20f, 0.80f, -0.44f, 0.232f), GhostH(0.42f, 1.16f, -0.46f, 0.278f),
                GhostH(0.80f, 1.32f, -0.46f, 0.232f), GhostH(1.14f, 1.26f, -0.44f, 0.081f) }, 12f, -12f, 0.18f, 0.12f, 0.9f, -1f, 1f, 0.05f, 20, 0.2f));
            for (int li = 0; li < locks.Count; li++)
            {
                float ph = li * 1.37f, sp = 0.58f + 0.085f * (li % 5);
                float amp = li >= ghostFirstWisp ? 6.5f : li >= ghostFirstMid ? 5.5f : 4f;
                BossMotion(locks[li], new Vector3(0.015f, 0.02f, 0f), sp * 0.8f, new Vector3(1.5f, 2.5f, amp + (li % 3)), sp,
                    new Vector3(0.04f, 0.055f, 0.04f), 1.05f + 0.13f * (li % 4), phase: ph);
            }

            // fine loose strands drifting off the mass (thin pale ribbons), two bundles that sway on their own
            for (int b = 0; b < 3; b++)
            {
                var smb = new MeshBuilder(1);
                Vector3 piv = b == 0 ? (Vector3)GhostH(0.3f, 0.3f, -0.1f, 0f) : b == 1 ? (Vector3)GhostH(-0.2f, 0.0f, -0.1f, 0f) : (Vector3)GhostH(0.6f, 0.5f, -0.1f, 0f);
                Vector4[][] st = b == 2
                    ? new[]
                    {
                        new[] { GhostH(0.70f, 0.90f, -0.30f, 0.007f), GhostH(1.20f, 1.26f, -0.30f, 0.008f), GhostH(1.70f, 1.22f, -0.30f, 0.007f), GhostH(2.02f, 0.92f, -0.30f, 0.005f) },
                        new[] { GhostH(1.10f, 0.50f, -0.06f, 0.007f), GhostH(1.56f, 0.52f, -0.06f, 0.008f), GhostH(1.86f, 0.22f, -0.06f, 0.007f), GhostH(1.84f, -0.14f, -0.06f, 0.005f) },
                        new[] { GhostH(1.0f, -0.20f, -0.30f, 0.007f), GhostH(1.50f, -0.42f, -0.30f, 0.008f), GhostH(1.72f, -0.78f, -0.30f, 0.007f), GhostH(1.56f, -1.06f, -0.30f, 0.005f) },
                        new[] { GhostH(-0.50f, 0.33f, -0.30f, 0.007f), GhostH(-0.92f, 0.34f, -0.30f, 0.008f), GhostH(-1.20f, -0.04f, -0.30f, 0.007f), GhostH(-1.16f, -0.44f, -0.30f, 0.005f) },
                    }
                    : b == 0
                    ? new[]
                    {
                        new[] { GhostH(0.30f, 0.50f, -0.10f, 0.008f), GhostH(0.80f, 0.82f, -0.10f, 0.009f), GhostH(1.30f, 0.80f, -0.10f, 0.008f), GhostH(1.66f, 0.56f, -0.10f, 0.006f) },
                        new[] { GhostH(0.50f, 0.20f, -0.08f, 0.008f), GhostH(1.0f, 0.30f, -0.08f, 0.009f), GhostH(1.46f, 0.10f, -0.08f, 0.008f), GhostH(1.52f, -0.24f, -0.08f, 0.006f) },
                        new[] { GhostH(0.20f, 0.60f, -0.12f, 0.008f), GhostH(0.46f, 1.0f, -0.12f, 0.009f), GhostH(0.84f, 1.18f, -0.12f, 0.007f), GhostH(1.16f, 1.12f, -0.12f, 0.005f) },
                        new[] { GhostH(0.60f, -0.10f, -0.09f, 0.008f), GhostH(1.04f, -0.26f, -0.09f, 0.009f), GhostH(1.30f, -0.60f, -0.09f, 0.007f), GhostH(1.22f, -0.86f, -0.09f, 0.005f) },
                    }
                    : new[]
                    {
                        new[] { GhostH(-0.30f, 0.34f, -0.10f, 0.008f), GhostH(-0.60f, 0.44f, -0.10f, 0.009f), GhostH(-0.80f, 0.18f, -0.10f, 0.008f), GhostH(-0.78f, -0.16f, -0.10f, 0.006f) },
                        new[] { GhostH(-0.40f, -0.10f, -0.12f, 0.008f), GhostH(-0.62f, -0.44f, -0.12f, 0.009f), GhostH(-0.54f, -0.76f, -0.12f, 0.007f), GhostH(-0.70f, -0.98f, -0.12f, 0.005f) },
                        new[] { GhostH(0.30f, -0.30f, -0.14f, 0.008f), GhostH(0.60f, -0.56f, -0.14f, 0.009f), GhostH(0.72f, -0.86f, -0.14f, 0.007f), GhostH(0.60f, -1.08f, -0.14f, 0.005f) },
                    };
                for (int k = 0; k < st.Length; k++)
                    GhostLockMesh(smb, 0, piv, st[k], 5, 1, 0f, 0f, 0f, 0.14f + 0.04f * (k % 2), 0.45f, k % 2 == 0 ? -1f : 1f, 3.0f, 0.85f, 40 + b * 7 + k);
                var strands = GhostPart(hairRoot, b == 0 ? "Hair_StrandsA" : b == 1 ? "Hair_StrandsB" : "Hair_StrandsC", smb, piv, GhostMatWisp);
                BossMotion(strands, new Vector3(0.02f, 0.02f, 0f), 0.7f, new Vector3(2f, 3f, 5f + b), 0.8f + 0.15f * b, new Vector3(0.05f, 0.06f, 0.05f), 1.3f, phase: 2.2f + b * 1.9f);
            }

            // a handful of tiny warm sparkles caught in the hair (two groups twinkling out of step)
            for (int b = 0; b < 2; b++)
            {
                var sp = new MeshBuilder(1);
                int sd = 91 + b * 53;
                Vector3[] spots = b == 0
                    ? new[] { (Vector3)GhostH(0.72f, 0.62f, -0.02f, 0f), (Vector3)GhostH(1.38f, 0.30f, -0.04f, 0f), (Vector3)GhostH(-0.52f, -0.18f, -0.02f, 0f), (Vector3)GhostH(1.08f, -0.42f, -0.02f, 0f), (Vector3)GhostH(0.34f, 1.0f, -0.06f, 0f) }
                    : new[] { (Vector3)GhostH(1.02f, 0.84f, -0.04f, 0f), (Vector3)GhostH(0.46f, 0.22f, 0.0f, 0f), (Vector3)GhostH(-0.66f, 0.26f, -0.02f, 0f), (Vector3)GhostH(1.62f, 0.0f, -0.06f, 0f), (Vector3)GhostH(-0.62f, -0.66f, -0.04f, 0f), (Vector3)GhostH(0.70f, -0.70f, -0.04f, 0f) };
                Vector3 piv = spots[0];
                foreach (var q in spots)
                {
                    float R = 0.013f + 0.013f * GhostRnd(ref sd);
                    sp.Star(0, q - piv, Vector3.right, Vector3.up, Vector3.forward, 4, R, R * 0.34f, R * 0.3f);
                }
                var spark = BossPart(hairRoot, b == 0 ? "Hair_SparklesA" : "Hair_SparklesB", sp, piv, GhostMatBone);
                BossMotion(spark, new Vector3(0.01f, 0.02f, 0f), 0.9f, Vector3.zero, 1f, new Vector3(0.3f, 0.3f, 0.3f), 2.3f + 0.6f * b, phase: b * 2.4f);
            }

            // ---- veils: long transparent ribbons round the legs (they turn slowly about the leg axis)
            var veils = BossGroup(body, "Veils", new Vector3(0.02f + GhostTorsoBend(0f), -0.06f, 0f));
            veils.localRotation = Quaternion.Euler(0f, 0f, legTilt + 3f);
            // (slim ribbons in long open loops from the hips to below the toes, never a wide band wrapped round the shins)
            // (steep spirals: a ribbon crosses the thighs on a slant, passes behind and comes out again at the calves)
            var va = GhostPart(veils, "Veil_Spiral", GhostVeilRibbon(72, 0.45f, 1f, 1, t =>
            {
                float a = t * 0.85f * Mathf.PI * 2f + 0.9f, R = 0.50f - 0.10f * t + 0.16f * Mathf.Sin(Mathf.PI * t);
                return GhostP(Mathf.Cos(a) * R, -0.15f - 2.27f * t, Mathf.Sin(a) * R,
                    0.012f + 0.18f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * t)), 0.6f));
            }), Vector3.zero, GhostMatVeil);
            BossMotion(va, new Vector3(0f, 0.04f, 0f), 0.9f, Vector3.zero, 1f, spin: new Vector3(0f, 15f, 0f));
            var vb = GhostPart(veils, "Veil_Trail", GhostVeilRibbon(56, 0.9f, 1f, 2, t =>
            {
                float a = -t * 0.62f * Mathf.PI * 2f + 2.6f, R = 0.50f + 1.0f * t * t;
                return GhostP(Mathf.Cos(a) * R, -0.60f - 1.66f * t + 0.14f * Mathf.Sin(t * 5f), Mathf.Sin(a) * R,
                    0.012f + 0.15f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * t)), 0.6f));
            }), Vector3.zero, GhostMatVeil);
            BossMotion(vb, new Vector3(0f, 0.05f, 0f), 0.7f, new Vector3(3f, 0f, 3f), 0.8f, phase: 1.7f, spin: new Vector3(0f, -10f, 0f));
            var vc = GhostPart(veils, "Veil_Low", GhostVeilRibbon(52, 0.45f, 1f, 3, t =>
            {
                float a = t * 0.58f * Mathf.PI * 2f + 4.4f, R = 0.30f + 0.95f * Mathf.Pow(t, 1.4f);
                return GhostP(Mathf.Cos(a) * R, -2.27f + 1.32f * t, Mathf.Sin(a) * R,
                    0.010f + 0.15f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * t)), 0.6f));
            }), Vector3.zero, GhostMatVeil);
            BossMotion(vc, new Vector3(0f, 0.03f, 0f), 1.2f, Vector3.zero, 1f, phase: 3.1f, spin: new Vector3(0f, 22f, 0f));

            // ---- ghost fire (wisp fire): she burns with purple spectral flames from the toes to the ends of her hair
            // the soul flame: a will-o'-the-wisp burning inside her, under the ribs (seen through the glass)
            {
                var smb = new MeshBuilder(2);
                var f = new GhostFire(torso, 501, smb, 0);
                Vector3 r0 = new Vector3(GhostTorsoBend(0.55f), 0.33f, GhostTorsoCz(0.5f));
                GhostTongue(f, r0, f.up, 0.9f, 0.175f, new Vector2(0.06f, 0f), 0.07f, 2.4f, 14, 0f);
                GhostTongue(f, r0 + f.right * 0.055f + f.up * 0.05f, f.up, 0.44f, 0.095f, new Vector2(0.3f, 0f), -0.07f, 2.0f, 8, 0f);
                GhostTongue(f, r0 - f.right * 0.055f + f.up * 0.05f, f.up, 0.5f, 0.095f, new Vector2(-0.28f, 0f), 0.07f, 2.0f, 8, 0f);
                smb.Sphere(1, r0 + f.up * 0.19f, Vector3.one * 0.055f, 1);
                var soul = GhostFirePart(torso, "Fire_Soul", f, r0, 0, GhostMatFire, GhostMatBone);
                GhostFlicker(soul, 0.4f, 0.8f);
            }
            // the aura: a wreath of flames behind her back that fans up and out past her waist and shoulders, blown a
            // little toward her left like the hair (drawn before the glass: seen through her where she covers it).
            // The tongues lean AWAY from the head, so the face keeps the dark hair as its background.
            {
                var f = new GhostFire(torso, 523);
                float bx = GhostTorsoBend(0.7f);
                // (x, y of the root, length, half width, lean, curl)
                float[,] au =
                {
                    // only the tongues behind the shoulders: the lower ones showed beside her arms as stray purple drops
                    { 0.40f, 0.34f, 0.86f, 0.21f, 0.30f, 0.19f },
                    { -0.34f, 0.40f, 1.30f, 0.24f, -0.50f, 0.20f },
                    { -0.22f, 0.66f, 0.95f, 0.18f, -0.75f, 0.19f },
                };
                for (int k = 0; k < au.GetLength(0); k++)
                    GhostTongue(f, new Vector3(bx + au[k, 0], au[k, 1], -0.15f), f.up, au[k, 2], au[k, 3], new Vector2(au[k, 4], -0.05f), au[k, 5], 0.9f, 16);
                var back = GhostFirePart(torso, "Fire_Back", f, new Vector3(0f, 0.4f, -0.16f), 0, GhostMatFire);
                GhostFlicker(back, 2.1f, 0.6f);
            }
            // flames licking off both shoulders
            {
                var f = new GhostFire(torso, 547);
                foreach (float sd in new[] { 1f, -1f })
                    GhostFlames(f, new Vector3(GhostTorsoBend(0.98f) + sd * 0.31f, 0.88f, -0.04f), 3, sd > 0f ? 0.86f : 0.76f, 0.17f, new Vector2(sd * 0.46f, 0f), 0.05f);
                var sh = GhostFirePart(torso, "Fire_Shoulders", f, new Vector3(0f, 0.97f, 0f), 1, GhostMatFire);
                GhostFlicker(sh, 3.3f);
            }
            // the fire she rises out of: one big flame that starts under her pointed toes and climbs behind her legs
            // to above the knees (drawn after the glass and hidden by her depth, so the legs stand out against it). Its
            // tongues lean the way the legs point; its rounded underside hangs below the toes like the tail of a wisp.
            if (toeShin != null)
            {
                var f = new GhostFire(toeShin, 613);
                Vector3 toe = new Vector3(0f, GhostToeY, 0.098f), r0 = toe - f.up * 0.26f - f.fwd * 0.30f;
                // (root: to her right, up; length, half width, lean, curl)
                float[,] ft =
                {
                    { 0.34f, 0.10f, 0.95f, 0.21f, 0.45f, 0.13f }, { -0.32f, 0.08f, 1.10f, 0.22f, -0.66f, -0.13f },
                    { 0.17f, 0.04f, 1.50f, 0.28f, 0.10f, -0.14f }, { -0.16f, 0.03f, 1.70f, 0.29f, -0.58f, 0.15f },
                    { 0.0f, 0.0f, 2.15f, 0.36f, -0.30f, 0.12f },
                };
                for (int k = 0; k < ft.GetLength(0); k++)
                    GhostTongue(f, r0 + f.right * ft[k, 0] + f.up * ft[k, 1], f.up, ft[k, 2], ft[k, 3], new Vector2(ft[k, 4], 0f), ft[k, 5], k < 2 ? 0.85f : 0.95f, 18);
                // a small forked flame in front of the toes
                GhostFlames(f, toe - f.up * 0.22f + f.fwd * 0.10f, 3, 0.66f, 0.14f, new Vector2(-0.1f, 0f), 0.05f);
                var ff = GhostFirePart(toeShin, "Fire_Feet", f, r0, 1, GhostMatFire);
                GhostFlicker(ff, 7.2f, 0.6f);
            }
            // (no detached will-o'-the-wisps and no little flames on the hair tips, arms or hips: the user found the small
            // flames scattered around her ugly. Her fire is the big flame she rises out of, the wreath behind her back and
            // shoulders, the soul flame and the burning ends of the hair sheets and veils.)
            // a pool of violet light on the ground under her (flat, unlit, almost additive)
            {
                var f = new GhostFire(BossForm, 701);
                float[] rr = { 0f, 0.4f, 0.85f, 1.3f };
                float[] ro = { 0.42f, 0.34f, 0.13f, 0f };
                const int gs = 20;
                var ring0 = new int[rr.Length];
                for (int r = 0; r < rr.Length; r++)
                {
                    ring0[r] = f.mb.verts.Count;
                    for (int k = 0; k < gs; k++)
                    {
                        float a = k * Mathf.PI * 2f / gs;
                        GhostV(f.mb, new Vector3(Mathf.Cos(a) * rr[r], 0f, Mathf.Sin(a) * rr[r]), new Vector4(0.2f * (1f - rr[r] / 1.3f), 0.5f, ro[r], 0f));
                    }
                }
                for (int r = 0; r < rr.Length - 1; r++)
                    for (int k = 0; k < gs; k++)
                    {
                        int k1 = (k + 1) % gs;
                        f.mb.Quad(0, ring0[r] + k, ring0[r] + k1, ring0[r + 1] + k1, ring0[r + 1] + k);
                    }
                var glow = GhostFirePart(BossForm, "Fire_GroundGlow", f, Vector3.zero, 0, GhostMatFire);
                glow.localPosition = new Vector3(0.05f, 0.04f, 0f);
                BossMotion(glow, Vector3.zero, 1f, Vector3.zero, 1f, new Vector3(0.07f, 0f, 0.07f), 4.5f, phase: 1.9f, flicker: true);
            }

            if (toeShin != null) Log("  ghost: toes at " + toeShin.TransformPoint(new Vector3(0f, GhostToeY, 0.098f)).ToString("F2") + " (boss root " + BossForm.position.ToString("F2") + ")");
        }

        // ------------------------------------------------------------------ friendly form: tiny lilac ghost girl
        static void GhostBuildCute()
        {
            var bob = BossGroup(CuteForm, "Bob", Vector3.zero);
            BossMotion(bob, new Vector3(0f, 0.012f, 0f), 2.4f, new Vector3(0f, 0f, 2f), 1.6f);

            // body with three pearl rib stripes and a pearl on the chest
            var bm = new MeshBuilder(2);
            float[] by = { 0f, 0.005f, 0.045f, 0.10f, 0.18f, 0.26f, 0.32f, 0.365f, 0.39f };
            float[] br = { 0.012f, 0.082f, 0.112f, 0.116f, 0.102f, 0.084f, 0.068f, 0.05f, 0.012f };
            var bprof = new List<Vector2>();
            for (int i = 0; i < by.Length; i++) bprof.Add(new Vector2(br[i], by[i]));
            bm.Lathe(0, bprof, 14, true, true, (ring, th, p) => new Vector3(p.x, p.y, p.z * 0.86f));
            float[] sy = { 0.115f, 0.165f, 0.215f };
            float[] sr = { 0.114f, 0.106f, 0.096f };
            for (int i = 0; i < 3; i++)
            {
                var rp = new List<Vector4>();
                for (int k = 0; k <= 8; k++)
                {
                    float a = Mathf.Lerp(22f, 158f, k / 8f) * Mathf.Deg2Rad, taper = Mathf.Min(1f, 0.45f + 2.4f * Mathf.Min(k, 8 - k) / 8f);
                    rp.Add(GhostP(Mathf.Cos(a) * sr[i], sy[i] - 0.012f * (1f - Mathf.Sin(a)), Mathf.Sin(a) * sr[i] * 0.86f, 0.011f * taper));
                }
                GhostLoft(bm, 1, rp, 4);
            }
            bm.Sphere(1, new Vector3(0f, 0.285f, 0.07f), Vector3.one * 0.04f, 1);
            BossPart(bob, "Body", bm, Vector3.zero, GhostMatSkin, "M_Pearl");

            // short legs pointing forward under the lap bar
            foreach (float side in new[] { 1f, -1f })
            {
                var lm = new MeshBuilder(1);
                GhostLoft(lm, 0, GhostSpline(new[] { GhostP(0f, 0f, -0.03f, 0.028f), GhostP(0f, 0f, 0.02f, 0.048f), GhostP(0f, 0f, 0.15f, 0.043f),
                    GhostP(0f, 0.003f, 0.27f, 0.037f), GhostP(0f, 0.008f, 0.35f, 0.036f), GhostP(0f, 0.01f, 0.385f, 0.02f) }, 2), 8);
                var leg = BossPart(bob, side > 0f ? "LegR" : "LegL", lm, new Vector3(side * 0.052f, 0.05f, 0.05f), GhostMatSkin);
                leg.localRotation = Quaternion.Euler(-5f, side * 4f, 0f);
                BossMotion(leg, Vector3.zero, 1f, new Vector3(5f, 0f, 0f), 2.8f, phase: side > 0f ? 0f : Mathf.PI);
            }

            // arms: both little hands raised shyly to the mouth
            foreach (float side in new[] { 1f, -1f })
            {
                var am = new MeshBuilder(1);
                GhostLoft(am, 0, GhostSpline(new[] { GhostP(0f, 0f, 0f, 0.034f), GhostP(side * 0.05f, -0.09f, 0.08f, 0.031f),
                    GhostP(-side * 0.028f, 0.05f, 0.14f, 0.029f) }, 3), 7);
                am.Sphere(0, new Vector3(-side * 0.036f, 0.09f, 0.15f), new Vector3(0.04f, 0.042f, 0.036f), 1);
                var arm = BossPart(bob, side > 0f ? "ArmR" : "ArmL", am, new Vector3(side * 0.08f, 0.325f, 0.02f), GhostMatSkin);
                BossMotion(arm, Vector3.zero, 1f, new Vector3(4f, 0f, side * 3f), 3.1f, phase: side > 0f ? 0.5f : 1.4f);
            }

            // big round head: dot eyes, blush, tiny smile, hair cap with a fringe of puffs
            Vector3 hc = new Vector3(0f, 0.19f, 0.01f), hr = new Vector3(0.198f, 0.186f, 0.188f);
            var hm = new MeshBuilder(5);                                                 // skin, hair, ink, blush, glint
            GhostBall(hm, 0, hc, hr, 16, 10);
            GhostBall(hm, 1, hc + new Vector3(0f, 0.034f, -0.036f), new Vector3(0.203f, 0.187f, 0.193f), 14, 9);
            hm.Sphere(1, hc + new Vector3(-0.078f, 0.118f, 0.108f), new Vector3(0.088f, 0.052f, 0.062f), 1, 0.1f, 2f, 3);
            hm.Sphere(1, hc + new Vector3(0.078f, 0.118f, 0.108f), new Vector3(0.088f, 0.052f, 0.062f), 1, 0.1f, 2f, 4);
            hm.Sphere(1, hc + new Vector3(0f, 0.152f, 0.082f), new Vector3(0.09f, 0.05f, 0.07f), 1, 0.1f, 2f, 5);
            foreach (float side in new[] { 1f, -1f })
            {
                GhostFaceDot(hm, 2, hc, hr, side * 0.08f, -0.018f, new Vector3(0.03f, 0.042f, 0.012f), 1);
                GhostFaceDot(hm, 4, hc, hr, side * 0.08f + 0.01f, 0.002f, Vector3.one * 0.0095f, 0, 0.012f);
                GhostFaceDot(hm, 3, hc, hr, side * 0.132f, -0.07f, new Vector3(0.036f, 0.022f, 0.005f), 0, 0.001f);
            }
            GhostFaceArc(hm, 2, hc, hr, -0.024f, 0.024f, -0.066f, 0.013f, 0.0065f, 4);
            var head = BossPart(bob, "Head", hm, new Vector3(0f, 0.37f, 0f), GhostMatSkin, GhostMatHair, GhostMatInk, GhostMatBlush, "M_Pearl");
            BossMotion(head, Vector3.zero, 1f, new Vector3(3f, 5f, 3f), 1.9f, phase: 1f);
            // a tiny ghost flame dances on her head between the buns (all that is left of the fire)
            {
                var f = new GhostFire(head, 811);
                Vector3 r0 = hc + new Vector3(0f, hr.y + 0.01f, 0.03f);
                GhostTongue(f, r0, Vector3.up, 0.21f, 0.065f, new Vector2(0.08f, 0f), 0.08f, 1.4f, 10, 0.3f);
                GhostTongue(f, r0 + new Vector3(0.024f, 0f, 0f), Vector3.up, 0.11f, 0.04f, new Vector2(0.35f, 0f), -0.05f, 1.2f, 7, 0.3f);
                var cf = GhostFirePart(head, "Fire_Wisp", f, r0, 0, GhostMatFire);
                GhostFlicker(cf, 1.2f, 0.8f);
            }

            // two huge cloud buns, each with two little see-through curls of the same organza as the boss's hair
            foreach (float side in new[] { 1f, -1f })
            {
                var um = new MeshBuilder(2);
                int sd = side > 0f ? 77 : 311;
                um.Sphere(0, Vector3.zero, new Vector3(0.132f, 0.13f, 0.122f), 1, 0.08f, 1.8f, sd);
                for (int j = 0; j < 4; j++)
                {
                    float a = (j * 90f + 20f + (side > 0f ? 0f : 45f)) * Mathf.Deg2Rad;
                    Vector3 o = new Vector3(Mathf.Cos(a) * 0.058f, Mathf.Sin(a) * 0.068f + 0.01f, (j % 2 == 0 ? 0.07f : -0.03f));
                    float pr = 0.066f + 0.012f * GhostRnd(ref sd);
                    um.Sphere(0, o, new Vector3(pr, pr, pr), 1, 0.1f, 2f, sd & 0xFF);
                }
                GhostLockMesh(um, 1, Vector3.zero, new[] { GhostP(side * 0.0f, 0.06f, -0.06f, 0.045f), GhostP(side * 0.035f, 0.15f, -0.07f, 0.05f), GhostP(side * 0.045f, 0.21f, -0.07f, 0.018f) },
                    3, 3, 8f, -10f, 0.2f, 0.03f, 0.8f, side, 1.5f, 0.1f, 5);
                GhostLockMesh(um, 1, Vector3.zero, new[] { GhostP(side * 0.04f, -0.02f, -0.07f, 0.04f), GhostP(side * 0.085f, -0.10f, -0.08f, 0.042f), GhostP(side * 0.085f, -0.16f, -0.08f, 0.016f) },
                    3, 3, -8f, 10f, 0.2f, 0.026f, 0.8f, side, 1.5f, 0.15f, 6);
                var bun = GhostPart(head, side > 0f ? "BunR" : "BunL", um, hc + new Vector3(side * 0.134f, 0.19f, -0.03f), GhostMatHair, GhostMatWisp);
                BossMotion(bun, Vector3.zero, 1f, new Vector3(0f, 0f, 4f), 2.2f, new Vector3(0.04f, 0.05f, 0.04f), 3f, phase: side > 0f ? 0.3f : 2.0f);
            }
        }
    }
}
