// 정전된 방의 어둠(NCBlackout, 2026-12-08 깊이 기반 상자로 교체).
// 방 크기의 상자를 뒷면으로 그리고, 픽셀마다 깊이 텍스처에서 "실제로 보이는 표면"의 월드 위치를 되살려
// 그 표면이 상자(_BoxMin~_BoxMax) 안일 때만 어둡게 한다 → 바닥·가구·캐릭터·벽 안쪽 면이 방 모양대로만 어둡고,
// 복도·벽 꼭대기는 밝게 남는다. 빛(손전등·몸 둘레·총구 불빛)도 그 표면의 실제 xz에서 계산한다.
// 상자 안에서도 방 바닥 모양 마스크(_Mask, 흐려 둠) 안만 어둡다 → 문간·복도에서 부드럽게 옅어진다.
// 전역 값(NCBlackout이 매 프레임 넣음): _NCLightPos[4](xyz, w = 1 켜짐), _NCLightDir[4](xy = 바닥 방향),
// _NCLightParams(x 거리, y cos(반각), z 몸 둘레 반경), _NCReveal[4](xyz, w = 반경, 0이면 꺼짐).
// URP 에셋의 Depth Texture가 켜져 있어야 한다(PC_RPAsset 켬).
Shader "NC/Darkness"
{
    Properties
    {
        _Color("Color", Color) = (0.015, 0.012, 0.03, 1)
        _Darkness("Darkness", Range(0, 1)) = 0.9
        _BoxMin("Box Min", Vector) = (0, 0, 0, 0)
        _BoxMax("Box Max", Vector) = (1, 1, 1, 0)
        [NoScaleOffset] _Mask("Room Mask", 2D) = "white" {}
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
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Darkness;
                float4 _BoxMin;
                float4 _BoxMax;
            CBUFFER_END

            TEXTURE2D(_Mask);
            SAMPLER(sampler_Mask);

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
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
            #if UNITY_REVERSED_Z
                float depth = SampleSceneDepth(uv);
            #else
                float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, SampleSceneDepth(uv));
            #endif
                float3 p = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);

                // 방 바닥 모양 마스크(NCBlackout이 바닥 메시로 만듦) 안의 표면만. 위(벽 꼭대기 쪽)는 0.3m에 걸쳐 옅어진다.
                float2 muv = (p.xz - _BoxMin.xz) / max(0.01, _BoxMax.xz - _BoxMin.xz);
                float room = (all(muv > 0) && all(muv < 1)) ? SAMPLE_TEXTURE2D(_Mask, sampler_Mask, muv).r : 0;
                float top = 1 - smoothstep(_BoxMax.y - 0.3, _BoxMax.y, p.y);
                float inside = room * top * step(_BoxMin.y, p.y);
                clip(inside - 0.001);

                float range = max(0.01, _NCLightParams.x);
                float cosHalf = _NCLightParams.y;
                float aura = max(0.01, _NCLightParams.z);
                float lit = 0;

                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float4 lp = _NCLightPos[k];
                    float2 d = p.xz - lp.xz;
                    float dist = length(d);
                    float around = 1 - smoothstep(aura * 0.55, aura, dist);
                    float facing = dot(d / max(dist, 0.001), _NCLightDir[k].xy);
                    float cone = smoothstep(cosHalf, cosHalf + 0.08, facing) * (1 - smoothstep(range * 0.7, range, dist));
                    lit = max(lit, max(around, cone) * step(0.5, lp.w));

                    float4 r = _NCReveal[k];
                    float flash = r.w > 0 ? 1 - smoothstep(r.w * 0.4, r.w, length(p.xz - r.xz)) : 0;
                    lit = max(lit, flash);
                }

                return half4(_Color.rgb, _Darkness * inside * (1 - lit * 0.9));
            }
            ENDHLSL
        }
    }
}
