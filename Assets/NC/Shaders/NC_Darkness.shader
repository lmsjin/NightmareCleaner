// 정전된 방을 덮는 어둠(NCBlackout, 2026-12-08). 방 위(머리 위 높이)에 수평 판으로 깔아 아래를 어둡게 하고,
// 우리 팀 손전등(원뿔)·몸 둘레·총구 불빛 자리만 뚫는다. 판은 바닥보다 높아서 카메라 쪽으로 비껴 보이므로,
// 픽셀마다 카메라에서 바닥(_FloorY)까지 이어 그 바닥 지점에서 빛을 계산한다.
// 전역 값(NCBlackout이 매 프레임 넣음): _NCLightPos[4](xyz, w = 1 켜짐), _NCLightDir[4](xy = 바닥 방향),
// _NCLightParams(x 거리, y cos(반각), z 몸 둘레 반경), _NCReveal[4](xyz, w = 반경, 0이면 꺼짐).
Shader "NC/Darkness"
{
    Properties
    {
        _Color("Color", Color) = (0.015, 0.012, 0.03, 1)
        _Darkness("Darkness", Range(0, 1)) = 0.9
        _FloorY("Floor Y", Float) = 0.05
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-1" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Darkness"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Darkness;
                float _FloorY;
            CBUFFER_END

            float4 _NCLightPos[4];
            float4 _NCLightDir[4];
            float4 _NCLightParams;
            float4 _NCReveal[4];

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = ws;
                output.positionCS = TransformWorldToHClip(ws);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 cam = _WorldSpaceCameraPos;
                float3 p = input.positionWS;
                float t = (p.y - _FloorY) / max(0.01, cam.y - p.y);
                float2 g = p.xz + (p.xz - cam.xz) * t; // 이 픽셀 아래 바닥 지점

                float range = max(0.01, _NCLightParams.x);
                float cosHalf = _NCLightParams.y;
                float aura = max(0.01, _NCLightParams.z);
                float lit = 0;

                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float4 lp = _NCLightPos[k];
                    float2 d = g - lp.xz;
                    float dist = length(d);
                    float around = 1 - smoothstep(aura * 0.55, aura, dist);
                    float facing = dot(d / max(dist, 0.001), _NCLightDir[k].xy);
                    float cone = smoothstep(cosHalf, cosHalf + 0.08, facing) * (1 - smoothstep(range * 0.7, range, dist));
                    lit = max(lit, max(around, cone) * step(0.5, lp.w));

                    float4 r = _NCReveal[k];
                    float flash = r.w > 0 ? 1 - smoothstep(r.w * 0.4, r.w, length(g - r.xz)) : 0;
                    lit = max(lit, flash);
                }

                return half4(_Color.rgb, _Darkness * (1 - lit * 0.9));
            }
            ENDHLSL
        }
    }
}
