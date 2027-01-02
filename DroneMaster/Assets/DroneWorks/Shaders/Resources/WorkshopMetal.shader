Shader "DroneMaster/WorkshopMetal"
{
    Properties { _MainTex("Surface", 2D) = "white" {} _Color("Finish", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _Color;
            float _Focus, _Plan;
            struct Varyings { float4 pos: SV_POSITION; float3 n:TEXCOORD0; float2 uv:TEXCOORD1; };
            Varyings vert(float3 pos:POSITION, float3 normal:NORMAL, float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.pos=TransformObjectToHClip(pos);
                o.n=TransformWorldToViewDir(TransformObjectToWorldNormal(normal));
                o.uv=uv;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.n);
                float3 key=normalize(float3(-.46,.85,.62));
                float f=pow(1-saturate(n.z),3);
                float3 mint=float3(.12,.94,.65);
                float3 base=_Color.rgb*SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                float3 col=base*(.44+1.32*saturate(dot(key,n)));
                col+=float3(.58,.78,1)*(.12*pow(saturate(n.y),5)+.58*f);
                col+=.74*pow(saturate(dot(n,normalize(key+float3(0,0,1)))),38);
                col+=float3(.42,.23,.085)*pow(saturate(dot(n,normalize(float3(1,.2,.14)))),9);
                if (_Plan > .5)
                {
                    float2 grid = abs(frac(i.pos.xy / 28 + .5) - .5) * 28;
                    float gridLine = 1 - smoothstep(.25, 1, min(grid.x,grid.y));
                    float edge = saturate(length(fwidth(n)) * 1.8 + f);
                    float3 ink = lerp(float3(.51,.76,.94), mint, saturate(_Focus));
                    float3 plan = ink * (.26 + .13 * gridLine + .53 * edge + .14 * abs(n.y));
                    #if !defined(UNITY_COLORSPACE_GAMMA)
                        plan = SRGBToLinear(plan);
                    #endif
                    return half4(plan,1);
                }
                col*=1+.58*min(0,_Focus);
                col+=max(0,_Focus)*mint*(.08+.58*f);
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}

