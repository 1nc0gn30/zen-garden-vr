Shader "QuestSuite/PlanetAtmo"
{
    Properties
    {
        _AtmoCol("Atmosphere Limb Color", Color) = (0.30, 0.72, 1.0, 1.0)
        _CloudCol("Cloud Swirl Color", Color) = (0.96, 0.98, 1.0, 1.0)
        _SunDir("Sun Direction", Vector) = (0.55, 0.45, 0.70, 0)
        _CloudSpeed("Cloud Speed", Float) = 0.22
        _CloudDensity("Cloud Density", Range(0, 1)) = 0.42
        _RimPow("Rayleigh Rim Power", Float) = 2.8
        _RimStr("Rayleigh Rim Strength", Float) = 1.15
    }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            Name "QuestPlanetAtmo"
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
                float3 obj : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _AtmoCol, _CloudCol;
            float4 _SunDir;
            float _CloudSpeed, _CloudDensity, _RimPow, _RimStr;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 wp = mul(unity_ObjectToWorld, v.vertex);
                o.w = wp.xyz;
                o.n = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                o.obj = normalize(v.vertex.xyz);
                o.pos = mul(UNITY_MATRIX_VP, wp);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 N = normalize(i.n);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.w);
                float3 L = normalize(_SunDir.xyz);
                float ndv = saturate(dot(N, V));
                float sunWrap = saturate(dot(N, L) * 0.68 + 0.42);

                // Rayleigh atmospheric scattering glow strongest around the silhouette limb
                float rim = pow(1.0 - ndv, max(1.0, _RimPow)) * _RimStr;

                // Seamless 3D spherical swirling cloud bands (zero UV seam at poles!)
                float3 p = i.obj;
                float t = _Time.y * _CloudSpeed;
                float swirl = sin(p.y * 7.5 + sin(p.x * 5.2 + t) * 1.4 + cos(p.z * 5.2 - t * 0.8) * 1.4);
                float wisps = cos(p.x * 9.5 - p.z * 8.2 + t * 1.3 + swirl * 1.6);
                float clouds = smoothstep(0.18, 0.85, (swirl * 0.5 + 0.5) * 0.58 + (wisps * 0.5 + 0.5) * 0.42) * _CloudDensity;

                // Sunlit terminator shifts atmosphere toward warm sunset gold along day/night edge
                float term = smoothstep(0.12, 0.55, sunWrap) * (1.0 - smoothstep(0.55, 0.92, sunWrap));
                float3 limbCol = lerp(_AtmoCol.rgb, float3(1.0, 0.58, 0.34), term * 0.42);

                float3 col = limbCol * rim * (0.35 + 0.85 * sunWrap) + _CloudCol.rgb * clouds * (0.22 + 0.88 * sunWrap);
                float alpha = saturate(rim * 0.72 * (0.35 + 0.65 * sunWrap) + clouds * 0.58);
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
