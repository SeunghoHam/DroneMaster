Shader "Rift Outpost/Drifting Mist"
{
    Properties
    {
        [MainTexture] _MainTex("Plume (RGBA)", 2D) = "white" {}
        [MainColor] _Color("Tint and opacity", Color) = (1, 0.95, 0.58, 0.52)
        _Drift("Wind", Range(0, 1)) = 0.55
        _Speed("Speed", Range(0, 2)) = 0.65
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            half4 _Color;
            float _Drift, _Speed;
            struct Input
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 uvPhase : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Input v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 origin = mul(unity_ObjectToWorld, float4(0,0,0,1)).xyz;
                float phase = _Time.y * _Speed + dot(origin, float3(.173,.11,.207));
                float h = saturate(v.vertex.y * .052);
                v.vertex.xz += _Drift * h * float2(1.15 * sin(phase + h * 2), .72 * cos(.77 * phase + h));
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uvPhase = float3(TRANSFORM_TEX(v.uv, _MainTex), phase);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uvPhase.xy;
                float pulse = sin(i.uvPhase.z - uv.y * 5.5 + uv.x * 2.0);
                uv.x += .03 * _Drift * pulse;
                uv.y += .02 * _Drift * cos(i.uvPhase.z - uv.x * 7.0);
                half4 col = tex2D(_MainTex, saturate(uv)) * _Color;
                col.a *= .94 + .06 * pulse;
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
    FallBack Off
}
