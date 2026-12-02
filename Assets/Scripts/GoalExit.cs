using UnityEngine;
using UnityEngine.SceneManagement;

public class GoalExit : MonoBehaviour
{
    [Header("Door Visuals")]
    [SerializeField] private SpriteRenderer doorRenderer;
    [SerializeField] private Color lockedColor = new Color(0.85f, 0.22f, 0.18f, 1f);
    [SerializeField] private Color unlockedColor = new Color(0.14f, 0.98f, 0f, 1f);

    private bool hasCompletedLevel;
    private bool wasUnlocked;
    private GameManager subscribedManager;

    private void Awake()
    {
        if (doorRenderer == null)
        {
            doorRenderer = GetComponent<SpriteRenderer>();
        }
    }

    private void Start()
    {
        BindGameManager();
        RefreshDoorState(playSoundOnUnlock: false);
    }

    private void OnEnable()
    {
        BindGameManager();
        RefreshDoorState(playSoundOnUnlock: false);
    }

    private void OnDisable()
    {
        UnbindGameManager();
    }

    private void BindGameManager()
    {
        if (subscribedManager != null || GameManager.Instance == null) return;

        subscribedManager = GameManager.Instance;
        subscribedManager.OnKeysChanged += HandleKeysChanged;
        subscribedManager.OnDoorsUnlocked += HandleDoorsUnlocked;
    }

    private void UnbindGameManager()
    {
        if (subscribedManager == null) return;

        subscribedManager.OnKeysChanged -= HandleKeysChanged;
        subscribedManager.OnDoorsUnlocked -= HandleDoorsUnlocked;
        subscribedManager = null;
    }

    private void HandleKeysChanged()
    {
        RefreshDoorState(playSoundOnUnlock: false);
    }

    private void HandleDoorsUnlocked()
    {
        RefreshDoorState(playSoundOnUnlock: true);
    }

    private void RefreshDoorState(bool playSoundOnUnlock)
    {
        bool isUnlocked = GameManager.Instance == null || GameManager.Instance.CanExit();

        if (doorRenderer != null)
        {
            doorRenderer.color = isUnlocked ? unlockedColor : lockedColor;
        }

        if (playSoundOnUnlock && isUnlocked && !wasUnlocked && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayDoorUnlock();
        }

        wasUnlocked = isUnlocked;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (hasCompletedLevel || !collision.CompareTag("Player")) return;

        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.CanExit())
            {
                hasCompletedLevel = true;
                GameManager.Instance.CompleteLevel();
            }
            else
            {
                Debug.Log("Drzwi są zamknięte! Zbierz wszystkie klucze.");
            }
        }
        else
        {
            hasCompletedLevel = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
