Shader "Plongee/Surface"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+20" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "DiveWater.hlsl"
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 v = normalize(i.positionWS - _WorldSpaceCameraPos);
                float2 uv = i.positionWS.xz;
                float t = _Time.y;
                half a = SAMPLE_TEXTURE2D(_DiveCausticTex, sampler_DiveCausticTex, uv * 0.06 + t * 0.012).r;
                half b = SAMPLE_TEXTURE2D(_DiveCausticTex, sampler_DiveCausticTex, uv * 0.17 - t * float2(0.02, 0.011)).r;
                half wave = a * 0.65 + b * 0.35;
                // Fenêtre de Snell : le ciel n'est visible que dans un cône de 48,6° ; au-delà, reflet total.
                half window = smoothstep(0.60, 0.74, v.y + (wave - 0.3) * 0.22);
                half3 sky = half3(0.50, 0.80, 0.92) * (0.75 + wave * 0.9);
                half glare = pow(saturate(dot(normalize(v + float3(wave - 0.3, 0, b - 0.3) * 0.25), _DiveSunDir.xyz)), 40.0);
                half3 mirror = DiveWaterColor(float3(v.x, -v.y * 0.3, v.z)) * (0.8 + wave * 0.9);
                half3 color = lerp(mirror, sky + glare * 2.0, window);
                return half4(DiveApplyWater(color, i.positionWS), 1);
            }
            ENDHLSL
        }
    }
}
