Shader "TINS/Vigilia"
{
    Properties
    {
        [PerRendererData] _MainTex ("Tiles", 2D) = "white" {}
        _FrameMap ("Frame map", 2D) = "black" {}
        _Frame ("Frame", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex, _FrameMap;
            float4 _MainTex_TexelSize;
            float _Frame;

            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            Varyings vert(float4 vertex : POSITION, float2 uv : TEXCOORD0, fixed4 color : COLOR)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.uv = float2(uv.x, 1.0 - uv.y);
                o.color = color;
                return o;
            }

            fixed4 frag(Varyings i) : SV_Target
            {
                // Each of the 10 x 20 maps stores a 24-bit little-endian tile index per 12 x 12 block.
                float2 pixel = floor(clamp(i.uv * float2(1536,864), 0, float2(1535,863)));
                float2 block = floor(pixel / 12.0);
                float row = floor(_Frame / 10.0);
                float2 origin = float2(_Frame - 10.0 * row, row) * float2(128,72);
                float2 mapUV = (origin + block + 0.5) / float2(1280,1440);
                mapUV.y = 1.0 - mapUV.y;
                float3 bytes = floor(tex2D(_FrameMap, mapUV).rgb * 255.0 + 0.5);
                float index = dot(bytes, float3(1,256,65536));
                float ty = floor(index / 341.0);
                float2 tile = float2(index - 341.0 * ty, ty);
                float2 uv = ((tile - block) * 12.0 + pixel + 0.5) * _MainTex_TexelSize.xy;
                uv.y = 1.0 - uv.y;
                return tex2D(_MainTex, uv) * i.color;
            }
            ENDCG
        }
    }
}
