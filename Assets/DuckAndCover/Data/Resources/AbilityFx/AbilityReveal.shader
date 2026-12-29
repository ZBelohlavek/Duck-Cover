// A marked enemy behind cover: a clear body with a bright rim, drawn only where something stands in front of it.
Shader "DuckAndCover/AbilityReveal"
{
    Properties
    {
        _Rim ("Rim", Color) = (0.62, 0.93, 1, 0.95)
        _Inside ("Inside", Color) = (0.45, 0.62, 1, 0.16)
        // The whole body is tested as if it stood this much nearer the eye than its middle, so it is never hidden by itself.
        _Nearer ("Nearer (m)", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Greater
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Rim;
            half4 _Inside;
            float _Nearer;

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
                float3 view = UnityObjectToViewPos(v.vertex);
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1));
                float3 near = view;
                near.z = min(UnityObjectToViewPos(float3(0, 0, 0)).z + _Nearer, -0.05);
                float4 nearPos = mul(UNITY_MATRIX_P, float4(near, 1));
                o.pos.z = nearPos.z / nearPos.w * o.pos.w;
                o.normal = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
                o.toEye = -view;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half facing = saturate(dot(normalize(i.normal), normalize(i.toEye)));
                half rim = smoothstep(0.55, 0.95, 1 - facing);
                return lerp(_Inside, _Rim, rim);
            }
            ENDCG
        }
    }
}
