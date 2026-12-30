Shader "Rift Reach Recast/Drift"
{
    Properties
    {
        [MainTexture] _MainTex("Plume (RGBA)", 2D) = "white" {}
        [MainColor] _Color("Tint and opacity", Color) = (1, 0.95, 0.58, 0.52)
        _Wind("Wind", Range(0, 1)) = 0.55
        _Speed("Speed", Range(0, 2)) = 0.65
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGB
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _Wind, _Speed;
            CBUFFER_END
            struct Attributes
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 uvPhase : TEXCOORD0;
                float3 world : TEXCOORD1;
                half fog : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 origin = TransformObjectToWorld(float3(0,0,0));
                float phase = _Time.y * _Speed + dot(origin, float3(.173,.11,.207));
                float h = saturate(v.vertex.y * .052);
                v.vertex.xz += _Wind * h * float2(1.28 * sin(phase + h * 2), .86 * cos(.77 * phase + h));
                o.world = TransformObjectToWorld(v.vertex.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.uvPhase = float3(TRANSFORM_TEX(v.uv, _MainTex), phase);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uvPhase.xy;
                float2 edge = min(uv,1-uv);
                float feather = smoothstep(0,.13,min(edge.x,edge.y));
                float pulse = sin(i.uvPhase.z - uv.y * 5.5 + uv.x * 2.0);
                uv.x += .044 * _Wind * pulse;
                uv.y += .024 * _Wind * cos(i.uvPhase.z - uv.x * 7.0);
                half4 col = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,saturate(uv)) * _Color;
                float3 toEye = GetCameraPositionWS() - i.world;
                float distanceWS = max(.01,length(toEye));
                half3 direction = toEye / distanceWS;
                float3 surface = cross(ddx(i.world),ddy(i.world));
                half angle = abs(dot(surface * rsqrt(max(dot(surface,surface),1e-14)),direction));
                // Two-sided crossed cards lose their hard rims edge-on, never the whole distant plume.
                half visible = lerp(.14h,1.0h,smoothstep(.015h,.34h,angle));
                col.a *= feather * visible * (.93 + .07 * pulse);
                col.a *= smoothstep(.8,5.8,distanceWS) * (1-.50*smoothstep(350,980,distanceWS));
                Light sun = GetMainLight();
                half through = pow(saturate(dot(-direction,sun.direction)),4.0h);
                col.rgb *= .96h + .16h * through * sun.color;
                return half4(MixFog(col.rgb,i.fog),col.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
