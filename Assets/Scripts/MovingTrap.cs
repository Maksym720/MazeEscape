using UnityEngine;
using UnityEngine.SceneManagement;

public class MovingTrap : MonoBehaviour
{
    [Header("Movement Endpoints")]
    [SerializeField] private Transform pointA;
    [SerializeField] private Transform pointB;
    [Tooltip("Використовується, якщо pointA / pointB не задані в інспекторі.")]
    [SerializeField] private Vector2 localMoveOffset = new Vector2(0f, 2f);

    [Header("Trap Parameters")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float waitAtEnds = 0.2f;
    [SerializeField] private float spinSpeed = 180f;
    [SerializeField] private string defeatReason = "Pułapka";

    private Rigidbody2D rb;
    private Vector2 worldStart;
    private Vector2 worldEnd;
    private bool movingToEnd = true;
    private float waitTimer;

    public void ConfigurePath(Vector2 startPos, Vector2 endPos, float speed = 3f)
    {
        worldStart = startPos;
        worldEnd = endPos;
        moveSpeed = Mathf.Max(0.1f, speed);
        transform.position = startPos;
        if (rb != null)
        {
            rb.position = startPos;
        }
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
        }
    }

    private void Start()
    {
        if (pointA != null && pointB != null)
        {
            worldStart = pointA.position;
            worldEnd = pointB.position;
        }
        else if (worldStart == Vector2.zero && worldEnd == Vector2.zero)
        {
            worldStart = transform.position;
            worldEnd = worldStart + localMoveOffset;
        }
    }

    private void Update()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            return;
        }

        if (Mathf.Abs(spinSpeed) > 0.01f)
        {
            transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
        }
    }

    private void FixedUpdate()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            return;
        }

        if (waitTimer > 0f)
        {
            waitTimer -= Time.fixedDeltaTime;
            return;
        }

        Vector2 currentPos = rb != null ? rb.position : (Vector2)transform.position;
        Vector2 target = movingToEnd ? worldEnd : worldStart;
        Vector2 nextPos = Vector2.MoveTowards(currentPos, target, moveSpeed * Time.fixedDeltaTime);

        if (rb != null)
        {
            rb.MovePosition(nextPos);
        }
        else
        {
            transform.position = nextPos;
        }

        if (Vector2.Distance(nextPos, target) <= 0.01f)
        {
            movingToEnd = !movingToEnd;
            waitTimer = waitAtEnds;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            TriggerTrapHit();
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            TriggerTrapHit();
        }
    }

    private void TriggerTrapHit()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayHazardHit();
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.GameOver(defeatReason);
        }
        else
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 a = pointA != null ? pointA.position : transform.position;
        Vector3 b = pointB != null ? pointB.position : transform.position + (Vector3)localMoveOffset;

        Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.9f);
        Gizmos.DrawLine(a, b);
        Gizmos.DrawWireSphere(a, 0.15f);
        Gizmos.DrawWireSphere(b, 0.15f);
    }
}
