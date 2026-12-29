// A bright rim over a body, faint inside: a buff's glow, or on its own a teammate's cloaked body.
Shader "DuckAndCover/AbilitySheen"
{
    Properties
    {
        // One pixel, the rim's colour.
        _MainTex ("Rim", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+4" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 toEye : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
                o.toEye = -UnityObjectToViewPos(v.vertex);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half facing = saturate(dot(normalize(i.normal), normalize(i.toEye)));
                half rim = smoothstep(0.45, 0.95, 1 - facing);
                half3 color = tex2D(_MainTex, half2(0.5, 0.5)).rgb;
                return half4(lerp(color, half3(1, 1, 1), rim * rim * 0.35), lerp(0.10, 0.95, rim));
            }
            ENDCG
        }
    }
}
