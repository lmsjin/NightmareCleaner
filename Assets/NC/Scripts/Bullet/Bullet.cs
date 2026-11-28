
using UnityEngine;

public class Bullet : MonoBehaviour
{
    [Header("총알 설정")]
    public float damage = 20f;
    public float speed = 14f;
    public float maxRange = 9f;

    private Vector3 startPosition;
    private Rigidbody rb;

    void Start()
    {
        startPosition = transform.position;

        rb = GetComponent<Rigidbody>();

        if (rb == null)
        {
            Debug.LogError("총알에 Rigidbody가 없습니다!");
            Destroy(gameObject);
            return;
        }

        // 중력 비활성화
        rb.useGravity = false;

        // 총알 발사 방향 설정
        rb.linearVelocity = transform.forward * speed;

        // 5초 후 자동 삭제
        Destroy(gameObject, 5f);
    }

    void Update()
    {
        // 이동 거리 확인
        float distance = Vector3.Distance(
            startPosition,
            transform.position
        );

        // 최대 사거리 도달 시 삭제
        if (distance >= maxRange)
        {
            Destroy(gameObject);
        }
    }

    // 충돌 처리
    void OnCollisionEnter(Collision collision)
    {
        IDamageable target =
            collision.gameObject.GetComponent<IDamageable>();

        if (target != null)
        {
            target.TakeDamage(damage);
        }

        Destroy(gameObject);
    }
}
