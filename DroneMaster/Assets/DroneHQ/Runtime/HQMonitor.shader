Shader "DroneHQ/Monitor"
{
    Properties
    {
        [MainTexture] _MainTex ("Video", 2D) = "white" {}
        [MainColor] _Color ("Tint", Color) = (0.035, 0.09, 0.14, 1)
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Cull Back
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct Input
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            sampler2D _MainTex;
            half4 _Color;
            Varyings vert(Input input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(input.vertex);
                o.uv = input.uv;
                return o;
            }
            half4 frag(Varyings input) : SV_Target
            {
                half3 rgb = tex2D(_MainTex, input.uv).rgb * _Color.rgb;
                return half4(rgb, 1);
            }
            ENDCG
        }
    }
}
