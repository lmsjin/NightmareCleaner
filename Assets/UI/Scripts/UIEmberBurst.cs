using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Screen Space - Overlay / Camera 캔버스 모두에서 동작하는 UI 전용 불티(Ember) 연출 스크립트.
/// 폭발 순간 사방·위쪽으로 흩날리는 불티(Burst)와, 이후 은은하게 피어오르는 잔불(Ambient)을 생성합니다.
/// </summary>
public class UIEmberBurst : MonoBehaviour
{
    [Header("Visual")]
    [SerializeField] Sprite emberSprite;
    [SerializeField] Material emberMaterial;

    [Header("Burst Settings (폭발 순간)")]
    [SerializeField] bool autoPlayOnEnable = true;
    [SerializeField] float burstDelay = 3.9f;
    [SerializeField] int burstCount = 45;
    [SerializeField] Vector2 burstOrigin = Vector2.zero;
    [SerializeField] float burstRadius = 60f;
    [SerializeField] Vector2 burstSpeedRange = new Vector2(180f, 620f);
    [SerializeField] float upwardBias = 220f;
    [SerializeField] Vector2 emberSizeRange = new Vector2(8f, 26f);
    [SerializeField] Vector2 lifetimeRange = new Vector2(0.9f, 2.2f);

    [Header("Ambient Embers (밑에서 올라오는 잔불)")]
    [SerializeField] bool emitAmbient = true;
    [SerializeField] float ambientStartDelay = 4.05f; // BlackImage가 완전히 사라진 직후(4.03초 이후)
    [SerializeField] float ambientSpawnInterval = 0.14f;
    [SerializeField] Vector2 ambientSpawnArea = new Vector2(1600f, 80f);
    [SerializeField] float ambientSpawnY = -520f;

    [Header("Colors")]
    [SerializeField] Color startColor = new Color(1f, 0.92f, 0.55f, 1f);
    [SerializeField] Color midColor = new Color(1f, 0.45f, 0.08f, 1f);
    [SerializeField] Color endColor = new Color(0.9f, 0.12f, 0.02f, 0f);

    class Ember
    {
        public RectTransform rect;
        public Image image;
        public Vector2 velocity;
        public float age;
        public float lifetime;
        public float baseSize;
        public float swayFreq;
        public float swayAmp;
        public float phase;
    }

    readonly List<Ember> active = new List<Ember>();
    readonly Stack<Ember> pool = new Stack<Ember>();

    Image blackImage;
    float delayTimer;
    bool burstFired;
    float ambientTimer;

    void Awake()
    {
        if (transform.parent != null)
        {
            Transform blackTr = transform.parent.Find("BlackImage");
            if (blackTr != null)
                blackImage = blackTr.GetComponent<Image>();
        }
    }

    void OnEnable()
    {
        delayTimer = 0f;
        burstFired = false;
        ambientTimer = 0f;
    }

