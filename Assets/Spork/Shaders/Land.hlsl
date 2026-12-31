// Shared by everything on land: the shape and colour of the island (two small pictures made while it is built, see
// LandLook.cs), the wind, the drifting shadows of clouds, and where the grass is trodden down.
#ifndef SPORK_LAND
#define SPORK_LAND
#include "Sea.hlsl"

TEXTURE2D(_SporkLandHeight); SAMPLER(sampler_SporkLandHeight);
TEXTURE2D(_SporkLandColor); SAMPLER(sampler_SporkLandColor);
float4 _SporkLand;      // how far the island reaches from its middle, the gap between points, how many points, 1 if there is one
float4 _SporkWind;      // which way (x, z), how strong
float4 _SporkSunTo;     // toward the sun or the moon, and how much it is night (w)
half4 _SporkSkyLow, _SporkSkyMid, _SporkSkyTop;
float4 _SporkTreads[48];    // x, z, how wide, and what: 0 somebody's feet, 1 a place kept clear
int _SporkTreadCount;
TEXTURE2D(_SporkWorn); SAMPLER(sampler_SporkWorn);
// Leaves on top of each other, as light and dark on a bunch of them: every cell of space holds one, long and pointed, and the
// one that lies highest is seen.
float LeafShapes(float3 q, float3 n)
{
    float3 cell = floor(q - 0.5);
    float best = -9, tone = 0;
    for (int k = 0; k < 8; k++)
    {
        float3 c = cell + float3(k & 1, (k >> 1) & 1, k >> 2);
        float3 r = frac(sin(float3(dot(c, float3(127.1, 311.7, 74.7)), dot(c, float3(269.5, 183.3, 246.1)), dot(c, float3(113.5, 271.9, 124.6)))) * 43758.5453);
        float3 way = r - 0.5;
        way = normalize(way - n * dot(way, n) + 1e-3);
        float3 d = q - (c + 0.25 + r * 0.5);
        d -= n * dot(d, n);
        float along = dot(d, way), side = length(d - way * along), t = saturate(along * 0.62 + 0.5);
        // (Broad near its stalk, pointed at its tip.)
        float inside = 1 - side / (0.05 + 0.5 * sin(3.14159 * sqrt(t))) - saturate(abs(along) - 0.8) * 6;
        float up = r.y + min(inside * 6, 1) * 2;
        if (up > best) { best = up; tone = inside < 0 ? 0.42 : (0.62 + 0.5 * r.z) * (0.7 + 0.4 * t) * (0.86 + 0.14 * smoothstep(0.02, 0.07, side)); }
    }
    return tone;
}
float _SporkLeafReach;  // how far off trees have leaves one by one
float _SporkWornOn;     // 1 if there is such a picture

// Many islands in one sea (the modern war stage): the middle of each (x, z); their pictures lie side by side in one sheet, _SporkIsleSheet
// = how many islands (0: only one, at the middle of the world), and how many pictures a row and a column.
float4 _SporkIsles[16];
float4 _SporkIsleSheet;
// The island nearest to a place: its middle, and its number.
float3 LandIsle(float2 p)
{
    float3 best = 0;
    float least = 1e12;
    for (int i = 0; i < (int)_SporkIsleSheet.x; i++)
    {
        float2 d = p - _SporkIsles[i].xy;
        float far = dot(d, d);
        if (far < least) { least = far; best = float3(_SporkIsles[i].xy, i); }
    }
    return best;
}
float2 LandUv(float2 p)
{
    if (_SporkIsleSheet.x < 0.5) return ((p + _SporkLand.x) / _SporkLand.y + 0.5) / _SporkLand.z;
    float3 isle = LandIsle(p);
    float2 dots = clamp((p - isle.xy + _SporkLand.x) / _SporkLand.y + 0.5, 0.5, _SporkLand.z - 0.5);
    float row = floor(isle.z / _SporkIsleSheet.y);
    return (dots + float2(isle.z - row * _SporkIsleSheet.y, row) * _SporkLand.z) / (_SporkLand.z * _SporkIsleSheet.yz);
}
// Out at sea, further than the picture of any island reaches.
bool LandNone(float2 p) { float2 uv = ((p - LandIsle(p).xy + _SporkLand.x) / _SporkLand.y + 0.5) / _SporkLand.z; return any(uv < 0.004) || any(uv > 0.996); }
float LandHeight(float2 p) { return SAMPLE_TEXTURE2D_LOD(_SporkLandHeight, sampler_SporkLandHeight, LandUv(p), 0).r; }
// rgb = the ground's colour, a = how much grass grows there.
half4 LandColor(float2 p) { return SAMPLE_TEXTURE2D_LOD(_SporkLandColor, sampler_SporkLandColor, LandUv(p), 0); }

