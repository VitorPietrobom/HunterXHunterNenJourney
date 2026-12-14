// Additive glow for things a Hatsu conjures (zones, shapes, tethers, shields): a colour that brightens toward the
// silhouette (fresnel) so solid shapes read as aura, not plastic. Vertex colour multiplies in (for LineRenderers).
Shader "HunterAwakening/NenGlow"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Float) = 1.5
        _Rim ("Rim", Float) = 2.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "NenGlow"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity, _Rim;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(positionWS);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 view = normalize(i.viewWS);
                // Lines have no meaningful normal: treat a zero-length one as facing the camera.
                float facing = dot(i.normalWS, i.normalWS) < 1e-4 ? 1.0 : abs(dot(n, view));
                float rim = pow(1.0 - facing, _Rim);
                half3 c = _Color.rgb * i.color.rgb * _Intensity * (0.25 + 1.5 * rim);
                return half4(c * _Color.a * i.color.a, 1);
            }
            ENDHLSL
        }
    }
}
