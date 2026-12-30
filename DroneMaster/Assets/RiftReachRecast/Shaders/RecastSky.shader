Shader "Rift Reach Recast/Dust Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (.90,.85,.80,1)
        _Zenith ("Zenith", Color) = (.40,.615,.815,1)
        _Warm ("Distant light", Color) = (1,.794,.453,1)
        _SunDirection ("Solar direction", Vector) = (-.63,.50,.625,0)
        _Haze ("Haze", Range(0,1)) = .33
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            half4 _Horizon, _Zenith, _Warm;
            float4 _SunDirection;
            half _Haze;

            struct Vertex { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Vertex vert(appdata_base v)
            {
                Vertex o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Vertex,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }
            float hash21(float2 xy)
            {
                float3 p = frac(float3(xy.xyx) * float3(.1031,.1030,.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }
            float smoothNoise(float2 p)
            {
                float2 b = floor(p), u = frac(p);
                u = u*u*(3.0-2.0*u);
                return lerp(lerp(hash21(b), hash21(b+float2(1,0)),u.x),
                            lerp(hash21(b+float2(0,1)),hash21(b+1.0),u.x),u.y);
            }
            half4 frag(Vertex i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = saturate(d.y);
                float2 p = 1.6*d.xz/(.12+h);
                float cloud = 0.0;
                float weight = .535;
                [unroll] for (int k=0;k<4;k++)
                {
                    cloud += weight*smoothNoise(p);
                    p = float2(1.82*p.x+.92*p.y, -.92*p.x+1.82*p.y) + 6.01;
                    weight *= .478;
                }
                float shape = smoothstep(.23,.79,cloud);
                float3 sky = lerp(_Horizon.rgb,_Zenith.rgb,smoothstep(0,.34,h));
                float3 dust = lerp(sky,lerp(sky*.48,_Horizon.rgb*1.31,shape),
                                   _Haze*smoothstep(.012,.225,h));
                float solar = saturate(dot(d,normalize(_SunDirection.xyz)));
                float halo = pow(solar,28.0)*.51+pow(solar,200.0)*1.1;
                dust += _Warm.rgb * halo * (.38+.93*shape) * smoothstep(.018,.15,h);
                return half4(dust,1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
