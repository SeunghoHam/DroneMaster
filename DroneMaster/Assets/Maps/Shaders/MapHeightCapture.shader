Shader "Hidden/Map/WorldHeightCapture"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex VertHeight
            #pragma fragment FragHeight
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GlobalSamplers.hlsl"

            TEXTURE2D_X(_MapCameraDepth);
            SAMPLER(sampler_PointClamp);
            float _MapNoHitHeight;

            struct HeightVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            HeightVaryings VertHeight(uint vertexID : SV_VertexID)
            {
                HeightVaryings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
                output.uv = GetFullScreenTriangleTexCoord(vertexID);
                return output;
            }

            float4 FragHeight(HeightVaryings input) : SV_Target
            {
                float rawDepth = SAMPLE_TEXTURE2D_X(_MapCameraDepth, sampler_PointClamp, input.uv).r;
                bool isSky;
                #if UNITY_REVERSED_Z
                    isSky = rawDepth <= 1e-6;
                    float depth = rawDepth;
                #else
                    isSky = rawDepth >= 0.999999;
                    float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
                #endif

                float3 worldPosition = ComputeWorldSpacePosition(input.uv, depth, UNITY_MATRIX_I_VP);
                float height = isSky ? _MapNoHitHeight : worldPosition.y;
                return float4(height, 0.0, 0.0, 1.0);
            }
            ENDHLSL
        }
    }
}
