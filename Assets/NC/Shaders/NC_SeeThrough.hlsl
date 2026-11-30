// NC/SeeThrough 셰이더의 원형 투시 함수. URP Core(LitInput.hlsl) 다음에 포함한다.
#ifndef NC_SEE_THROUGH_INCLUDED
#define NC_SEE_THROUGH_INCLUDED

// 전역 값(NCWallFade가 매 프레임 설정)
float4 _NCSee0;          // 대상 0 월드 위치 xyz, 켜짐 w
float4 _NCSee1;          // 대상 1
float _NCSeeRadius;      // 원 반지름(화면 높이 대비)
float _NCSeeSoft;        // 가장자리 부드러운 폭
float _NCSeeStrength;    // 가운데 비침 정도(0~1)
float _NCSeeDepthMargin; // 대상보다 이만큼 카메라 쪽이어야 자른다

// 대상 하나에 대해 이 화면 조각을 얼마나 비칠지(0~1)
float NCSeeAmount(float4 target, float4 positionCS)
{
    if (target.w < 0.5)
    {
        return 0.0;
    }

    float4 targetCS = TransformWorldToHClip(target.xyz);
    if (targetCS.w <= 0.0)
    {
        return 0.0;
    }

    // 대상보다 카메라 쪽에 있는 부분만(대상 뒤쪽 벽은 그대로)
    float fragmentDepth = LinearEyeDepth(positionCS.z, _ZBufferParams);
    if (fragmentDepth > targetCS.w - _NCSeeDepthMargin)
    {
        return 0.0;
    }

    float2 fragmentUV = GetNormalizedScreenSpaceUV(positionCS);
    float4 targetScreen = ComputeScreenPos(targetCS);
    float2 targetUV = targetScreen.xy / targetScreen.w;
    float2 delta = (fragmentUV - targetUV) * _ScaledScreenParams.xy / _ScaledScreenParams.y;
    return (1.0 - smoothstep(_NCSeeRadius - _NCSeeSoft, _NCSeeRadius, length(delta))) * _NCSeeStrength;
}

// 4×4 디더로 잘라 낸다(불투명 렌더링 그대로라 정렬 문제 없음)
void NCSeeThroughClip(float4 positionCS)
{
    float amount = max(NCSeeAmount(_NCSee0, positionCS), NCSeeAmount(_NCSee1, positionCS));
    if (amount <= 0.0)
    {
        return;
    }

    const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
    uint2 pixel = uint2(positionCS.xy) % 4;
    float threshold = (bayer[pixel.y * 4 + pixel.x] + 0.5) / 16.0;
    clip(threshold - amount);
}

#endif
