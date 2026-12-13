// Shared lighting, fog and "revive" helpers for the hand-drawn toon look.
// Globals are set from Environment.cs (Shader.SetGlobal*), so no built-in light/fog variants are needed.
#ifndef OB_COMMON_INCLUDED
#define OB_COMMON_INCLUDED
#include "UnityCG.cginc"

float4 _OB_LightDir;    // xyz: direction toward the light (normalised)
float4 _OB_LightCol;    // rgb: key light tint
float4 _OB_SkyAmb;      // ambient from above
float4 _OB_GroundAmb;   // ambient from below
float4 _OB_FogCol;      // rgb: fog colour
float4 _OB_FogParams;   // x: start, y: end, z: max amount
float _OB_Bloom;        // 0 = sea is dim and grey, 1 = fully revived colours

inline float OB_Hash(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

// Smooth value noise, used for a soft painted mottling.
inline float OB_Noise(float3 x)
{
    float3 i = floor(x);
    float3 f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(OB_Hash(i + float3(0, 0, 0)), OB_Hash(i + float3(1, 0, 0)), f.x),
                     lerp(OB_Hash(i + float3(0, 1, 0)), OB_Hash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(OB_Hash(i + float3(0, 0, 1)), OB_Hash(i + float3(1, 0, 1)), f.x),
                     lerp(OB_Hash(i + float3(0, 1, 1)), OB_Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

inline half3 OB_Desat(half3 c, float amount)
{
    half l = dot(c, half3(0.299, 0.587, 0.114));
    half3 grey = lerp(half3(l, l, l) * 0.62, c * 0.35, 0.25);
    return lerp(grey, c, amount);
}

inline float OB_FogAmount(float3 wpos)
{
    float d = distance(wpos, _WorldSpaceCameraPos.xyz);
    float f = saturate((d - _OB_FogParams.x) / max(0.01, _OB_FogParams.y - _OB_FogParams.x));
    return f * f * (3.0 - 2.0 * f) * _OB_FogParams.z;
}

inline half3 OB_ApplyFog(half3 c, float3 wpos)
{
    return lerp(c, _OB_FogCol.rgb, OB_FogAmount(wpos));
}

// Three-tone cel ramp on a half-lambert term with soft (hand-inked) edges.
inline half OB_Ramp(float ndl)
{
    float h = ndl * 0.5 + 0.5;
    return smoothstep(0.40, 0.46, h) * 0.55 + smoothstep(0.70, 0.75, h) * 0.45;
}
#endif
