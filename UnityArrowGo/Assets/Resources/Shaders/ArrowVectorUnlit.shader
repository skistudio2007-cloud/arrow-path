Shader "ArrowGo/VectorUnlit"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _DashScale ("Dash Scale", Float) = 0.0
        _DashDuty ("Dash Duty", Float) = 0.55
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            fixed4 _Color;
            float _DashScale;
            float _DashDuty;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float edge = abs(i.uv.y);
                // Clamp derivative so dense 24x24/26x26 shafts (~2-3px wide) keep a 100% solid opaque core
                float fw = clamp(fwidth(edge), 0.012, 0.30);
                float alphaEdge = 1.0 - smoothstep(1.0 - fw * 0.85, 1.0 + fw * 0.25, edge);

                float dashAlpha = 1.0;
                if (_DashScale > 0.001)
                {
                    float phase = frac(i.uv.x * _DashScale);
                    float dfw = clamp(fwidth(i.uv.x * _DashScale), 0.01, 0.22);
                    dashAlpha = (1.0 - smoothstep(_DashDuty - dfw, _DashDuty + dfw, phase)) * smoothstep(0.0, dfw, phase);
                }

                fixed4 col = i.color;
                col.a *= saturate(alphaEdge * dashAlpha);
                return col;
            }
            ENDCG
        }
    }
}
