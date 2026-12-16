#ifndef TINS_VELARIA_LIGHTING
#define TINS_VELARIA_LIGHTING

float4 _VelariaBounds; // world min.xy, inverse size.zw. Zero outside Velaria.
float4 _VelariaProfile; // receiver tier, facing (+/-1 for normal maps), feet Y, relief scale
float4 _VelariaRect; // sprite min.xy, inverse size.zw
sampler2D _VelariaShadows;
sampler2D _VelariaActorShadows;
sampler2D _VelariaSurface;

half SceneryVisibility(float2 world, float2 player)
{
    return smoothstep(1.15, 4.25, distance(world, player));
}

half3 VelariaLight(float2 world, half3 albedo, float2 player, inout half3 flash)
{
    // World units above the road, independent of the expanding light radius.
    const float sphereHeight = 3.2;
    float tier = _VelariaProfile.x;
    float2 ground = world;
    half height = 0;
    half direct = 1;
    half rim = 0;
    if (tier > 0)
    {
        float2 uv = saturate((world - _VelariaRect.xy) * _VelariaRect.zw);
        float facing = _VelariaProfile.y;
        if (facing != 0)
        {
            if (facing < 0) uv.x = 1 - uv.x;
            half4 surface = tex2D(_VelariaSurface, uv);
            half3 normal = surface.rgb * 2 - 1;
            normal.x *= facing;
            height = surface.a;
            float elevation = height * _VelariaProfile.w;
            ground.y -= elevation;
            float3 toSphere = normalize(float3(_Center.xy - ground, sphereHeight - elevation));
            float3 toFlash = normalize(float3(player - ground, 1.6 - elevation));
            half incidence = saturate(dot(normal, toSphere));
            if (tier == 4)
            {
                direct = incidence;
                // Only the two outward bevel pixels carry a horizontal normal.
                // A back-facing edge or horizontal roof gets no highlight.
                rim = step(.99h, abs(normal.x)) * incidence;
            }
            else
            {
                // Softer sky fill on curved hoods and bin lids.
                direct = saturate(1.18h * incidence + .10h + .27h * saturate(normal.z));
            }
            flash *= .78h + .62h * saturate(dot(normal, toFlash));
        }
        else
        {
            height = uv.y;
            ground.y = _VelariaProfile.z;
        }
    }

    float2 uvShadow = (ground - _VelariaBounds.xy) * _VelariaBounds.zw;
    half4 shadows = tex2D(_VelariaShadows, saturate(uvShadow));
    if (any(uvShadow < 0) || any(uvShadow > 1)) shadows = 0;
    // R = contact and low props, G = cars/signals, B = trees, A = buildings.
    // Each projected volume loses height towards its tip.
    // Small props fade away near the player. Their contact marks should
    // follow that fade instead of remaining as detached spots on the road.
    half shadow = tier == 0 ? shadows.r * SceneryVisibility(world, player) : 0;
    // Actors receive no proximity fade and cast only onto the road.
    if (tier == 0 && all(uvShadow >= 0) && all(uvShadow <= 1))
        shadow = max(shadow, tex2D(_VelariaActorShadows, uvShadow).r);
    if (tier < 2) shadow = max(shadow, shadows.g - height * .16h);
    if (tier < 3) shadow = max(shadow, shadows.b - height * .18h);
    if (tier < 4) shadow = max(shadow, shadows.a - height * .22h);

    // Shadows attenuate direct light. A dim, cool sky keeps detail in
    // unlit walls without painting over the black outside the playable area.
    half luminance = dot(albedo, half3(.2126, .7152, .0722));
    half3 ambient = lerp(albedo, luminance.xxx, .32h) * half3(.18h, .16h, .36h);
    half3 lit = albedo * half3(1.035h, 1, .955h);
    half visibility = 1 - saturate(shadow * 1.28h);
    visibility *= visibility;
    half3 color = lerp(ambient, lit, direct * visibility);
    color += sqrt(max(albedo, 0)) * half3(.88h, .68h, .40h) * (rim * visibility);
    float2 offset = (world - _Center.xy) / max(_LightRadius, 1.0);
    half exposure = lerp(.90h, .75h, saturate(dot(offset, offset)));
    return color * exposure;
}
#endif
