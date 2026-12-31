// Shared by everything drawn underwater: smooth noise, and the web of light that ripples over things below the surface.
#ifndef SPORK_SEA
#define SPORK_SEA

// Set by the stage (see Sea.cs): x = how strong the rippling light is (0 = none), y = the water's height, z = size of the ripples.
float4 _SporkSea;
// How pale or deep the water's colour is where the camera is (see SeaView); a = 0: just as it is.
half4 _SporkMurk;
half3 SeaMurk(half3 water) { return _SporkMurk.a > 0 ? water * _SporkMurk.rgb : water; }

float SeaHash(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float SeaNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3 - 2 * f);
    return lerp(lerp(SeaHash(i), SeaHash(i + float2(1, 0)), f.x), lerp(SeaHash(i + float2(0, 1)), SeaHash(i + float2(1, 1)), f.x), f.y);
}

float SeaCloud(float2 p)
{
    return SeaNoise(p) * 0.55 + SeaNoise(p * 2.03 + 17) * 0.28 + SeaNoise(p * 4.1 + 41) * 0.17;
}

// Thin bright lines where two drifting ripples meet: 0..1.
float SeaWeb(float2 p, float t)
{
    float2 bend = float2(SeaNoise(p * 0.7 + t * 0.21), SeaNoise(p * 0.7 + 31 - t * 0.17)) * 1.7;
    float a = SeaNoise(p + bend + t * float2(0.23, 0.11));
    float b = SeaNoise(p * 1.13 - bend.yx + 57 - t * float2(0.13, 0.21));
    float web = 1 - saturate(abs(a - b) * 3.6);
    web *= web;
    return web * web;
}

// Wavelength-dependent absorption on the path from the surface to the reef.
// Keep some red in deep water so species markings stay recognizable.
half3 SeaDaylight(float3 world)
{
    float depth = max(0, _SporkSea.y - world.y);
    float2 p = (world.xz + world.y * float2(0.35, 0.2)) * 0.13;
    float sunlight = smoothstep(0.23, 0.76, SeaCloud(p + _Time.y * float2(0.025, -0.018)));
    half3 through = 0.24 + 0.76 * exp(-depth * half3(0.084, 0.029, 0.009));
    return lerp(1, through * lerp(0.62, 1.28, sunlight), smoothstep(0, 1.6, depth) * step(0.001, _SporkSea.x));
}

// The rippling sunlight at a point in the world, on a surface facing n.
half3 SeaSun(float3 world, float3 n, half3 sun)
{
    if (_SporkSea.x <= 0) return 0;
    float deep = _SporkSea.y - world.y;
    float k = _SporkSea.x * saturate(deep * 2) * exp(-max(0, deep) * 0.045) * saturate(n.y * 1.2 + 0.1);
    if (k <= 0.004) return 0;
    // Slanted with the sun, so it slides down the sides of things.
    float2 p = (world.xz + world.y * float2(0.35, 0.2)) * _SporkSea.z;
    // Two nets of light over each other, brightest where they cross, and stronger in some places than in others.
    float t = _Time.y * 1.3, wide = SeaWeb(p, t), fine = SeaWeb(p * 1.83 + 19, t * 1.15);
    float net = wide * 0.62 + fine * 0.38 + wide * fine * 1.5;
    return sun * net * k * (0.45 + 1.1 * SeaNoise(p * 0.21 + t * 0.06));
}

// Smooth noise in all three directions, for things that stand up: 0..1.
float SeaNoise3(float3 p)
{
    float3 i = floor(p), f = p - i;
    f = f * f * (3 - 2 * f);
    float2 a = i.xz + i.y * float2(37.1, 17.7), b = a + float2(37.1, 17.7);
    float low = lerp(lerp(SeaHash(a), SeaHash(a + float2(1, 0)), f.x), lerp(SeaHash(a + float2(0, 1)), SeaHash(a + float2(1, 1)), f.x), f.z);
    float high = lerp(lerp(SeaHash(b), SeaHash(b + float2(1, 0)), f.x), lerp(SeaHash(b + float2(0, 1)), SeaHash(b + float2(1, 1)), f.x), f.z);
    return lerp(low, high, f.y);
}

// How far away the depths take the light: 1 near the top, less far down.
half SeaDeepness(float y) { return exp(-max(0, _SporkSea.y - y) * 0.014); }
#endif
