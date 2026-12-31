// The stars on the map: each a card with its light, a ring where you have been, a small gold sign where you won something, and two bows in the
// color of what those are like who live there.
Shader "Spork/MapStars"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float2 sign : TEXCOORD1; half4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 sign : TEXCOORD1; half4 color : COLOR; };
            V vert(A v) { V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = v.uv * 2 - 1; o.sign = v.sign; o.color = v.color; return o; }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv), k = i.color.a, e = fwidth(r);
                float ball = smoothstep(0.17, 0.1, r), halo = exp(-r * r * 11) * 0.75 + exp(-r * 6) * 0.35, rays = exp(-abs(i.uv.x) * 26) * exp(-abs(i.uv.y) * 5) + exp(-abs(i.uv.y) * 26) * exp(-abs(i.uv.x) * 5);
                half3 c = i.color.rgb * (halo + rays * 0.45) + lerp(i.color.rgb, 1, 0.75) * ball * 1.3;
                c *= k * saturate((1 - r) * 5);
                float a = ball * k;
                // (1: been there; 2: you are there.)
                float ring = smoothstep(e * 1.6, 0, abs(r - 0.42)) * step(0.5, i.sign.x) * (i.sign.x > 1.5 ? 1 : 0.55);
                half3 rc = i.sign.x > 1.5 ? half3(1, 0.71, 0.18) : half3(0.75, 0.92, 1);
                if (i.sign.x > 1.5) { float w = frac(_Time.y * 0.5); ring += smoothstep(e * 2.5, 0, abs(r - lerp(0.42, 0.95, w))) * (1 - w) * 0.8; }
                c = lerp(c, rc, saturate(ring));
                a = max(a, saturate(ring));
                float2 q = abs(i.uv - float2(0.36, 0.36));
                float gem = smoothstep(0.13, 0.1, q.x + q.y) * step(0.5, fmod(i.sign.y + 0.01, 2));
                float folk = floor(i.sign.y * 0.5 + 0.01);
                if (folk > 0.5)
                {
                    half3 fc = folk < 1.5 ? half3(0.3, 1, 0.5) : folk < 2.5 ? half3(1, 0.88, 0.25) : folk < 3.5 ? half3(1, 0.52, 0.1) : folk < 4.5 ? half3(1, 0.22, 0.16) : folk < 5.5 ? half3(0.7, 0.75, 0.9) : half3(0.3, 1, 0.5);
                    float bow = smoothstep(e * 2.6, e * 1.2, abs(r - 0.64)) * smoothstep(0.25, 0.4, abs(i.uv.x) / max(r, 1e-3)) * (folk > 4.5 && folk < 5.5 ? 0.6 : 1);
                    c = lerp(c, fc, bow);
                    a = max(a, bow);
                }
                c = lerp(c, half3(1, 0.8, 0.25), gem);
                return half4(c, max(a, gem));
            }
            ENDHLSL
        }
    }
}
