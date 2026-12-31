// A planet's path: a thin, even line, bright just behind the planet and fading away round the circle. With _Belt on, a ring of
// little tumbling rocks instead.
Shader "Spork/SpacePath"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.6, 0.72, 1, 1)
        _Angle ("Where the planet is (radians)", Float) = 0
        _Belt ("Rocks (the ring's half width, 0 = a line)", Range(0, 0.3)) = 0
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
            float _Angle, _Belt;
            struct V { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            V vert(float4 pos : POSITION, float2 uv : TEXCOORD0) { V o; o.pos = TransformObjectToHClip(pos.xyz); o.p = uv * 2 - 1; return o; }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.p), px = max(fwidth(r), 1e-5), a = atan2(i.p.y, i.p.x);
                if (_Belt <= 0)
                {
                    float behind = frac((_Angle - a) / 6.2831853);
                    float lit = exp(-behind * 3.4);
                    float line_ = saturate(1.35 - abs(r - 0.985) / px * lerp(0.95, 0.6, lit));
                    return half4(_BaseColor.rgb * (0.8 + lit), line_ * (0.13 + 0.6 * lit) * _BaseColor.a);
                }
                float mid = 1 - _Belt, across = (r - mid) / _Belt;
                if (abs(across) > 1) return 0;
                half3 c = 0; float al = 0;
                // Two layers of rocks, one row for each distance; inner rows go round faster.
                for (int k = 0; k < 2; k++)
                {
                    float rows = k == 0 ? 7 : 12, row = floor((across * 0.5 + 0.5) * rows);
                    float count = floor((k == 0 ? 150 : 330) * (mid + _Belt * (row / rows * 2 - 1)));
                    float u = (a + _Time.y * (0.016 - 0.0006 * row)) / 6.2831853 * count, cell = floor(u);
                    cell -= count * floor(cell / count);
                    float3 id = float3(cell, row, k * 31 + 5);
                    float h = SpaceHash(id * 0.731), size = lerp(0.12, 0.36, h * h);
                    float2 at = float2(0.5 + (SpaceHash(id * 1.37 + 3) - 0.5) * 0.5, 0.5 + (SpaceHash(id * 0.91 + 9) - 0.5) * 0.5);
                    float2 f = float2(frac(u), frac((across * 0.5 + 0.5) * rows)) - at;
                    // In real lengths, so the rocks are round.
                    float2 m = f * float2(6.2831853 * r / count, 2 * _Belt / rows);
                    float rad = size * 2 * _Belt / rows * 0.8, dist = length(m), soft = max(px * 1.2, rad * 0.25);
                    float on = saturate((rad - dist) / soft + 0.5) * step(SpaceHash(id * 2.3 + 1), 1.25 - abs(across)) * saturate(rad / px * 0.9);
                    // Lit on the side toward the sun (the middle).
                    float lit = saturate(0.5 - dot(m / max(rad, 1e-5), i.p / r) * 0.6);
                    c = lerp(c, _BaseColor.rgb * lerp(0.7, 1.25, SpaceHash(id * 3.1)) * (0.3 + lit), on);
                    al = max(al, on);
                }
                float dust = SpaceCloud(float3(i.p * 9, 2), 3) * saturate(1 - across * across) * 0.16;
                return half4(lerp(_BaseColor.rgb * 0.8, c, saturate(al / max(al + dust, 1e-3))), max(al, dust) * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
