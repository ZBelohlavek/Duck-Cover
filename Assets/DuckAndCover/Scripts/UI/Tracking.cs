using UnityEngine;
using UnityEngine.UI;

namespace DuckAndCover.UI
{
    /// <summary>
    /// Space between the letters of a one-line <see cref="Text"/>, which Unity's own Text can't do. Add it before
    /// any shadow or outline, so those copy the spaced letters. <see cref="Text.preferredWidth"/> doesn't know
    /// about it: measure with <see cref="UIKit.WidthOf"/>.
    /// </summary>
    public class Tracking : BaseMeshEffect
    {
        /// <summary>Layout pixels added after each letter.</summary>
        public float spacing;

        public override void ModifyMesh(VertexHelper vh)
        {
            var label = GetComponent<Text>();
            if (!IsActive() || label == null || spacing == 0f) return;
            string s = label.text;
            int quads = vh.currentVertCount / 4;
            // Unity leaves blanks out of the mesh in some versions and keeps them in others.
            bool blanksDrawn = quads >= s.Length;
            float total = spacing * (s.Length - 1);
            float start = label.alignment == TextAnchor.UpperLeft || label.alignment == TextAnchor.MiddleLeft || label.alignment == TextAnchor.LowerLeft ? 0f
                : label.alignment == TextAnchor.UpperRight || label.alignment == TextAnchor.MiddleRight || label.alignment == TextAnchor.LowerRight ? -total
                : -total * 0.5f;
            var v = new UIVertex();
            int quad = 0;
            for (int i = 0; i < s.Length && quad < quads; i++)
            {
                if (!blanksDrawn && char.IsWhiteSpace(s[i])) continue;
                for (int k = 0; k < 4; k++)
                {
                    vh.PopulateUIVertex(ref v, quad * 4 + k);
                    v.position += new Vector3(start + spacing * i, 0f, 0f);
                    vh.SetUIVertex(v, quad * 4 + k);
                }
                quad++;
            }
        }
    }
}
