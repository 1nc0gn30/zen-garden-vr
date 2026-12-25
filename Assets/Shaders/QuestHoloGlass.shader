Shader "QuestSuite/HoloGlass"
{
    Properties
    {
        _Tint("Glass Tint", Color) = (0.015, 0.028, 0.052, 0.78)
        _Accent("Edge Accent", Color) = (0.18, 0.92, 1.0, 1.0)
        _ScanSpeed("Scanline Speed", Float) = 1.6
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv  : TEXCOORD0;
                float3 w   : TEXCOORD1;
                float3 n   : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Tint, _Accent;
            float _ScanSpeed;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 wp = mul(unity_ObjectToWorld, v.vertex);
                o.w = wp.xyz;
                o.n = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                o.uv = v.uv;
                o.pos = mul(UNITY_MATRIX_VP, wp);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.w);
                float fres = pow(1.0 - saturate(abs(dot(normalize(i.n), V))), 2.2);
                float scan = 0.5 + 0.5 * sin(i.uv.y * 85.0 - _Time.y * _ScanSpeed * 4.0);
                float sweep = exp(-pow(frac(i.uv.y - _Time.y * 0.22) - 0.5, 2.0) * 90.0);
                float border = max(smoothstep(0.455, 0.495, abs(i.uv.x - 0.5)), smoothstep(0.445, 0.495, abs(i.uv.y - 0.5)));
                float3 col = _Tint.rgb + _Accent.rgb * (border * 0.85 + fres * 0.22 + scan * 0.035 + sweep * 0.14);
                float a = saturate(_Tint.a + border * 0.22 + fres * 0.10);
                return fixed4(col, a);
            }
            ENDCG
        }
    }
    Fallback Off
}
