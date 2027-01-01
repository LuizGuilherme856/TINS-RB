Shader "TINS/Zoomable Bitmap"
{
    Properties
    {
        _MainTex ("Font Atlas", 2D) = "white" {}
        _FaceColor ("Text Color", Color) = (1,1,1,1)
        _ClipRect ("Clip Rect", Vector) = (-32767,-32767,32767,32767)
        _StencilComp ("Comparison", Float) = 8
        _Stencil ("ID", Float) = 0
        _StencilOp ("Operation", Float) = 0
        _StencilWriteMask ("Write Mask", Float) = 255
        _StencilReadMask ("Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        _CullMode ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull [_CullMode] ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _ClipRect;
            fixed4 _FaceColor;
            int _UIVertexColorAlwaysGammaSpace;
            struct Glyph
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
                fixed4 color : COLOR;
            };

            Glyph vert(appdata_full v)
            {
                Glyph o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.local = v.vertex.xy;
                if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace())
                    v.color.rgb = UIGammaToLinear(v.color.rgb);
                o.color = v.color * _FaceColor;
                return o;
            }

            fixed4 frag(Glyph i) : SV_Target
            {
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                float2 footprint = (abs(dx) + abs(dy)) * _MainTex_TexelSize.zw;
                half ink = tex2D(_MainTex, i.uv).a;
                // At overview zoom a screen pixel spans multiple texels. Count coverage
                // inside that pixel so one-texel strokes don't disappear between samples.
                UNITY_BRANCH if (max(footprint.x, footprint.y) > 1.001)
                {
                    half sum = 0;
                    [unroll] for (int y = -1; y <= 1; ++y)
                        [unroll] for (int x = -1; x <= 1; ++x)
                            sum += tex2Dlod(_MainTex, float4(i.uv + (x * dx + y * dy) / 3.0, 0, 0)).a;
                    ink = saturate(sum * (1.3h / 9.0h));
                }
                #ifdef UNITY_UI_CLIP_RECT
                    ink *= UnityGet2DClipping(i.local, _ClipRect);
                #endif
                fixed4 col = fixed4(i.color.rgb, ink * i.color.a);
                #ifdef UNITY_UI_ALPHACLIP
                    clip(col.a - 0.001);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
