// Shades a flat drawing so it reads as a rounded, lit object, without repainting it.
// Height comes from the drawing's own alpha (blurred), which gives normals for a soft
// top-left light, a small highlight, darker edges and a drop shadow.
// With _WaveAmp > 0 the image sways sideways, more toward the top (for seaweed).
Shader "Spork/Sprite"
{
    Properties
    {
        [MainTexture] _BaseMap ("Sprite", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _ShadeStrength ("Shade strength", Range(0, 4)) = 1.4
        _ShadeRadius ("Shade radius (uv)", Range(0.002, 0.05)) = 0.016
        _LightDir ("Light direction (xy)", Vector) = (-0.55, 0.7, 0, 0)
        _Highlight ("Highlight", Range(0, 1)) = 0.3
        _RimDark ("Edge darkening", Range(0, 1)) = 0.32
        _ShadowColor ("Drop shadow", Color) = (0.0, 0.12, 0.14, 0.35)
        _ShadowOffset ("Drop shadow offset (uv)", Vector) = (0.018, -0.026, 0, 0)
        _WaveAmp ("Wave amplitude", Range(0, 0.2)) = 0
        _WaveFreq ("Wave frequency", Range(0, 30)) = 8
        _WaveSpeed ("Wave speed", Range(0, 10)) = 2
        _WaveRoot ("Wave root (uv y)", Range(0, 1)) = 0.14
        _Phase ("Phase", Float) = 0
        _EdgeLight ("Light round the edge", Range(0, 1)) = 0
        // How big the round glass is (share of the picture, 0 = not glass)
        _Glass ("Glass bubble", Range(0, 0.5)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SporkSprite"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _ShadeStrength;
                float _ShadeRadius;
                float4 _LightDir;
                half _Highlight;
                half _RimDark;
                half4 _ShadowColor;
                float4 _ShadowOffset;
                float _WaveAmp;
                float _WaveFreq;
                float _WaveSpeed;
                float _WaveRoot;
                float _Phase;
                half _EdgeLight;
                float _Glass;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float2 Wave(float2 uv)
            {
                float t = saturate((uv.y - _WaveRoot) / max(1e-3, 1.0 - _WaveRoot));
                float time = _Time.y * _WaveSpeed;
                float s = sin(time + uv.y * _WaveFreq + _Phase)
                        + 0.35 * sin(time * 1.7 + uv.y * _WaveFreq * 2.3 + _Phase * 1.3);
                uv.x += s * _WaveAmp * t * t;
                return uv;
            }

            half A(float2 uv) { return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a; }

            // Soft alpha: high in the middle of a shape, falling off toward its edges.
            half Soft(float2 uv, float r)
            {
                const float d = 0.7071;
                half s = A(uv);
                s += A(uv + float2(r, 0)) + A(uv - float2(r, 0)) + A(uv + float2(0, r)) + A(uv - float2(0, r));
                s += A(uv + float2(r, r) * d) + A(uv - float2(r, r) * d) + A(uv + float2(r, -r) * d) + A(uv - float2(r, -r) * d);
                return s / 9.0;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = Wave(i.uv);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;

                float r = _ShadeRadius;
                half gx = (Soft(uv + float2(r, 0), r) - Soft(uv - float2(r, 0), r))
                        + (Soft(uv + float2(2 * r, 0), 2 * r) - Soft(uv - float2(2 * r, 0), 2 * r));
                half gy = (Soft(uv + float2(0, r), r) - Soft(uv - float2(0, r), r))
                        + (Soft(uv + float2(0, 2 * r), 2 * r) - Soft(uv - float2(0, 2 * r), 2 * r));
                float3 n = normalize(float3(-gx * _ShadeStrength, -gy * _ShadeStrength, 1.0));
                float3 l = normalize(float3(_LightDir.xy, 0.8));

                half ndl = saturate(dot(n, l));
                half shade = lerp(0.6, 1.12, ndl);
                half spec = pow(saturate(dot(reflect(-l, n), float3(0, 0, 1))), 18.0) * _Highlight;
                half inner = Soft(uv, 3 * r);
                half edge = lerp(1.0 - _RimDark, 1.0, smoothstep(0.35, 0.9, inner));
                half3 col = tex.rgb * shade * edge + spec * tex.a;

                // A soft light catching the side toward the sun, and a cool one on the far side.
                float side = dot(normalize(n.xy + 1e-4), l.xy / max(1e-3, length(l.xy))) * saturate(length(n.xy) * 1.4);
                col += (half3(1, 0.97, 0.85) * saturate(side) + half3(0.25, 0.55, 0.65) * saturate(-side) * 0.6) * _EdgeLight * (tex.rgb * 0.7 + 0.18);

                half sh = A(Wave(i.uv - _ShadowOffset.xy)) * _ShadowColor.a;
                half a = tex.a;
                half outA = a + sh * (1.0 - a);
                half3 outC = lerp(_ShadowColor.rgb, col, a / max(outA, 1e-4));
                if (_Glass > 0.0)
                {
                    // The inside of a bubble: clear in the middle, brighter toward the edge, with just a hint of rainbow.
                    float2 g = (i.uv - 0.5) / _Glass;
                    float d = length(g);
                    float in_ = 1.0 - smoothstep(0.95, 1.0, d);
                    float rim = d * d * d * d;
                    float swirl = sin(g.x * 3.0 + _Time.y * 0.6 + _Phase) + cos(g.y * 3.4 - _Time.y * 0.5);
                    half3 film = 0.5 + 0.5 * cos(6.28 * (d * 1.1 + swirl * 0.12 + float3(0.0, 0.33, 0.67)));
                    half3 gc = lerp(half3(0.62, 0.9, 1.0), film, 0.18);
                    float glint = 1.0 - smoothstep(0.0, 0.24, length((g - float2(-0.42, 0.46)) * float2(1.0, 1.5)));
                    float low = smoothstep(0.5, 0.9, d) * saturate(dot(g, float2(0.6, -0.75)));
                    half ga = saturate(rim * 0.42 + 0.07 + glint * 0.75 + low * 0.35) * in_;
                    gc = lerp(gc, half3(1, 1, 1), glint);
                    outC = lerp(gc, outC, outA);
                    outA = outA + ga * (1.0 - outA);
                }
                outC = MixFog(outC, i.fog);
                return half4(outC, outA);
            }
            ENDHLSL
        }
    }
}
