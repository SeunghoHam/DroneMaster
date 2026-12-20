using UnityEngine;
using UnityEngine.UI;

public sealed class MapBrushCursor : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float r = rectTransform.rect.width * .5f;
        int count = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(r) * 6), 24, 128);
        for (int i = 0; i <= count; i++)
        {
            float angle = i * 2 * Mathf.PI / count;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            mesh.AddVert(dir * Mathf.Max(0, r - 1), Color.white, Vector2.zero);
            mesh.AddVert(dir * r, Color.white, Vector2.zero);
            mesh.AddVert(dir * r, Color.black, Vector2.zero);
            mesh.AddVert(dir * (r + 1), Color.black, Vector2.zero);
            if (i == 0) continue;
            for (int j = i * 4; j <= i * 4 + 2; j += 2)
            {
                mesh.AddTriangle(j - 4, j, j - 3);
                mesh.AddTriangle(j, j + 1, j - 3);
            }
        }
    }
}
