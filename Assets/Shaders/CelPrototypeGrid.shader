Shader "Custom/CelPrototypeGrid"
{
    Properties
    {
        _BaseMap ("Base Map (grid texture)", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _UnitsPerTile ("Units Per Tile", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            float  _UnitsPerTile;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 scaledPosOS  : TEXCOORD0; // object-space position * object scale
                float3 normalOS     : TEXCOORD1;
                float3 positionWS   : TEXCOORD2;
                float3 normalWS     : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);

                // Object scale (includes parent scales) read from the object-to-world matrix
                float3 scale = float3(
                    length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20)),
                    length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21)),
                    length(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22)));

                OUT.positionCS  = pos.positionCS;
                OUT.positionWS  = pos.positionWS;
                OUT.scaledPosOS = IN.positionOS.xyz * scale;
                OUT.normalOS    = IN.normalOS;
                OUT.normalWS    = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Box mapping: project the texture along the axis the face points to.
                // Positions are scaled by the object's size, so one tile always
                // covers the same number of Unity units whatever the scale is.
                float3 n = abs(normalize(IN.normalOS));
                float2 uv;
                if (n.x >= n.y && n.x >= n.z)      uv = IN.scaledPosOS.zy;
                else if (n.y >= n.z)               uv = IN.scaledPosOS.xz;
                else                               uv = IN.scaledPosOS.xy;
                uv /= max(_UnitsPerTile, 0.0001);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;

                // Simple main light shading so the shapes still read
                float3 normalWS = normalize(IN.normalWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                float ndl   = dot(normalWS, mainLight.direction) * 0.5 + 0.5;
                float light = ndl * mainLight.shadowAttenuation;
                half3 color = albedo * lerp(0.4, 1.0, light) * mainLight.color;

                return half4(color, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }

    Fallback "Universal Render Pipeline/Lit"
}
