Shader "TINS/Kepler Laser"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Gain ("Bloom", Range(0, 3)) = 1
        _Radiance ("Linear radiance", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One One
        ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
                half4 tint : COLOR;
            };
            sampler2D _MainTex;
            float4 _ClipRect;
            half _Gain;
            half4 _Radiance;

            Varyings vert(appdata_full input)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(input.vertex);
                o.local = input.vertex.xy;
                o.uv = input.texcoord.xy;
                o.tint = input.color;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 pixel = tex2D(_MainTex, input.uv) * input.tint;
                // The preview's falloff was authored as additive brightness in sRGB.
                // In a linear canvas, straight alpha makes the outer glow too opaque.
                #ifndef UNITY_COLORSPACE_GAMMA
                pixel.a *= pixel.a;
                pixel.rgb *= _Radiance.rgb;
                #endif
                #ifdef UNITY_UI_CLIP_RECT
                pixel.a *= UnityGet2DClipping(input.local, _ClipRect);
                #endif
                pixel.rgb *= pixel.a * _Gain;
                return pixel;
            }
            ENDCG
        }
    }
}
