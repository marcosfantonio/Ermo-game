Shader "Ermo/Meadow"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _Grass ("Grass texture", Float) = 0
        _Road ("Chalk texture", Float) = 0
        _MainTex ("Surface texture", 2D) = "white" {}
        _RoadTex ("Painted road texture", 2D) = "white" {}
        _DrivewayMask ("Painted driveway mask", 2D) = "black" {}
        _RoadMaskRect ("Chunk mask rect", Vector) = (0,0,0,0)
        _RoadBaseColor ("Painted road color", Color) = (1,1,1,1)
        _RoadWidth ("Painted road width", Float) = 0
        _RoadTextureScale ("Painted road texture scale", Float) = 1
        _TextureScale ("Texture scale", Float) = 1
        _Wobble ("Subpixel vertex snap", Range(0,1)) = 0
        _Cull ("Cull", Float) = 2
        [HideInInspector] _ErmoInteriorEnabled ("Room lighting", Float) = 0
        [HideInInspector] _ErmoInteriorRoof ("Interior roof", Float) = 0
        [HideInInspector] _ErmoInteriorMin ("Room minimum", Vector) = (0,0,0,0)
        [HideInInspector] _ErmoInteriorMax ("Room maximum", Vector) = (0,0,0,0)
        [HideInInspector] _ErmoInteriorCeiling ("Pitched room ceiling", Vector) = (0,0,0,0)
        [HideInInspector] _ErmoInteriorCylinder ("Round room", Vector) = (0,0,0,0)
        [HideInInspector] _ErmoPortalCount ("Room openings", Integer) = 0
        [HideInInspector] _ErmoWaterLight ("Water light (local pos, radius)", Vector) = (0,0,0,0)
        [HideInInspector] _ErmoWaterLightColor ("Water light color and intensity", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Atmosphere.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; half4 color : COLOR; float2 uv : TEXCOORD2; };
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_RoadTex); SAMPLER(sampler_RoadTex);
            TEXTURE2D(_DrivewayMask); SAMPLER(sampler_DrivewayMask);
            float4 _ErmoAmbientColor;
            float _ErmoFoundFootage;
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RoadBaseColor;
                float4 _RoadMaskRect;
                float _Grass;
                float _Road;
                float _RoadWidth;
                float _RoadTextureScale;
                float _TextureScale;
                float _Wobble;
                float _ErmoInteriorEnabled;
                float _ErmoInteriorRoof;
                float4 _ErmoInteriorMin;
                float4 _ErmoInteriorMax;
                float4 _ErmoInteriorCeiling;
                float4 _ErmoInteriorCylinder;
                float4x4 _ErmoInteriorWorldToLocal;
                int _ErmoPortalCount;
                float4 _ErmoPortalMin[8];
                float4 _ErmoPortalMax[8];
                float4 _ErmoWaterLight;
                float4 _ErmoWaterLightColor;
            CBUFFER_END
            #include "HouseInterior.hlsl"
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                float2 ndc = output.positionCS.xy / output.positionCS.w;
                float2 grid = float2(320,180);
                float2 snapped = floor(ndc*grid+.5)/grid;
                output.positionCS.xy = lerp(ndc,snapped,_Wobble) * output.positionCS.w;
                output.normal = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1,311.7))) * 43758.5453); }
            // The winding roads are painted straight onto the meadow surface:
            // same centreline as WorldSampler.RoadX, with an organic brush edge
            // (hand wobble, dragged bristles and dry-brush grain) instead of a
            // separate road mesh floating over the terrain.
            void ErmoPaintedRoad(float2 worldXZ, float width, out float2 roadUV, out float mask)
            {
                float lane = floor(worldXZ.x / 256.0 + 0.5);
                float phase = lane * 1.7;
                float z = worldXZ.y;
                float centerX = lane * 256.0 + 10.0 * sin(z / 37.0 + phase) + 14.0 * sin(z / 93.0 + phase);
                float across = worldXZ.x - centerX;
                float lateral = across / max(width, 0.001);
                float distanceFromCenter = abs(lateral);
                float wobble = ErmoNoise(float2(worldXZ.x * 0.17, z * 0.21)) - 0.5;
                float broad = ErmoNoise(float2(worldXZ.x * 0.43 + 11.0, z * 0.33 + 3.0)) - 0.5;
                float bristle = ErmoNoise(float2(across * 2.3 + 7.0, z * 0.26)) - 0.5;
                float grain = ErmoNoise(float2(across * 5.1 + 2.0, z * 1.45 + 9.0)) - 0.5;
                float halfWidth = 0.5 + wobble * 0.10 + broad * 0.06;
                float edge = halfWidth + bristle * 0.06 + grain * 0.025;
                float feather = 0.055 + abs(grain) * 0.035;
                mask = saturate((edge - distanceFromCenter) / feather);
                mask = mask * mask * (3.0 - 2.0 * mask);
                // Same texel scale as the old road ribbon: one tile across the
                // road and a slight organic warp so the brush does not tile flat.
                roadUV = float2(lateral + 0.5 + bristle * 0.035, z * 0.18 + broad * 0.05);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.world));
                half diffuse = saturate(dot(normalize(input.normal), sun.direction));
                // Keep blue fill subtle, with deeper cast shadows and unchanged direct sunlight.
                half3 ambient = lerp(half3(.035,.065,.12),_ErmoAmbientColor.rgb,_ErmoAmbientColor.a);
                ambient *= lerp(.45, 1.0, sun.shadowAttenuation);
                float3 roomLighting = ErmoRoomLighting(input.world, normalize(input.normal), sun.direction);
                half3 lighting = ambient * roomLighting.x + sun.color * diffuse * sun.shadowAttenuation * roomLighting.y;
                half3 color = _BaseColor.rgb * input.color.rgb;
                half3 detail = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,input.uv*_TextureScale).rgb;
                if (_ErmoFoundFootage > .5 && _Grass > .5)
                    detail = SAMPLE_TEXTURE2D(_MainTex,sampler_LinearRepeat,input.uv*_TextureScale).rgb;
                float2 uv = input.uv;
                float patches = sin(uv.x*.7 + sin(uv.y*.4))*sin(uv.y*.5+cos(uv.x*.6));
                float textureStrength = lerp(.4,.2,saturate(_ErmoFoundFootage));
                half3 textured = lerp(detail,lerp(half3(1,1,1),detail*1.65,textureStrength)*(1+patches*.07),_Grass);
                color *= textured;
                // Keep a saturated meadow without pre-clipping the green channel;
                // camera color response supplies the nostalgic color, not neon paint.
                if (_Grass > .5)
                {
                    half3 greenTint = color * half3(.94, 1.1, .82);
                    color = lerp(color, greenTint, .55);
                    if (_RoadWidth > .001)
                    {
                        float2 roadUV;
                        float roadMask;
                        ErmoPaintedRoad(input.world.xz, _RoadWidth, roadUV, roadMask);
                        float2 maskUV = (input.world.xz - _RoadMaskRect.xy) * _RoadMaskRect.zw;
                        float drivewayMask = SAMPLE_TEXTURE2D(_DrivewayMask, sampler_DrivewayMask, maskUV).r;
                        float paintedMask = max(roadMask, drivewayMask);
                        half3 roadDetail = SAMPLE_TEXTURE2D(_RoadTex, sampler_RoadTex,
                            roadUV * _RoadTextureScale).rgb;
                        half3 roadColor = _RoadBaseColor.rgb * roadDetail;
                        color = lerp(color, roadColor, paintedMask);
                    }
                }
                color *= lighting;
                if (_ErmoWaterLight.w > .001 && roomLighting.z > .5)
                {
                    float3 localSurface = mul(_ErmoInteriorWorldToLocal, float4(input.world, 1)).xyz;
                    float3 toLight = _ErmoWaterLight.xyz - localSurface;
                    float distanceToLight = length(toLight);
                    float attenuation = saturate(1 - distanceToLight / _ErmoWaterLight.w);
                    attenuation *= attenuation;
                    float3 localNormal = normalize(mul((float3x3)_ErmoInteriorWorldToLocal, normalize(input.normal)));
                    float diffuseLight = saturate(dot(localNormal, toLight / max(distanceToLight, .001))) * .75 + .25;
                    color += _BaseColor.rgb * input.color.rgb * textured *
                        _ErmoWaterLightColor.rgb * _ErmoWaterLightColor.a * attenuation * diffuseLight;
                }
                // Outdoor distance haze must not add sky-colored light to a sealed room.
                if (roomLighting.z < .5)
                    color = ErmoAtmosphere(color, input.world, _WorldSpaceCameraPos, _Time.y);
                return half4(color, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
