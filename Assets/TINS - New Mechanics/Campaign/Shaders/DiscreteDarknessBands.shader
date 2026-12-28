Shader "TINS/Campaign/Discrete Darkness Bands"
{
    Properties
    {
        _Color ("Darkness Color", Color) = (0,0,0,1)
        _Center ("Light Center", Vector) = (0,0,0,0)
        _LightRadius ("Illuminated Radius", Float) = 2
        _PenumbraWidth ("Penumbra Width", Float) = 2
        _PenumbraOpacity ("Penumbra Darkness", Range(0,1)) = 0.62
        [HideInInspector] _PenumbraSteps ("Count, first width, outer darkness", Vector) = (1,0.45,0.92,0)
        _BandSize ("Pixel Step", Float) = 0.0625
        _BorderNoise ("Edge Noise", Range(0,0.3)) = 0.15
        _BreathExpansion ("Breathing Expansion", Range(0,0.5)) = 0.18
        _BreathPeriod ("Breathing Period (seconds)", Float) = 4.6
        _PurificationWave ("Purification Wave", Vector) = (0,0,0,0)
        [HideInInspector] _FurnaceHit ("Furnace dimming", Float) = 0
        [NoScaleOffset] _TerrainTiles ("16 px Terrain Tiles", 2D) = "white" {}
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [HideInInspector] _VelariaShadowStrength ("Velaria shadow strength", Float) = 1
        [HideInInspector] _VelariaBounds ("Velaria map bounds", Vector) = (0,0,0,0)
        [HideInInspector] _VelariaProfile ("Velaria receiver", Vector) = (0,0,0,0)
        [HideInInspector] _VelariaRect ("Velaria sprite bounds", Vector) = (0,0,0,0)
        [HideInInspector][NoScaleOffset] _VelariaShadows ("Velaria shadows", 2D) = "black" {}
        [HideInInspector][NoScaleOffset] _VelariaActorShadows ("Velaria actor shadows", 2D) = "black" {}
        [HideInInspector][NoScaleOffset] _VelariaSurface ("Velaria normal and height", 2D) = "gray" {}
        [HideInInspector] _SceneSprite ("Scene Sprite", Float) = 0
        [HideInInspector] _FloorMapParams ("Player XY, Map, Scenery", Vector) = (0,0,0,0)
        [HideInInspector] _TerrainAtlasSize ("Terrain Atlas Size", Vector) = (112,64,0,0)
        [HideInInspector] _TerrainEnabled ("Terrain Enabled", Float) = 0
        [HideInInspector] _TerrainOnly ("Terrain Pass", Float) = 0
        [HideInInspector] _PurifiedRadius ("Purified Grass Radius", Float) = 0
        [HideInInspector][NoScaleOffset] _FlashTrail ("Flash Trail Times", 2D) = "black" {}
        [HideInInspector] _FlashTrailBounds ("Flash Trail Bounds and Time", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+500" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode"="Universal2D" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile USE_SHAPE_LIGHT_TYPE_0 __
            #pragma multi_compile USE_SHAPE_LIGHT_TYPE_1 __
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/LightingUtility.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightVariables.hlsl"

            half4 _Color;
            float4 _Center;
            float4 _FieldLights[8];
            int _FieldCount;
            float _LightRadius;
            float _PenumbraWidth;
            float _PenumbraOpacity;
            float4 _PenumbraSteps;
            float _BandSize;
            float _BorderNoise;
            float _BreathExpansion;
            float _BreathPeriod;
            float4 _PurificationWave;
            float _FurnaceHit;
            sampler2D _TerrainTiles;
            float4 _TerrainAtlasSize;
            sampler2D _MainTex;
            float _SceneSprite;
            float4 _FloorMapParams;
            float _TerrainEnabled;
            float _TerrainOnly;
            float _PurifiedRadius;
            sampler2D _FlashTrail;
            float4 _FlashTrailBounds;
            float4 _IceShadowMap;

            #include "VelariaLighting.hlsl"

            struct appdata { float3 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 world : TEXCOORD0; half2 lightingUV : TEXCOORD1; float2 uv : TEXCOORD2; half4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = TransformObjectToHClip(v.vertex);
                o.world = TransformObjectToWorld(v.vertex).xy;
                o.uv = v.uv;
                o.color = v.color;
                o.lightingUV = ComputeScreenPos(o.vertex / o.vertex.w).xy;
                return o;
            }

            float TrailAge(float2 world)
            {
                if (_FlashTrailBounds.w <= 0.0) return 1.0;
                float2 uv = (world - _FlashTrailBounds.xy) * _FlashTrailBounds.z;
                if (any(uv < 0.0) || any(uv >= 1.0)) return 1.0;
                float stamp = tex2D(_FlashTrail, uv).r;
                return stamp > 0.0 ? _FlashTrailBounds.w - stamp : 1.0;
            }

            half3 SampleTerrain(float2 world, float band, half3 art)
            {
                // Breu is opaque black. Only a real flash or its short-lived trail can reveal the map there.
                if (band == 3.0) return 0.0;
                half3 ground = 0.0;
                if (_FloorMapParams.z > 0.5)
                {
                    if (band <= 1.0) ground = art;
                    else ground = art * half3(0.27, 0.20, 0.46) + half3(0.009, 0.004, 0.027);
                }
                else
                {
                    // Each world unit is one 16×16 tile. All visible palettes share its variant.
                    float2 cell = floor(world);
                    float columns = _TerrainAtlasSize.x / 16.0;
                    float column = floor(frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453) * columns);
                    float2 texel = float2(column, 3.0 - band) * 16.0 + floor(frac(world) * 16.0);
                    ground = tex2D(_TerrainTiles, (texel + 0.5) / _TerrainAtlasSize.xy).rgb;
                }
                return ground;
            }

            half3 SampleFlashTerrain(float2 world, float band, half2 lightingUV, half flashStrength, half4 art, float darkness)
            {
                if (band == 3.0 && flashStrength <= 0.0 && _FlashTrailBounds.w <= 0.0)
                    return 0.0;

                half3 ground = SampleTerrain(world, band, art.rgb);
                // Tile maps repeat the same penumbra ink in both passes. Shade the
                // outer step before applying the flash trail so the two bands differ.
                if (_FloorMapParams.z < 0.5 && band == 2.0)
                {
                    float extraShade = saturate((darkness - _PenumbraOpacity) / max(0.001, 1.0 - _PenumbraOpacity));
                    ground *= 1.0 - extraShade * exp2(-flashStrength * 3.4);
                }

                // Velaria applies its own finite tree shadows after the flash trail.
                #if USE_SHAPE_LIGHT_TYPE_0
                    half3 irradiance = SAMPLE_TEXTURE2D(_ShapeLightTexture0, sampler_ShapeLightTexture0, lightingUV).rgb * _HDREmulationScale;
                    half3 exposure = saturate(irradiance * (_FloorMapParams.z > 0.5 && band <= 1.0 ? 1.7 : 1.1));
                    // Keep the face of an upright sprite legible in its own projected shadow.
                    half ambient = lerp(0.025, 0.44, art.a);
                    if (_VelariaBounds.z == 0) ground *= lerp(ambient, 1.0, exposure * exposure);
                #endif

                if (band == 3.0 && flashStrength > 0.0)
                    ground = SampleTerrain(world, 2.0, art.rgb) * saturate(flashStrength * 3.4);
                if (band == 0.0) return ground;
                float age = TrailAge(world);
                if (age >= 1.0) return ground;

                // Freshly lit terrain gives way to lighter purple before the original palette returns.
                half purified = 1.0 - smoothstep(0.22, 0.46, age);
                half linger = 1.0 - smoothstep(0.60, 1.0, age);
                half3 penumbra = band == 3.0 ? SampleTerrain(world, 2.0, art.rgb) : ground;
                return lerp(lerp(ground, penumbra, linger), SampleTerrain(world, 0.0, art.rgb), purified);
            }

            float HashCell(float2 cell)
            {
                float3 seed = frac(cell.xyx * 0.1031);
                seed += dot(seed, seed.yzx + 33.33);
                return frac((seed.x + seed.y) * seed.z);
            }

            float EdgeNoise(float2 pixel)
            {
                // Stable six-pixel clusters, with a little variation at each pixel.
                float2 patch = pixel / 6.0;
                float2 cell = floor(patch);
                float2 blend = smoothstep(0.0, 1.0, frac(patch));
                float bottom = lerp(HashCell(cell), HashCell(cell + float2(1, 0)), blend.x);
                float top = lerp(HashCell(cell + float2(0, 1)), HashCell(cell + float2(1, 1)), blend.x);
                return lerp(lerp(bottom, top, blend.y), HashCell(pixel), 0.24) * 2.0 - 1.0;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 art = 0.0;
                half opacity = 1.0;
                if (_SceneSprite > 0.5)
                {
                    // Scene view shows each placed sprite in full, even outside the gameplay light.
                    art = tex2D(_MainTex, i.uv) * i.color;
                    if (_TerrainEnabled < 0.5) return art;
                    // The city atlas uses translucent dark violet for baked contact
                    // shadows. Replace that ink only, preserving e.g. signal glows.
                    if (_VelariaBounds.z > 0 && _FloorMapParams.w > 0 && art.a < .99 &&
                        max(art.r, max(art.g, art.b)) < .045) discard;
                    opacity = art.a;
                    // Only reveal a player who is actually behind a large canopy or facade.
                    if (_VelariaProfile.x >= 3 && _FloorMapParams.y - .46 > _VelariaProfile.z)
                    {
                        float2 d = (i.world - _FloorMapParams.xy - float2(0, .25)) / float2(.85, 1.2);
                        opacity *= lerp(.32, 1, smoothstep(.65, 1.45, length(d)));
                    }
                    art.a *= _FloorMapParams.w;
                    clip(opacity - 0.001);
                }

                float stepSize = max(0.01, _BandSize);
                float2 pixel = floor(i.world / stepSize);
                float2 pixelCenter = (pixel + 0.5) * stepSize;
                float phase = _Time.y * (TWO_PI / max(0.1, _BreathPeriod));
                float breath = _BreathExpansion * (0.5 - 0.5 * cos(phase));
                float distanceFromEdge = length(pixelCenter - _Center.xy) - breath;
                float outerRadius = _LightRadius + _PenumbraWidth;
                float nearestEdge = min(abs(distanceFromEdge - _LightRadius), abs(distanceFromEdge - outerRadius));
                if (_PurifiedRadius > 0.0)
                    nearestEdge = min(nearestEdge, abs(distanceFromEdge - _PurifiedRadius));
                // Keep the same noisy, pixel-snapped edges on all the inner steps.
                float extraSteps = _PenumbraSteps.x - 1.0;
                float firstEdge = _LightRadius + _PenumbraWidth * _PenumbraSteps.y;
                float stepWidth = max(0.0001, (outerRadius - firstEdge) / max(extraSteps, 1.0));
                if (extraSteps > 0.0)
                {
                    float closest = clamp(round((distanceFromEdge - firstEdge) / stepWidth), 0.0, extraSteps - 1.0);
                    nearestEdge = min(nearestEdge, abs(distanceFromEdge - (firstEdge + closest * stepWidth)));
                }
                if (nearestEdge < _BorderNoise)
                    distanceFromEdge += EdgeNoise(pixel) * _BorderNoise;

                float band = _PurifiedRadius > 0.0 && distanceFromEdge < _PurifiedRadius ? 0.0 : 1.0;
                if (distanceFromEdge >= _LightRadius)
                    band = distanceFromEdge >= outerRadius ? 3.0 : 2.0;
                [unroll] for (int n = 0; n < 8; ++n)
                {
                    if (n >= _FieldCount) break;
                    float4 zone = _FieldLights[n];
                    float edge = length(pixelCenter - zone.xy) - breath;
                    if (abs(edge - zone.z) < _BorderNoise) edge += EdgeNoise(pixel) * _BorderNoise;
                    if (edge < zone.z) band = min(band, 1.0);
                    else if (edge < zone.z + zone.w) band = min(band, 2.0);
                }
                float darkness = _PenumbraOpacity;
                if (extraSteps > 0.0 && distanceFromEdge >= firstEdge)
                {
                    float index = 1.0 + floor((distanceFromEdge - firstEdge) / stepWidth);
                    darkness = lerp(darkness, _PenumbraSteps.z, saturate(index / extraSteps));
                }
                float alpha = band == 3.0 ? 1.0 : (band == 2.0 ? darkness : 0.0);
                // The Flash uses the renderer's Additive blend style. Its Light2D
                // buffer already includes the shadows from the scene's ShadowCaster2D components.
                half3 light = 0.0;
                #if USE_SHAPE_LIGHT_TYPE_1
                    light = SAMPLE_TEXTURE2D(_ShapeLightTexture1, sampler_ShapeLightTexture1, i.lightingUV).rgb * _HDREmulationScale;
                #endif
                half lightStrength = max(light.r, max(light.g, light.b));
                // Lift the existing darkness gradually as the light grows.
                alpha *= exp2(-lightStrength * 3.4);

                if (_TerrainOnly > 0.5)
                {
                    half3 ground = SampleFlashTerrain(i.world, band, i.lightingUV, lightStrength, art, darkness);
                    // The scene's penumbra has a black veil instead of a second copy of the map.
                    if (_SceneSprite > 0.5 && band == 2.0)
                        ground *= 1.0 + 1.5 * exp2(-lightStrength * 3.4);
                    if (_VelariaBounds.z > 0)
                        ground = VelariaLight(i.world, ground, _FloorMapParams.xy, light);
                    if (_IceShadowMap.z > 0)
                    {
                        float2 uv = (i.world - _IceShadowMap.xy) * _IceShadowMap.zw;
                        ground *= 1.0h - .68h * tex2D(_VelariaActorShadows, saturate(uv)).r;
                    }
                    // Trace the threshold in the actual, shadowed URP flash buffer.
                    half cone = smoothstep(.055h, .24h, lightStrength);
                    half rim = saturate(fwidth(cone) * 2.5h);
                    ground += half3(.28h, .75h, .68h) * (rim + .14h * cone);
                    // Compress the HDR peak so the beam reveals the surface instead of bleaching it.
                    half3 reflectedLight = light / (1.0 + 0.65 * lightStrength) * (0.035 + 0.48 * ground);
                    return half4(ground + reflectedLight, opacity);
                }

                half3 darknessColor = _Color.rgb;
                if (_TerrainEnabled > 0.5 && alpha > 0.0)
                {
                    if (_FloorMapParams.z < 0.5)
                        darknessColor = SampleFlashTerrain(i.world, band, i.lightingUV, lightStrength, art, darkness);
                    else if (band == 3.0)
                        alpha *= smoothstep(0.60, 1.0, TrailAge(i.world));
                }
                half4 overlay = half4(darknessColor, alpha * _Color.a);
                if (_FurnaceHit > 0.0 && band < 3.0)
                {
                    float falloff = saturate((distanceFromEdge - _LightRadius) / max(0.001, _PenumbraWidth));
                    half dip = _FurnaceHit * (1.0 - falloff);
                    overlay.rgb *= 1.0 - dip;
                    overlay.a = lerp(overlay.a, 1.0, dip);
                }

                if (_PurificationWave.z > 0.0)
                {
                    float waveDistance = floor(length(i.world - _Center.xy) / stepSize) * stepSize;
                    float fromWave = abs(waveDistance - _PurificationWave.x);
                    float ring = saturate(1.0 - fromWave / max(0.01, _PurificationWave.y));
                    float glow = waveDistance <= _PurificationWave.x ? 0.22 : 0.0;
                    if (ring > 0.0 || glow > 0.0)
                        overlay = half4(1.0, 0.83, 0.48, max(ring, glow) * _PurificationWave.z);
                }

                return overlay;
            }
            ENDHLSL
        }

        // Explicitly drawn into the floor mask, never by the 2D camera.
        Pass
        {
            Name "VelariaActorShadow"
            Tags { "LightMode"="VelariaActorShadow" }
            Blend One One
            BlendOp Max
            ColorMask R

            HLSLPROGRAM
            #pragma vertex ProjectActor
            #pragma fragment ShadowAlpha
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            sampler2D _MainTex;
            float4 _VelariaActorMap;
            float4 _VelariaCast; // foot XY, displacement per unit of height ZW
            float _VelariaCastStrength;

            struct ShadowVertex
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float elevation : TEXCOORD1;
            };

            ShadowVertex ProjectActor(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                ShadowVertex o;
                float3 vertex = UnityFlipSprite(positionOS, unity_SpriteProps.xy);
                float2 delta = TransformObjectToWorld(vertex).xy - _VelariaCast.xy;
                float2 lateral = normalize(float2(_VelariaCast.w, -_VelariaCast.z));
                float2 world = _VelariaCast.xy + lateral * delta.x * .92 + _VelariaCast.zw * delta.y;
                float2 map = (world - _VelariaActorMap.xy) * _VelariaActorMap.zw;
                o.positionCS = float4(map * 2 - 1, 0, 1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.positionCS.y = -o.positionCS.y;
                #endif
                o.uv = uv;
                o.elevation = delta.y;
                return o;
            }

            half4 ShadowAlpha(ShadowVertex i) : SV_Target
            {
                clip(i.elevation + .06);
                half alpha = tex2D(_MainTex, i.uv).a;
                half fade = i.elevation < 1.05 ? 1 : (i.elevation < 1.3 ? .85 : .68);
                return half4(alpha * _VelariaCastStrength * fade, 0, 0, 1);
            }
            ENDHLSL
        }
    }
}
