Shader "QuestSuite/Vignette"
{
    Properties
    {
        _Intensity("Intensity", Range(0, 1)) = 0.0
        _Radius("Inner Radius", Range(0.2, 0.9)) = 0.46
        _Softness("Feather", Range(0.05, 0.6)) = 0.26
    }
    SubShader
    {
        Tags { "Queue" = "Overlay+100" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always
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

            float _Intensity, _Radius, _Softness;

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
                float2 d = i.uv - 0.5;
                float r = length(d) * 2.0;
                float edge = smoothstep(_Radius, _Radius + _Softness, r);
                return fixed4(0.0, 0.0, 0.0, saturate(edge * _Intensity * 0.92));
            }
            ENDCG
        }
    }
    Fallback Off
}
