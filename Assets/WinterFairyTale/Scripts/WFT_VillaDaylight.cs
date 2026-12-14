// The stairwell and the kitchen share the same two banks of windows. Fixtures stay
// in room space. The scene's ride grade resumes as the camera leaves the villa.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WinterFairyTale
{
    sealed class WFT_VillaDaylight
    {
        readonly Camera camera;
        readonly Bounds room;
        readonly Light sun;
        readonly float shadowStrength;
        readonly List<(int slot, MaterialPropertyBlock block)> originalSurfaces = new();
        readonly Renderer interior;
        readonly UniversalAdditionalCameraData cameraData;
        readonly int indoorRenderer = -1;
        bool indoorRendererActive;
        bool inside;

        internal static readonly Vector3 UpperWindow = new(-5.8f, 9.1f, -132.8f);
        internal static readonly Vector3 LowerWindow = new(-5.8f, 5.5f, -130.5f);
        static readonly Quaternion SunDirection = Quaternion.LookRotation(new Vector3(.55f, -.67f, -.50f));

        public WFT_VillaDaylight(Camera view, Renderer house, Light main)
        {
            camera = view;
            interior = house;
            if (view.TryGetComponent(out cameraData) &&
                GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline &&
                cameraData.scriptableRenderer == pipeline.GetRenderer(-1))
            {
                var renderers = pipeline.rendererDataList;
                for (int i = 0; i < renderers.Length; i++)
                    if (renderers[i] && renderers[i].name == "VillaInteriorRenderer")
                        indoorRenderer = i;
            }
            room = house.bounds;
            room.Expand(.8f);
            sun = main;
            shadowStrength = sun ? sun.shadowStrength : 0f;
            var materials = house.sharedMaterials;
            for (int i = 0; i < materials.Length; ++i)
            {
                var m = materials[i];
                if (!m) continue;
                var block = new MaterialPropertyBlock();
                house.GetPropertyBlock(block, i);
                var old = new MaterialPropertyBlock();
                house.GetPropertyBlock(old, i);
                switch (m.name)
                {
                    case "M_In_Daylight":
                    case "M_GlowWarm":
                    case "M_In_LED":
                        var tint = m.name == "M_In_Daylight" ? new Color(1.06f,1.04f,.995f) : new Color(1.24f,1.10f,.87f);
                        block.SetColor(m.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", tint);
                        break;
                    case "M_In_Pearl":
                    case "M_In_Gold":
                    case "M_In_Trim":
                        if (!m.HasProperty("_Sheen")) continue;
                        block.SetFloat("_Sheen", m.name == "M_In_Gold" ? .38f : .18f);
                        block.SetFloat("_Metal", m.name == "M_In_Gold" ? .48f : 0f);
                        block.SetFloat("_RimStrength", .055f);
                        block.SetFloat("_RoomBounce", m.name == "M_In_Pearl" ? .285f : .18f);
                        break;
                    case "M_In_Carpet":
                    case "M_In_Wall":
                    case "M_In_RB0": case "M_In_RB1": case "M_In_RB2":
                    case "M_In_RB3": case "M_In_RB4": case "M_In_RB5":
                        if (!m.HasProperty("_RoomBounce")) continue;
                        block.SetFloat("_RoomBounce", .25f);
                        block.SetFloat("_Wrap", .62f);
                        block.SetFloat("_Sheen", .10f);
                        block.SetColor("_ShadowTint", new Color(.98f, .96f, .99f));
                        break;
                    default: continue;
                }
                originalSurfaces.Add((i, old));
                house.SetPropertyBlock(block, i);
            }
        }

        // Called after RideLightDirector sets the outdoor grade for this frame.
        public void Apply()
        {
            float distance = camera && camera.isActiveAndEnabled ? Mathf.Sqrt(room.SqrDistance(camera.transform.position)) : 3f;
            float weight = 1f - Mathf.SmoothStep(0f, 1f, distance / 2.5f);
            // Outdoor AO spans entire stair posts. Keep its radius at contact scale
            // while the gameplay camera is inside the house.
            bool useIndoorRenderer = weight > .5f;
            if (indoorRenderer >= 0 && cameraData && useIndoorRenderer != indoorRendererActive)
            {
                cameraData.SetRenderer(useIndoorRenderer ? indoorRenderer : -1);
                indoorRendererActive = useIndoorRenderer;
            }
            if (weight <= 0f)
            {
                if (inside && sun) sun.shadowStrength = shadowStrength;
                inside = false;
                return;
            }
            inside = true;
            if (sun)
            {
                sun.transform.rotation = Quaternion.Slerp(sun.transform.rotation, SunDirection, weight);
                sun.color = Color.Lerp(sun.color, new Color(1f,.96f,.90f), weight);
                sun.intensity = Mathf.Lerp(sun.intensity, 1.0f, weight);
                sun.shadowStrength = Mathf.Lerp(shadowStrength, .15f, weight);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, new Color(.89f,.89f,.91f), weight);
            RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, new Color(.82f,.80f,.79f), weight);
            RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, new Color(.67f,.61f,.59f), weight);
        }

        public void Release()
        {
            if (indoorRendererActive && cameraData) cameraData.SetRenderer(-1);
            if (interior)
                foreach (var (slot, old) in originalSurfaces)
                    interior.SetPropertyBlock(old.isEmpty ? null : old, slot);
            if (inside && sun) sun.shadowStrength = shadowStrength;
        }
    }
}
