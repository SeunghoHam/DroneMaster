Shader "Rift Reach Recast/Mineral Flow"
{
    Properties
    {
        [NoScaleOffset] _Flow("Packed current pattern",2D)="gray" {}
        _Shallow("Mineral deposits",Color)=(.82,.78,.37,1)
        _Deep("Deep water",Color)=(.49,.52,.16,1)
        _Glint("Glint",Range(0,2))=.78
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+5" }
        Cull Off ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_Flow); SAMPLER(sampler_Flow);
        TEXTURE2D(_RRMirror); SAMPLER(sampler_RRMirror);
        float4x4 _RRMirrorVP;
        float _RRMirrorBlend;
        CBUFFER_START(UnityPerMaterial)
            half4 _Shallow, _Deep;
            half _Glint;
        CBUFFER_END
        struct Attributes
        {
            float4 vertex:POSITION;
            half4 tint:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 pos:SV_POSITION;
            float3 world:TEXCOORD0;
            half4 shore:TEXCOORD1;
            half fog:TEXCOORD2;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings vert(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.world = TransformObjectToWorld(v.vertex.xyz);
            o.pos = TransformWorldToHClip(o.world);
            // River bends at +/- 160 m. The smaller, centered pool meshes stay nearly still.
            float turn = 1.7 * smoothstep(94,148,abs(v.vertex.z)) * (1-smoothstep(174,236,abs(v.vertex.z)));
            float2 flow = normalize(float2(turn,1));
            o.shore = half4(v.tint.rg, TransformObjectToWorldDir(float3(flow.x,0,flow.y)).xz);
            o.fog = ComputeFogFactor(o.pos.z);
            return o;
        }
        half4 frag(Varyings i):SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float2 p = i.world.xz;
            half2 flow = i.shore.zw;
            float phase = frac(_Time.y * .16);
            float2 drift = flow * (.24 + .28 * i.shore.g);
            float2 uv = p * float2(.13,.09);
            // Dual phase advection avoids bending UVs further every second.
            half4 a = SAMPLE_TEXTURE2D(_Flow,sampler_Flow,uv - drift * phase);
            half4 b = SAMPLE_TEXTURE2D(_Flow,sampler_Flow,uv - drift * frac(phase + .5));
            half4 m = lerp(b,a,1 - abs(2*phase - 1));
            half4 ripples = SAMPLE_TEXTURE2D(_Flow,sampler_Flow,
                .32*float2(.81*p.x+.59*p.y,.81*p.y-.59*p.x)+frac(_Time.y*float2(.012,-.063)));
            half shore = saturate(i.shore.r + (m.b - .5h) * .48h + (ripples.b - .5h) * .13h);
            half depth = saturate(i.shore.g * 1.25h);
            half2 slope = half2(m.b-ripples.b, m.g-ripples.g+(m.b-.5h)*.67h);
            half3 n = normalize(half3(.33h*slope.x,1,.38h*slope.y));
            float3 view = GetWorldSpaceNormalizeViewDir(i.world);
            half3 ray = reflect(-view,n);
            Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
            half shadow = lerp(.47h,1.0h,sun.shadowAttenuation);
            half foam = smoothstep(.40h,.82h,shore) * saturate(.41h + (ripples.b - m.b)*2.8h);
            // A dark wet edge surrounds a broken band of pale deposits.
            half silt = smoothstep(.38h,.76h,shore) * (1-smoothstep(.77h,1.0h,shore));
            half3 body = lerp(_Deep.rgb * half3(.48,.59,1.14),_Shallow.rgb,.42h*shore+.18h*(1-depth));
            body *= (.80h+.43h*m.b) * (1-.43h*smoothstep(.8h,1.0h,shore));
            body += (silt*.18h+foam*.21h)*half3(.83,.75,.44);
            half3 sky = GlossyEnvironmentReflection(ray, .33h, 1.0h, true);
            sky = max(sky,lerp(half3(.41,.40,.33),half3(.14,.25,.40),saturate(ray.y*2.8h)));
            // Depth and distance to bank approximate the amount of open sky reflected.
            half openness = saturate((ray.y + .37h*depth - .46h*shore)*2.0h);
            half3 reflected = lerp(half3(.083,.068,.05),sky,openness);
            UNITY_BRANCH if (_RRMirrorBlend > .001)
            {
                float4 clipPos = mul(_RRMirrorVP, float4(i.world,1));
                float2 screen = clipPos.xy / max(.001,clipPos.w) * .5 + .5 + slope * .023;
                float2 edge = min(screen,1-screen);
                half weight = smoothstep(0,.046,min(edge.x,edge.y)) * step(.001,clipPos.w);
                half3 scene = SAMPLE_TEXTURE2D_LOD(_RRMirror,sampler_RRMirror,saturate(screen),0).rgb;
                reflected = lerp(reflected,scene,weight*_RRMirrorBlend);
            }
            half fresnel = .046h + .77h * Pow4(1-saturate(dot(view,n)));
            half glare = saturate(dot(ray,sun.direction));
            half3 shine = sun.color * (.08h*pow(glare,18.0h) + .89h*pow(glare,96.0h))*_Glint;
            half3 color = lerp(body * shadow,reflected,fresnel) + shine * shadow;
            return half4(MixFog(color,i.fog),1);
        }
        half4 depthFrag(Varyings i):SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            Name "Flow"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depthFrag
            #pragma target 3.5
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
    FallBack Off
}
