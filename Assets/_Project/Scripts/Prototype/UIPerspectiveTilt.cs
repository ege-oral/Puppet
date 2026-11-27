using UnityEngine;
using UnityEngine.UI;

namespace Puppet.Prototype
{
    /// <summary>
    /// Fakes perspective on a UI graphic tilted around its X axis: the edge leaning away
    /// gets narrower, the edge leaning in gets wider (a trapezoid). Our UI camera is
    /// orthographic, so without this a tilt would only squash the graphic.
    /// Pair with a matching X rotation on a parent for the vertical foreshortening.
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    public class UIPerspectiveTilt : BaseMeshEffect
    {
        [Tooltip("Degrees. Positive = top leans away from the camera.")]
        [SerializeField] float tilt;
        [Tooltip("How strong the narrowing is.")]
        public float strength = 0.6f;

        public float Tilt
        {
            get => tilt;
            set
            {
                if (Mathf.Approximately(tilt, value)) return;
                tilt = value;
                if (graphic != null) graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || Mathf.Approximately(tilt, 0f)) return;

            var rect = graphic.rectTransform.rect;
            float halfH = Mathf.Max(1f, rect.height * 0.5f);
            float k = strength * Mathf.Sin(tilt * Mathf.Deg2Rad);
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float ny = (v.position.y - rect.center.y) / halfH; // -1 bottom .. +1 top
                float factor = 1f - k * ny;
                v.position.x = rect.center.x + (v.position.x - rect.center.x) * factor;
                vh.SetUIVertex(v, i);
            }
        }
    }
}
