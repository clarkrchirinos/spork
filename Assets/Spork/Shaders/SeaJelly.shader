// A jellyfish: see-through, brightest at its edges, opening and closing as it swims, its arms trailing after.
// COLOR rgb = colour, a = how far down an arm (0 on the bell).
Shader "Spork/SeaJelly"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "Sea.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 n : TEXCOORD1; half4 color : COLOR; float fog : TEXCOORD2; float2 bell : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(float3(0, 0, 0));
                float own = SeaHash(at.xz) * 6.2832, t = _Time.y * 1.5 + own, down = v.color.a;
                float3 p = v.pos.xyz;
                // The bell closes quickly and opens slowly; the arms follow a little later.
                float beat = sin(t - down * 2.4 + 0.5 * sin(t - down * 2.4));
                float rim = down > 0 ? 1 : saturate((0.42 - p.y) * 2.4);
                p.xz *= 1 + 0.17 * beat * rim * (1 - down * 0.5);
                p.y -= 0.05 * beat * rim;
                p.x += sin(t * 0.8 - down * 5) * 0.16 * down;
                p.z += cos(t * 0.7 - down * 4) * 0.16 * down;
                o.world = TransformObjectToWorld(p);
                // It drifts slowly in a wide round, up a bit with every beat.
                float slow = _Time.y * 0.11 + own;
                o.world += float3(cos(slow) * 2.4, sin(t - 1) * 0.12 + sin(slow * 2) * 0.7, sin(slow) * 2.4);
                o.pos = TransformWorldToHClip(o.world);
                o.n = TransformObjectToWorldNormal(v.n);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.pos.z);
                o.bell = float2(atan2(v.pos.z, v.pos.x), v.pos.y);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 v = normalize(_WorldSpaceCameraPos - i.world), n = normalize(i.n);
                float edge = pow(1 - abs(dot(n, v)), 2);
                Light sun = GetMainLight();
                sun.color *= SeaDaylight(i.world);
                half3 c = i.color.rgb * _BaseColor.rgb;
                half arm = step(0.001, i.color.a);
                // Lines from the top to the rim, and the four rings inside.
                float lines = pow(0.5 + 0.5 * cos(i.bell.x * 16), 6) * (1 - arm);
                float rings = (1 - arm) * smoothstep(0.35, 0.1, abs(frac(i.bell.x / 1.5708) - 0.5)) * smoothstep(0.07, 0.02, abs(i.bell.y - 0.31));
                half a = lerp(0.2 + 0.65 * edge + lines * 0.16 + rings * 0.5, 0.62 * (1 - i.color.a * 0.85), arm);
                half3 lit = c * (SampleSH(float3(0, 0.6, 0)) * 0.8 + sun.color * (0.45 + 0.5 * edge)) + c * (0.22 + rings * 0.5 + lines * 0.15);
                lit += SeaSun(i.world, float3(0, 1, 0), sun.color) * c * 0.5;
                half3 mirror = _SporkSkyOn.x * RealSky(reflect(-v, n), 0.12) * RealShare(0.04, 0.12, abs(dot(n, v))) * (1 - arm);
                lit += mirror + RealGleam(0.04, 0.2, n, v, sun.direction) * sun.color * (1 - arm);
                a = saturate(a + dot(mirror, 0.4));
                return half4(RealAir(lit, i.world, i.fog), saturate(a) * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
