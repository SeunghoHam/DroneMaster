Shader "Rift Outpost/Vent particles"
{
    Properties
    {
        [MainTexture] _MainTex ("Plume", 2D) = "white" {}
        [MainColor] _Tint ("Scattering", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END

            struct Inputs
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Inputs v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                o.color = v.color * _Tint;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 d = i.uv - .5;
                half4 wisp = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half light = dot(wisp.rgb, half3(.26, .61, .13));
                half falloff = saturate((.25 - dot(d, d)) * 8);
                half3 rgb = i.color.rgb * (.59h + light * .85h);
                return half4(BlendDistanceFog(rgb,i.positionCS), wisp.a * i.color.a * falloff);
            }
            ENDHLSL
        }
    }
}
