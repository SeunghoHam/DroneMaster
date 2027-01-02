Shader "DroneMaster/UI/CCTV Muzzle Flash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Feed", 2D) = "white" {}
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _ShotParams; // Seconds since shot, seed, flash strength, heat
            float _ViewAspect;
            float4 _ClipRect;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 localPos : TEXCOORD1;
                half4 tint : COLOR;
            };

            Varyings vert(float4 pos : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(pos.xyz);
                o.uv = uv;
                o.localPos = pos.xy;
                o.tint = color;
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float noise2D(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }

            float3 muzzle(float2 p, float seed, float age)
            {
                // Local x points from the muzzle toward the sight.
                float2 axis = normalize(float2(.38 * _ViewAspect, .42));
                float2 q = float2(dot(p,axis), dot(p,float2(-axis.y,axis.x)));
                float t = saturate(age * 14);
                q /= (.86 + .32 * hash(float2(seed,7))) * (1 + t * .45);
                float2 flow = q * float2(28,48) + float2(seed - age*65,seed*.37);
                float n = .55*noise2D(flow) + .3*noise2D(flow*2.17) + .15*noise2D(flow*5.1);
                float x = max(0,q.x);
                float y = abs(q.y + (n-.5)*(.018+x*.23));
                float r = length(q);
                float core = exp2(-r*r*1800);
                float jet = exp2(-y / (.008+.11*x) - x*11 + min(q.x,0)*140);
                float lateral = exp2(-abs(q.x-.015-y*.55)*130 - y*32);
                float flame = saturate((jet + lateral*.75 + core*.6) * (1.1+2.6*n) - .24);
                float pulse = 1-smoothstep(.006,.072,age);
                float3 fire = float3(1,.19,.016)*flame + float3(.95,.84,.42)*flame*flame
                            + float3(1,.96,.84)*core;
                float3 glow = float3(.62,.225,.04)*exp2(-r*19);
                float smoke = saturate(n-.31)*exp2(-length(q-float2(.085,.018))*13);
                return (fire+glow)*pulse + float3(.32,.24,.17)*smoke*(1-smoothstep(.04,.18,age));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float2 offset = uv-.5;
                float edge = smoothstep(.24,.58,length(offset));
                float heat = edge * _ShotParams.w;
                float2 shift = 0;
                if (heat > .001)
                {
                    float2 wave = uv * float2(27*_ViewAspect,16) - float2(0,_Time.y*5);
                    shift = (float2(noise2D(wave),noise2D(wave+51.2))-.5)
                          * float2(.008/_ViewAspect,.006)*heat;
                }
                half4 feed = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,saturate(uv+shift));
                if (heat > .001)
                {
                    float2 trail = offset * (.009 * heat);
                    feed.rgb = feed.rgb*.5 +
                        .25*(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,saturate(uv+shift-trail)).rgb
                           + SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,saturate(uv+shift-2*trail)).rgb);
                }
                float2 p = float2((min(uv.x,1-uv.x)-.12)*_ViewAspect,uv.y-.08);
                if (_ShotParams.x < .18 && dot(p,p) < .16)
                {
                    float seed = _ShotParams.y + step(.5,uv.x)*317;
                    feed.rgb += muzzle(p,seed,_ShotParams.x)*_ShotParams.z
                              * (1-smoothstep(.26,.39,length(p)));
                }
                #ifdef UNITY_UI_CLIP_RECT
                float2 inside = step(_ClipRect.xy,i.localPos)*step(i.localPos,_ClipRect.zw);
                feed.a *= inside.x*inside.y;
                #endif
                return feed*i.tint;
            }
            ENDHLSL
        }
    }
}
