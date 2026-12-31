// Real light, the same for everything in the game: what a surface is (its colour, which way it faces, how rough it is, whether it
// is metal), and how the sun, the sky all round it, fires and the things close by light it. Include after Lighting.hlsl.
// The game sets the globals: SkyLight.cs (the sky picture, the air), Surfaces.cs (the surface maps).
#ifndef SPORK_REAL
#define SPORK_REAL
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

TEXTURECUBE(_SporkSkyCube); SAMPLER(sampler_SporkSkyCube);      // the sky; every step smaller is a rougher mirror
TEXTURECUBE(_SporkSkySoft); SAMPLER(sampler_SporkSkySoft);      // the light that falls on a matt surface facing each way
float4 _SporkSkyOn;     // x = 1 if there is such a picture, y = how strong reflections are, z = a number that changes every frame
float4 _SporkSunlight; // x = how much stronger the sun is than the stage says, y = the same for the light from all round (0 = as it is)
float4 _SporkAir;       // how the air thickens: x = how much (0 = only the fog), y = over how many metres, z = how high it reaches, w = the ground's height
TEXTURE2D_ARRAY(_SporkSurfaces); SAMPLER(sampler_SporkSurfaces);
float4 _SporkSurfacesOn;

// The surface maps (see Surfaces.shader).
#define REAL_WOOD 0
#define REAL_STRAW 1
#define REAL_CLOTH 2
#define REAL_STONE 3
#define REAL_METAL 4
#define REAL_SKIN 5
#define REAL_SAND 6
#define REAL_EARTH 7

// ---------- Surface maps, laid on from three sides ----------

// Leans n as the map says and gives how rough (x) and how high (y) it is there, both round 0.5. p = the place on the thing, m =
// which way it faces there (both in the same space), size = metres to one turn of the map, deep = how strong. toWorld: turns a
// direction from that space into the world.
half2 RealMap(int map, float3 p, float3 m, float size, float deep, float3x3 toWorld, inout float3 n)
{
    if (_SporkSurfacesOn.x < 0.5) return 0.5;
    float3 k = pow(abs(m), 6);
    k /= k.x + k.y + k.z + 1e-5;
    p /= size;
    float3 dx = ddx(p), dy = ddy(p);
    half4 x = 0.5, y = 0.5, z = 0.5;
    if (k.x > 0.02) x = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SporkSurfaces, sampler_SporkSurfaces, p.zy, map, dx.zy, dy.zy);
    if (k.y > 0.02) y = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SporkSurfaces, sampler_SporkSurfaces, p.xz, map, dx.xz, dy.xz);
    if (k.z > 0.02) z = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SporkSurfaces, sampler_SporkSurfaces, p.xy, map, dx.xy, dy.xy);
    x.rg = x.rg * 2 - 1; y.rg = y.rg * 2 - 1; z.rg = z.rg * 2 - 1;
    float3 lean = float3(0, x.g, x.r) * k.x + float3(y.r, 0, y.g) * k.y + float3(z.r, z.g, 0) * k.z;
    lean = mul(toWorld, lean);
    n = normalize(n + (lean - n * dot(lean, n)) * deep);
    return x.ba * k.x + y.ba * k.y + z.ba * k.z;
}
half2 RealMapWorld(int map, float3 w, float3 m, float size, float deep, inout float3 n)
{
    return RealMap(map, w, m, size, deep, float3x3(1, 0, 0, 0, 1, 0, 0, 0, 1), n);
}

// ---------- The sky as a lamp ----------

half3 RealSky(float3 way, half rough)
{
    return SAMPLE_TEXTURECUBE_LOD(_SporkSkyCube, sampler_SporkSkyCube, way, rough * (1.7 - 0.7 * rough) * 6).rgb;
}

// The light from all round on a surface facing n.
half3 RealAround(float3 n)
{
    if (_SporkSkyOn.x < 0.5) return SampleSH(n);
    // (Half of it is what the stage asks for, so nights and depths stay as light as they were made.)
    return lerp(SampleSH(n), SAMPLE_TEXTURECUBE_LOD(_SporkSkySoft, sampler_SporkSkySoft, n, 0).rgb, 0.65);
}

// ---------- Contact shadows ----------

float RealDither(float2 pixel)
{
    pixel += 5.588238 * _SporkSkyOn.z;
    return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
}

// Small shadows right where things touch, too fine for the shadow map: a short walk toward the sun over what is on the screen.
half RealContact(float3 w, float3 n, float3 sun, float2 pixel)
{
    #if defined(_SCREEN_SPACE_OCCLUSION)
        float far = distance(w, _WorldSpaceCameraPos), facing = dot(n, sun);
        if (far > 45 || facing <= 0) return 1;
        float reach = clamp(far * 0.045, 0.06, 0.7);
        float3 from = w + n * (0.004 + far * 0.0015);
        float4 a = TransformWorldToHClip(from), b = TransformWorldToHClip(from + sun * reach);
        const int steps = 8;
        float jump = RealDither(pixel);
        for (int i = 0; i < steps; i++)
        {
            float t = (i + jump) / steps;
            float4 c = lerp(a, b, t * t);
            float2 uv = c.xy / c.w * 0.5 + 0.5;
            #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1 - uv.y;
            #endif
            if (any(uv < 0) || any(uv > 1)) break;
            float there = LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r, _ZBufferParams), over = c.w - there;
            if (over > 0.006 + far * 0.0012 && over < reach * 0.75) return lerp(1, saturate(t * t * t), saturate((45 - far) / 15) * saturate(facing * 5));
        }
    #endif
    return 1;
}

// ---------- A surface, and the light on it ----------