    void OnDisable()
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            Recycle(i);
        }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        delayTimer += dt;

        if (autoPlayOnEnable && !burstFired && delayTimer >= burstDelay)
        {
            TriggerBurst();
        }

        bool isBlackHidden = (blackImage == null) || (blackImage.color.a <= 0.05f);
        if (emitAmbient && isBlackHidden && delayTimer >= ambientStartDelay)
        {
            ambientTimer += dt;
            if (ambientTimer >= ambientSpawnInterval)
            {
                ambientTimer = 0f;
                SpawnAmbientEmber();
            }
        }

        for (int i = active.Count - 1; i >= 0; i--)
        {
            Ember e = active[i];
            e.age += dt;
            if (e.age >= e.lifetime)
            {
                Recycle(i);
                continue;
            }

            float t = e.age / e.lifetime;

            // 공기 저항 + 위로 떠오르는 부력 + 좌우 일렁임
            e.velocity *= Mathf.Exp(-1.6f * dt);
            e.velocity.y += 90f * dt;
            float sway = Mathf.Sin((e.age * e.swayFreq) + e.phase) * e.swayAmp;

            Vector2 pos = e.rect.anchoredPosition;
            pos += (e.velocity + new Vector2(sway, 0f)) * dt;
            e.rect.anchoredPosition = pos;

            // 크기 축소 (끝으로 갈수록 작아짐)
            float scale = Mathf.Lerp(1f, 0.15f, t * t);
            e.rect.sizeDelta = Vector2.one * (e.baseSize * scale);

            // 색상 전환 (밝은 금빛 -> 주황 -> 붉은 잔광 소멸) + 미세 깜빡임
            Color c = t < 0.35f
                ? Color.Lerp(startColor, midColor, t / 0.35f)
                : Color.Lerp(midColor, endColor, (t - 0.35f) / 0.65f);
            float flicker = 0.8f + 0.2f * Mathf.Sin(e.age * 22f + e.phase);
            c.a *= flicker;
            e.image.color = c;
        }
    }

    /// <summary>
    /// Animation Event 또는 코드에서 직접 호출할 수 있는 불티 폭발 메서드.
    /// </summary>
    public void TriggerBurst()
    {
        burstFired = true;
        for (int i = 0; i < burstCount; i++)
        {
            SpawnBurstEmber();
        }
    }

    void SpawnBurstEmber()
    {
        Ember e = GetEmber();
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float speed = Random.Range(burstSpeedRange.x, burstSpeedRange.y);
        Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        e.rect.anchoredPosition = burstOrigin + dir * Random.Range(0f, burstRadius);
        e.velocity = dir * speed + new Vector2(0f, Random.Range(upwardBias * 0.4f, upwardBias * 1.2f));
        e.age = 0f;
        e.lifetime = Random.Range(lifetimeRange.x, lifetimeRange.y);
        e.baseSize = Random.Range(emberSizeRange.x, emberSizeRange.y);
        e.swayFreq = Random.Range(3f, 7f);
        e.swayAmp = Random.Range(25f, 80f);
        e.phase = Random.Range(0f, Mathf.PI * 2f);
        e.rect.sizeDelta = Vector2.one * e.baseSize;
        e.image.color = startColor;

        active.Add(e);
    }

    void SpawnAmbientEmber()
    {
        Ember e = GetEmber();
        float x = Random.Range(-ambientSpawnArea.x * 0.5f, ambientSpawnArea.x * 0.5f);
        float y = ambientSpawnY + Random.Range(-ambientSpawnArea.y * 0.5f, ambientSpawnArea.y * 0.5f);

        e.rect.anchoredPosition = new Vector2(x, y);
        e.velocity = new Vector2(Random.Range(-25f, 25f), Random.Range(60f, 160f));
        e.age = 0f;
        e.lifetime = Random.Range(2.2f, 4.2f);
        e.baseSize = Random.Range(emberSizeRange.x * 0.6f, emberSizeRange.y * 0.7f);
        e.swayFreq = Random.Range(2f, 4.5f);
        e.swayAmp = Random.Range(20f, 55f);
        e.phase = Random.Range(0f, Mathf.PI * 2f);
        e.rect.sizeDelta = Vector2.one * e.baseSize;
        e.image.color = midColor;

        active.Add(e);
    }

    Ember GetEmber()
    {
        if (pool.Count > 0)
        {
            Ember reused = pool.Pop();
            reused.rect.gameObject.SetActive(true);
            return reused;
        }

        GameObject go = new GameObject("Ember", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(transform, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);

        Image img = go.GetComponent<Image>();
        img.sprite = emberSprite;
        img.material = emberMaterial;
        img.raycastTarget = false;

        return new Ember { rect = rt, image = img };
    }

    void Recycle(int index)
    {
        Ember e = active[index];
        e.rect.gameObject.SetActive(false);
        pool.Push(e);
        active.RemoveAt(index);
    }
}
