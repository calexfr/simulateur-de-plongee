Shader "Plongee/Rayons"
{
    Properties { _Strength ("Force", Range(0,1)) = 0.16 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" }
        Blend One One ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "DiveWater.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Strength;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uvf : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                float dist = distance(p, _WorldSpaceCameraPos);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float flicker = 0.6 + 0.4 * sin(_Time.y * 0.5 + origin.x * 1.7 + origin.z);
                o.uvf = float3(i.uv, saturate(dist * 0.35 - 0.7) * exp(-dist * 0.055) * flicker);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half edge = saturate(1.0 - abs(i.uvf.x * 2.0 - 1.0));
                half fade = i.uvf.y * i.uvf.y;
                return half4(half3(0.45, 0.85, 0.95) * (edge * edge * fade * i.uvf.z * _Strength), 0);
            }
            ENDHLSL
        }
    }
}
