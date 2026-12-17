Shader "Plongee/Particule"
{
    Properties { _Ring ("Bulle (anneau)", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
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
                half _Ring;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.uv = i.uv * 2.0 - 1.0;
                half3 lit = i.color.rgb * (DiveDaylight(-p.y) + DiveLamp(p, half3(0, 1, 0)));
                o.color = half4(DiveApplyWater(lit, p) * (1.0 - _DiveEyeShadow), i.color.a * exp(-distance(p, _WorldSpaceCameraPos) * 0.08));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half r = length(i.uv);
                half disc = smoothstep(1.0, 0.8, r);
                half soft = saturate(1.0 - r); soft *= soft;
                half glint = smoothstep(0.32, 0.0, length(i.uv - float2(-0.3, 0.4)));
                half ring = disc * (0.15 + 0.7 * r * r * r) + glint * 0.8;
                return half4(i.color.rgb * (1.0 + glint * _Ring), i.color.a * lerp(soft, ring, _Ring));
            }
            ENDHLSL
        }
    }
}
