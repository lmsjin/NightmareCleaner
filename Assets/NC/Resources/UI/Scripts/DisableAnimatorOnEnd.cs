using UnityEngine;

[RequireComponent(typeof(Animator))]
public class DisableAnimatorOnEnd : MonoBehaviour
{
    Animator animator;
    bool waitFirstFrame;

    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    void OnEnable()
    {
        if (animator != null)
        {
            animator.enabled = true;
            waitFirstFrame = true;
        }
    }

    void Update()
    {
        if (animator == null || !animator.enabled)
            return;

        if (waitFirstFrame)
        {
            waitFirstFrame = false;
            return;
        }

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        if (!state.loop && state.normalizedTime >= 1f && !animator.IsInTransition(0))
        {
            FinishAnimation();
        }
    }

    // Animation Event로 특정 시점에 미리 끄고 싶을 때도 호출 가능
    public void OnAnimationEnd()
    {
        FinishAnimation();
    }

    void FinishAnimation()
    {
        if (animator != null)
            animator.enabled = false;

        foreach (var hover in GetComponentsInChildren<ButtonHoverScale>(true))
        {
            hover.RefreshOriginalScale();
        }
    }
}
