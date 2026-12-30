using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IndependenceWar
{
    /// <summary>매 프레임 새로 그리는 그림들. 쓰지 않는 것은 껐다가 다시 쓴다.</summary>
    public sealed class SpriteBatch
    {
        readonly Transform parent; readonly Material material; readonly List<SpriteRenderer> items = new List<SpriteRenderer>(); int used;
        public SpriteBatch(Transform parent, Material material = null) { this.parent = parent; this.material = material; }
        public void Begin() => used = 0;

        public void Draw(Sprite s, Vector2 pos, float width, float height, Color c, int order, float angle = 0)
        {
            if (used == items.Count) { var g = new GameObject("그림"); g.transform.SetParent(parent, false); var made = g.AddComponent<SpriteRenderer>(); if (material) made.sharedMaterial = material; items.Add(made); }
            var r = items[used++];
            if (!r.enabled) r.enabled = true;
            r.sprite = s; r.color = c; r.sortingOrder = order;
            var t = r.transform; t.localPosition = pos; t.localScale = new Vector3(width, height, 1); t.localRotation = angle == 0 ? Quaternion.identity : Quaternion.Euler(0, 0, angle);
        }

        public void End() { for (int i = used; i < items.Count; i++) if (items[i].enabled) items[i].enabled = false; }
    }

    /// <summary>칸 표시와 총탄 자국처럼 선과 면으로 그리는 층</summary>
    public sealed class ShapeLayer
    {
        readonly Mesh mesh; readonly List<Vector3> v = new List<Vector3>(); readonly List<Color> c = new List<Color>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> t = new List<int>();
        static readonly Vector2[] Corner = MakeCorners();
        static Vector2[] MakeCorners() { var a = new Vector2[6]; for (int i = 0; i < 6; i++) { float r = Mathf.Deg2Rad * (60 * i - 90); a[i] = new Vector2(Mathf.Cos(r), -Mathf.Sin(r) * FieldBaker.Tilt); } return a; }

        public ShapeLayer(Transform parent, Material material, int order, Texture2D texture = null)
        {
            var g = new GameObject("도형"); g.transform.SetParent(parent, false); mesh = new Mesh { name = "도형" }; mesh.MarkDynamic();
            g.AddComponent<MeshFilter>().sharedMesh = mesh; Renderer = g.AddComponent<MeshRenderer>(); Renderer.sharedMaterial = material; Renderer.sortingOrder = order; Renderer.shadowCastingMode = ShadowCastingMode.Off;
            var p = new MaterialPropertyBlock(); p.SetTexture("_MainTex", texture ? texture : Texture2D.whiteTexture); Renderer.SetPropertyBlock(p);
        }
        public readonly MeshRenderer Renderer;
        public void Begin() { v.Clear(); c.Clear(); uv.Clear(); t.Clear(); }
        public void End() { mesh.Clear(); mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateBounds(); }
        public void Destroy() => Object.Destroy(mesh);

        void Vert(Vector2 p, Color col, Vector2 u = default) { v.Add(p); c.Add(col); uv.Add(u); }

        public void Hex(Vector2 p, float s, Color col)
        {
            int o = v.Count; for (int i = 0; i < 6; i++) Vert(p + Corner[i] * s, col);
            for (int i = 1; i < 5; i++) { t.Add(o); t.Add(o + i); t.Add(o + i + 1); }
        }

        public void HexLine(Vector2 p, float s, float width, Color col)
        {
            int o = v.Count; for (int i = 0; i < 6; i++) { Vert(p + Corner[i] * (s - width), col); Vert(p + Corner[i] * s, col); }
            for (int i = 0; i < 6; i++) { int a = o + i * 2, b = o + (i + 1) % 6 * 2; t.Add(a); t.Add(a + 1); t.Add(b + 1); t.Add(a); t.Add(b + 1); t.Add(b); }
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 d, Vector2 e, Color ca, Color cb, Vector2 ua = default, Vector2 ub = default, Vector2 ud = default, Vector2 ue = default)
        {
            int o = v.Count; Vert(a, ca, ua); Vert(b, cb, ub); Vert(d, cb, ud); Vert(e, ca, ue); t.Add(o); t.Add(o + 1); t.Add(o + 2); t.Add(o); t.Add(o + 2); t.Add(o + 3);
        }

        public void Line(Vector2 a, Vector2 b, float width, Color ca, Color cb) { var n = (b - a).normalized; n = new Vector2(-n.y, n.x) * width / 2; Quad(a + n, b + n, b - n, a - n, ca, cb); }
    }
}
