// The Smother: a thick, soft felt with folds, threads and pale lamps in it, over whatever it has taken (see Smother.cs).
#ifndef SPORK_SMOTHER
#define SPORK_SMOTHER
#include "Space.hlsl"

// On the ground: the middle of it (x, z), how far it reaches (z, in meters; 0: there is none), and how bright its lamps beat (w).
float4 _SporkFelt;

// Its colors, all of them nearly black: from deep in a fold (0) over its felt (0.6) to its ropes (1).
half3 FeltTone(half k)
{
    return k < 0.6 ? lerp(half3(0.002, 0.002, 0.003), half3(0.02, 0.02, 0.024), k / 0.6) : lerp(half3(0.02, 0.02, 0.024), half3(0.062, 0.062, 0.072), (k - 0.6) / 0.4);
}

// How much of this place it covers. (Never the spot where your ship stands.)
float FeltAt(float3 w)
{
    float r = _SporkFelt.z;
    if (r <= 0.01) return 0;
    float n = SpaceNoise(float3(w.x, 0, w.z) * 0.13) * 0.65 + SpaceNoise(float3(w.x, 3, w.z) * 0.6) * 0.35, soft = min(r * 0.45, 16);
    return smoothstep(r + soft * (n - 0.5) * 2.4, r + soft * (n - 0.5) * 2.4 - min(1.6, r * 0.4), distance(w.xz, _SporkFelt.xy)) * smoothstep(15, 21, length(w.xz) + n * 4);
}

// Grass, leaves and stones that stand in it are as black as it is, and shine a little at their tips (up: 0..1).
half3 FeltPlant(half3 c, float3 w, half up)
{
    return lerp(c, lerp(half3(0.003, 0.003, 0.004), half3(0.04, 0.04, 0.05), up * up), FeltAt(w));
}

// What it is like at a place of it (p, where 1 is about a meter): its color, how it leans the light, and the light of its lamps.
half3 Felt(float3 p, float near, inout float3 n, out half3 lamp)
{
    float3 bend = float3(SpaceNoise(p * 0.5), SpaceNoise(p * 0.5 + 17), SpaceNoise(p * 0.5 + 31)) - 0.5;
    float fold = SpaceBillow(p * 0.42 + bend * 0.9), small = SpaceBillow(p * 1.7 + bend * 2);
    float hair = lerp(0.5, SpaceNoise((p + bend) * float3(31, 7, 31)) * 0.6 + SpaceNoise((p.zxy + bend) * float3(9, 47, 23)) * 0.4, near);
    float rope = smoothstep(0.09, 0.0, SpaceCracks(p * 0.33 + bend * 0.5));
    half3 c = FeltTone(0.6 * saturate(fold * 0.75 + small * 0.4)) * (0.55 + 0.9 * hair);
    c = lerp(c, FeltTone(1) * (0.65 + 0.7 * hair), rope * 0.6);
    n = normalize(n + (float3(small, SpaceBillow(p * 1.7 + 40), SpaceBillow(p * 1.7 + 80)) - 0.5) * 0.85 + (hair - 0.5) * 0.3 * near);
    // Its lamps: small round lights deep in the folds, that beat slowly.
    float3 q = p * 0.62, i = floor(q), at = 0.3 + 0.4 * float3(SpaceHash(i), SpaceHash(i + 7), SpaceHash(i + 13));
    float own = SpaceHash(i + 29), far = distance(q - i, at), beat = 0.6 + 0.4 * sin(_Time.y * 1.1 + own * 40);
    lamp = half3(1, 0.72, 0.36) * step(0.6, own) * (smoothstep(0.13, 0.05, far) * 2.2 + smoothstep(0.42, 0.05, far) * 0.22) * beat;
    return c;
}
#endif
