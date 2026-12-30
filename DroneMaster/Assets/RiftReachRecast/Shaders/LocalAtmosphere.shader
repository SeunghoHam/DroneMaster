Shader "Rift Reach Recast/Local Atmosphere"
{
    Properties
    {
        [NoScaleOffset] _Plume("Density",2D)="white"{}
        [HideInInspector] _Cull("Cull",Int)=1
        [HideInInspector] _ZTest("Depth",Int)=8
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-2" "RenderType"="Transparent" "DisableBatching"="True" }
        ZWrite Off
        ZTest [_ZTest]
        Cull [_Cull]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGB
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ RR_DUST
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Plume); SAMPLER(sampler_Plume);
            struct A { float3 position:POSITION; half4 tint:COLOR; float2 uv:TEXCOORD0; };
            struct V { float4 clip:SV_POSITION; float3 world:TEXCOORD0; half4 tint:COLOR; float2 uv:TEXCOORD1; };
            V vert(A i)
            {
                V o;
                o.world = TransformObjectToWorld(i.position);
                o.clip = TransformWorldToHClip(o.world);
                o.tint = i.tint;
                o.uv = i.uv;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                #ifdef RR_DUST
                    half opacity = SAMPLE_TEXTURE2D(_Plume,sampler_Plume,i.uv).a;
                    float2 rim = min(i.uv,1-i.uv);
                    opacity *= smoothstep(0,.18,min(rim.x,rim.y));
                    return half4(i.tint.rgb,opacity*i.tint.a);
                #else
                    // Integrate only the camera ray segment inside an oriented ellipsoid,
                    // clipping against opaque depth. No history buffer or full-screen pass.
                    float3 dir = normalize(i.world-GetCameraPositionWS());
                    float3 a = TransformWorldToObject(GetCameraPositionWS());
                    float3 b = mul((float3x3)unity_WorldToObject,dir);
                    float inv = rcp(max(.0000001,dot(b,b)));
                    float center = -dot(a,b)*inv;
                    float disc = center*center-(dot(a,a)-1)*inv;
                    clip(disc);
                    float depth = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.clip)),_ZBufferParams);
                    float limit = depth/max(.01,dot(-UNITY_MATRIX_V[2].xyz,dir));
                    float first = max(0,center-sqrt(disc));
                    float last = min(limit,center+sqrt(disc));
                    clip(last-first);
                    float ds = (last-first)*.2;
                    half density = 0;
                    [unroll] for(int n=0;n<5;n++)
                    {
                        float3 p = a+b*(first+(n+.5)*ds);
                        half profile = saturate(1-dot(p,p));
                        float2 uv = .5+.34*p.xz+float2(.05*sin(.17*_Time.y),.11*p.y);
                        half noise = SAMPLE_TEXTURE2D_LOD(_Plume,sampler_Plume,uv,3).a;
                        density += profile*profile*(.42h+.58h*noise);
                    }
                    Light sun = GetMainLight();
                    half scatter = .42h+.58h*pow(saturate(dot(dir,sun.direction)),3.0h);
                    half strength = min(.17h,(1-exp2(-.019h*density*ds))*scatter);
                    return half4(half3(.86h,.79h,.66h)*min(sun.color,1.2h),strength);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
