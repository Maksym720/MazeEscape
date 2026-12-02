using UnityEngine;

public class KeyItem : MonoBehaviour
{
    [Header("Key Settings")]
    [SerializeField] private int scoreBonus = 25;
    [SerializeField] private bool enableIdlePulse = true;
    [SerializeField] private float pulseSpeed = 4f;
    [SerializeField] private float pulseAmount = 0.1f;

    private Vector3 initialScale;
    private float phaseOffset;
    private bool isCollected;

    private void Awake()
    {
        initialScale = transform.localScale;
        phaseOffset = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Update()
    {
        if (!enableIdlePulse) return;
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;

        float factor = 1f + Mathf.Sin(Time.time * pulseSpeed + phaseOffset) * pulseAmount;
        transform.localScale = initialScale * factor;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isCollected || !collision.CompareTag("Player")) return;

        isCollected = true;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayKeyPickup();
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.CollectKey(scoreBonus);
        }

        Destroy(gameObject);
    }
}
