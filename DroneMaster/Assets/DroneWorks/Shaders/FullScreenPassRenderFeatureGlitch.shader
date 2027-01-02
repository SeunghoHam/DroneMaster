Shader "DroneWorks/UI/FullScreenPassRenderFeatureGlitch"
{
    Properties
    {
        [PerRendererData] _MainTex ("History", 2D) = "black" {}
        _Title ("Station", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Title); SAMPLER(sampler_Title);
            CBUFFER_START(UnityPerMaterial)
                float4 _GlitchColor;
                float _Intensity, _Progress, _Station;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(float4 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.uv = uv;
                return o;
            }
            float noise(float2 v)
            {
                float3 p = frac(v.xyx * float3(.1031,.1030,.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }
            half3 source(float2 uv, bool title)
            {
                half3 rgb = 0;
                [branch] if (title)
                {
                    float aspect = _ScreenParams.x / _ScreenParams.y * .5625;
                    uv = (uv - .5) * max(float2(aspect, rcp(aspect)), 1.) + .5;
                    rgb = SAMPLE_TEXTURE2D_LOD(_Title,sampler_Title,saturate(uv),0).rgb;
                }
                else
                {
                    #if UNITY_UV_STARTS_AT_TOP
                        uv.y = 1 - uv.y;
                    #endif
                    rgb = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,saturate(uv),0).rgb;
                }
                return rgb;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float t = lerp(.18 * _Station, 1., _Progress);
                float2 uv = i.uv;
                float tick = floor(t * 12);
                float2 cell = floor(uv * float2(28,42));
                float block = noise(cell + tick);
                float row = noise(float2(cell.y, tick));
                float jitter = noise(float2(floor(i.position.y), tick));
                float power = _Intensity * smoothstep(0,.18,t) * (1 - smoothstep(.56,1,t));
                float tear = step(.78,row) * (row-.89) + step(.86,block) * (block-.93);
                uv.x += power * (tear + (jitter-.5)*.009);
                // Persist displaced source macroblocks while the live destination is revealed.
                float hold = noise(floor(i.uv * float2(22,25)));
                bool trail = hold > 1 - .34 * power;
                if (trail) uv.x -= floor(t*7) * .012;
                bool title = _Station > .5 && !trail;
                float2 split = float2(power * (.009 + abs(tear)*.11),0);
                half3 c = source(uv,title);
                c.r = source(uv+split,title).r;
                c.b = source(uv-split,title).b;
                // Rank a sparse horizontal run of four samples by luminance.
                [branch] if (block > 1 - .18*power)
                {
                    float2 start = float2(floor(uv.x*48)/48,uv.y);
                    half3 run[4];
                    [unroll] for(int k=0;k<4;k++) run[k]=source(start+float2(k/192.,0),title);
                    [unroll] for(int a=0;a<3;a++)
                    [unroll] for(int b=a+1;b<4;b++)
                    {
                        if(dot(run[a]-run[b],half3(.21,.72,.07))>0)
                        { half3 tmp=run[a]; run[a]=run[b]; run[b]=tmp; }
                    }
                    c=run[(int)floor(frac(uv.x*48)*4)];
                }
                c *= 1 - power * .34 * step(.68,frac(i.position.y/3));
                c += _GlitchColor.rgb * power * (.045 + .35*step(.94,block) + .22*step(.97,row));
                float cut = lerp(.39,.66,_Station) + (hold-.5)*power*.55;
                float alpha = 1 - smoothstep(cut-.12,cut+.3,t);
                if (trail) alpha=max(alpha,1-smoothstep(.55,1,t));
                return half4(c,alpha);
            }
            ENDHLSL
        }
    }
}
