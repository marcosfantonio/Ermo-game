Shader "Ermo/Cloud Sea Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            float4 _ErmoSunDirection;
            struct Varyings { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex);
                output.direction = vertex.xyz;
                return output;
            }
            float CloudHash(float2 p)
            {
                return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);
            }
            float CloudNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(CloudHash(i),CloudHash(i+float2(1,0)),f.x),
                    lerp(CloudHash(i+float2(0,1)),CloudHash(i+1),f.x),f.y);
            }
            float CloudFbm(float2 p)
            {
                float v = 0, a = .55;
                for (int i = 0; i < 5; i++)
                {
                    v += CloudNoise(p)*a;
                    p = p*2.03+float2(17.3,9.7);
                    a *= .5;
                }
                return v;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.direction);
                float h = saturate(ray.y);
                float3 zenith = float3(.035,.25,.62);
                float3 horizon = float3(.68,.86,.96);
                float3 sky = lerp(horizon,zenith,pow(h,.52));
                float2 skyPlane = ray.xz/max(ray.y,.10);
                float t = _Time.y;
                float2 drift = float2(t*.003,t*.0015);
                float large = CloudFbm(skyPlane*float2(.34,.52)+drift);
                float detail = CloudFbm(skyPlane*float2(1.15,1.65)-drift*1.7+23.1);
                float cloud = smoothstep(.47,.70,large*.72+detail*.28);
                float cover = smoothstep(-.06,.22,ray.y);
                float3 cloudColor = lerp(float3(.72,.78,.84),float3(1,1,.99),saturate(detail*.8+.15));
                sky = lerp(sky,cloudColor,cloud*cover*(.78+.14*h));
                // Low cloud banks wrap around the horizon so the sea reads as
                // an immense drop below a bright, open sky.
                float bank = smoothstep(.40,.65,CloudFbm(float2(atan2(ray.x,ray.z)*2.4,t*.012)*float2(1,2.2)));
                sky = lerp(sky,cloudColor,bank*smoothstep(.30,.02,h)*smoothstep(-.16,.02,h)*.62);
                float3 sun = dot(_ErmoSunDirection.xyz,_ErmoSunDirection.xyz) > .0001
                    ? normalize(_ErmoSunDirection.xyz) : float3(0,.8,-.6);
                float sd = saturate(dot(ray,sun));
                sky += float3(1,.90,.66)*(smoothstep(.9992,.99965,sd)*1.1+pow(sd,18)*.18);
                // The underside of the sky fades into a deep cloud-sea haze.
                float under = smoothstep(0,-.35,ray.y);
                sky = lerp(sky,float3(.22,.34,.42),under*.72);
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
