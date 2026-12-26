Shader "Rift Outpost/Acid Current"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap("Fissure (tileable)", 2D) = "white" {}
        _Speed("Current (m/s, positive north)", Range(-10, 10)) = 3.6
        _Deep("Deep current", Color) = (0.26, 0.315, 0.081, 1)
        _Shallow("Sulfur", Color) = (0.804, 0.875, 0.17, 1)
        [HDR] _Foam("Luminous crests", Color) = (1.12, 1.2, 0.52, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "AcidCurrent"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Deep, _Shallow, _Foam;
                float _Speed;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 channel : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(float3 positionOS : POSITION, float3 river : TEXCOORD1)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(float3(0, 1, 0));
                // UV2 stores the smoothed transverse offset, downstream distance and original bank fraction.
                o.channel = river;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float u = i.channel.x;
                float travel = _Time.y * _Speed;
                float s = i.channel.y - travel;
                float bank = abs(i.channel.z * 2.0 - 1.0);
                // Independent velocities create sliding eddies without accumulating UV shear.
                float2 eddyUV = float2(u * 1.37 + 0.32, (s + 0.37 * travel) * 0.044);
                half eddy = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, eddyUV).g;
                float crossCurrent = 0.025 * sin(s * 0.37 + u * 12.2) + 0.052 * (eddy - 0.4);
                float2 bodyUV = float2(u * 2.38 + crossCurrent, (s + bank * bank * 1.15) * 0.061);
                half body = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, bodyUV).g;
                float2 threadsUV = float2(u * 6.7 + crossCurrent, (s - 0.21 * travel) * 0.14 + body * 0.1);
                half threads = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, threadsUV).g;

                half current = 0.65h * body + 0.22h * eddy + 0.13h * threads;
                half3 surface = lerp(_Deep.rgb, _Shallow.rgb, smoothstep(0.016h, 0.64h, current));
                half edge = smoothstep(0.53, 0.96, bank + (eddy - 0.4) * 0.22);
                half foam = smoothstep(0.60h, 0.83h, threads + edge * 0.24h + body * 0.11h);
                foam *= 0.37h + 0.49h * edge;
                foam += 0.64h * smoothstep(0.68h, 0.91h, body);
                surface = lerp(surface, _Foam.rgb, saturate(foam));

                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                half grazing = 1.0h - saturate(dot(view, i.normalWS));
                half sheen = grazing * grazing * grazing * (0.07h + threads * 0.27h);
                surface += half3(0.51h, 0.68h, 0.73h) * sheen;
                return half4(BlendDistanceFog(surface, i.positionCS), 1.0h);
            }
            ENDHLSL
        }
    }
}
