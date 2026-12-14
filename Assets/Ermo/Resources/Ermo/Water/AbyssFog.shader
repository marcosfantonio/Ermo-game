Shader "Ermo/Abyss Fog"
{
    Properties
    {
        _Color ("Dark fog color", Color) = (0.004, 0.009, 0.016, 1)
        _Opacity ("Fog density", Range(0, 1)) = 0.72
        _Scale ("Noise scale", Float) = 0.35
        _Scroll ("Noise scroll", Float) = 0.07
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Opacity, _Scale, _Scroll;
            CBUFFER_END
            struct Attributes { float4 position : POSITION; };
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.position.xyz);
                output.position = TransformWorldToHClip(output.world);
                return output;
            }
            float FogHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }
            float FogNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(FogHash(i), FogHash(i + float2(1, 0)), f.x),
                    lerp(FogHash(i + float2(0, 1)), FogHash(i + 1), f.x), f.y);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _Scroll;
                float2 p = float2(input.world.x, input.world.z) * _Scale +
                    float2(input.world.y * .11 + t, input.world.y * .07 - t * 1.3);
                float n = FogNoise(p) * .55 + FogNoise(p * 2.1 + 9.3) * .30 +
                    FogNoise(p * 4.3 - 4.1) * .15;
                float alpha = saturate(_Opacity * (.42 + n * .72));
                return half4(_Color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
