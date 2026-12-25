Shader "QuestSuite/Skybox360"
{
    Properties
    {
        _MainTex("Equirectangular 360 Panorama", 2D) = "black" {}
        _Tint("Sky Tint", Color) = (1, 1, 1, 1)
        _Exposure("Exposure", Float) = 1.05
        _RotSpeed("Rotation Speed", Float) = 0.0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" }
        Cull Front
        ZWrite Off
        Pass
        {
            Name "QuestSkybox360"
            Tags { "LightMode" = "UniversalForward" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Tint;
            float _Exposure, _RotSpeed;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.dir = v.vertex.xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir);
                float u = atan2(d.x, d.z) / (2.0 * 3.14159265) + 0.5 + _Time.y * _RotSpeed;
                float v = asin(clamp(d.y, -1.0, 1.0)) / 3.14159265 + 0.5;
                float3 col = tex2D(_MainTex, float2(frac(u), v)).rgb * _Tint.rgb * _Exposure;
                col = (col * (2.51 * col + 0.03)) / (col * (2.43 * col + 0.59) + 0.14);
                return fixed4(saturate(col), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
