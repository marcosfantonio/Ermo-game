Shader "Ermo/Slide Water"
{
    Properties
    {
        _BaseColor ("Water blue tint", Color) = (0.02, 0.42, 0.58, 1)
        _DepthColor ("Deep blue", Color) = (0.01, 0.19, 0.32, 1)
        _FoamColor ("Foam tint", Color) = (0.86, 0.95, 0.98, 1)
        _Opacity ("Water body opacity", Range(0, 1)) = 0.45
        _FlowSpeed ("Flow speed", Float) = 5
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "WaterSky.hlsl"
            #include "../BalnearioFog.hlsl"
            TEXTURECUBE(_BalnearioReflection); SAMPLER(sampler_BalnearioReflection);
            float4 _BalnearioReflectionHDR;
            float _BalnearioReflectionReady;
            // 1 = water runs down the flume; -1 = the special slide's wrong flow.
            float _FlowDirection;
            float4 _BaseColor, _DepthColor, _FoamColor;
            float _Opacity, _FlowSpeed;
            struct V { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; float spill : TEXCOORD3; };
            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0, float3 n : NORMAL, float4 color : COLOR)
            {
                V o; o.world = TransformObjectToWorld(p.xyz); o.position = TransformWorldToHClip(o.world);
                o.uv = uv; o.normal = TransformObjectToWorldNormal(n); o.spill = color.r; return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float flowDirection = _FlowDirection == 0 ? 1 : _FlowDirection;
                float flowSpeed = _FlowSpeed > .001 ? _FlowSpeed : 5;
                float2 flow = float2(i.uv.x*5,i.uv.y*1.8-_Time.y*flowSpeed*flowDirection);
                float a = WaterNoise(flow*2.3), b = WaterNoise(flow*2.3+float2(.08,0)), c = WaterNoise(flow*2.3+float2(0,.08));
                float3 baseNormal = normalize(i.normal);
                float3 dx = ddx(i.world), dy = ddy(i.world);
                float2 ux = ddx(i.uv), uy = ddy(i.uv);
                float3 tangent = normalize(dx*uy.y-dy*ux.y+float3(.00001,0,0));
                float3 bitangent = normalize(cross(baseNormal,tangent));
                float3 n = normalize(baseNormal+tangent*(b-a)*.9+bitangent*(c-a)*.6);
                float3 view = normalize(_WorldSpaceCameraPos-i.world);
                if (dot(n,view) < 0) n = -n;
                float fresnel = .0204+.9796*pow(1-saturate(dot(n,view)),5);
                float3 reflected = reflect(-view,n);
                float3 reflection = OtherSideSky(reflected);
                if (_BalnearioReflectionReady > .5)
                    reflection = DecodeHDREnvironment(SAMPLE_TEXTURECUBE_LOD(_BalnearioReflection,sampler_BalnearioReflection,reflected,0),_BalnearioReflectionHDR);
                Light sun = GetMainLight();
                float glint = pow(saturate(dot(n,normalize(sun.direction+view))),220)*.8;
                // Blue aerated flume water: stronger body tint and irregular
                // white foam, still translucent on the thin edges.
                float edge = smoothstep(.32,.5,abs(i.uv.x-.5));
                float streak = WaterNoise(float2(flow.x*1.7,flow.y*3.1));
                float foam = smoothstep(.60,.86,WaterNoise(flow*5))*saturate(i.spill*.8+edge*.28+streak*.18);
                float body = saturate(_Opacity + streak*.16 + edge*.08);
                float alpha = saturate(body+fresnel*.55+foam*.58+glint*.5);
                float3 deep = lerp(_DepthColor.rgb,_BaseColor.rgb,body);
                float3 color = lerp(deep,reflection,saturate(fresnel*.78));
                color = lerp(color,_FoamColor.rgb,foam*.9)+sun.color*glint;
                if (_CameraOpaqueTexture_TexelSize.z > 16)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(i.position);
                    float2 distortion = mul((float3x3)UNITY_MATRIX_V,n).xy*(.0015+i.spill*.0015);
                    float3 transmitted = SampleSceneColor(saturate(screenUV+distortion));
                    transmitted = lerp(transmitted,deep,body*.72);
                    transmitted *= float3(.90,.975,.995);
                    float3 reflectedFog = BalnearioFog(reflection,i.world,_WorldSpaceCameraPos);
                    color = lerp(transmitted,reflectedFog,fresnel*.72);
                    color = lerp(color,BalnearioFog(_FoamColor.rgb,i.world,_WorldSpaceCameraPos),foam*.72)+sun.color*glint;
                    return half4(color,1);
                }
                return half4(BalnearioFog(color,i.world,_WorldSpaceCameraPos),alpha);
            }
            ENDHLSL
        }
    }
}
