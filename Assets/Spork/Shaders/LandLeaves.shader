// Leaves on a bunch of a tree's crown, one by one (see Leaves.cs). Every leaf stands on its point of the bunch, leans outwards,
// flutters, and lets the sun shine through.
//   POSITION, NORMAL = the point it grows from; TEXCOORD0 = across the leaf (-1..1), along it (0..1), and two random numbers
Shader "Spork/LandLeaves"
{
    Properties { _Leaf ("Colour", Color) = (0.4, 0.6, 0.3, 1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+5" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Real.hlsl"
            #include "Land.hlsl"
            #include "FireLight.hlsl"
            #include "Smother.hlsl"
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Leaf)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; float4 at : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; half3 n : TEXCOORD1; half3 color : TEXCOORD2; half3 lamps : TEXCOORD3; float fog : TEXCOORD4; };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o = (Varyings)0;
                float3 w = TransformObjectToWorld(v.pos.xyz), n = TransformObjectToWorldNormal(v.n);
                float far = distance(w, _WorldSpaceCameraPos), gone = saturate((_SporkLeafReach - far) / 14);
                // (A view from inside a tree isn't covered by leaves right in front of it.)
                gone *= smoothstep(0.7, 2.1, far);
                // Fewer and bigger ones further off.
                float keep = lerp(1, 0.38, saturate((far - 14) / 34));
                half burnt = LandBurnt(w.xz).x;
                if (v.at.z > keep * (1 - 0.6 * burnt) || gone <= 0) { o.pos = float4(0, 0, -10, 1); return o; }
                float big = dot(float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22)), 0.3333);
                float own = v.at.w, len = clamp(big * 0.18, 0.17, 0.42) * (0.7 + 0.6 * frac(own * 7.3)) * gone / sqrt(keep);
                float turn = own * 40;
                float3 a = normalize(cross(n, abs(n.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0))), b = cross(n, a);
                // (They hang a little.)
                float3 along = normalize(a * cos(turn) + b * sin(turn) + n * (0.35 + 0.7 * frac(own * 3.7)) - float3(0, 0.3, 0));
                float3 side = normalize(cross(along, n));
                // It leans with its tree (as in LandGround), and flutters by itself.
                float up = max(0, w.y - LandHeight(w.xz));
                float2 wind = LandWind(w.xz, frac(floor(w.x * 0.2) * 0.37));
                w.xz += wind * min(0.16, up * up * 0.0016);
                along = normalize(along + side * 0.16 * sin(_Time.y * (3.5 + own * 3) + own * 60) * (0.4 + length(wind)));
                w += along * v.at.y * len + side * v.at.x * len * 0.3 + n * abs(v.at.x) * len * 0.1 - n * len * 0.05;
                o.world = w;
                o.pos = TransformWorldToHClip(w);
                o.n = normalize(n + along * 0.35 + side * v.at.x * 0.3);
                half3 c = UNITY_ACCESS_INSTANCED_PROP(Props, _Leaf).rgb;
                float patch = SeaNoise(v.pos.xz * 2.7 + v.pos.y * 2);
                c *= (0.55 + 0.8 * frac(own * 13.1)) * (0.78 + 0.4 * patch) * lerp(0.74, 1.16, saturate(n.y * 0.6 + 0.5)) * lerp(0.7, 1.12, v.at.y);
                o.color = lerp(lerp(c, c * half3(1.2, 1.08, 0.85), frac(own * 5.9) * 0.7), half3(0.075, 0.045, 0.032), burnt * 0.88);
                o.color = FeltPlant(o.color, w, v.at.y);
                o.lamps = FireLight(w, n);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.n), v = GetWorldSpaceNormalizeViewDir(i.world);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                Real s = RealSurface(i.color, dot(n, v) < -0.2 ? -n : n, i.world, i.pos.xy, 0.5);
                s.thin = 0.75;
                s.wrap = 0.3;
                s.coat = 0.55;
                s.lamps = i.lamps;
                half3 o = RealLight(s, sun, sun.shadowAttenuation * LandClouds(i.world.xz));
                return half4(RealAir(o, i.world, i.fog), 1);

            }
            ENDHLSL
        }
    }
}
