// Sandy seabed: toon-lit dunes (vertex colours) with animated caustic light and a warm pool of light under the player.
Shader "OB/Seabed"
{
    Properties
    {
        _Color ("Sand", Color) = (0.9,0.84,0.66,1)
        _ShadeColor ("Shade", Color) = (0.6,0.65,0.85,1)
        _CausticCol ("Caustics", Color) = (0.85,1,1,1)
        _Caustic ("Caustic Strength", Float) = 0.55
        _PoolCol ("Beacon Pool", Color) = (0.6,1,0.95,1)
        _Pool ("Pool Strength", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry-10" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "OBCommon.cginc"
            float4 _Color, _ShadeColor, _CausticCol, _PoolCol;
            float _Caustic, _Pool;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 wn : TEXCOORD1; float4 col : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(o.wp);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.col = v.color;
                return o;
            }
            float2 Hash2(float2 p)
            {
                return frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)))) * 43758.5453);
            }
            // Cartoon caustics: the edges of animated Voronoi cells (F2 - F1), drawn as soft ink-like light lines.
            float Caustic(float2 p, float t)
            {
                float2 ip = floor(p), fp = frac(p);
                float f1 = 8.0, f2 = 8.0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y);
                        float2 o = 0.5 + 0.45 * sin(t + 6.2831 * Hash2(ip + g));
                        float d = length(g + o - fp);
                        if (d < f1) { f2 = f1; f1 = d; } else if (d < f2) { f2 = d; }
                    }
                return 1.0 - smoothstep(0.03, 0.11, f2 - f1);
            }
            half4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.wn);
                half3 base = _Color.rgb * i.col.rgb;
                float mott = OB_Noise(i.wp * 0.9) * 0.6 + OB_Noise(i.wp * 4.0) * 0.4;
                base *= 0.92 + mott * 0.16;
                // soft wrap lighting for the sand (hard cel bands on dunes read as dark stains)
                half ramp = smoothstep(-0.2, 0.9, dot(n, _OB_LightDir.xyz));
                half3 c = lerp(base * lerp(_ShadeColor.rgb, half3(1, 1, 1), 0.55), base * _OB_LightCol.rgb, ramp);
                c *= lerp(_OB_GroundAmb.rgb, _OB_SkyAmb.rgb, 0.85);
                float d = length(i.wp.xz);
                float ca = Caustic(i.wp.xz * 0.75, _Time.y * 0.6) * 0.75 + Caustic(i.wp.xz * 1.3 + 7.0, -_Time.y * 0.45) * 0.35;
                c += _CausticCol.rgb * ca * _Caustic * (1.0 - smoothstep(6.0, 22.0, d));
                c += _PoolCol.rgb * _Pool * (1.0 - smoothstep(0.6, 2.6, d));
                c = lerp(OB_Desat(c, 0.35 + _OB_Bloom * 0.65), c, 0.4);
                c = OB_ApplyFog(c, i.wp);
                return half4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
