Shader "Plongee/Lit"
{
    Properties
    {
        _BaseColor ("Couleur", Color) = (1,1,1,1)
        _DetailTex ("Grain", 2D) = "gray" {}
        _DetailScale ("Echelle du grain", Float) = 0.35
        _DetailStrength ("Force du grain", Range(0,1)) = 0.5
        _Caustics ("Caustiques", Range(0,1)) = 1
        _Sway ("Balancement (alpha des sommets)", Float) = 0
        _Occlusion ("Ombre portee par l'alpha des sommets (grottes)", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Faces cachees", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "DiveWater.hlsl"
            TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; float4 _DetailTex_ST; float _DetailScale; half _DetailStrength; half _Caustics; float _Sway; float _Cull; half _Occlusion;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                float w = i.color.a * _Sway;
                float t = _Time.y;
                p.x += w * (sin(t * 0.9 + p.x * 0.35 + p.z * 0.25) + 0.35 * sin(t * 2.1 + p.z * 1.7));
                p.z += w * 0.6 * cos(t * 0.75 + p.x * 0.3 + p.z * 0.4);
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color;
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normalWS) * (front ? 1 : -1);
                // Deux projections (dessus, côté) pour ne pas étirer le grain sur les parois verticales.
                float3 p = i.positionWS * _DetailScale;
                half top = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, p.xz).r;
                half side = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, float2(p.x * 0.6 + p.z, p.y)).r;
                half detail = lerp(side, top, smoothstep(0.45, 0.75, abs(n.y)));
                half3 albedo = i.color.rgb * _BaseColor.rgb * lerp(1.0, detail * 2.0, _DetailStrength);
                // Grottes : l'alpha des sommets dit quelle part de la lumière du jour arrive ; la lampe, elle, éclaire tout.
                half daylight = lerp(1.0, i.color.a, _Occlusion);
                return half4(DiveShadeLit(albedo, i.positionWS, n, _Caustics, daylight), 1);
            }
            ENDHLSL
        }
    }
}
