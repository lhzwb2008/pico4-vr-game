// Inside-out sky dome: bright rippling sea surface overhead, fading into the deep below the horizon,
// with soft light rays fanning down from the sun spot.
Shader "OB/Sky"
{
    Properties
    {
        _TopCol ("Surface", Color) = (0.75,0.95,1,1)
        _MidCol ("Water", Color) = (0.2,0.6,0.75,1)
        _DeepCol ("Deep", Color) = (0.03,0.18,0.28,1)
        _SunCol ("Sun", Color) = (1,0.97,0.85,1)
        _RayStrength ("Rays", Float) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Front
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "OBCommon.cginc"
            float4 _TopCol, _MidCol, _DeepCol, _SunCol;
            float _RayStrength;
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;
                half3 c = lerp(_MidCol.rgb, _TopCol.rgb, smoothstep(0.05, 0.95, y));
                c = lerp(_DeepCol.rgb, c, smoothstep(-0.55, 0.12, y));
                float t = _Time.y;
                // rippling surface: two scrolling wave sets projected onto the ceiling
                if (y > 0.15)
                {
                    float2 uv = d.xz / y;
                    float w = sin(uv.x * 3.1 + t * 0.6) * sin(uv.y * 2.7 - t * 0.5) + sin((uv.x + uv.y) * 5.3 + t * 0.9) * 0.5;
                    float band = smoothstep(0.6, 0.95, w) * smoothstep(0.15, 0.6, y);
                    c += _SunCol.rgb * band * 0.18;
                }
                // sun spot and rays
                float3 sunDir = normalize(float3(0.25, 0.92, 0.3));
                float s = saturate(dot(d, sunDir));
                c += _SunCol.rgb * (pow(s, 40.0) * 0.8 + pow(s, 6.0) * 0.18);
                float ang = atan2(d.x - sunDir.x * d.y, d.z - sunDir.z * d.y);
                float rays = pow(saturate(sin(ang * 9.0 + sin(t * 0.15) * 2.0) * 0.5 + 0.5), 6.0)
                           + pow(saturate(sin(ang * 5.0 - t * 0.07) * 0.5 + 0.5), 8.0) * 0.6;
                c += _SunCol.rgb * rays * _RayStrength * smoothstep(-0.1, 0.5, y) * (1.0 - smoothstep(0.75, 1.0, y)) * 0.35;
                return half4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
