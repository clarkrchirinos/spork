// Noise shared by the space shaders (the menu's solar system and the start of the cutscene).
#ifndef SPORK_SPACE
#define SPORK_SPACE
float SpaceHash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float SpaceNoise(float3 x)
{
    float3 i = floor(x), f = frac(x);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(lerp(SpaceHash(i), SpaceHash(i + float3(1,0,0)), f.x), lerp(SpaceHash(i + float3(0,1,0)), SpaceHash(i + float3(1,1,0)), f.x), f.y),
                lerp(lerp(SpaceHash(i + float3(0,0,1)), SpaceHash(i + float3(1,0,1)), f.x), lerp(SpaceHash(i + float3(0,1,1)), SpaceHash(i + 1), f.x), f.y), f.z);
}
// Clouds: noise at several sizes, about 0 to 1.
float SpaceCloud(float3 p, int sizes)
{
    float s = 0, a = 0.5;
    for (int i = 0; i < sizes; i++) { s += a * SpaceNoise(p); p = p.yzx * 2.03 + 11.7; a *= 0.5; }
    return s;
}
// How near a point is to the edge between bumps (0 on the line): cracks and crater rims.
float SpaceCracks(float3 p)
{
    return abs(SpaceNoise(p) - 0.5) + abs(SpaceNoise(p * 2.1 + 5) - 0.5) * 0.4;
}
// Round heaps on heaps, 0 to 1.
float SpaceBillow(float3 p) { return (1 - abs(SpaceNoise(p) * 2 - 1)) * 0.5 + (1 - abs(SpaceNoise(p * 2.1 + 7) * 2 - 1)) * 0.3 + (1 - abs(SpaceNoise(p * 4.3 + 3) * 2 - 1)) * 0.2; }
#endif
