// The sea under the pink sky, all the way to the horizon. From above: waves that mirror the sky, glitter under the sun and
// the falling fire's light. From below: a bright, rippling window onto the sky.
Shader "Spork/DawnSea"
{
    Properties
    {
        [MainColor] _BaseColor ("Water", Color) = (0.03, 0.2, 0.52, 1)
        _Low ("Sky by the horizon", Color) = (1, 0.72, 0.72, 1)
        _Mid ("Sky higher", Color) = (0.86, 0.4, 0.68, 1)
        _Under ("Water from below", Color) = (0.05, 0.32, 0.52, 1)
        _Sun ("Toward the sun", Vector) = (0.34, 0.1, 1, 0)
        _Fire ("The fire: where, and how bright (w)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Sea.hlsl"
            half4 _BaseColor, _Low, _Mid, _Under;
            float4 _Sun, _Fire;
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.world = TransformObjectToWorld(p.xyz); o.pos = TransformWorldToHClip(o.world); return o; }
            float Wave(float2 p, float t, float3 keep)
            {
                return (SeaNoise(p * 0.07 + t * float2(0.1, 0.13)) * 4.5 + SeaNoise(p * 0.23 - t * float2(0.2, 0.31)) * 1.7) * keep.x
                    + SeaNoise(p * 0.8 + t * float2(0.6, -0.4)) * 0.5 * keep.y + SeaNoise(p * 2.3 - t * float2(0.7, 0.9)) * 0.15 * keep.z;
            }
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.world.xz;
                float3 e = _WorldSpaceCameraPos - i.world;
                float far = length(e);
                float3 v = e / far;
                if (v.y < 0)
                {
                    float2 b = float2(SeaNoise(p * 0.5 + t * 0.4), SeaNoise(p * 0.5 + 19 - t * 0.35)) - 0.5;
                    float up = saturate(-v.y + (b.x + b.y) * 0.16);
                    float window = smoothstep(0.35, 0.95, up);
                    float web = SeaWeb(p * 0.2, t * 1.1) * 0.7 + SeaWeb(p * 0.45 + 7, t * 1.4) * 0.45;
                    half3 c = lerp(_Under.rgb, lerp(half3(0.45, 0.85, 0.95), _Low.rgb, 0.4), window * 0.75);
                    c += half3(0.75, 0.95, 1) * web * (0.12 + 0.5 * window);
                    return half4(c, saturate(0.25 + window * 0.65 + web * 0.35) * exp(-far * 0.016));
                }
                // Small waves drop out far off, before they would flicker.
                float3 keep = saturate(float3(520, 130, 45) / far - 0.12);
                float w = Wave(p, t, keep), s = 0.35;
                float2 g = float2(w - Wave(p + float2(s, 0), t, keep), w - Wave(p + float2(0, s), t, keep)) / s;
                float3 n = normalize(float3(g.x * 0.42, 1, g.y * 0.42));
                float3 r = reflect(-v, n);
                r.y = abs(r.y);
                float mirror = 0.03 + 0.97 * pow(1 - saturate(dot(v, n)), 4);
                half3 sky = lerp(_Low.rgb, _Mid.rgb, smoothstep(0, 0.35, r.y));
                half3 deep = _BaseColor.rgb * (0.7 + 0.25 * smoothstep(1, 5, w)) + half3(0, 0.12, 0.13) * smoothstep(0.05, 0.4, g.y) * keep.x;
                half3 c = lerp(deep, sky * 0.9, saturate(mirror) * 0.72);
                float3 sd = normalize(_Sun.xyz);
                float path = saturate(dot(r, sd));
                c += half3(1, 0.68, 0.42) * (pow(path, 220) * 2.4 + pow(path, 24) * 0.28);
                // The fire's light on the water, brightest right under it.
                float3 toFire = _Fire.xyz - i.world;
                float d2 = dot(toFire, toFire);
                c += half3(1, 0.36, 0.1) * _Fire.w * (pow(saturate(dot(r, toFire / sqrt(d2))), 30) * 1.6 + 0.2 * exp(-dot(toFire.xz, toFire.xz) / 700)) / (1 + d2 / 2600);
                c = lerp(c, _Low.rgb * 0.95, smoothstep(250, 2200, far) * 0.75);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
