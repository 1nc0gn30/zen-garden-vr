Shader "QuestSuite/CrispUI"
{
    Properties
    {
        _MainTex("UI Texture", 2D) = "white" {}
        _Color("Tint", Color) = (1, 1, 1, 1)
        _Accent("Hover Accent", Color) = (0.18, 0.92, 1.0, 1)
        _Hover("Hover Amount", Range(0, 1)) = 0.0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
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
                float2 uv     : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv  : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color, _Accent;
            float _Hover;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.uv = v.uv;
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                fixed4 tex = tex2D(_MainTex, i.uv);
                float edge = max(smoothstep(0.45, 0.495, abs(i.uv.x - 0.5)), smoothstep(0.43, 0.495, abs(i.uv.y - 0.5)));
                float sheen = exp(-pow(frac(i.uv.x * 0.8 + i.uv.y * 0.4 - _Time.y * 0.45) - 0.5, 2.0) * 65.0) * _Hover * 0.22;
                float3 col = tex.rgb * _Color.rgb;
                col = lerp(col, col + _Accent.rgb * 0.28, _Hover);
                col += _Accent.rgb * (edge * _Hover * 0.55 + sheen);
                return fixed4(saturate(col), tex.a * _Color.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
