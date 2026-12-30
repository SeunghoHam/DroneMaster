Shader "Rift Reach Recast/Surface"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Base color", 2D) = "white" {}
        [Normal] [NoScaleOffset] _NormalMap ("Tangent normal", 2D) = "bump" {}
        [NoScaleOffset] _MaskMap ("Metal / AO / Height / Smoothness", 2D) = "white" {}
        [NoScaleOffset] _EmissionMap ("Signal lights", 2D) = "black" {}
        _EmissionGain ("Signal intensity", Range(0,8)) = 1
        [NoScaleOffset] _GritMap ("Ground color", 2D) = "gray" {}
        [Normal] [NoScaleOffset] _GritNormal ("Ground normal", 2D) = "bump" {}
        [NoScaleOffset] _GritMask ("Ground packed mask", 2D) = "white" {}
        [NoScaleOffset] _Weather ("Weathering / fractures / relief XY", 2D) = "gray" {}
        [HideInInspector] _Armor ("Armor mask layout", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" }
        Cull Back
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _EmissionGain;
            float _Armor;
        CBUFFER_END

        // Reuse the layer sampler for its aligned material maps. This also
        // leaves room for URP shadows, SSAO and environment samplers on D3D11.
        TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap);
        TEXTURE2D(_MaskMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        TEXTURE2D(_GritMap);     SAMPLER(sampler_GritMap);
        TEXTURE2D(_GritNormal);
        TEXTURE2D(_GritMask);
        TEXTURE2D(_Weather); SAMPLER(sampler_Weather);

        struct RRVertex
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            float2 bank : TEXCOORD1;
            half4 tint : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct RRForward
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half4 tangentWS : TEXCOORD2;
            float2 uv : TEXCOORD3;
            half4 tint : TEXCOORD4;
            half4 fogAndVertexLight : TEXCOORD5;
            half3 distanceAndBank : TEXCOORD6;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        RRForward RRForwardVert(RRVertex v)
        {
            RRForward o = (RRForward)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_TRANSFER_INSTANCE_ID(v,o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
            VertexNormalInputs basis = GetVertexNormalInputs(v.normalOS,v.tangentOS);
            o.positionCS = pos.positionCS;
            o.positionWS = pos.positionWS;
            o.normalWS = basis.normalWS;
            o.tangentWS = half4(basis.tangentWS, v.tangentOS.w * GetOddNegativeScale());
            o.uv = v.uv;
            o.tint = v.tint;
            o.distanceAndBank.x = saturate(1.0 - distance(_WorldSpaceCameraPos, pos.positionWS) / 110.0);
            o.distanceAndBank.y = v.bank.x;
            // RC06 crystals use uniform scaling. UV2.y is zero on all other surfaces.
            o.distanceAndBank.z = v.bank.y * length(GetObjectToWorldMatrix()[0].xyz);
            o.fogAndVertexLight.x = ComputeFogFactor(pos.positionCS.z);
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                o.fogAndVertexLight.yzw = VertexLighting(pos.positionWS,basis.normalWS);
            #endif
            return o;
        }

        half4 RRForwardFrag(RRForward i) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            half3 baseColor = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
            half3 tn = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap,sampler_BaseMap,i.uv));
            half4 maskValue = SAMPLE_TEXTURE2D(_MaskMap,sampler_BaseMap,i.uv);
            half3 n = NormalizeNormalPerPixel(i.normalWS);
            half nearWeight = i.distanceAndBank.x;
            half up = saturate(n.y);
            // A fixed, slightly slanted world projection keeps runoff continuous across
            // module boundaries. A second, much smaller scale supplies tangent relief.
            float2 stoneUV = (i.positionWS.xz + i.positionWS.y * float2(.083,-.053)) * .0119;
            half2 climate = SAMPLE_TEXTURE2D(_Weather,sampler_Weather,stoneUV).rg;
            SurfaceData surf = (SurfaceData)0;
            #if defined(_LAYER_GROUND)
                // Alpha stores sediment coverage. Height only shifts the boundary,
                // so fully bare and fully buried surfaces remain stable.
                float2 uv2 = i.uv * 1.8;
                half4 grit = SAMPLE_TEXTURE2D(_GritMask,sampler_GritMap,uv2);
                half a = saturate(i.tint.a);
                half w = saturate(a + (grit.b - maskValue.b) * (1.35h * a * (1.0h - a)));
                maskValue = lerp(maskValue,grit,w);
                baseColor = lerp(baseColor,SAMPLE_TEXTURE2D(_GritMap,sampler_GritMap,uv2).rgb,w);
                tn = lerp(tn,UnpackNormal(SAMPLE_TEXTURE2D(_GritNormal,sampler_GritMap,uv2)),w);

                half4 grain = SAMPLE_TEXTURE2D(_Weather,sampler_Weather,i.uv * 3.82);
                half wall = 1.0h - up * up;
                half crack = saturate(.45h * climate.g * wall + .36h * grain.g * nearWeight);
                half oxide = saturate((climate.r - .34h) * 2.3h);
                baseColor *= lerp(half3(.76,.8,.85),half3(1.21,1.10,.96),oxide);
                baseColor *= 1.0h - crack;
                // Ground wetting is restricted to cells under and immediately adjacent
                // to the actual runoff / pool meshes. Dry depressions stay rough.
                half wet = i.distanceAndBank.y * (1.0h - smoothstep(.04h,.71h,
                    (half)abs(i.positionWS.y + .375) + (grain.r - .5h) * .54h));
                baseColor *= 1.0h - .41h * wet;
                maskValue.a = lerp(maskValue.a, .68h, wet);
                tn.xy += (grain.ba - .5h) * (nearWeight * .83h);
            #else
                surf.emission = SAMPLE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,i.uv).rgb * _EmissionGain;
                // Alloy is a 4x4 atlas. Sample it in original UV space, leaving the
                // lights and glass unaffected. Armor uses mask B as a detail gate.
                half detailGate = lerp(1.0h, maskValue.b, _Armor);
                half solid = 1.0h - saturate(dot(surf.emission, half3(1,1,1)) * 6.0h);
                half dust = up * up * saturate(climate.r * 1.72h - .43h) *
                    (1.0h - smoothstep(.62h,.8h,maskValue.a)) * detailGate * solid;
                baseColor = lerp(baseColor,half3(.27,.19,.127),dust * .33h);
                maskValue.r *= 1.0h - dust * .43h;
                maskValue.a = lerp(maskValue.a,.22h,dust * .7h);
                half4 chip = SAMPLE_TEXTURE2D(_Weather,sampler_Weather,i.uv * 19.33);
                half wear = solid * nearWeight * detailGate * (1.0h - maskValue.a);
                baseColor *= 1.0h - .25h * chip.g * wear;
                tn.xy += (chip.ba - .5h) * (.46h * wear);
            #endif
            // Keep recesses readable where vertex shading, AO and direct shadows coincide.
            surf.albedo = baseColor * lerp(i.tint.rgb, half3(1,1,1), .095h);
            tn.xy *= lerp(.52h,1.08h,nearWeight);
            surf.normalTS = tn; // Normalize once below, after transforming to world space.
            surf.metallic = maskValue.r;
            surf.occlusion = lerp(1.0h,maskValue.g,.76h);
            surf.smoothness = maskValue.a * lerp(.88h,1.0h,nearWeight);
            surf.alpha = 1.0h;

            half3 t = SafeNormalize(i.tangentWS.xyz - n * dot(n,i.tangentWS.xyz));
            half3 b = cross(n,t) * i.tangentWS.w;
            InputData lighting = (InputData)0;
            lighting.positionWS = i.positionWS;
            lighting.positionCS = i.positionCS;
            lighting.normalWS = SafeNormalize(t*surf.normalTS.x + b*surf.normalTS.y + n*surf.normalTS.z);
            lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                lighting.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
            #endif
            lighting.vertexLighting = i.fogAndVertexLight.yzw;
            lighting.fogCoord = i.fogAndVertexLight.x;
            lighting.bakedGI = SampleSH(lighting.normalWS);
            lighting.shadowMask = half4(1,1,1,1);
            lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
            #if !defined(_LAYER_GROUND)
                // Local, single-scattering approximation on translucent ore faces only.
                half thickness = i.distanceAndBank.z;
                UNITY_BRANCH if (thickness > .001h && nearWeight > 0.0h)
                {
                    Light sun = GetMainLight();
                    half facing = saturate(-dot(n, sun.direction));
                    half through = saturate(-dot(lighting.viewDirectionWS, sun.direction));
                    half energy = facing * through * exp2(-4.0h * thickness) * nearWeight;
                    float3 exitWS = i.positionWS + sun.direction * (thickness + .035h);
                    half visibility = SampleMainLightRealtimeShadow(TransformWorldToShadowCoord(exitWS), false);
                    surf.emission += half3(1.0h,.42h,.07h) * sun.color * (energy * visibility * .68h);
                }
            #endif
            half4 color = UniversalFragmentPBR(lighting,surf);
            return half4(MixFog(color.rgb,lighting.fogCoord),1.0h);
        }

        // Same material layout across all passes. Geometry is static and opaque.
        struct RRDepth
        {
            float4 positionCS : SV_POSITION;
            half3 normalWS : TEXCOORD0;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        RRDepth RRDepthVert(RRVertex v)
        {
            RRDepth o = (RRDepth)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            return o;
        }

        half4 RRNormalsFrag(RRDepth i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float3 n = normalize((float3)i.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5);
                return half4(PackFloat2To888(oct),0);
            #else
                return half4(n,0);
            #endif
        }

        float RRDepthFrag(RRDepth i) : SV_Target { return i.positionCS.z; }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RRForwardVert
            #pragma fragment RRForwardFrag
            #pragma shader_feature_local_fragment _ _LAYER_GROUND
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #if UNITY_VERSION >= 600010
                #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #else
                #pragma multi_compile _ _FORWARD_PLUS
            #endif
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma vertex RRShadowVert
            #pragma fragment RRDepthFrag
            float3 _LightDirection;
            float3 _LightPosition;
            RRDepth RRShadowVert(RRVertex v)
            {
                RRDepth o = (RRDepth)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDir = normalize(_LightPosition - world);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 clipPos = TransformWorldToHClip(ApplyShadowBias(world,normal,lightDir));
                #if UNITY_REVERSED_Z
                    clipPos.z = min(clipPos.z,clipPos.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    clipPos.z = max(clipPos.z,clipPos.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = clipPos;
                return o;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RRDepthVert
            #pragma fragment RRDepthFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RRDepthVert
            #pragma fragment RRNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
