// Body of the OB/Toon and OB/ToonOutline shaders.
#ifndef OB_TOON_CORE_INCLUDED
#define OB_TOON_CORE_INCLUDED
#include "OBCommon.cginc"

float4 _ShadeColor;
float4 _RimColor;
float _RimPower;
float _Emission;
float _Revive;
float _SwayMode;   // 0 none, 1 kelp (world sway, weight uv.y), 2 fish tail (object x wag, weight uv.x)
float _SwayAmp;
float _SwayFreq;
float _Face;       // 0 none, 1 grumpy blob, 2 happy, 3 fish side eyes, 4 sleepy
float4 _FaceColor;
float _Mottle;
float _OutlineWidth;
float4 _OutlineColor;

UNITY_INSTANCING_BUFFER_START(OBProps)
    UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
UNITY_INSTANCING_BUFFER_END(OBProps)

struct appdata
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float4 color : COLOR;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct v2f
{
    float4 pos : SV_POSITION;
    float3 wn : TEXCOORD0;
    float3 wp : TEXCOORD1;
    float3 on : TEXCOORD2;
    float4 col : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

float4 OB_Sway(appdata v, float3 worldOrigin)
{
    float4 p = v.vertex;
    float t = _Time.y;
    if (_SwayMode > 1.5)
    {
        float w = v.uv.x;
        p.x += sin(t * _SwayFreq + worldOrigin.x * 1.7 + worldOrigin.z - p.z * 3.0) * _SwayAmp * w;
    }
    else if (_SwayMode > 0.5)
    {
        float w = v.uv.y * v.uv.y;
        float3 wp = mul(unity_ObjectToWorld, p).xyz;
        float ph = wp.x * 0.7 + wp.z * 0.5;
        float3 off = float3(sin(t * _SwayFreq + ph), 0, cos(t * _SwayFreq * 0.8 + ph * 1.3)) * _SwayAmp * w;
        p.xyz += mul((float3x3)unity_WorldToObject, off);
    }
    return p;
}

v2f vert(appdata v)
{
    v2f o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(v2f, o);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 origin = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
    float4 p = OB_Sway(v, origin);
    o.wp = mul(unity_ObjectToWorld, p).xyz;
    o.pos = UnityWorldToClipPos(o.wp);
    o.wn = UnityObjectToWorldNormal(v.normal);
    o.on = normalize(v.normal);
    o.col = v.color;
    return o;
}

// Procedural cartoon faces drawn in object space (+Z is the front of the object).
half4 OB_FaceLayer(float3 n)
{
    half4 r = half4(0, 0, 0, 0);
    if (_Face < 0.5) return r;
    if (_Face > 2.5 && _Face < 3.5)
    {
        // fish: one eye on each side near the head
        if (abs(n.x) < 0.55) return r;
        float d = length(float2(n.z - 0.55, n.y - 0.18));
        if (d < 0.22) r = half4(1, 1, 1, 1);
        if (d < 0.13) r = half4(0.05, 0.06, 0.1, 1);
        if (length(float2(n.z - 0.59, n.y - 0.23)) < 0.045) r = half4(1, 1, 1, 1);
        return r;
    }
    if (n.z < 0.2) return r;
    float2 p = n.xy / max(0.35, n.z);
    float side = p.x < 0 ? -1.0 : 1.0;
    float2 e = float2(p.x - side * 0.36, p.y - 0.12);
    float de = length(e * float2(1.0, 0.85));
    if (_Face > 1.5 && _Face < 2.5)
    {
        // happy: closed ^ ^ eyes, a little smile and blush
        float arc = abs(length(float2(e.x, e.y + 0.08)) - 0.15);
        if (arc < 0.035 && e.y > -0.03) r = _FaceColor;
        float2 m = float2(p.x, p.y + 0.18);
        float sm = abs(length(m) - 0.12);
        if (sm < 0.03 && m.y < -0.02) r = _FaceColor;
        float2 b = float2(abs(p.x) - 0.56, p.y + 0.06);
        if (length(b * float2(1, 1.6)) < 0.12 && r.a < 0.5) r = half4(1.0, 0.55, 0.65, 0.65);
        return r;
    }
    // grumpy (1) or sleepy (4): white eye, pupil, lid cut
    if (de < 0.2) r = half4(0.97, 0.98, 1, 1);
    float2 pp = e - float2(-side * 0.02, -0.03);
    if (length(pp) < 0.095) r = half4(0.06, 0.06, 0.12, 1);
    if (length(pp - float2(0.035, 0.04)) < 0.03) r = half4(1, 1, 1, 1);
    float lid = (_Face > 3.5) ? 0.02 : (0.07 + side * e.x * 0.5); // angry brows slant toward the centre
    if (de < 0.21 && e.y > lid) r = half4(0, 0, 0, 0);
    if (de < 0.22 && abs(e.y - lid) < 0.025 && r.a < 0.5) r = _FaceColor;
    return r;
}

half4 frag(v2f i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    float4 color = UNITY_ACCESS_INSTANCED_PROP(OBProps, _Color);
    float3 n = normalize(i.wn);
    float3 v = normalize(_WorldSpaceCameraPos.xyz - i.wp);
    half3 base = color.rgb * i.col.rgb;
    float mott = OB_Noise(i.wp * 2.3) * 0.6 + OB_Noise(i.wp * 7.1) * 0.4;
    base *= 1.0 + (mott - 0.5) * _Mottle;
    half ramp = OB_Ramp(dot(n, _OB_LightDir.xyz));
    half3 c = lerp(base * _ShadeColor.rgb, base * _OB_LightCol.rgb, ramp);
    c *= lerp(_OB_GroundAmb.rgb, _OB_SkyAmb.rgb, n.y * 0.5 + 0.5);
    float rim = 1.0 - saturate(dot(n, v));
    rim = smoothstep(0.55, 0.62, pow(rim, _RimPower) + 0.25) * saturate(n.y * 0.6 + 0.6);
    c += _RimColor.rgb * rim * _RimColor.a;
    c += base * (_Emission + (1.0 - i.col.a) * 1.6); // vertex alpha < 1 marks glowing parts
    half4 face = OB_FaceLayer(normalize(i.on));
    c = lerp(c, face.rgb, face.a);
    c = lerp(c, OB_Desat(c, _OB_Bloom), _Revive);
    c = OB_ApplyFog(c, i.wp);
    return half4(c, 1);
}

// ---------- outline (inverted hull) ----------
struct v2fo
{
    float4 pos : SV_POSITION;
    float3 wp : TEXCOORD0;
    UNITY_VERTEX_OUTPUT_STEREO
};

v2fo vertOutline(appdata v)
{
    v2fo o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(v2fo, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 origin = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
    float4 p = OB_Sway(v, origin);
    float3 wp = mul(unity_ObjectToWorld, p).xyz;
    float3 wn = normalize(UnityObjectToWorldNormal(v.normal));
    float dist = distance(wp, _WorldSpaceCameraPos.xyz);
    wp += wn * _OutlineWidth * clamp(dist * 0.12, 0.35, 2.5);
    o.wp = wp;
    o.pos = UnityWorldToClipPos(wp);
    return o;
}

half4 fragOutline(v2fo i) : SV_Target
{
    half3 c = _OutlineColor.rgb;
    c = lerp(c, OB_Desat(c, _OB_Bloom), _Revive);
    return half4(OB_ApplyFog(c, i.wp), 1);
}
#endif
