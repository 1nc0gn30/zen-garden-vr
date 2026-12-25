Shader "QuestSuite/StereoPBR"
{
    Properties
    {
        _Color("Base Albedo", Color) = (0.5, 0.5, 0.5, 1)
        _MainTex("Albedo Map", 2D) = "white" {}
        _BumpMap("Normal Map", 2D) = "bump" {}
        _OrmMap("ORM Map (R:AO G:Rough B:Metal)", 2D) = "white" {}
        _Emission("Emission", Color) = (0, 0, 0, 1)
        _RimCol("Fresnel Rim", Color) = (0.2, 0.85, 1.0, 1)
        _Metallic("Metallic", Range(0, 1)) = 0.2
        _Roughness("Roughness", Range(0.05, 1.0)) = 0.35
        _RimPow("Rim Power", Float) = 3.0
        _RimStr("Rim Strength", Float) = 0.35
        _Pulse("Pulse Speed", Float) = 0.0
        _Caustics("Underwater Caustics", Float) = 0.0
        _Grid("Floor Grid Scale", Float) = 0.0
        _UseTex("Use Albedo Tex", Float) = 0.0
        _UseOrm("Use ORM Map", Float) = 0.0
        _TexTile("Texture Tiling", Float) = 1.0
        _BumpStr("Normal Strength", Float) = 0.0
        _Triplanar("World Triplanar", Float) = 0.0
        _AnimMode("Anim Mode (0=None,1=Wind,2=Swim,3=Flow)", Float) = 0.0
        _AnimAmp("Anim Amplitude", Float) = 0.06
        _AnimSpeed("Anim Speed", Float) = 2.2
        _AnimFreq("Anim Frequency", Float) = 5.0
        _AnimPhase("Anim Phase", Float) = 0.0
        _HitFlash("Hit Flash", Range(0, 1)) = 0.0
        _SSS("Subsurface Warmth", Range(0, 1)) = 0.0
        _Clearcoat("Clearcoat Gloss", Range(0, 1)) = 0.0
        _MicroDetail("Micro Surface Detail", Range(0, 1)) = 0.22
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Back
        ZWrite On
        Pass
        {
            Name "QuestStereoPBR"
            Tags { "LightMode" = "UniversalForward" }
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

            sampler2D _MainTex;
            sampler2D _BumpMap;
            sampler2D _OrmMap;
            fixed4 _Color, _Emission, _RimCol;
            float _Metallic, _Roughness, _RimPow, _RimStr, _Pulse, _Caustics, _Grid;
            float _UseTex, _UseOrm, _TexTile, _BumpStr, _Triplanar;
            float _AnimMode, _AnimAmp, _AnimSpeed, _AnimFreq, _AnimPhase, _HitFlash, _SSS, _Clearcoat, _MicroDetail;

            float4 _QKeyDir;
            fixed4 _QKeyCol;
            fixed4 _QAmbCol;
            fixed4 _QFogCol;
            float4 _QFogParams;
            float4 _QPointPos;
            fixed4 _QPointCol;
            float4 _QSpotDir;
            float4 _QPoint2Pos;
            fixed4 _QPoint2Col;
            float4 _QPoint3Pos;
            fixed4 _QPoint3Col;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float4 lv = v.vertex;
                if (_AnimMode > 0.5 && _AnimMode < 1.5)
                {
                    // Mode 1: Organic Multi-Frequency Wind Foliage Sway (base rooted at y<=0)
                    float3 objOrig = float3(unity_ObjectToWorld[0].w, unity_ObjectToWorld[1].w, unity_ObjectToWorld[2].w);
                    float hW = saturate(lv.y);
                    float t = _Time.y * _AnimSpeed + objOrig.x * 0.37 + objOrig.z * 0.29 + _AnimPhase;
                    float gust = sin(t) * 0.65 + sin(t * 2.13 + lv.y * _AnimFreq) * 0.35;
                    lv.x += gust * _AnimAmp * hW * hW;
                    lv.z += cos(t * 0.87 + lv.x * 2.1) * _AnimAmp * 0.65 * hW * hW;
                }
                else if (_AnimMode >= 1.5 && _AnimMode < 2.5)
                {
                    // Mode 2: Living Fish / Marine Spine & Fin Swim Undulation along local Z axis
                    float spine = saturate(0.5 - lv.z);
                    float wave = sin(lv.z * _AnimFreq + _Time.y * _AnimSpeed + _AnimPhase);
                    lv.x += wave * _AnimAmp * (0.28 + 0.95 * spine * spine);
                    lv.y += sin(lv.x * 6.0 + _Time.y * _AnimSpeed * 0.8 + _AnimPhase) * (_AnimAmp * 0.22) * abs(lv.x);
                }

                float4 wpos = mul(unity_ObjectToWorld, lv);
                o.w = wpos.xyz;
                o.n = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                o.uv = v.uv;
                o.pos = mul(UNITY_MATRIX_VP, wpos);
                return o;
            }

            float D_GGX(float ndh, float r)
            {
                float a = r * r; float a2 = a * a;
                float d = (ndh * ndh) * (a2 - 1.0) + 1.0;
                return a2 / (3.14159265 * d * d + 1e-5);
            }

            float3 SampleTriplanar(sampler2D tex, float3 wpos, float3 wnorm, float scale)
            {
                float3 bw = pow(abs(wnorm), 4.0);
                bw /= max(0.0001, bw.x + bw.y + bw.z);
                float3 cx = tex2D(tex, wpos.zy * scale).rgb;
                float3 cy = tex2D(tex, wpos.xz * scale).rgb;
                float3 cz = tex2D(tex, wpos.xy * scale).rgb;
                return cx * bw.x + cy * bw.y + cz * bw.z;
            }

            float3 PerturbNormal(float3 N, float3 wpos, float2 uv, float3 mapN)
            {
                float3 dp1  = ddx(wpos);
                float3 dp2  = ddy(wpos);
                float2 duv1 = ddx(uv);
                float2 duv2 = ddy(uv);
                float3 dp2perp = cross(dp2, N);
                float3 dp1perp = cross(N, dp1);
                float3 T = dp2perp * duv1.x + dp1perp * duv2.x;
                float3 B = dp2perp * duv1.y + dp1perp * duv2.y;
                float invmax = rsqrt(max(dot(T, T), dot(B, B)) + 1e-6);
                float3x3 TBN = float3x3(T * invmax, B * invmax, N);
                return normalize(mul(mapN, TBN));
            }

            float3 EvalPointLight(float4 pPos, fixed4 pCol, float3 w, float3 N, float3 V, float3 alb, float metal, float rough, float3 F0)
            {
                if (pPos.w <= 0.01) return float3(0, 0, 0);
                float3 toP = pPos.xyz - w;
                float pd = max(0.25, length(toP));
                float3 Lp = toP / pd;
                float att = pPos.w / (1.0 + 0.085 * pd * pd);
                float ndlp = saturate(dot(N, Lp));
                float3 Hp = normalize(Lp + V);
                float sp = D_GGX(saturate(dot(N, Hp)), rough) * 0.26;
                return (alb * (1.0 - metal) + sp * F0) * pCol.rgb * (att * ndlp * 2.3);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 N = normalize(i.n);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.w);
                float dist = length(_WorldSpaceCameraPos.xyz - i.w);
                float tile = max(0.01, _TexTile);
                float2 uv = i.uv * tile;

                float3 alb = _Color.rgb;
                if (_UseTex > 0.5)
                {
                    float3 texCol = (_Triplanar > 0.5)
                        ? SampleTriplanar(_MainTex, i.w, N, tile)
                        : tex2D(_MainTex, uv).rgb;
                    alb *= texCol;
                }

                float ao = 1.0;
                float rough = clamp(_Roughness, 0.06, 0.96);
                float metal = saturate(_Metallic);
                if (_UseOrm > 0.5)
                {
                    float3 orm = (_Triplanar > 0.5)
                        ? SampleTriplanar(_OrmMap, i.w, N, tile)
                        : tex2D(_OrmMap, uv).rgb;
                    ao = lerp(1.0, saturate(orm.r), 0.82);
                    rough = clamp(lerp(rough, orm.g, 0.78), 0.06, 0.96);
                    metal = saturate(max(metal * 0.6, orm.b));
                }

                if (_BumpStr > 0.01)
                {
                    float3 rawN = (_Triplanar > 0.5)
                        ? SampleTriplanar(_BumpMap, i.w, N, tile)
                        : tex2D(_BumpMap, uv).rgb;
                    float3 mapN = rawN * 2.0 - 1.0;
                    mapN.xy *= _BumpStr;
                    float2 bUv = (_Triplanar > 0.5) ? (i.w.xz * tile) : uv;
                    N = PerturbNormal(N, i.w, bUv, normalize(mapN));
                }

                if (_MicroDetail > 0.01)
                {
                    float mg = sin(i.w.x * 37.0 + sin(i.w.z * 29.0)) * cos(i.w.y * 41.0 + i.w.x * 19.0);
                    alb *= (1.0 + mg * 0.045 * _MicroDetail);
                    rough = clamp(rough + mg * 0.055 * _MicroDetail, 0.06, 0.96);
                }
                float3 F0 = lerp(float3(0.04, 0.04, 0.04), alb, metal);

                float gridGlow = 0.0;
                if (_Grid > 0.01)
                {
                    float2 g = abs(frac(i.w.xz * _Grid) - 0.5);
                    gridGlow = smoothstep(0.46, 0.50, max(g.x, g.y));
                }

                // Key Directional Light
                float3 L = normalize(_QKeyDir.w > 0.01 ? _QKeyDir.xyz : float3(0.4, 0.85, 0.35));
                float3 lCol = _QKeyCol.a > 0.01 ? _QKeyCol.rgb : float3(1.0, 0.95, 0.90);
                float ndl = saturate(dot(N, L));
                float3 H = normalize(L + V);
                float D = D_GGX(saturate(dot(N, H)), rough);
                float3 F = F0 + (1.0 - F0) * pow(1.0 - saturate(dot(V, H)), 5.0);
                float3 spec = D * F * 0.34;
                float3 col = (alb * (1.0 - metal) * 0.90 + spec) * lCol * (0.24 + 0.76 * ndl) * ao;
                if (_SSS > 0.01)
                {
                    float wrap = saturate((dot(N, L) + 0.55) / 1.55);
                    float backScatter = pow(saturate(dot(V, -L)), 2.5) * 0.35;
                    float3 sssTint = alb * float3(1.18, 0.62, 0.44);
                    col += sssTint * lCol * ((wrap * 0.42 + backScatter) * _SSS) * ao;
                }
                if (_Clearcoat > 0.01)
                {
                    float ccD = D_GGX(saturate(dot(N, H)), 0.11);
                    float ccF = 0.04 + 0.96 * pow(1.0 - saturate(dot(V, H)), 5.0);
                    col += lCol * (ccD * ccF * 0.48 * _Clearcoat);
                }

                // Opposite Warm/Cool Fill Bounce + Grounded Vertical Ambient Gradient
                float3 Lfill = normalize(float3(-L.x, 0.32, -L.z));
                float ndf = saturate(dot(N, Lfill));
                float3 amb = _QAmbCol.a > 0.01 ? _QAmbCol.rgb : float3(0.14, 0.18, 0.26);
                float groundBounce = saturate(-N.y * 0.5 + 0.5);
                col += alb * amb * ((0.48 + 0.52 * (N.y * 0.5 + 0.5)) + ndf * 0.28) * ao;
                col += alb * (amb * float3(1.18, 0.98, 0.82) + lCol * 0.10) * (groundBounce * 0.24) * ao;

                // Analytic Sky-Hemisphere Environment IBL Reflection
                float3 R = reflect(-V, N);
                float skyH = saturate(R.y * 0.5 + 0.5);
                float3 envCol = lerp(amb * 0.85, lerp(amb * 1.45 + lCol * 0.28, lCol * 0.95 + amb * 0.65, skyH), skyH);
                float ndv = saturate(dot(N, V));
                float3 Fenv = F0 + (max(float3(1.0 - rough, 1.0 - rough, 1.0 - rough), F0) - F0) * pow(1.0 - ndv, 4.0);
                col += envCol * Fenv * ((1.0 - rough) * (1.0 - rough) * 0.56) * ao;

                // Dynamic Point / Spot Light 1
                if (_QPointPos.w > 0.01)
                {
                    float3 toP = _QPointPos.xyz - i.w;
                    float pd = max(0.25, length(toP));
                    float3 Lp = toP / pd;
                    float att = _QPointPos.w / (1.0 + 0.08 * pd * pd);
                    if (_QSpotDir.w > 0.1)
                    {
                        float cone = saturate(dot(-Lp, normalize(_QSpotDir.xyz)));
                        att *= pow(cone, _QSpotDir.w);
                    }
                    float ndlp = saturate(dot(N, Lp));
                    float3 Hp = normalize(Lp + V);
                    float sp = D_GGX(saturate(dot(N, Hp)), rough) * 0.28;
                    col += (alb * (1.0 - metal) + sp * F0) * _QPointCol.rgb * (att * ndlp * 2.4);
                }

                // Dynamic Point Lights 2 & 3
                col += EvalPointLight(_QPoint2Pos, _QPoint2Col, i.w, N, V, alb, metal, rough, F0);
                col += EvalPointLight(_QPoint3Pos, _QPoint3Col, i.w, N, V, alb, metal, rough, F0);

                if (_Caustics > 0.01)
                {
                    float t = _Time.y * 1.45;
                    float c1 = sin(i.w.x * 2.1 + t + sin(i.w.z * 1.7 - t * 0.8));
                    float c2 = sin(i.w.z * 2.3 - t * 1.1 + cos(i.w.x * 1.9 + t * 0.6));
                    float caust = pow(saturate((c1 * c2) * 0.5 + 0.5), 4.0) * saturate(N.y * 0.6 + 0.4);
                    col += float3(0.24, 0.88, 1.0) * (caust * _Caustics * exp(-max(0.0, -i.w.y) * 0.045));
                }

                // Mode 3: Animated Flowing Energy / Plasma / Lava Veins
                float3 flowEm = float3(0, 0, 0);
                if (_AnimMode >= 2.5)
                {
                    float ft = _Time.y * _AnimSpeed + _AnimPhase;
                    float b1 = sin(i.uv.y * _AnimFreq * 3.14159 - ft + sin(i.uv.x * 6.283 + ft * 0.5) * 0.7);
                    float b2 = cos(i.uv.x * _AnimFreq * 2.4 + ft * 0.75);
                    float vein = pow(saturate(b1 * 0.5 + 0.5) * saturate(b2 * 0.35 + 0.65), 2.2);
                    flowEm = (_Emission.rgb + _RimCol.rgb * 0.45) * (vein * (0.65 + _AnimAmp * 4.0));
                }

                float fres = pow(1.0 - ndv, max(1.0, _RimPow));
                float pulse = _Pulse > 0.01 ? (0.72 + 0.28 * sin(_Time.y * _Pulse)) : 1.0;
                col += _RimCol.rgb * (fres * _RimStr + gridGlow * 0.45);
                col += _Emission.rgb * pulse + flowEm;

                // Damage Hit-Flash Reaction
                if (_HitFlash > 0.01)
                    col = lerp(col, float3(2.4, 2.1, 1.7), saturate(_HitFlash));

                float fNear = _QFogParams.x > 0.01 ? _QFogParams.x : 18.0;
                float fFar  = _QFogParams.y > 1.0  ? _QFogParams.y : 120.0;
                float fog = saturate((dist - fNear) / max(1.0, fFar - fNear));
                float3 fCol = _QFogCol.a > 0.01 ? _QFogCol.rgb : float3(0.02, 0.03, 0.06);
                col = lerp(col, fCol, fog * fog);

                col = (col * (2.51 * col + 0.03)) / (col * (2.43 * col + 0.59) + 0.14);
                return fixed4(saturate(col), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
