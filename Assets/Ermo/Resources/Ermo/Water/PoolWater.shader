Shader "Ermo/Pool Water"
{
    Properties
    {
        _BaseColor ("Shallow turquoise tint", Color) = (0.035,0.44,0.53,1)
        _DepthColor ("Deep basin tint", Color) = (0.006,0.14,0.24,1)
        _WaveStrength ("Small surface waves", Range(0,0.3)) = 0.06
        _ReflectionFloor ("Sky reflection balance", Range(0.02,0.4)) = 0.14
        _Opacity ("Surface opacity", Range(0,1)) = 0.38
        _FresnelOpacity ("Fresnel opacity", Range(0,1)) = 0.55
        _Absorption ("Depth absorption rate", Range(0,2)) = 0.32
        _AbsorptionOpacity ("Absorption opacity", Range(0,1)) = 0.42
        _EmissionColor ("Emission color", Color) = (0,0,0,1)
        _Emission ("Emission", Range(0,4)) = 0
        _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull [_Cull]
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "WaterSky.hlsl"
            #include "../BalnearioFog.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _DepthColor, _EmissionColor;
                float _WaveStrength, _ReflectionFloor, _Opacity, _FresnelOpacity, _Absorption, _AbsorptionOpacity, _Emission, _Cull;
            CBUFFER_END
            float4 _BalnearioWorldOffset;
            TEXTURECUBE(_BalnearioReflection); SAMPLER(sampler_BalnearioReflection);
            float4 _BalnearioReflectionHDR;
            float _BalnearioReflectionReady;
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings o; o.world = TransformObjectToWorld(vertex.xyz);
                o.position = TransformWorldToHClip(o.world); return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.world.xz+_BalnearioWorldOffset.xy;
                float time = _Time.y;
                // Bright chlorinated water: the mosaic floor stays visible through the
                // turquoise film, while Fresnel reflection takes over at grazing angles.
                float2 gradient = float2(cos(p.x*1.1+time*.8)+.5*cos((p.x+p.y)*2.3-time),
                    .7*cos(p.y*1.5-time*.6)+.5*cos((p.x+p.y)*2.3-time));
                float3 n = normalize(float3(-gradient.x*_WaveStrength,1,-gradient.y*_WaveStrength));
                float3 view = normalize(_WorldSpaceCameraPos-input.world);
                if (dot(n,view) < 0) n = -n;
                float fresnel = _ReflectionFloor+(1-_ReflectionFloor)*pow(1-saturate(dot(n,view)),5);
                float deep = .55+.45*WaterNoise(p*.18);
                float3 base = lerp(_BaseColor.rgb,_DepthColor.rgb,deep);
                // The opaque depth pass gives the real water column thickness, so deep
                // diving basins read darker and the raised wading shelves stay pale.
                float column = 0;
                if (_CameraDepthTexture_TexelSize.z > 16)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.position);
                    float floorEye = LinearEyeDepth(SampleSceneDepth(screenUV),_ZBufferParams);
                    float surfaceEye = LinearEyeDepth(input.position.z,_ZBufferParams);
                    column = max(0,floorEye-surfaceEye);
                }
                float absorption = saturate(1-exp(-column*_Absorption));
                base = lerp(base,_DepthColor.rgb,absorption*.82);
                Light sun = GetMainLight();
                float specular = pow(saturate(dot(n,normalize(sun.direction+view))),200)*.9;
                float3 reflected = reflect(-view,n);
                float3 sky = OtherSideSky(reflected);
                if (_BalnearioReflectionReady > .5)
                {
                    half4 probe = SAMPLE_TEXTURECUBE_LOD(_BalnearioReflection,sampler_BalnearioReflection,reflected,0);
                    sky = DecodeHDREnvironment(probe,_BalnearioReflectionHDR);
                }
                float3 color = lerp(base,sky,fresnel)+sun.color*specular;
                if (_Emission > .001)
                {
                    float pulse = .8+.2*WaterNoise(p*.6+float2(time*.25,-time*.18));
                    color += _EmissionColor.rgb*_Emission*pulse*(.65+.35*saturate(dot(n,view)));
                }
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint i = 0; i < count; i++)
                {
                    Light light = GetAdditionalLight(i,input.world);
                    color += light.color*light.distanceAttenuation*light.shadowAttenuation*
                        pow(saturate(dot(n,normalize(light.direction+view))),120)*.6;
                }
                #endif
                float alpha = saturate(_Opacity+fresnel*_FresnelOpacity+absorption*_AbsorptionOpacity+specular*.30);
                return half4(BalnearioFog(color,input.world,_WorldSpaceCameraPos),alpha);
            }
            ENDHLSL
        }
    }
}
