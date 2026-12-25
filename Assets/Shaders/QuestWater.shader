Shader "QuestSuite/Water"
{
    Properties
    {
        _DeepCol("Deep Color", Color) = (0.02, 0.14, 0.24, 0.88)
        _ShallowCol("Shallow / Crest Color", Color) = (0.10, 0.52, 0.68, 0.85)
        _FoamCol("Foam / Highlight Color", Color) = (0.78, 0.94, 1.0, 1.0)
        _WaveAmp("Wave Amplitude", Float) = 0.06
        _WaveFreq("Wave Frequency", Float) = 1.4
        _WaveSpeed("Wave Speed", Float) = 1.8
        _LavaMode("Mode (0=Water,1=Lava,2=Waterfall)", Float) = 0.0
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
            #pragma target 3.0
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
                float4 pos  : SV_POSITION;
                float3 w    : TEXCOORD0;
                float2 uv   : TEXCOORD1;
                float  crest: TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _DeepCol, _ShallowCol, _FoamCol;
            float _WaveAmp, _WaveFreq, _WaveSpeed, _LavaMode;
            float4 _QKeyDir;
            fixed4 _QKeyCol, _QFogCol;
            float4 _QFogParams;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 wp = mul(unity_ObjectToWorld, v.vertex);
                float t = _Time.y * _WaveSpeed;
                float w1 = sin(wp.x * _WaveFreq + t) * cos(wp.z * _WaveFreq * 0.85 - t * 0.72);
                float w2 = sin((wp.x * 0.7 - wp.z * 0.9) * _WaveFreq * 1.7 + t * 1.35) * 0.45;
                float disp = (w1 + w2) * _WaveAmp;
                if (_LavaMode < 1.5) wp.y += disp;
                else wp.z += disp * 0.6;
                o.w = wp.xyz;
                o.uv = v.uv;
                o.crest = saturate((w1 + w2) * 0.45 + 0.5);
                o.pos = mul(UNITY_MATRIX_VP, wp);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t = _Time.y * _WaveSpeed;
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.w);
                float dist = length(_WorldSpaceCameraPos.xyz - i.w);

                if (_LavaMode > 0.5 && _LavaMode < 1.5)
                {
                    // Flowing Molten Volcanic Magma River!
                    float2 p = i.w.xz * 0.42 + float2(0.0, -t * 0.35);
                    float n1 = sin(p.x * 2.4 + sin(p.y * 1.9 + t * 0.4));
                    float n2 = cos(p.y * 2.7 - sin(p.x * 2.1 - t * 0.55));
                    float molten = smoothstep(-0.25, 0.78, n1 * n2 + sin(p.x * 5.2 + p.y * 4.1 - t) * 0.25);
                    float hotCore = pow(saturate(molten), 2.8);
                    float3 lavaCol = lerp(_DeepCol.rgb, _ShallowCol.rgb * 1.9, molten) + _FoamCol.rgb * (hotCore * 2.2);
                    lavaCol = (lavaCol * (2.51 * lavaCol + 0.03)) / (lavaCol * (2.43 * lavaCol + 0.59) + 0.14);
                    return fixed4(saturate(lavaCol), 0.98);
                }

                if (_LavaMode >= 1.5)
                {
                    // Cascading Waterfall Curtain
                    float2 uv = i.uv;
                    float s1 = sin(uv.x * 28.0 + sin(uv.y * 12.0 + t * 3.8));
                    float s2 = sin(uv.x * 46.0 - t * 2.2 + uv.y * 24.0 + t * 5.2);
                    float streak = saturate((s1 * 0.5 + 0.5) * 0.65 + (s2 * 0.5 + 0.5) * 0.55);
                    float mist = smoothstep(0.18, 0.0, uv.y) + smoothstep(0.86, 1.0, uv.y) * 0.7;
                    float3 c = lerp(_ShallowCol.rgb, _FoamCol.rgb, saturate(streak * 0.75 + mist));
                    float alpha = saturate(0.45 + streak * 0.35 + mist * 0.35) * smoothstep(0.0, 0.08, uv.x) * smoothstep(1.0, 0.92, uv.x);
                    return fixed4(c, alpha * 0.86);
                }

                // Animated Stereo Crystal Water with Dual Ripple Normals & Fresnel Sky Glints
                float2 p1 = i.w.xz * (_WaveFreq * 1.6) + float2(t * 0.55, t * 0.38);
                float2 p2 = i.w.xz * (_WaveFreq * 2.7) + float2(-t * 0.42, t * 0.64);
                float nx = cos(p1.x + sin(p1.y)) * 0.16 + cos(p2.x - cos(p2.y)) * 0.11;
                float nz = sin(p1.y + cos(p1.x)) * 0.16 + sin(p2.y + sin(p2.x)) * 0.11;
                float3 N = normalize(float3(nx, 1.0, nz));
                if (V.y < 0.0) N = -N; // viewed from underwater!

                float ndv = saturate(abs(dot(N, V)));
                float fres = pow(1.0 - ndv, 3.6);

                float3 L = normalize(_QKeyDir.w > 0.01 ? _QKeyDir.xyz : float3(0.4, 0.85, 0.35));
                float3 lCol = _QKeyCol.a > 0.01 ? _QKeyCol.rgb : float3(1.0, 0.96, 0.90);
                float3 H = normalize(L + V);
                float spec = pow(saturate(dot(N, H)), 96.0) * 1.85;

                // Subtle edge foam + wave crest sparkle
                float edge = max(smoothstep(0.44, 0.50, abs(i.uv.x - 0.5)), smoothstep(0.44, 0.50, abs(i.uv.y - 0.5)));
                float foam = saturate(edge * 0.75 + smoothstep(0.76, 0.96, i.crest) * 0.32);

                float3 col = lerp(_DeepCol.rgb, _ShallowCol.rgb, saturate(fres * 0.85 + i.crest * 0.35));
                col += _FoamCol.rgb * (fres * 0.42 + foam * 0.55) + lCol * spec;

                float fNear = _QFogParams.x > 0.01 ? _QFogParams.x : 18.0;
                float fFar  = _QFogParams.y > 1.0  ? _QFogParams.y : 120.0;
                float fog = saturate((dist - fNear) / max(1.0, fFar - fNear));
                float3 fCol = _QFogCol.a > 0.01 ? _QFogCol.rgb : float3(0.02, 0.04, 0.08);
                col = lerp(col, fCol, fog * fog);

                float alpha = saturate(lerp(_DeepCol.a, 0.95, fres * 0.65 + foam * 0.5));
                return fixed4(saturate(col), alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
