#ifndef DIVE_WATER_INCLUDED
#define DIVE_WATER_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Fournis par UnderwaterEnvironment. La surface de l'eau est à y = 0.
TEXTURE2D(_DiveCausticTex); SAMPLER(sampler_DiveCausticTex);
float4 _DiveWater;    // rgb = couleur de l'eau, w = turbidité
float4 _DiveSunDir;
float4 _DiveLampPos;  // w = allumée
float4 _DiveLampDir;
// Profondeur des yeux, envoyée par le script : dans le casque, la passe du ciel ne connaît pas la position de la caméra.
float _DiveEyeDepth;
// Ombre autour des yeux (0 = pleine eau, 1 = fond de grotte), envoyée par le script : assombrit l'équipement et les particules proches.
float _DiveEyeShadow;

// Lumière du jour restante à une profondeur : le rouge disparaît d'abord.
half3 DiveDaylight(float depth)
{
    return exp(-max(depth, 0.0) * float3(0.090, 0.032, 0.021));
}

// Couleur de l'eau dans une direction. Le fond et le brouillard partagent cette fonction : aucune couture.
half3 DiveWaterColor(float3 viewDir)
{
    float d = max(0.0, _DiveEyeDepth + 3.0 - viewDir.y * 11.0);
    float3 c = _DiveWater.rgb * exp(-d * float3(0.13, 0.046, 0.027));
    // Le lointain se perd dans une brume sombre ; la direction de la surface reste claire,
    // et vers le bas la brume reprend un peu de la lumière renvoyée par le sable.
    float up = saturate(viewDir.y * 0.8 + 0.16);
    float down = saturate(-viewDir.y * 2.2 + 0.12);
    c *= 0.17 + 0.83 * up * up * (3.0 - 2.0 * up) + 0.42 * down;
    // Volutes lentes : la brume n'est jamais un aplat uniforme.
    float t = _Time.y * 0.06;
    float wisp = sin(viewDir.x * 5.3 + t * 1.3 + 2.1 * sin(viewDir.z * 3.1 - t)) * sin(viewDir.z * 4.7 - t * 0.9 + 1.8 * sin(viewDir.y * 5.0 + viewDir.x * 2.0 + t));
    c *= 1.0 + 0.34 * wisp * (1.0 - abs(viewDir.y));
    float sun = saturate(dot(viewDir, _DiveSunDir.xyz));
    return c * (1.0 + 0.9 * sun * sun * sun);
}

// inScatter : la lumière que l'eau renvoie vers l'œil ; dans une grotte, cette eau-là est dans le noir aussi.
half3 DiveApplyWaterLit(half3 color, float3 positionWS, half inScatter)
{
    float3 ray = positionWS - _WorldSpaceCameraPos;
    float dist = length(ray);
    // Nappes plus ou moins denses : les objets disparaissent à des distances différentes.
    float t = _Time.y * 0.05;
    float patch = sin(positionWS.x * 0.16 + t + 1.5 * sin(positionWS.z * 0.07)) * sin(positionWS.z * 0.13 - t * 1.2 + positionWS.y * 0.11);
    dist *= 1.0 + 0.30 * patch;
    // Le terme en distance² laisse voir net de près, puis efface tout avant la limite d'affichage.
    float3 through = exp(-dist * (_DiveWater.w * float3(0.135, 0.070, 0.062) + dist * 0.0042));
    return color * through + DiveWaterColor(normalize(ray)) * (1.0 - through) * inScatter;
}

half3 DiveApplyWater(half3 color, float3 positionWS)
{
    return DiveApplyWaterLit(color, positionWS, 1.0);
}

half DiveCaustics(float3 positionWS)
{
    float2 uv = positionWS.xz + _DiveSunDir.xz * -positionWS.y * 0.6;
    float t = _Time.y;
    half a = SAMPLE_TEXTURE2D(_DiveCausticTex, sampler_DiveCausticTex, uv * 0.21 + t * float2(0.021, 0.013)).r;
    half b = SAMPLE_TEXTURE2D(_DiveCausticTex, sampler_DiveCausticTex, uv * 0.27 - t * float2(0.016, 0.022)).r;
    return min(a, b);
}

// La lampe ravive les vraies couleurs de près.
half3 DiveLamp(float3 positionWS, half3 normalWS)
{
    float3 to = _DiveLampPos.xyz - positionWS;
    float d = max(length(to), 1e-3);
    to /= d;
    half cone = smoothstep(0.86, 0.965, dot(-to, _DiveLampDir.xyz));
    half facing = saturate(dot(normalWS, to)) * 0.8 + 0.2;
    return _DiveLampPos.w * cone * facing * 3.4 / (1.0 + 0.14 * d * d) * half3(1.0, 0.95, 0.86);
}

// daylight : part de la lumière du jour qui atteint la surface (1 en pleine eau, presque 0 au fond d'une grotte).
half3 DiveShadeLit(half3 albedo, float3 positionWS, half3 normalWS, half causticAmount, half daylight)
{
    float depth = -positionWS.y;
    // Tout ce qui est près des yeux partage l'ombre de la grotte où se trouve le plongeur (ses bras, son matériel).
    half nearEye = saturate(1.0 - length(positionWS - _WorldSpaceCameraPos) * 0.25);
    daylight = min(daylight, 1.0 - _DiveEyeShadow * nearEye);
    half3 day = DiveDaylight(depth) * daylight;
    half sun = saturate(dot(normalWS, _DiveSunDir.xyz) * 0.65 + 0.35);
    half caustic = DiveCaustics(positionWS) * causticAmount * saturate(normalWS.y * 1.2) * exp(-max(depth, 0.0) * 0.045) * 3.2;
    half sky = normalWS.y * 0.12 + 0.2;
    half3 light = day * (sun * (0.85 + caustic) + sky) + DiveLamp(positionWS, normalWS);
    return DiveApplyWaterLit(albedo * light, positionWS, daylight);
}

half3 DiveShade(half3 albedo, float3 positionWS, half3 normalWS, half causticAmount)
{
    return DiveShadeLit(albedo, positionWS, normalWS, causticAmount, 1.0);
}
#endif
