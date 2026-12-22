// The asteroid's fire. _Head 0: the trail, on a long card whose top is at the rock: flames, white hot by the rock, then
// orange, red and smoke, with sparks. _Head 1: the glowing cap of air in front of the rock, on a square card.
Shader "Spork/Fire"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour of the far flames (strength in alpha)", Color) = (2.3, 0.22, 0.1, 1)
        _Head ("The cap in front", Float) = 0
        _Rock ("The rock's radius (m)", Float) = 1
        _Dir ("Which way it flies (as seen)", Vector) = (0, -1, 0, 0)
        _Smoke ("Smoke", Range(0, 1)) = 1
        _Clock ("Time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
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
            float4 _Dir;
            float _Head, _Rock, _Smoke, _Clock;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 size : TEXCOORD1; };
            V vert(float4 pos : POSITION, float2 uv : TEXCOORD0)
            {
                V o;
                o.pos = TransformObjectToHClip(pos.xyz);
                o.uv = uv;
                // The card's size, in rocks.
                o.size = float2(length(mul((float3x3)UNITY_MATRIX_M, float3(1, 0, 0))), length(mul((float3x3)UNITY_MATRIX_M, float3(0, 1, 0)))) / _Rock;
                return o;
            }
            half3 Heat(float k)
            {
                half3 c = lerp(_BaseColor.rgb * 0.35, _BaseColor.rgb, smoothstep(0, 0.35, k));
                c = lerp(c, half3(2.6, 0.95, 0.16), smoothstep(0.3, 0.65, k));
                return lerp(c, half3(3.4, 2.6, 1.5), smoothstep(0.68, 1, k));
            }
            half4 frag(V i) : SV_Target
            {
                float t = _Clock;
                if (_Head > 0.5)
                {
                    float2 p = (i.uv - 0.5) * i.size;
                    float r = length(p), way = length(_Dir.xy);
                    float2 d = p / max(r, 1e-3);
                    float front = way > 0.01 ? dot(d, _Dir.xy / way) : 1;
                    float lick = SpaceCloud(float3(d * 2.3 - _Dir.xy * t * 0.8, t * 2.2 - r * 0.8), 4);
                    float shell = exp(-max(0, r - 0.92) * lerp(4.2, 2.1, lick)) * smoothstep(-0.55, 0.75, front + (lick - 0.45) * 0.8);
                    float glow = exp(-max(0, r - 0.6) * 1.35) * 0.34 * (0.6 + 0.4 * front);
                    float edge = saturate((i.size.x * 0.5 - r) * 1.2);
                    float a = saturate(shell + glow) * edge * _BaseColor.a;
                    return half4(Heat(saturate(shell * 0.8 + glow * 0.5)) * a, saturate(shell) * edge * _BaseColor.a * 0.85);
                }
                float x = (i.uv.x - 0.5) * i.size.x, y = (1 - i.uv.y) * i.size.y, s = 1 - i.uv.y;
                // It snakes a little, more toward the end.
                float bend = (SpaceNoise(float3(y * 0.35 - t * 3, t * 0.5, 1)) - 0.5) * 1.5 * smoothstep(0, 0.5, s);
                float fx = x + bend;
                float n = SpaceCloud(float3(fx * 1.25, y * 0.42 - t * 7, t * 1.1), 5);
                float fine = SpaceCloud(float3(fx * 3.2 + n * 2, y * 0.9 - t * 12, t * 1.7), 3);
                // Flames.
                float k = s / 0.85, wide = 1.45 * pow(saturate(1 - k), 0.55) * smoothstep(-1.1, 1.8, y) + 0.02;
                float body = 1 - (fx * fx) / (wide * wide);
                float f = saturate(body * 0.85 + (n - 0.46) * 2.1 + (fine - 0.45) * 0.7) * saturate(body + 0.55) * saturate((1 - k) * 2.2);
                float core = saturate(1 - abs(fx) / (0.62 * wide)) * saturate(1 - k * 1.5);
                float heat = saturate(f * (0.78 - k * 0.42) + core * 0.42);
                float fa = smoothstep(0.04, 0.4, f);
                // Smoke, spreading out behind.
                float sw = 0.8 + 2 * s, sm = SpaceCloud(float3(x * 0.8 + 7, y * 0.3 - t * 2.6, t * 0.35), 5);
                float smoke = smoothstep(0.25, 0.85, (1 - x * x / (sw * sw)) * 0.8 + (sm - 0.45) * 1.7) * smoothstep(0.12, 0.45, s) * smoothstep(1, 0.5, s) * _Smoke * 0.85;
                half3 sc = lerp(half3(0.2, 0.1, 0.2), half3(0.72, 0.42, 0.52), smoothstep(0.3, 0.7, sm)) + _BaseColor.rgb * 0.22 * saturate(1 - s * 1.7);
                half3 c = sc * smoke;
                float a = smoke;
                c = lerp(c, Heat(heat), fa);
                a = lerp(a, 1, fa * lerp(0.7, 1, heat));
                // Sparks thrown off, falling behind.
                for (int j = 0; j < 2; j++)
                {
                    float2 p = float2(x * (j ? 3.4 : 2.1) + j * 5, y * (j ? 0.75 : 0.5) - t * (j ? 11 : 8)), id = floor(p), g = p - id - 0.5;
                    float h = SpaceHash(float3(id, j + 2));
                    g -= (float2(SpaceHash(float3(id, 5)), SpaceHash(float3(id, 8))) - 0.5) * 0.6;
                    float dot_ = smoothstep(0.13, 0, length(g * float2(1, 0.5))) * step(0.72, h) * saturate(1.15 - s * 1.3) * saturate((1 + 2.2 * s - abs(x)) * 2);
                    c += half3(3.2, 1.5, 0.4) * dot_;
                    a = max(a, dot_ * 0.9);
                }
                float side = saturate((0.5 - abs(i.uv.x - 0.5)) * 12);
                return half4(c, a) * side * _BaseColor.a;
            }
            ENDHLSL
        }
    }
}
