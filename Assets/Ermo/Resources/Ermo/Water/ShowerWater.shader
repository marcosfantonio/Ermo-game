Shader "Ermo/Shower Water"
{
    Properties
    {
        _BaseColor ("Water tint", Color) = (0.10, 0.52, 0.72, 1)
        _FoamColor ("Foam and highlight", Color) = (0.92, 0.98, 1, 1)
        _Opacity ("Body opacity", Range(0, 1)) = 0.22
        _FlowSpeed ("Flow speed (m/s)", Float) = 2.4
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
            #include "WaterSky.hlsl"
            #include "../BalnearioFog.hlsl"
            float4 _BaseColor, _FoamColor;
            float _Opacity, _FlowSpeed;
            struct V { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; float spill : TEXCOORD3; };
            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0, float3 n : NORMAL, float4 color : COLOR)
            {
                V o; o.world = TransformObjectToWorld(p.xyz); o.position = TransformWorldToHClip(o.world);
                o.uv = uv; o.normal = TransformObjectToWorldNormal(n); o.spill = color.r; return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float y = i.uv.y-_Time.y*_FlowSpeed;
                float2 flow = float2(i.uv.x*3.1,y*2.1);
                // Break the ribbon edges and let the falling sheet tear into strands.
                float edge = 1-abs(i.uv.x*2-1);
                float wobble = WaterNoise(float2(flow.y*1.4,flow.x*2.3+3.7))-.5;
                float mask = smoothstep(.04,.42,edge+wobble*.42-.08*i.spill);
                float strand = WaterNoise(float2(flow.y*3.6+wobble*.8,i.uv.x*4.2));
                float fine = WaterNoise(float2(flow.y*8.3,i.uv.x*7.1+1.9));
                float foam = smoothstep(.55,.86,strand*.72+fine*.28+i.spill*.22)*saturate(.28+i.spill*.8);
                float body = saturate(_Opacity+strand*.18+i.spill*.08);
                float3 n = normalize(i.normal);
                float3 view = normalize(_WorldSpaceCameraPos-i.world);
                if (dot(n,view) < 0) n = -n;
                float fresnel = pow(1-saturate(dot(n,view)),4);
                float3 reflected = OtherSideSky(reflect(-view,n));
                Light sun = GetMainLight();
                float glint = pow(saturate(dot(n,normalize(sun.direction+view))),160)*.5;
                float3 color = lerp(_BaseColor.rgb,reflected,saturate(fresnel*.55));
                color = lerp(color,_FoamColor.rgb,saturate(foam*.72+fresnel*.28))+sun.color*glint;
                float alpha = saturate((body+foam*.55+fresnel*.42+glint*.35)*mask*(.45+.55*saturate(i.spill*1.4+.35)));
                return half4(BalnearioFog(color,i.world,_WorldSpaceCameraPos),alpha);
            }
            ENDHLSL
        }
    }
}
