using UnityEngine;

public class BonusCollectible : MonoBehaviour
{
    [Header("Bonus Settings (Dodatkowe znaleziska)")]
    [SerializeField] private int pointsValue = 50;
    [SerializeField] private bool enablePulseAnimation = true;
    [SerializeField] private float pulseSpeed = 3.5f;
    [SerializeField] private float pulseScaleAmount = 0.12f;

    private Vector3 baseScale;
    private float phaseOffset;
    private bool isCollected;

    private void Awake()
    {
        baseScale = transform.localScale;
        phaseOffset = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Update()
    {
        if (!enablePulseAnimation) return;
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;

        float factor = 1f + Mathf.Sin(Time.time * pulseSpeed + phaseOffset) * pulseScaleAmount;
        transform.localScale = baseScale * factor;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isCollected || !other.CompareTag("Player")) return;

        isCollected = true;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayBonusPickup();
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddScore(pointsValue);
        }

        Destroy(gameObject);
    }
}
