// 전장 화면을 마무리한다: 밝은 곳의 번짐, 시간대의 색, 가장자리 어둠, 필름 결
Shader "IndependenceWar/BattlePost"
{
    Properties { _MainTex ("화면", 2D) = "white" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _Bloom; float4 _MainTex_TexelSize; float2 _Dir; float _Threshold, _Power, _Vignette, _Grain, _Contrast, _Saturation; float4 _Tint;
    float3 Take(float2 uv) { return tex2D(_MainTex, uv).rgb; }
    fixed4 bright(v2f_img i) : SV_Target
    {
        float2 d = _MainTex_TexelSize.xy; float3 c = (Take(i.uv + d) + Take(i.uv - d) + Take(i.uv + float2(d.x, -d.y)) + Take(i.uv + float2(-d.x, d.y))) / 4;
        float m = max(c.r, max(c.g, c.b)); return fixed4(c * saturate((m - _Threshold) / (1.001 - _Threshold)), 1);
    }
    fixed4 blur(v2f_img i) : SV_Target
    {
        float2 d = _Dir * _MainTex_TexelSize.xy; float3 c = Take(i.uv) * .227;
        c += (Take(i.uv + d * 1.385) + Take(i.uv - d * 1.385)) * .316; c += (Take(i.uv + d * 3.231) + Take(i.uv - d * 3.231)) * .0703; return fixed4(c, 1);
    }
    fixed4 finish(v2f_img i) : SV_Target
    {
        float3 c = Take(i.uv), b = tex2D(_Bloom, i.uv).rgb * _Power; c = 1 - (1 - saturate(c)) * (1 - saturate(b));
        float l = dot(c, float3(.3, .59, .11)); c = lerp(l.xxx, c, _Saturation) * _Tint.rgb; c = saturate((c - .5) * _Contrast + .5);
        float2 p = i.uv - .5; c *= 1 - _Vignette * smoothstep(.28, .82, length(p * float2(1.05, 1.2)));
        float n = frac(sin(dot(i.uv * 917 + frac(_Time.y * 7), float2(12.9898, 78.233))) * 43758.5453); return fixed4(c + (n - .5) * _Grain, 1);
    }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment bright
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment blur
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment finish
            ENDCG }
    }
}
