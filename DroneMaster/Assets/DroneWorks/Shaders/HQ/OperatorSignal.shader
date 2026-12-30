Shader "DroneHQ/OperatorSignal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Portrait", 2D) = "white" {}
        _Power ("Power", Range(0,1)) = 1
        _SignalTime ("Unscaled time", Float) = 0
        _Crop ("Portrait UV rectangle", Vector) = (0,0,1,1)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Crop;
                float _Power, _SignalTime;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = uv;
                o.color = color;
                return o;
            }

            float Noise(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031, .1030, .0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = (i.uv - _Crop.xy) / _Crop.zw;
                float tick = floor(_SignalTime * 26);
                float instability = (1 - _Power) * (1 - _Power);
                float band = Noise(float2(floor(uv.y * 32), tick));
                float tear = (band - .5) * step(.72, band) * instability * .22;
                float split = instability * .028;
                float2 sampleUV = i.uv + float2(tear, 0);
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sampleUV);
                c.r = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sampleUV + float2(split, 0)).r;
                c.b = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sampleUV - float2(split, 0)).b;

                float grain = Noise(floor(uv * float2(232,220)) + tick) - .5;
                float scan = .5 + .5 * cos(uv.y * 6.2831853 * 72 + _SignalTime * 2);
                half3 cyan = half3(.31, 1, .91);
                half luminance = dot(c.rgb, half3(.2126,.7152,.0722));
                c.rgb = lerp(c.rgb, luminance * cyan, .16 + .55 * instability);
                c.rgb *= 1 - scan * (.085 + instability * .4);
                c.rgb += grain * (.026 + instability * .62);
                float edge = abs(uv.y - .5) * 2;
                float sweep = abs(edge - _Power);
                c.rgb += cyan * exp2(-sweep * 22) * (1 - smoothstep(.8,1,_Power));
                c.rgb = lerp(half3(.65,1,.98), c.rgb, smoothstep(0,.36,_Power));
                return c * i.color;
            }
            ENDHLSL
        }
    }
}
