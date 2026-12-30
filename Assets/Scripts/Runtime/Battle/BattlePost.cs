using System.Collections.Generic;
using UnityEngine;

namespace IndependenceWar
{
    /// <summary>전장을 비추는 카메라의 마무리: 불빛이 번지고 시간대에 맞는 색이 돈다. 셰이더를 쓸 수 없는 기기에서는 그대로 보여 준다.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BattlePost : MonoBehaviour
    {
        static readonly Dictionary<string, (Color tint, float saturation, float contrast)> Looks = new Dictionary<string, (Color, float, float)>
        {
            ["day"] = (new Color(1.04f, 1.02f, .97f), 1.08f, 1.07f), ["dawn"] = (new Color(1.09f, 1, .95f), 1.1f, 1.07f), ["dusk"] = (new Color(1.05f, 1, .95f), .9f, 1.08f), ["night"] = (new Color(.92f, 1, 1.14f), .96f, 1.08f), ["fire"] = (new Color(1.05f, .99f, .94f), .86f, 1.08f),
        };
        Material mat; (Color tint, float saturation, float contrast) look = Looks["day"];
        /// <summary>폭발의 순간에 더해지는 번짐. 저절로 잦아든다.</summary>
        public float Burst;

        public void Set(string time) { look = Looks.TryGetValue(time, out var l) ? l : Looks["day"]; Burst = 0; }

        void Awake() { var s = Resources.Load<Shader>("Shaders/BattlePost"); if (s && s.isSupported) mat = new Material(s) { hideFlags = HideFlags.DontSave }; }
        void OnDestroy() { if (mat) Destroy(mat); }

        void OnRenderImage(RenderTexture from, RenderTexture to)
        {
            if (!mat) { Graphics.Blit(from, to); return; }
            Burst *= Mathf.Exp(-6 * Time.deltaTime);
            int w = Mathf.Max(1, from.width / 4), h = Mathf.Max(1, from.height / 4); var a = RenderTexture.GetTemporary(w, h, 0); var b = RenderTexture.GetTemporary(w, h, 0); a.filterMode = b.filterMode = FilterMode.Bilinear;
            mat.SetFloat("_Threshold", .8f); Graphics.Blit(from, a, mat, 0);
            for (int i = 0; i < 3; i++) { mat.SetVector("_Dir", new Vector2(1 + i, 0)); Graphics.Blit(a, b, mat, 1); mat.SetVector("_Dir", new Vector2(0, 1 + i)); Graphics.Blit(b, a, mat, 1); }
            mat.SetTexture("_Bloom", a); mat.SetFloat("_Power", .75f + Burst); mat.SetFloat("_Vignette", .42f); mat.SetFloat("_Grain", .022f); mat.SetFloat("_Contrast", look.contrast); mat.SetFloat("_Saturation", look.saturation); mat.SetColor("_Tint", look.tint);
            Graphics.Blit(from, to, mat, 2); RenderTexture.ReleaseTemporary(a); RenderTexture.ReleaseTemporary(b);
        }
    }
}
