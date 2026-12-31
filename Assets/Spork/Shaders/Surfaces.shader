// Draws the surface maps (see Surfaces.cs): pass 0 how high each spot is and how rough, pass 1 which way it leans. They go on
// without a seam.
Shader "Hidden/Spork/Surfaces"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float _Map, _Lean;
        TEXTURE2D(_High);
        struct V { float4 pos : SV_POSITION; float2 at : TEXCOORD0; };
        V vert(uint id : SV_VertexID) { V o; o.pos = GetFullScreenTriangleVertexPosition(id); o.at = GetFullScreenTriangleTexCoord(id); return o; }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float2 Dice(float2 p) { float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.xx + q.yz) * q.zy); }
            float2 Round(float2 p, float2 n) { return p - n * floor(p / n); }
            // Smooth noise that comes round again after n.
            float Noise(float2 uv, float2 n, float own)
            {
                float2 p = uv * n, i = floor(p), f = p - i;
                f = f * f * f * (f * (f * 6 - 15) + 10);
                float a = Dice(Round(i, n) + own).x, b = Dice(Round(i + float2(1, 0), n) + own).x, c = Dice(Round(i + float2(0, 1), n) + own).x, d = Dice(Round(i + 1, n) + own).x;
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }
            float Cloud(float2 uv, float2 n, float own)
            {
                float s = 0, a = 0.5;
                for (int k = 0; k < 5; k++) { s += a * Noise(uv, n, own + k * 17); n *= 2; a *= 0.5; }
                return s;
            }
            // The nearest and second nearest of scattered points, and the nearest one's own number.
            float3 Cells(float2 uv, float2 n, float own)
            {
                float2 p = uv * n, i = floor(p), f = p - i;
                float3 o = float3(9, 9, 0);
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y), r = Dice(Round(i + g, n) + own);
                        float d = length(g + r * 0.8 + 0.1 - f);
                        if (d < o.x) o = float3(d, o.x, r.x);
                        else if (d < o.y) o.y = d;
                    }
                return o;
            }
            float2 frag(V i) : SV_Target
            {
                float2 uv = i.at;
                int map = (int)(_Map + 0.5);
                float h = 0.5, r = 0.5;
                if (map == 0)
                {
                    // Wood: long pores, rings, and here and there a knock.
                    float bend = (Noise(uv, float2(3, 2), 1) - 0.5) * 0.09;
                    float2 w = uv + float2(bend, 0);
                    float pores = Noise(w, float2(110, 5), 2), rings = Cloud(w, float2(14, 1), 3), fine = Noise(w, float2(230, 14), 4);
                    h = rings * 0.55 + pores * 0.28 + fine * 0.17 - 0.35 * smoothstep(0.74, 0.92, Noise(w, float2(70, 3), 9));
                    r = 0.35 + 0.5 * pores;
                }
                else if (map == 1)
                {
                    // Straw and reeds: round stalks, over and under each other.
                    float2 w = uv + float2((Noise(uv, float2(4, 3), 1) - 0.5) * 0.05, 0);
                    float x = w.x * 40, id = Round(floor(x), 40), one = Dice(float2(id, 5)).x;
                    float stalk = sqrt(saturate(1 - pow(frac(x) * 2 - 1, 2)));
                    h = stalk * 0.6 + one * 0.3 + Noise(w, float2(160, 9), 2) * 0.12 - 0.3 * smoothstep(0.03, 0, abs(frac(w.y * 3 + one) - 0.5));
                    r = 0.6 + 0.3 * one;
                }
                else if (map == 2)
                {
                    // Cloth: threads over and under.
                    float2 p = uv * 64, f = frac(p) * 2 - 1, id = floor(p);
                    float over = Round(id.x + id.y, 2);
                    float across = sqrt(saturate(1 - f.y * f.y)) * (0.55 + 0.45 * cos(f.x * 1.57)), up = sqrt(saturate(1 - f.x * f.x)) * (0.55 + 0.45 * cos(f.y * 1.57));
                    h = (over < 0.5 ? max(across, up * 0.55) : max(up, across * 0.55)) * 0.6 + Cloud(uv, 6, 3) * 0.45;
                    r = 0.75 + 0.2 * Noise(uv, 128, 4);
                }
                else if (map == 3)
                {
                    // Stone: chipped faces, pits, and hair cracks.
                    float3 c = Cells(uv + (Cloud(uv, 5, 7) - 0.5) * 0.08, 7, 1), d = Cells(uv, 34, 2);
                    h = Cloud(uv, 4, 3) * 0.75 + c.z * 0.16 + smoothstep(0, 0.12, c.y - c.x) * 0.1 - smoothstep(0.24, 0.05, d.x) * step(0.72, d.z) * 0.22 + Noise(uv, 180, 5) * 0.06;
                    r = 0.5 + 0.35 * Cloud(uv, 12, 6);
                }
                else if (map == 4)
                {
                    // Beaten metal: hammer marks, scratches, bright where it is rubbed.
                    float3 c = Cells(uv, 11, 1);
                    h = saturate(c.x * c.x * 1.1) * 0.6 + Noise(uv, float2(9, 260), 2) * 0.05 + Cloud(uv, 24, 3) * 0.08;
                    r = Cloud(uv, 5, 4) * 0.8 + Noise(uv, float2(7, 220), 5) * 0.3;
                }
                else if (map == 5)
                {
                    // Skin: little cushions with creases between them, in two sizes, and pores.
                    float3 c = Cells(uv + (Noise(uv, 9, 7) - 0.5) * 0.03, 26, 1), d = Cells(uv, 62, 2);
                    h = smoothstep(0, 0.42, c.y - c.x) * 0.52 + smoothstep(0, 0.4, d.y - d.x) * 0.24 + Cloud(uv, 5, 3) * 0.2 - smoothstep(0.16, 0.02, d.x) * 0.12;
                    r = 0.35 + 0.35 * (1 - smoothstep(0, 0.3, c.y - c.x)) + 0.3 * Cloud(uv, 8, 4);
                }
                else if (map == 6)
                {
                    // Sand: wind ripples and grains.
                    float2 w = uv + (float2(Noise(uv, 4, 1), Noise(uv, 4, 2)) - 0.5) * 0.13;
                    float wave = 0.5 + 0.5 * sin((w.y * 9 + w.x * 2) * 6.28318);
                    h = pow(wave, 1.4) * 0.34 + Noise(uv, 210, 3) * 0.16 + Noise(uv, 96, 4) * 0.12 + Cloud(uv, 5, 5) * 0.3;
                    r = 0.8 + 0.15 * Noise(uv, 150, 6);
                }
                else
                {
                    // Earth: crumbs, small stones, dried cracks.
                    float3 c = Cells(uv, 38, 1), d = Cells(uv, 13, 2), e = Cells(uv + (Noise(uv, 14, 8) - 0.5) * 0.04, 8, 5);
                    float stone = smoothstep(0.36, 0.14, d.x) * step(0.66, d.z);
                    h = Cloud(uv, 6, 3) * 0.6 + smoothstep(0.5, 0.05, c.x) * c.z * 0.26 + stone * 0.4 - smoothstep(0.05, 0, e.y - e.x) * 0.16 + Noise(uv, 200, 4) * 0.08;
                    r = 0.85 - stone * 0.35;
                }
                return float2(h, saturate(r));
            }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target
            {
                int2 at = int2(i.pos.xy), size;
                uint sx, sy;
                _High.GetDimensions(sx, sy);
                size = int2(sx, sy);
                #define H(dx, dy) _High.Load(int3((at + int2(dx, dy) + size) % size, 0)).r
                float2 here = _High.Load(int3(at, 0)).xy;
                // How it falls toward +x and +y (in the map's own directions).
                float2 fall = float2(H(-1, 0) - H(1, 0), H(0, -1) - H(0, 1)) * _Lean;
                #if UNITY_UV_STARTS_AT_TOP
                    // (The picture is written from the top down, the way it is read back: nothing to turn.)
                #endif
                return float4(fall / sqrt(1 + dot(fall, fall)) * 0.5 + 0.5, here.y, saturate(here.x));
            }
            ENDHLSL
        }
    }
}