// Crumbs and grains, for looking at the ground from close by.
float LandGrain(float2 p, float close) { return SeaNoise(p * 7.3) * 0.45 + SeaNoise(p * 23 + 5) * 0.32 + (SeaNoise(p * 67 + 9) - 0.5) * 0.23 * close + 0.115; }

// Where feet have worn the grass away: 0 grass, 1 bare earth, with an uneven edge.
half LandWorn(float2 p)
{
    if (_SporkWornOn < 0.5) return 0;
    half k = SAMPLE_TEXTURE2D_LOD(_SporkWorn, sampler_SporkWorn, (p + _SporkLand.x) / (2 * _SporkLand.x), 0).r;
    return k < 0.02 ? 0 : smoothstep(0.32, 0.68, k + (SeaNoise(p * 0.9) - 0.5) * 0.42 + (SeaNoise(p * 3.7) - 0.5) * 0.26);
}

// The land isn't the same colour everywhere: cooler and warmer, lighter and darker patches.
half3 LandMood(float2 p)
{
    float warm = SeaNoise(p * 0.031 + 3), light = SeaNoise(p * 0.085 + 21);
    return lerp(half3(0.56, 0.8, 1.05), half3(1.32, 1.08, 0.82), smoothstep(0.15, 0.85, warm)) * (0.62 + 0.76 * light);
}

float4 _SporkBurnt[32];     // x, z, how wide, and how black it is (up to 1; what is more than 1 still glows)
int _SporkBurntCount;
// Burnt ground: how black (x), and how hot (y).
half2 LandBurnt(float2 p)
{
    half2 k = 0;
    if (_SporkBurntCount > 0)
    {
        float rough = (SeaNoise(p * 1.3) - 0.5) * 0.4 + (SeaNoise(p * 4.1) - 0.5) * 0.25;
        for (int i = 0; i < _SporkBurntCount; i++)
        {
            float4 s = _SporkBurnt[i];
            half within = smoothstep(1.05, 0.6, distance(p, s.xy) / s.z + rough);
            k = max(k, within * half2(min(s.w, 1), max(s.w - 1, 0)));
        }
    }
    return k;
}

// How much sun comes through the clouds: soft shadows drifting over the land. None at night.
half LandClouds(float2 p)
{
    float c = SeaCloud(p * 0.014 + _SporkWind.xy * _Time.y * 0.035);
    return 1 - 0.44 * smoothstep(0.48, 0.58, c) * (1 - _SporkSunTo.w);
}

// Which way the wind pushes at a place, now: a steady sway with gusts running over the land.
float2 LandWind(float2 p, float own, float delay = 0)
{
    float t = _Time.y - delay;
    float gust = SeaNoise(p * 0.07 - _SporkWind.xy * t * 0.55);
    float sway = sin(t * 2.1 + dot(p, _SporkWind.xy) * 0.4 + own * 6.3);
    float2 across = float2(-_SporkWind.y, _SporkWind.x);
    return (_SporkWind.xy * (gust * gust * 1.5 + 0.18 * sway + 0.08) + across * 0.14 * sin(t * 1.3 + own * 11 + p.x * 0.3)) * _SporkWind.z;
}

// The delay increases toward flexible branch tips. The same field drives the
// bark, leaf clusters, shadow caster and individual leaves, without a grid seam.
float2 BranchWind(float2 p, float height)
{
    float flex = saturate(height * 0.105);
    float t = _Time.y - 0.24 * flex;
    float2 gust = LandWind(p, sin(dot(p, float2(0.049, 0.023))) * 0.4, 0.24 * flex);
    float2 lateral = float2(-_SporkWind.y, _SporkWind.x);
    return gust + lateral * sin(t * 2.83 + dot(p, float2(0.41, 0.21))) * 0.16 * flex * _SporkWind.z;
}
#endif
