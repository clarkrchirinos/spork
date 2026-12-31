// White water thrown up by the asteroid. _Kind 0: the tall column. 1: the low crown round its foot. 2: foam flat on the sea.
Shader "Spork/Splash"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Kind ("Kind", Float) = 0
        _Age ("Seconds since the splash", Float) = 0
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
            #include "Space.hlsl"
            half4 _BaseColor;
            float _Kind, _Age;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(float4 p : POSITION, float2 uv : TEXCOORD0) { V o; o.pos = TransformObjectToHClip(p.xyz); o.uv = uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float x = i.uv.x * 2 - 1, y = i.uv.y, a, n, to;
                if (_Kind < 0.5)
                {
                    float3 q = float3(x * 2.6, y * 3.6 - _Age * 2.2, _Age * 0.7);
                    n = SpaceCloud(q, 5); to = SpaceCloud(q + float3(0.16, 0.12, 0), 5);
                    // A waist, then opening out at the top, breaking into spray.
                    float wide = 0.34 + 0.2 * pow(1 - y, 3) + 0.42 * y * y;
                    float jets = SpaceNoise(float3(x / wide * 4.5, 2, _Age * 0.4));
                    a = smoothstep(0.1, 0.5, (1 - x * x / (wide * wide)) * 0.95 - pow(y, 1.5) * (1.25 - jets * 0.7) + (n - 0.42) * 1.9);
                    a *= saturate((1 - abs(x)) * 6) * saturate((1 - y) * 6) * smoothstep(0, 0.04, y);
                }
                else if (_Kind < 1.5)
                {
                    float jets = SpaceNoise(float3(x * 7, 4, _Age * 0.6)) * 0.65 + SpaceNoise(float3(x * 17, 9, _Age * 0.8)) * 0.35;
                    float top = (0.22 + 0.95 * jets * jets) * (1 - x * x * 0.75);
                    float3 q = float3(x * 7, y * 3 - _Age * 2, _Age);
                    n = SpaceCloud(q, 5); to = SpaceCloud(q + float3(0.16, 0.12, 0), 5);
                    a = smoothstep(0, 0.28, top - y + (n - 0.45) * 0.55) * saturate((1 - abs(x)) * 4) * smoothstep(0, 0.12, y);
                }
                else
                {
                    float2 p = i.uv * 2 - 1;
                    float r = length(p);
                    float3 q = float3(p * 5, _Age * 0.5);
                    n = SpaceCloud(q + SpaceNoise(q * 1.3) * 1.2, 5); to = n - 0.05;
                    // Lacy: it opens into holes as it thins out.
                    a = smoothstep(0, 0.22, 0.09 + 0.1 * saturate(1.6 - _Age) - abs(n - 0.46)) * smoothstep(1, 0.55, r + (n - 0.45) * 0.5);
                    a = max(a, smoothstep(0.5, 0.1, r) * saturate(1.2 - _Age));
                }
                // Blue in its hollows, warm where the low sun catches it.
                half3 c = lerp(half3(0.45, 0.58, 0.82), half3(1.02, 0.97, 0.96), saturate(0.55 + (n - to) * 6 + (n - 0.45) * 0.9));
                c += half3(0.2, 0.06, 0) * saturate(x) * 0.5;
                return half4(c, saturate(a)) * _BaseColor;
            }
            ENDHLSL
        }
    }
}
