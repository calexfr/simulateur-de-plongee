Shader "Plongee/Brume"
{
    Properties { _Glow ("Clarte du voile", Float) = 1.5 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "DiveWater.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Glow;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float3 uvh : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.uvh = float3(i.uv * 2.0 - 1.0, p.y);
                float3 ray = p - _WorldSpaceCameraPos;
                float dist = length(ray);
                // Un voile trop proche s'efface, pour ne jamais passer en travers du visage.
                o.color = half4(DiveWaterColor(ray / max(dist, 1e-3)) * _Glow * (1.0 - _DiveEyeShadow), i.color.a * saturate(dist * 0.2 - 0.7));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half soft = saturate(1.0 - dot(i.uvh.xy, i.uvh.xy));
                // Fondu près de la surface et du fond, pour éviter une coupure nette.
                soft *= saturate((-i.uvh.z - 0.5) * 0.3) * saturate((i.uvh.z + 19.5) * 0.4);
                return half4(i.color.rgb, i.color.a * soft * soft);
            }
            ENDHLSL
        }
    }
}
