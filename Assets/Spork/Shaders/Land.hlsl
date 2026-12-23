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
float _SporkWornOn;     // 1 if there is such a picture

float2 LandUv(float2 p) { return ((p + _SporkLand.x) / _SporkLand.y + 0.5) / _SporkLand.z; }
float LandHeight(float2 p) { return SAMPLE_TEXTURE2D_LOD(_SporkLandHeight, sampler_SporkLandHeight, LandUv(p), 0).r; }
// rgb = the ground's colour, a = how much grass grows there.
half4 LandColor(float2 p) { return SAMPLE_TEXTURE2D_LOD(_SporkLandColor, sampler_SporkLandColor, LandUv(p), 0); }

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
    return lerp(half3(0.72, 0.9, 1.12), half3(1.2, 1.0, 0.9), smoothstep(0.15, 0.85, warm)) * (0.8 + 0.4 * light);
}

// How much sun comes through the clouds: soft shadows drifting over the land. None at night.
half LandClouds(float2 p)
{
    float c = SeaCloud(p * 0.014 + _SporkWind.xy * _Time.y * 0.035);
    return 1 - 0.34 * smoothstep(0.5, 0.68, c) * (1 - _SporkSunTo.w);
}

// Which way the wind pushes at a place, now: a steady sway with gusts running over the land.
float2 LandWind(float2 p, float own)
{
    float t = _Time.y;
    float gust = SeaNoise(p * 0.07 - _SporkWind.xy * t * 0.55);
    float sway = sin(t * 2.1 + dot(p, _SporkWind.xy) * 0.4 + own * 6.3);
    float2 across = float2(-_SporkWind.y, _SporkWind.x);
    return (_SporkWind.xy * (gust * gust * 1.5 + 0.18 * sway + 0.08) + across * 0.14 * sin(t * 1.3 + own * 11 + p.x * 0.3)) * _SporkWind.z;
}
#endif
