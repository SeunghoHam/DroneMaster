Shader "DroneMaster/UI/FieldChart"
{
    Properties
    {
        [PerRendererData] _MainTex ("Baked ground color", 2D) = "black" {}
        _HeightTex ("Baked elevation in meters", 2D) = "black" {}
        _Bounds ("World origin XZ, width, height range", Vector) = (0,0,1,1)
        _Minimum ("Minimum elevation", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_HeightTex); SAMPLER(sampler_HeightTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Bounds;
                float _Minimum;
            CBUFFER_END

            struct Vertex { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Pixel { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half opacity : COLOR; };

            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.opacity = v.color.a;
                return o;
            }

            float Grid(float2 world, float stepSize, float pixelSize)
            {
                float2 d = abs(frac(world / stepSize + 0.5) - 0.5) * stepSize;
                return saturate(1.0 - min(d.x, d.y) / pixelSize);
            }

            half4 Frag(Pixel i) : SV_Target
            {
                // Both baked textures share MapInfo.WorldToUV. Derivatives give relief
                // and anti-aliased 10 m contours with only two texture lookups.
                float2 world = i.uv * _Bounds.z + _Bounds.xy;
                float2 uv = saturate(i.uv);
                float h = SAMPLE_TEXTURE2D(_HeightTex, sampler_HeightTex, uv).r;
                half3 ground = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                float pixelSize = max(0.001, fwidth(world.x));
                float2 slope = float2(ddx(h), ddy(h)) / pixelSize;
                float shade = dot(normalize(float3(-slope, 1.0)), float3(-0.54, -0.51, 0.67));
                float band = abs(frac(h * 0.1 + 0.5) - 0.5) * 10.0;
                float width = fwidth(h);
                float contour = saturate(1.2 - band / max(width, 0.001)) *
                                smoothstep(0.01, 0.08, width) * (1.0 - smoothstep(1.2, 3.0, width));
                float altitude = saturate((h - _Minimum) / _Bounds.w);
                float luma = dot(ground, half3(0.299, 0.587, 0.114));
                float tone = saturate(0.06 + 0.40 * altitude + 0.21 * shade + 0.42 * luma);
                half3 rgb = lerp(half3(0.043, 0.067, 0.054), half3(0.194, 0.248, 0.188), tone);
                rgb += contour * half3(0.060, 0.082, 0.057);
                float edge = min(min(i.uv.x, i.uv.y), min(1.0 - i.uv.x, 1.0 - i.uv.y));
                rgb = lerp(half3(0.052, 0.077, 0.063), rgb, smoothstep(0.0, 0.024, edge));
                rgb += half3(0.047, 0.064, 0.046) * (Grid(world, 100.0, pixelSize) +
                                                     0.23 * Grid(world, 25.0, pixelSize));
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = SRGBToLinear(rgb);
                #endif
                return half4(rgb, i.opacity);
            }
            ENDHLSL
        }
    }
}
