Shader "DroneMaster/Drone Hull"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        struct Attributes
        {
            float3 position : POSITION;
            half3 normal : NORMAL;
            half4 paint : COLOR;
            float3 rotor : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 position : SV_POSITION;
            half3 color : TEXCOORD0;
        };

        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            if (input.rotor.z != 0)
            {
                float s, c;
                sincos(_Time.y * 37 * input.rotor.z, s, c);
                float2x2 spin = float2x2(c, -s, s, c);
                input.position.xz = input.rotor.xy + mul(spin, input.position.xz - input.rotor.xy);
                input.normal.xz = mul(spin, input.normal.xz);
            }

            Varyings output;
            float3 world = TransformObjectToWorld(input.position);
            half3 n = TransformObjectToWorldNormal(input.normal);
            Light sun = GetMainLight();
            half3 view = GetWorldSpaceNormalizeViewDir(world);
            half3 diffuse = 0.3h + 0.12h * n.y + 0.53h * saturate(dot(n, sun.direction)) * sun.color;
            half shine = pow(saturate(dot(n, SafeNormalize(view + sun.direction))), 32.0h);
            half3 baseColor = input.paint.rgb * input.paint.rgb;
            output.color = baseColor * (diffuse + 1.4h * input.paint.a) + 0.19h * shine;
            output.position = TransformWorldToHClip(world);
            return output;
        }

        half4 Frag(Varyings input) : SV_Target { return half4(input.color, 1); }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
