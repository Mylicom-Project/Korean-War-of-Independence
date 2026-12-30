using UnityEngine;
using UnityEngine.UIElements;

namespace IndependenceWar
{
    /// <summary>그림 위를 떠도는 눈, 불티, 먼지. 자리와 밝기를 시간에서 바로 셈하므로 화면을 다시 짜도 끊기지 않는다.</summary>
    public sealed class Motes : VisualElement
    {
        readonly string kind; readonly Texture2D dot;
        public Motes(string kind)
        {
            this.kind = kind; dot = GameAssets.Texture("UI/soft"); pickingMode = PickingMode.Ignore; AddToClassList("fill");
            generateVisualContent += Paint; schedule.Execute(MarkDirtyRepaint).Every(33);
        }

        static float Hash(int i, float k) { float v = Mathf.Sin((i + 1) * k) * 43758.55f; return v - Mathf.Floor(v); }

        void Paint(MeshGenerationContext c)
        {
            float w = contentRect.width, h = contentRect.height, t = Time.unscaledTime; if (!(w > 9) || !(h > 9)) return;
            var (n, size, fall, wind, color) = kind == "snow" ? (90, 9f, .05f, .03f, new Color(.95f, .97f, 1, .7f)) : kind == "ember" ? (60, 7f, -.07f, .03f, new Color(1, .55f, .2f, .9f)) : (42, 6f, -.01f, .01f, new Color(1, .9f, .7f, .32f));
            var m = c.Allocate(n * 4, n * 6, dot); var uv = m.uvRegion;
            for (int i = 0; i < n; i++)
            {
                float a = Hash(i, 91.7f), b = Hash(i, 47.3f), k = .5f + a, x = (Mathf.Repeat(Hash(i, 12.9f) + t * wind * k + Mathf.Sin(t * (.4f + b) + i) * .012f, 1.04f) - .02f) * w, y = (Mathf.Repeat(b + t * fall * k, 1.04f) - .02f) * h, s = size * (.5f + a * a * 1.6f) * h / 900; var q = color; q.a *= .5f + .5f * Mathf.Sin(t * (.8f + b * 2) + i * 2);
                void V(float dx, float dy) => m.SetNextVertex(new Vertex { position = new Vector3(x + dx * s, y + dy * s, Vertex.nearZ), tint = q, uv = uv.position + Vector2.Scale(new Vector2(dx * .5f + .5f, .5f - dy * .5f), uv.size) });
                V(-1, -1); V(1, -1); V(1, 1); V(-1, 1); int o = i * 4; foreach (var j in new[] { 0, 1, 2, 0, 2, 3 }) m.SetNextIndex((ushort)(o + j));
            }
        }
    }

    /// <summary>큰 작전을 펼칠 때 초상 뒤로 뻗는 빛살</summary>
    public sealed class Rays : VisualElement
    {
        readonly float born = Time.unscaledTime;
        public Rays() { pickingMode = PickingMode.Ignore; AddToClassList("fill"); style.overflow = Overflow.Hidden; generateVisualContent += Paint; schedule.Execute(MarkDirtyRepaint).Every(16); }

        void Paint(MeshGenerationContext c)
        {
            float w = contentRect.width, h = contentRect.height, t = Time.unscaledTime - born; if (!(w > 9)) return; const int n = 26; var m = c.Allocate(n * 4, n * 6);
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Repeat(Mathf.Sin(i * 127.1f) * 43758.55f, 1), b = Mathf.Repeat(Mathf.Sin(i * 311.7f) * 43758.55f, 1), y = b * h, len = w * (.18f + a * .35f), x = Mathf.Repeat(a * 3 + t * (1.4f + b * 1.6f), 1.6f) * w - w * .3f, k = 1 + a * 3; Color on = new Color(1, .78f, .42f, .1f + a * .16f), off = new Color(1, .6f, .3f, 0);
                void V(float px, float py, Color q) => m.SetNextVertex(new Vertex { position = new Vector3(px, py, Vertex.nearZ), tint = q });
                V(x, y, off); V(x + len, y - k / 2, on); V(x + len, y + k / 2, on); V(x, y + k, off); int o = i * 4; foreach (var j in new[] { 0, 1, 2, 0, 2, 3 }) m.SetNextIndex((ushort)(o + j));
            }
        }
    }
}
