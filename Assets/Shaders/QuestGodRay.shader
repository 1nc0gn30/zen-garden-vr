Shader "QuestSuite/GodRay"
{
    Properties
    {
        _Color("Beam Color", Color) = (1.0, 0.88, 0.62, 1.0)
        _Intensity("Beam Intensity", Float) = 0.24
        _Speed("Dust Shimmer Speed", Float) = 0.65
        _Softness("Edge Fresnel Softness", Float) = 1.75
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            Name "QuestGodRay"
            Tags { "LightMode"="UniversalForward" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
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
                float3 w   : TEXCOORD0;
                float3 n   : TEXCOORD1;
                float2 uv  : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float _Intensity, _Speed, _Softness;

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
                float3 N = normalize(i.n);
                float dist = length(_WorldSpaceCameraPos.xyz - i.w);

                // Soft camera near-fade so walking inside shafts never blinds the player
                float nearFade = smoothstep(0.65, 2.6, dist);
                // Smooth Fresnel fade at cone silhouette edges so no hard cylinder lines appear
                float edge = pow(saturate(abs(dot(N, V))), max(0.5, _Softness));
                // Vertical gradient (godray_shaft.obj has uv.y = 1 at top source, 0 at bottom floor)
                float topFade = smoothstep(1.0, 0.84, i.uv.y);
                float botFade = smoothstep(0.0, 0.58, i.uv.y);
                float vertical = topFade * botFade;

                // Animated volumetric light-ray streaks + floating dust shimmer
                float t = _Time.y * _Speed;
                float streaks = 0.68 + 0.32 * sin(i.uv.x * 18.84955 + t * 0.7) * cos(i.uv.x * 12.56637 - t * 0.45);
                float dust = 0.82 + 0.18 * sin(i.w.y * 2.8 - t * 1.6 + sin(i.w.x * 2.1 + i.w.z * 1.9));

                float alpha = vertical * edge * nearFade * streaks * dust * _Intensity;
                return fixed4(_Color.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
