// Sparks, the blades of a shot's flash, and flying chips (see Sparks.cs), each on a card along the way it goes.
//   COLOR = colour and strength; TEXCOORD0 x = across (-1..1), y = along (0..1), z = 1 for light, 0 for a chip
Shader "Spork/WarSparks"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+12" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings { float4 pos : SV_POSITION; half4 color : COLOR; float3 uv : TEXCOORD0; half3 light : TEXCOORD1; };
            Varyings vert(float4 p : POSITION, half4 color : COLOR, float3 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(p.xyz);
                o.color = color;
                o.uv = uv;
                o.light = SampleSH(half3(0, 1, 0)) + GetMainLight().color * 0.55;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float x = abs(i.uv.x), y = i.uv.y;
                if (i.uv.z < 0.5) { half a = i.color.a * step(x + abs(y * 2 - 1) * 0.6, 1); return half4(i.color.rgb * i.light * a * (0.8 + 0.4 * y), a); }
                // Pointed at its far end, white hot in the middle.
                float wide = saturate(y * 7) * (1 - y * y), core = saturate(1 - x / max(wide, 0.001));
                half k = core * core * i.color.a;
                return half4((i.color.rgb * 2.6 * k + pow(core, 5) * i.color.a * 2.2), 0);
            }
            ENDHLSL
        }
    }
}
