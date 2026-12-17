// Soft scrolling fog for card meshes placed around the village.
Shader "Lanternfall/Fog Card"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 1, 1, 0.5)
        _MainTex ("Noise", 2D) = "white" {}
        _Density ("Density", Range(0, 1)) = 0.5
        _ScrollSpeed ("Scroll Speed", Vector) = (0.05, 0, 0, 0)
        [Toggle(_SOFT_EDGES)] _SoftEdges ("Soft Edges", Float) = 0
        [HideInInspector] _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SOFT_EDGES
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Density;
            float4 _ScrollSpeed;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 raw : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex) + _ScrollSpeed.xy * _Time.y;
                o.raw = v.texcoord.xy;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = _Color;
                c.a *= tex2D(_MainTex, i.uv).r * _Density;
                #if _SOFT_EDGES
                float2 e = min(i.raw, 1 - i.raw);
                c.a *= saturate(min(e.x, e.y) * 4);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
