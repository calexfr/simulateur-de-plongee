Shader "Plongee/Poisson"
{
    Properties { _BaseColor ("Couleur", Color) = (1,1,1,1) _Wiggle ("Ondulation", Float) = 0.09 _Beat ("Battement", Float) = 9 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "DiveWater.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; float _Wiggle; float _Beat;
            CBUFFER_END
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float, _Phase)
            UNITY_INSTANCING_BUFFER_END(Props)
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half3 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = i.positionOS.xyz;
                float phase = UNITY_ACCESS_INSTANCED_PROP(Props, _Phase);
                float tail = saturate(0.35 - p.z);
                p.x += sin(_Time.y * _Beat + phase + p.z * 5.0) * _Wiggle * (tail * tail * 2.0 + 0.08);
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color.rgb * _BaseColor.rgb;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return half4(DiveShade(i.color, i.positionWS, normalize(i.normalWS), 0.5), 1);
            }
            ENDHLSL
        }
    }
}
