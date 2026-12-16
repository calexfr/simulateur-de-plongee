Shader "Plongee/Filet"
{
    Properties { _Color ("Couleur", Color) = (1,0.45,0.08,1) _Cell ("Maille (m)", Float) = 0.6 _Rope ("Epaisseur (m)", Float) = 0.022 _Alpha ("Opacite", Range(0,1)) = 1 _Radius ("Rayon visible (m)", Float) = 7 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Cell; float _Rope; half _Alpha; float _Radius;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 local : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.local = i.positionOS.xy;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // Mailles en losange, fixes dans le monde même si le panneau suit le plongeur.
                float along = i.positionWS.x + i.positionWS.z;
                float2 g = float2(along + i.positionWS.y, along - i.positionWS.y) / _Cell;
                float2 d = abs(frac(g) - 0.5) * _Cell;
                float2 w = fwidth(g) * _Cell;
                float2 rope = 1.0 - smoothstep(_Rope, _Rope + w, 0.5 * _Cell - d);
                half fade = saturate(1.0 - length(i.local) / _Radius);
                return half4(_Color.rgb, max(rope.x, rope.y) * fade * _Alpha);
            }
            ENDHLSL
        }
    }
}
