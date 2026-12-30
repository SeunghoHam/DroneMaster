Shader "Game/MapDisplay"
{
    // 목적: 평면 색상 그림(_MainTex) 위에 높이 맵(_HeightTex)으로 계산한
    //       음영기복 / 그림자 / 윤곽선을 곱해서 "그림인데 입체감 있는" 지도를 만든다.
    Properties
    {
        [PerRendererData] _MainTex ("Color Map", 2D) = "white" {}
        _HeightTex ("Height Map (meters)", 2D) = "black" {}
        [HideInInspector] _VisibilityMap ("CCTV Visibility", 2D) = "black" {}
        [HideInInspector] _CoverageEnabled ("Coverage", Float) = 0
        [HideInInspector] _UnseenAlpha ("Unseen Alpha", Range(0,1)) = 0.85
        _Color ("Tint", Color) = (1,1,1,1)
        _ClipRect ("UI Clip Rect", Vector) = (-32767, -32767, 32767, 32767)

        // MapView가 베이크 결과(MapInfo)에서 채워 주는 값
        _MapSizeMeters ("Map Size (m)", Float) = 1000
        _HeightMin ("Height Min (m)", Float) = 0
        _HeightMax ("Height Max (m)", Float) = 100

        // 빛이 오는 방향(해를 향하는 벡터): x=동, y=위, z=북. 기본은 북서쪽(지도학 관례)
        _SunDir ("Sun Direction (toward sun)", Vector) = (-0.5, 0.7, 0.5, 0)
        _Exaggeration ("Relief Exaggeration", Range(0.5, 6)) = 2.5
        _ShadeStrength ("Hillshade Strength", Range(0, 2)) = 0.8

        _HeightTint ("Height Tint", Range(0, 0.3)) = 0.1

        _CastShadowStrength ("Cast Shadow Strength", Range(0, 1)) = 0.35
        _CastShadowRange ("Cast Shadow Range (m)", Float) = 30

        _EdgeThreshold ("Edge Threshold (m)", Float) = 3
        _EdgeStrength ("Edge Strength", Range(0, 1)) = 0.5

        _Desaturate ("Desaturate", Range(0, 1)) = 0.2
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "MapDisplay"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma target 3.5
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_MainTex);   SAMPLER(sampler_MainTex);
            TEXTURE2D(_HeightTex); SAMPLER(sampler_HeightTex);
            TEXTURE2D(_VisibilityMap); SAMPLER(sampler_VisibilityMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _HeightTex_TexelSize;
                half4 _Color;
                float4 _ClipRect; // 지도 주변을 가리기 위해서 Rect를 만들어줌
                float _MapSizeMeters, _HeightMin, _HeightMax;
                float4 _SunDir;
                float _Exaggeration, _ShadeStrength, _HeightTint;
                float _CastShadowStrength, _CastShadowRange;
                float _EdgeThreshold, _EdgeStrength, _Desaturate;
                float _CoverageEnabled, _UnseenAlpha;
                float4 _CoverageOrigin;
                float4 _CoverageBoundsXZ;
                float4x4 _CoverageVP[4];
                float4 _CoverageEyes[4];
                float4 _CoverageDirections[4];
                float4 _CameraShowColors[4];
                float4 _CameraNoShowColors[4];
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;   // RawImage의 Color/알파
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float2 clipPosition : TEXCOORD1;
                float4 color      : COLOR;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                // Unity's RectMask2D supplies its clip rectangle in UI vertex coordinates.
                o.clipPosition = v.positionOS.xy;
                o.color = v.color * _Color;
                return o;
            }

            // 높이(m) 샘플. 루프 안에서도 안전하도록 LOD 샘플 사용
            float H(float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_HeightTex, sampler_HeightTex, uv, 0).r;
            }

            float3 ApplyCoverage(float3 terrain, float2 uv, float height)
            {
                float2 xz = _CoverageOrigin.xy + uv * _MapSizeMeters;
                // Keep the baked map's padding free of both coverage tint and blackout.
                if (any(xz < _CoverageBoundsXZ.xy) || any(xz > _CoverageBoundsXZ.zw))
                    return terrain;
                float4 world = float4(xz.x, height, xz.y, 1);
                float4 visibility = SAMPLE_TEXTURE2D_LOD(_VisibilityMap, sampler_VisibilityMap, uv, 0);
                float4 sum = 0;
                float count = 0;
                float4 hiddenSum = 0;
                float hiddenCount = 0;
                [unroll]
                for (int c = 0; c < 4; c++)
                {
                    float4 eye = _CoverageEyes[c];
                    float3 delta = world.xyz - eye.xyz;
                    float distanceXZ = dot(delta.xz, delta.xz);
                    if (eye.w <= 0 || distanceXZ > eye.w) continue;

                    if (visibility[c] >= .5 && dot(delta, delta) <= eye.w)
                    {
                        float4 p = mul(_CoverageVP[c], world);
                        if (p.w > 0 && all(abs(p.xyz) <= p.w))
                        {
                            sum += _CameraShowColors[c];
                            count += 1;
                            continue;
                        }
                    }

                    // Project heading onto the ground, independent of terrain height and pitch.
                    float4 dir = _CoverageDirections[c];
                    float along = dot(delta.xz, dir.xy);
                    if (along > 0 && along * along >= distanceXZ * dir.z && _CameraNoShowColors[c].a > 0)
                    {
                        hiddenSum += _CameraNoShowColors[c];
                        hiddenCount += 1;
                    }
                }

                // Actual coverage always wins over a direction-only sector.
                if (count == 0)
                {
                    terrain *= 1 - saturate(_UnseenAlpha);
                    if (hiddenCount == 0) return terrain;
                    sum = hiddenSum;
                    count = hiddenCount;
                }
                float4 tint = sum / count;
                #ifndef UNITY_COLORSPACE_GAMMA
                    tint.rgb = SRGBToLinear(tint.rgb);
                #endif
                return lerp(terrain, tint.rgb, saturate(tint.a));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;

                // ── 1) 기본 색: 살짝 탈색해서 사진보다 그려진 지도 느낌으로
                half3 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                float gray = dot(col, half3(0.299, 0.587, 0.114));
                col = lerp(col, gray.xxx, _Desaturate);

                // ── 2) 이웃 픽셀 높이 (경사 계산용)
                float2 px = _HeightTex_TexelSize.xy;                 // 픽셀 1개의 UV 크기
                float texelMeters = _MapSizeMeters * px.x;           // 픽셀 1개의 실제 길이(m)
                float hC = H(uv);
                float hL = H(uv - float2(px.x, 0));
                float hR = H(uv + float2(px.x, 0));
                float hD = H(uv - float2(0, px.y));
                float hU = H(uv + float2(0, px.y));

                // ── 3) 음영기복: 경사 → 법선 → 빛과의 내적
                //    평지의 밝기를 기준(1.0)으로 삼아, 경사만 밝아지거나 어두워지게 한다
                float dx = (hR - hL) / (2.0 * texelMeters);          // 동쪽으로 갈 때 m당 높이 변화
                float dz = (hU - hD) / (2.0 * texelMeters);          // 북쪽으로 갈 때 m당 높이 변화
                float3 n = normalize(float3(-dx * _Exaggeration, 1.0, -dz * _Exaggeration));
                float3 L = normalize(_SunDir.xyz);
                float shade = 1.0 + (dot(n, L) - L.y) * _ShadeStrength;
                col *= clamp(shade, 0.35, 1.5);

                // ── 4) 투사 그림자: 해 쪽으로 걸어가며 "빛줄기보다 높은 지형"이 있으면 가려진 곳
                float2 sunXZ = L.xz;
                float sunLen = max(length(sunXZ), 1e-4);
                float2 toSun = sunXZ / sunLen;       // 지도 위에서 해가 있는 방향 (u=동, v=북)
                float tanElev = L.y / sunLen;        // 태양 고도각의 tan: 거리 d만큼 가면 빛줄기는 d*tan 만큼 올라감
                float occlusion = 0.0;
                [unroll]
                for (int k = 1; k <= 8; k++)
                {
                    float d = _CastShadowRange * k / 8.0;                    // 해 쪽으로 d미터
                    float2 suv = uv + toSun * (d / _MapSizeMeters);
                    float rayH = hC + d * tanElev;                           // 그 지점을 지나는 빛줄기의 높이
                    occlusion = max(occlusion, saturate((H(suv) - rayH) * 0.5));
                }
                col *= 1.0 - occlusion * _CastShadowStrength;

                // ── 5) 높이 틴트: 낮은 곳은 약간 어둡게, 높은 곳은 약간 밝게 (계단 없이 부드럽게)
                float ht = saturate((hC - _HeightMin) / max(_HeightMax - _HeightMin, 0.001));
                col *= lerp(1.0 - _HeightTint, 1.0 + _HeightTint, ht);

                // ── 6) 윤곽선: 높이가 급격히 변하는 곳 = 건물 벽, 절벽
                float edge = max(abs(hR - hL), abs(hU - hD));
                float outline = smoothstep(_EdgeThreshold, _EdgeThreshold * 2.0, edge);
                col = lerp(col, col * 0.35, outline * _EdgeStrength);
                if (_CoverageEnabled > 0.5) col = ApplyCoverage(col, uv, hC);

                // - 지도 주변의 구간을 사라지기하기? 확인 필요
                half alpha = i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                    float2 inside = step(_ClipRect.xy, i.clipPosition) * step(i.clipPosition, _ClipRect.zw);
                    alpha *= inside.x * inside.y;
                #endif

                return half4(col * i.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
