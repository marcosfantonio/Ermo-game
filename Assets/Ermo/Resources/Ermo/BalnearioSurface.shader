Shader "Ermo/Balneario Surface"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _MainTex ("Surface detail", 2D) = "white" {}
        _Cull ("Cull", Float) = 2
        _DepthBias ("Overlay depth bias", Float) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0
        _Metallic ("Metallic", Range(0, 1)) = 0
        _EmissionColor ("Emission color", Color) = (0,0,0,1)
        _Emission ("Emission", Range(0, 4)) = 0
        _Caustics ("Underwater caustics", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull [_Cull]
        Offset 0, [_DepthBias]
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BalnearioFog.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _EmissionColor;
                float _Cull, _Smoothness, _Metallic, _Emission, _Caustics;
            CBUFFER_END
            float CisternCausticHash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float CisternCausticNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f*f*(3-2*f);
                return lerp(lerp(CisternCausticHash(i),CisternCausticHash(i+float2(1,0)),f.x),
                    lerp(CisternCausticHash(i+float2(0,1)),CisternCausticHash(i+1),f.x),f.y);
            }
            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float2 uv : TEXCOORD2; half4 color : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings Vert(Attributes input)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(input); UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.world = TransformObjectToWorld(input.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(input.normal); o.uv = input.uv; o.color = input.color; return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.world));
                float diffuse = dot(normalize(input.normal),sun.direction);
                diffuse = _Cull < .5 ? abs(diffuse) : saturate(diffuse);
                // Warm sand bounce from below, saturated sky fill from above. This is a
                // bright holiday palette, deliberately separate from the rural room globals.
                half3 ambient = lerp(half3(.34,.30,.21),half3(.46,.60,.76),normalize(input.normal).y*.5+.5);
                // Authored shrubs carry their PS1 palette as sRGB vertex colours;
                // uncoloured meshes default to white, leaving the old look intact.
                half3 baseColor = _BaseColor.rgb*SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,input.uv).rgb*SRGBToLinear(input.color.rgb);
                if (_Caustics > .001)
                {
                    float2 cp = input.world.xz;
                    float t = _Time.y;
                    float a = CisternCausticNoise(cp*1.35+float2(t*.20,t*.14));
                    float b = CisternCausticNoise(cp*2.10-float2(t*.16,-t*.22)+float2(4.3,1.9));
                    float ridge = saturate(1-abs(a-b)*3.4);
                    baseColor *= 1+ridge*ridge*_Caustics*.75h;
                }
                half3 color = baseColor*(ambient+sun.color*diffuse*sun.shadowAttenuation*.82h);
                // Smooth fibreglass/plastic highlight matching the .blend
                // roughness values; defaults to matte for ordinary park masks.
                half smoothness = saturate(_Smoothness);
                if (smoothness > .001)
                {
                    half3 normal = normalize(input.normal);
                    half3 viewDir = normalize(_WorldSpaceCameraPos-input.world);
                    if (_Cull < .5 && dot(normal,viewDir) < 0) normal = -normal;
                    half3 halfDir = normalize(sun.direction+viewDir);
                    half specPower = exp2(1+smoothness*9);
                    half spec = pow(saturate(dot(normal,halfDir)),specPower)*smoothness*.85;
                    half3 specColor = lerp(half3(1,1,1),baseColor,saturate(_Metallic));
                    color += sun.color*specColor*spec*sun.shadowAttenuation;
                }
                // A restrained vibrance lift keeps fibreglass and mosaic paints saturated in shade.
                half luminance = dot(color,half3(.299,.587,.114));
                color = lerp(luminance.xxx,color,1.1h);
                if (_Emission > .001)
                    color += baseColor*_EmissionColor.rgb*_Emission;
                return half4(BalnearioFog(color,input.world,_WorldSpaceCameraPos),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
