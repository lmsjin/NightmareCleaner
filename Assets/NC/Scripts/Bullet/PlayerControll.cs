
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class PlayerController : MonoBehaviour, IDamageable
{
    [Header("이동 설정")]
    public float moveSpeed = 4.5f;
    private CharacterController controller;

    [Header("체력 설정")]
    public float maxHP = 100f;
    private float currentHP;
    public float hitGuard = 0.5f;
    private float lastHitTime = -999f;

    [Header("일반 총알")]
    public GameObject normalBulletPrefab;

    [Header("과충전 총알")]
    public GameObject chargedBulletPrefab;

    [Header("발사 설정")]
    public Transform firePoint;
    public float damage = 20f;
    public float fireInterval = 0.25f;
    public float bulletSpeed = 14f;
    public float bulletRange = 9f;

    private float lastFireTime;

    [Header("탄창 설정")]
    public int maxAmmo = 12;
    private int currentAmmo;
    public float reloadTime = 1.8f;
    private bool isReloading;

    [Header("과충전 설정")]
    public bool isCharged = false;

    void Start()
    {
        controller = GetComponent<CharacterController>();

        if (controller == null)
        {
            Debug.LogError("CharacterController가 없습니다!");
            enabled = false;
            return;
        }

        currentHP = maxHP;
        currentAmmo = maxAmmo;
    }

    void Update()
    {
        if (Keyboard.current == null) return;

        Move();

        // E키로 일반 / 과충전 전환
        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            ToggleChargedMode();
        }

        // 스페이스바 발사
        if (Keyboard.current.spaceKey.isPressed)
        {
            Shoot();
        }

        // R키 재장전
        if (Keyboard.current.rKey.wasPressedThisFrame)
        {
            Reload();
        }
    }

    void Move()
    {
        Vector3 move = Vector3.zero;

        if (Keyboard.current.wKey.isPressed)
            move.z += 1;

        if (Keyboard.current.sKey.isPressed)
            move.z -= 1;

        if (Keyboard.current.aKey.isPressed)
            move.x -= 1;

        if (Keyboard.current.dKey.isPressed)
            move.x += 1;

        move.Normalize();

        controller.Move(move * moveSpeed * Time.deltaTime);

        if (move != Vector3.zero)
        {
            transform.forward = move;
        }
    }

    // 과충전 모드 전환
    void ToggleChargedMode()
    {
        isCharged = !isCharged;

        if (isCharged)
        {
            Debug.Log("과충전 모드 ON!");
        }
        else
        {
            Debug.Log("일반 모드 ON!");
        }
    }

    // 총알 발사
    void Shoot()
    {
        if (isReloading) return;
        if (currentAmmo <= 0) return;
        if (Time.time < lastFireTime + fireInterval) return;
        if (firePoint == null) return;

        GameObject selectedBullet = isCharged
            ? chargedBulletPrefab
            : normalBulletPrefab;

        if (selectedBullet == null)
        {
            Debug.LogError("총알 프리팹이 연결되지 않았습니다!");
            return;
        }

        lastFireTime = Time.time;
        currentAmmo--;

        GameObject bullet = Instantiate(
            selectedBullet,
            firePoint.position,
            firePoint.rotation
        );

        // 플레이어와 총알 충돌 무시
        Collider[] playerColliders =
            GetComponentsInChildren<Collider>();

        Collider[] bulletColliders =
            bullet.GetComponentsInChildren<Collider>();

        foreach (Collider playerCol in playerColliders)
        {
            foreach (Collider bulletCol in bulletColliders)
            {
                Physics.IgnoreCollision(playerCol, bulletCol);
            }
        }

        Bullet bulletScript = bullet.GetComponent<Bullet>();

        if (bulletScript != null)
        {
            bulletScript.damage = damage;
            bulletScript.speed = bulletSpeed;
            bulletScript.maxRange = bulletRange;
        }

        Debug.Log(isCharged ? "과충전 탄환 발사!" : "일반 탄환 발사!");
    }

    // 재장전
    void Reload()
    {
        if (isReloading || currentAmmo == maxAmmo)
            return;

        StartCoroutine(ReloadCoroutine());
    }

    IEnumerator ReloadCoroutine()
    {
        isReloading = true;

        Debug.Log("재장전 중...");

        yield return new WaitForSeconds(reloadTime);

        currentAmmo = maxAmmo;
        isReloading = false;

        Debug.Log("재장전 완료!");
    }

    // 피해 받기
    public void TakeDamage(float amount)
    {
        if (Time.time < lastHitTime + hitGuard)
            return;

        lastHitTime = Time.time;
        currentHP -= amount;

        Debug.Log("현재 체력: " + currentHP);

        if (currentHP <= 0)
        {
            Die();
        }
    }

    void Die()
    {
        Debug.Log("플레이어 사망!");
        gameObject.SetActive(false);
    }
}
