using UnityEngine;

namespace DigiPhant
{
    [ExecuteAlways]
    public sealed class DigiPhantSeatedPreview : MonoBehaviour
    {
        public Renderer[] animatedRenderers;
        public Renderer[] previewRenderers;
        bool? showingPreview;

        void OnEnable() => Update();

        void Update()
        {
            bool preview = !Application.IsPlaying(gameObject);
            if (showingPreview == preview) return;
            SetVisibility(preview);
            showingPreview = preview;
        }

        void OnDisable()
        {
            if (animatedRenderers != null)
                foreach (var renderer in animatedRenderers)
                    if (renderer) renderer.forceRenderingOff = false;
            if (previewRenderers != null)
                foreach (var renderer in previewRenderers)
                    if (renderer) renderer.forceRenderingOff = true;
            showingPreview = null;
        }

        void SetVisibility(bool preview)
        {
            if (animatedRenderers != null)
                foreach (var renderer in animatedRenderers)
                    if (renderer) renderer.forceRenderingOff = preview;
            if (previewRenderers != null)
                foreach (var renderer in previewRenderers)
                    if (renderer) renderer.forceRenderingOff = !preview;
        }
    }
}