struct Real
{
    half3 colour;
    float3 normal, view, world;
    half rough;     // 0 = a mirror, 1 = chalk
    half metal;
    half wrap;      // light creeps round it (skin, cloth)
    half thin;      // light comes through it (leaves)
    half coat;      // how much of a mirror the sky finds in it (1 = as physics says)
    half dark;      // hollows the sky doesn't reach: 1 = open
    half3 lamps;    // light of fires on it
    float2 pixel;   // SV_POSITION.xy
};

Real RealSurface(half3 colour, float3 normal, float3 world, float2 pixel, half rough)
{
    Real s = (Real)0;
    s.colour = colour;
    s.normal = normal;
    s.world = world;
    s.view = GetWorldSpaceNormalizeViewDir(world);
    s.rough = rough;
    s.coat = 1;
    s.dark = 1;
    s.pixel = pixel;
    return s;
}

half3 RealFirst(Real s) { return lerp(0.04, s.colour, s.metal); }

// The sun's own reflection: long and soft on rough things, small and sharp on smooth ones.
half3 RealGleam(half3 first, half rough, float3 n, float3 v, float3 l)
{
    float3 h = normalize(l + v);
    float nh = saturate(dot(n, h)), lh = saturate(dot(l, h)), a = max(rough * rough, 0.012), a2 = a * a;
    float d = nh * nh * (a2 - 1) + 1.00001;
    return first * min(a2 / (d * d * max(0.1, lh * lh) * (a * 4 + 2)), 24);
}

// How much of the sky a surface throws back, seen at this slant.
half3 RealShare(half3 first, half rough, half nv)
{
    half4 r = rough * half4(-1, -0.0275, -0.572, 0.022) + half4(1, 0.0425, 1.04, -0.04);
    half a = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y;
    return first * (-1.04 * a + r.z) + 1.04 * a + r.w;
}

// Everything together. sunShade = the shadow map, clouds and so on.
half3 RealLight(Real s, Light sun, half sunShade)
{
    float3 n = s.normal, v = s.view, l = sun.direction;
    half most = 1;
    if (_SporkSunlight.x > 0) { sun.color *= _SporkSunlight.x; most = _SporkSunlight.y; }
    // (The stages' colours were picked for flat light: under a real sun they are a little deeper.)
    s.colour *= 0.7 + 0.32 * s.colour;
    half3 first = RealFirst(s), matt = s.colour * (1 - s.metal);
    half nv = saturate(dot(n, v)), open = s.dark;
    #if defined(_SCREEN_SPACE_OCCLUSION)
        AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(s.pixel));
        open *= ao.indirectAmbientOcclusion;
        sunShade *= ao.directAmbientOcclusion;
    #endif
    // (Blades and leaves are not in the depth picture, so nothing can be told about what touches them.)
    if (sunShade > 0.01 && s.thin < 0.1) sunShade *= RealContact(s.world, n, l, s.pixel);
    float nl = dot(n, l);
    half face = saturate((nl + s.wrap) / ((1 + s.wrap) * (1 + s.wrap)));
    // Light that has come through skin is redder at the edge of the shade.
    half3 lit = s.wrap > 0 ? lerp(face, saturate(nl), half3(0, 0.45, 0.6)) : face;
    half3 o = matt * sun.color * lit * sunShade;
    if (s.thin > 0)
    {
        half through = saturate(-nl * 0.6 + 0.3) * 0.7 + pow(saturate(dot(-v, normalize(l + n * 0.25))), 4) * 1.4;
        o += matt * (matt + 0.35) * sun.color * through * s.thin * sunShade;
    }
    // Dark hollows take on the colour of what is round them, rather than going grey.
    half3 hollow = max(open, open * open * open * (1 - matt) + open * matt);
    o += matt * RealAround(n) * hollow * most;
    o += matt * s.lamps;
    // What shines.
    o += RealGleam(first, s.rough, n, v, l) * sun.color * saturate(nl) * sunShade;
    if (_SporkSkyOn.x > 0.5)
    {
        float3 r = reflect(-v, n);
        // (Nothing of the sky is seen from inside a hollow.)
        half shut = saturate(pow(nv + open, exp2(-16 * s.rough - 1)) - 1 + open) * saturate(1 + 1.3 * r.y + n.y * 0.4);
        // (Metal has no colour of its own to fall back on: it always finds something to mirror.)
        shut = max(shut, s.metal * 0.6 * open);
        o += RealSky(r, s.rough) * RealShare(first, s.rough, nv) * shut * s.coat * _SporkSkyOn.y;
    }
    o += s.lamps * RealShare(first, s.rough, nv) * 0.6;
    return o;
}

// ---------- The air in between ----------

// fog = the usual fog's factor. On land the air also thickens before that, more so low down, and takes its colour from the sky behind.
half3 RealAir(half3 c, float3 world, float fog)
{
    c = MixFog(c, fog);
    if (_SporkAir.x <= 0) return c;
    float3 way = world - _WorldSpaceCameraPos;
    float far = length(way);
    way /= max(far, 1e-3);
    float low = exp(-max(0, (world.y + _WorldSpaceCameraPos.y) * 0.5 - _SporkAir.w) / _SporkAir.z);
    float much = (1 - exp(-pow(far / _SporkAir.y, 1.35))) * low * _SporkAir.x;
    half3 air = RealSky(normalize(float3(way.x, max(way.y, 0) + 0.06, way.z)), 0.55);
    // Toward the sun it glows.
    Light sun = GetMainLight();
    air += sun.color * pow(saturate(dot(way, sun.direction)), 6) * 0.22;
    return lerp(c, air, saturate(much));
}
#endif
