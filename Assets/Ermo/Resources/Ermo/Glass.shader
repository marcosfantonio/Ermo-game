Shader "Ermo/Glass"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (0.07,0.11,0.13,0.20)
        _ReflectionColor ("Reflection tint", Color) = (0.62,0.70,0.74,1)
        _FresnelOpacity ("Fresnel opacity", Range(0,1)) = 0.34
        _ReflectionMix ("Reflection mix at grazing angles", Range(0,1)) = 0.72
        _Highlight ("Sun highlight", Range(0,2)) = 0.55
        _Gloss ("Highlight tightness", Range(8,256)) = 96
        _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull [_Cull]
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _ReflectionColor;
                float _FresnelOpacity, _ReflectionMix, _Highlight, _Gloss, _Cull;
            CBUFFER_END
            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; };
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.world = TransformObjectToWorld(input.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(input.normal);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normal);
                float3 view = normalize(_WorldSpaceCameraPos - input.world);
                // Single sheets are seen from the platform and from the cabin.
                if (dot(n, view) < 0) n = -n;
                half facing = saturate(dot(n, view));
                half fresnel = pow(1 - facing, 3);
                // Thin tinted pane: the scene behind stays readable at almost full
                // strength; only grazing angles pick up the sky reflection.
                half alpha = saturate(_BaseColor.a + fresnel * _FresnelOpacity);
                half3 reflection = _ReflectionColor.rgb * (0.45 + 0.55 * fresnel);
                half3 color = lerp(_BaseColor.rgb, reflection, saturate(fresnel * _ReflectionMix + .12));
                Light sun = GetMainLight();
                half3 h = normalize(sun.direction + view);
                half spec = pow(saturate(dot(n, h)), _Gloss) * _Highlight;
                color += sun.color * spec;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
