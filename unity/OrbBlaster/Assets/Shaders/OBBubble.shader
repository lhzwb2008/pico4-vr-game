// Soap-bubble / jelly membrane: transparent centre, iridescent cel rim. Used for shields, jellies' bells, the Beacon dome.
Shader "OB/Bubble"
{
    Properties
    {
        _Color ("Tint", Color) = (0.6,0.95,1,1)
        _Alpha ("Centre Alpha", Float) = 0.12
        _RimAlpha ("Rim Alpha", Float) = 0.85
        _Irid ("Iridescence", Float) = 0.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 3.0
            #include "OBCommon.cginc"
            float _Alpha, _RimAlpha, _Irid;
            UNITY_INSTANCING_BUFFER_START(BProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
            UNITY_INSTANCING_BUFFER_END(BProps)
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 wn : TEXCOORD1; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.wp);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.col = v.color;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(BProps, _Color);
                float3 n = normalize(i.wn);
                float3 v = normalize(_WorldSpaceCameraPos.xyz - i.wp);
                float f = 1.0 - saturate(abs(dot(n, v)));
                float band = smoothstep(0.55, 0.62, f) * 0.7 + smoothstep(0.82, 0.88, f) * 0.3;
                half3 irid = 0.5 + 0.5 * cos(6.2831 * (f * 1.3 + float3(0.0, 0.33, 0.67)) + _Time.y * 0.6);
                half3 c = lerp(tint.rgb, irid, _Irid * band) * i.col.rgb;
                float spec = smoothstep(0.96, 0.985, dot(reflect(-v, n), normalize(float3(0.3, 0.9, -0.2))));
                c += spec;
                half a = lerp(_Alpha, _RimAlpha, band) * tint.a * i.col.a + spec * 0.8;
                c = OB_ApplyFog(c, i.wp);
                a *= 1.0 - OB_FogAmount(i.wp) * 0.8;
                return half4(c, saturate(a));
            }
            ENDCG
        }
    }
    Fallback Off
}
