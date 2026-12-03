using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    // Legacy UGUI Text samples at canvas.scaleFactor. A game can add another scale between
    // the canvas and its bottom sheet. Project that scale into pixels without replacing the
    // control, moving its rect, or invalidating a screen reader's current accessibility node.
    internal sealed class DialogSampledText : Text
    {
        private readonly UIVertex[] quad = new UIVertex[4];
        internal float RenderedPixelsPerUnit { get; private set; }

        private float Sampling()
        {
            var root = canvas != null ? canvas.rootCanvas : null;
            if (root == null || font == null || !font.dynamic) return pixelsPerUnit;
            var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            var origin = RectTransformUtility.WorldToScreenPoint(camera, rectTransform.position);
            var up = RectTransformUtility.WorldToScreenPoint(camera, rectTransform.TransformPoint(Vector3.up));
            float projected = Vector2.Distance(origin, up);
            // Quantize subpixel rounding so panel translation cannot churn the font atlas.
            return Mathf.Max(pixelsPerUnit, Mathf.Ceil((projected - .001f) * 16) / 16);
        }

        private float requestedDensity;
        protected override void OnEnable()
        {
            base.OnEnable();
            Canvas.preWillRenderCanvases += CheckDensity;
        }

        protected override void OnDisable()
        {
            Canvas.preWillRenderCanvases -= CheckDensity;
            base.OnDisable();
        }

        private void CheckDensity()
        {
            float density = Sampling();
            if (Mathf.Abs(density - requestedDensity) < .005f) return;
            requestedDensity = density;
            SetAllDirty();
        }

        private TextGenerationSettings SampledSettings(Vector2 size, float density)
        {
            var settings = GetGenerationSettings(size);
            settings.scaleFactor = density;
            return settings;
        }

        public override float preferredWidth
        {
            get
            {
                float density = Sampling();
                var settings = SampledSettings(Vector2.zero, density);
                return cachedTextGeneratorForLayout.GetPreferredWidth(text, settings) / density;
            }
        }

        public override float preferredHeight
        {
            get
            {
                float density = Sampling();
                var settings = SampledSettings(new Vector2(GetPixelAdjustedRect().width, 0), density);
                return cachedTextGeneratorForLayout.GetPreferredHeight(text, settings) / density;
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            RenderedPixelsPerUnit = Sampling();
            if (RenderedPixelsPerUnit <= pixelsPerUnit || font == null)
            {
                base.OnPopulateMesh(mesh);
                return;
            }
            // Match UGUI Text's text generation and pixel adjustment at the actual density.
            // Font atlas growth can notify active Text objects synchronously during Populate.
            m_DisableFontTextureRebuiltCallback = true;
            try
            {
                var settings = SampledSettings(rectTransform.rect.size, RenderedPixelsPerUnit);
                cachedTextGenerator.Populate(text, settings);
                var vertices = cachedTextGenerator.verts;
                mesh.Clear();
                if (vertices.Count == 0) return;
                Vector2 first = (Vector2)vertices[0].position / RenderedPixelsPerUnit;
                Vector3 offset = PixelAdjustPoint(first) - first;
                for (int i = 0; i < vertices.Count; i++)
                {
                    int corner = i % 4;
                    quad[corner] = vertices[i];
                    quad[corner].position = vertices[i].position / RenderedPixelsPerUnit + offset;
                    if (corner == 3) mesh.AddUIVertexQuad(quad);
                }
            }
            finally { m_DisableFontTextureRebuiltCallback = false; }
        }
    }
}
