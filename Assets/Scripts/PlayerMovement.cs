using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float speed = 5f;

    private Rigidbody2D rb;
    private Vector2 movement;

    public float Speed
    {
        get => speed;
        set => speed = Mathf.Max(0f, value);
    }

    public void TeleportTo(Vector2 worldPos)
    {
        movement = Vector2.zero;
        transform.position = worldPos;
        if (rb != null)
        {
            rb.position = worldPos;
            rb.linearVelocity = Vector2.zero;
        }
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        if (rb == null)
        {
            enabled = false;
            return;
        }

        PlayerMovement[] components = GetComponents<PlayerMovement>();
        if (components.Length > 1 && components[0] != this)
        {
            enabled = false;
            return;
        }

        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
    }

    private void Update()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            movement = Vector2.zero;
            return;
        }

        float moveX = 0f;
        float moveY = 0f;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
                moveX -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
                moveX += 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
                moveY += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
                moveY -= 1f;
        }
#if ENABLE_LEGACY_INPUT_MANAGER
        else
        {
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
                moveX -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
                moveX += 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
                moveY += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
                moveY -= 1f;
        }
#endif

        movement = new Vector2(moveX, moveY).normalized;
    }

    private void FixedUpdate()
    {
        if (rb == null) return;

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        rb.linearVelocity = movement * speed;
    }

    private void OnDisable()
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }
    }
}
