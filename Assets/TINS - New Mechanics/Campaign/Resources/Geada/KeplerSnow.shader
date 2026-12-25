Shader "TINS/Campaign/Kepler Snow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Map", 2D) = "white" {}
        [HideInInspector] _Flow ("Direction, travel, density", Vector) = (1,0,0,0)
        [HideInInspector] _Focus ("Player, gust, seconds", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+501" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Flow;
            float4 _Shelter;
            float4 _Focus;
            CBUFFER_END

            struct Output { float4 position : SV_POSITION; float2 world : TEXCOORD0; };
            Output vert(float3 vertex : POSITION)
            {
                Output o;
                o.position = TransformObjectToHClip(vertex);
                o.world = TransformObjectToWorld(vertex).xy;
                return o;
            }

            float2 randomPair(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(.1031, .1030, .0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.xx + p.yz) * p.zy);
            }

            float mist(float2 p)
            {
                float2 cell = floor(p);
                float2 w = smoothstep(0.0, 1.0, frac(p));
                return lerp(lerp(randomPair(cell).x, randomPair(cell + float2(1,0)).x, w.x),
                            lerp(randomPair(cell + float2(0,1)).x, randomPair(cell + 1.0).x, w.x), w.y);
            }

            // Each cell has a short, bright flake head with a tapering tail along the wind.
            float flake(float2 pixel, float cellSize, float lengthPx, float widthPx)
            {
                float2 cell = floor(pixel / cellSize);
                float2 rnd = randomPair(cell);
                float2 pos = pixel - (cell + float2(.54, .12) + rnd * float2(.39, .76)) * cellSize;
                float along = -pos.x / lengthPx;
                float inside = step(-.7, pos.x + lengthPx) * step(pos.x, .6) * step(abs(pos.y), widthPx);
                return inside * saturate(1.0 - .85 * along) * (.5 + .5 * rnd.y);
            }

            half4 frag(Output i) : SV_Target
            {
                // Sample on the map's 16 pixels per unit grid, independent of screen resolution.
                float2 world = (floor(i.world * 16.0) + .5) / 16.0;
                float2 dir = _Flow.xy;
                float2 uv = float2(dot(world, dir), dot(world, float2(-dir.y,dir.x)));
                float travel = _Flow.z;
                float wind = _Focus.z;
                float2 sheet = uv - float2(travel * .36, _Focus.w * .12);
                float broad = mist(sheet * float2(.12, .4));
                float fine = mist((uv - float2(travel * .73,0)) * float2(.32,1.7));
                float layers = floor((broad * .72 + fine * .28) * 7.0) / 7.0;
                float2 offset = world - _Focus.xy;
                float outer = smoothstep(4.0, 99.0, dot(offset, offset));
                float fog = (.30 + .56 * layers) * lerp(.20, 1.0, outer);
                float farSnow = flake((uv - float2(travel * .65, 0)) * 16.0, 14.0, 1.2 + 4.0 * wind, .56);
                float nearSnow = flake((uv - float2(travel, _Focus.w * .36)) * 16.0, 30.0, 2.0 + 12.0 * wind, .92);
                float snow = max(farSnow * .76, nearSnow) * lerp(.54, 1.0, outer);
                float3 haze = lerp(float3(.38,.56,.78), float3(.74,.86,.97), layers);
                float d = distance(world, _Shelter.xy);
                half light = d < _Shelter.z ? 1.0h : d < lerp(_Shelter.z, _Shelter.w, .5) ? .36h : d < _Shelter.w - .4 ? .12h : 0.0h;
                return half4(lerp(haze, float3(.93,.98,1), snow), _Flow.w * light * saturate(fog + snow));
            }
            ENDHLSL
        }
    }
}