Shader "OB/ToonOutline"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadeColor ("Shade (multiplier)", Color) = (0.55,0.6,0.85,1)
        _RimColor ("Rim (rgb, a = strength)", Color) = (0.8,0.95,1,0.6)
        _RimPower ("Rim Power", Float) = 1.5
        _Emission ("Emission", Float) = 0
        _Revive ("Desaturate when the sea is dim", Float) = 0
        _SwayMode ("Sway Mode", Float) = 0
        _SwayAmp ("Sway Amp", Float) = 0
        _SwayFreq ("Sway Freq", Float) = 1
        _Face ("Face", Float) = 0
        _FaceColor ("Face Line", Color) = (0.08,0.08,0.15,1)
        _Mottle ("Painted mottling", Float) = 0.18
        _OutlineWidth ("Outline", Float) = 0.012
        _OutlineColor ("Outline Color", Color) = (0.06,0.1,0.18,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 3.0
            #include "OBToonCore.cginc"
            ENDCG
        }
        Pass
        {
            Name "OUTLINE"
            Cull Front
            CGPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline
            #pragma multi_compile_instancing
            #pragma target 3.0
            #include "OBToonCore.cginc"
            ENDCG
        }
    }
    Fallback Off
}
