Shader "TINS/Boss Pixel Title"
{
    Properties
    {
        _MainTex ("Font atlas", 2D) = "white" {}
        _Padding ("Glyph padding", Float) = 4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }

            // Sample TMP's localized glyphs at the centers of the same pixels as the portrait.
            fixed4 frag(v2f i) : SV_Target
            {
                float unit = min(_ScreenParams.x / 640.0, _ScreenParams.y / 360.0);
                float2 offset = (0.5 - frac((i.pos.xy - 0.5 * _ScreenParams.xy) / unit)) * unit;
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                float2 uv = i.uv + dx * offset.x + dy * offset.y;
                #if UNITY_UV_STARTS_AT_TOP
                    dy = -dy;
                #endif
                float face = tex2D(_MainTex, uv).a;
                float shadow = tex2D(_MainTex, uv + dy * unit * 2.0).a;
                clip(max(face,shadow) - 0.37);
                fixed3 ink = i.color.rgb;
                if (face < 0.5) ink *= shadow >= 0.5 ? fixed3(0.21,0.066,0.1) : fixed3(0.005,0.003,0.009);
                return fixed4(ink, i.color.a);
            }
            ENDCG
        }
    }
}
