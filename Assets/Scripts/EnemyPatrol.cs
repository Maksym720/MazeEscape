using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyPatrol : MonoBehaviour
{
    public enum AIMode
    {
        ChasePlayerAStar,
        ClosedWaypointPatrol,
        PatrolAndChaseInRange
    }

    [Header("AI Behavior Mode")]
    [SerializeField] private AIMode aiMode = AIMode.ChasePlayerAStar;
    [SerializeField] private float speed = 2.5f;
    [SerializeField] private float detectionRange = 25f;
    [SerializeField] private Transform playerTarget;
    [SerializeField] private LayerMask wallLayer;

    [Header("Optional Closed Path Waypoints (GDD §8)")]
    [SerializeField] private Transform[] patrolWaypoints;

    [Header("A* Pathfinding Settings")]
    [SerializeField] private float gridCellSize = 0.25f;
    [SerializeField] private float clearanceRadius = 0.24f;
    [SerializeField] private float repathInterval = 0.25f;
    [SerializeField] private int maxSearchNodes = 1200;

    private Rigidbody2D rb;
    private Vector2 currentMoveDir;
    private readonly List<Vector2> currentPath = new List<Vector2>();
    private int currentWaypointIndex;
    private int patrolPointIndex;
    private float nextRepathTime;
    private Vector2 lastProgressPos;
    private float stuckTimer;

    private struct PathNode
    {
        public Vector2Int Coord;
        public float G;
        public float F;
    }

    private static readonly Vector2Int[] NeighborDirs =
    {
        new Vector2Int(0, 1),
        new Vector2Int(0, -1),
        new Vector2Int(-1, 0),
        new Vector2Int(1, 0),
        new Vector2Int(1, 1),
        new Vector2Int(1, -1),
        new Vector2Int(-1, 1),
        new Vector2Int(-1, -1)
    };

    public void ConfigureSpeed(float newSpeed)
    {
        speed = Mathf.Max(0.2f, newSpeed);
    }

    public void ConfigureAI(float newSpeed, float newDetectionRange)
    {
        speed = Mathf.Max(0.2f, newSpeed);
        detectionRange = Mathf.Max(2f, newDetectionRange);
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        if (wallLayer.value == 0)
        {
            int wallMask = LayerMask.GetMask("Wall");
            wallLayer = wallMask != 0 ? wallMask : Physics2D.DefaultRaycastLayers;
        }
    }

    private void Start()
    {
        AcquirePlayerTarget();
        PickRandomCardinalDirection();
        lastProgressPos = rb.position;
        nextRepathTime = Time.time + Random.Range(0.02f, repathInterval);
    }

    private void Update()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            currentMoveDir = Vector2.zero;
            return;
        }

        if (aiMode == AIMode.ClosedWaypointPatrol)
        {
            UpdateClosedWaypointPatrol();
            return;
        }

        AcquirePlayerTarget();
        if (playerTarget == null)
        {
            UpdateClosedWaypointPatrol();
            return;
        }

        Vector2 currentPos = rb.position;
        Vector2 targetPos = playerTarget.position;
        float distToPlayer = Vector2.Distance(currentPos, targetPos);

        if (distToPlayer > detectionRange)
        {
            currentPath.Clear();
            if (aiMode == AIMode.PatrolAndChaseInRange && patrolWaypoints != null && patrolWaypoints.Length > 0)
            {
                UpdateClosedWaypointPatrol();
            }
            else
            {
                UpdateCorridorRoam(currentPos);
            }
            return;
        }

        if (HasDirectLineOfSight(currentPos, targetPos))
        {
            currentPath.Clear();
            Vector2 delta = targetPos - currentPos;
            currentMoveDir = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector2.zero;
            return;
        }

        if (Time.time >= nextRepathTime)
        {
            nextRepathTime = Time.time + repathInterval;
            RebuildPathAStar(currentPos, targetPos);
        }

        FollowCurrentPath(currentPos);
    }

    private void FixedUpdate()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        if ((rb.position - lastProgressPos).sqrMagnitude < 0.0004f)
        {
            stuckTimer += Time.fixedDeltaTime;
            if (stuckTimer > 0.35f)
            {
                stuckTimer = 0f;
                PickOpenCardinalDirection();
                nextRepathTime = Time.time + 0.15f;
            }
        }
        else
        {
            stuckTimer = 0f;
            lastProgressPos = rb.position;
        }

        rb.MovePosition(rb.position + currentMoveDir * (speed * Time.fixedDeltaTime));
    }

    private void AcquirePlayerTarget()
    {
        if (playerTarget != null) return;
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTarget = playerObj.transform;
        }
    }

    private void UpdateClosedWaypointPatrol()
    {
        if (patrolWaypoints == null || patrolWaypoints.Length == 0)
        {
            return;
        }

        Transform targetWp = patrolWaypoints[patrolPointIndex % patrolWaypoints.Length];
        if (targetWp == null) return;

        Vector2 delta = (Vector2)targetWp.position - rb.position;
        if (delta.magnitude <= 0.15f)
        {
            patrolPointIndex = (patrolPointIndex + 1) % patrolWaypoints.Length;
            targetWp = patrolWaypoints[patrolPointIndex];
            if (targetWp != null)
            {
                delta = (Vector2)targetWp.position - rb.position;
            }
        }

        currentMoveDir = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector2.zero;
    }

    private void UpdateCorridorRoam(Vector2 currentPos)
    {
        bool blockedAhead = currentMoveDir.sqrMagnitude < 0.01f ||
                            Physics2D.CircleCast(currentPos, clearanceRadius * 0.8f, currentMoveDir.normalized, 0.48f, wallLayer).collider != null;

        if (blockedAhead || Time.time >= nextRepathTime)
        {
            nextRepathTime = Time.time + Random.Range(0.9f, 1.6f);
            Vector2[] directions = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
            List<Vector2> candidates = new List<Vector2>(4);
            Vector2 reverseDir = -currentMoveDir.normalized;

            for (int i = 0; i < directions.Length; i++)
            {
                if (Vector2.Dot(directions[i], reverseDir) > 0.85f) continue;
                RaycastHit2D hit = Physics2D.CircleCast(currentPos, clearanceRadius * 0.8f, directions[i], 1.15f, wallLayer);
                if (hit.collider == null)
                {
                    candidates.Add(directions[i]);
                }
            }

            if (candidates.Count > 0)
            {
                currentMoveDir = candidates[Random.Range(0, candidates.Count)];
            }
            else
            {
                PickOpenCardinalDirection();
            }
        }
    }

    private bool HasDirectLineOfSight(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float dist = delta.magnitude;
        if (dist < 0.05f) return true;

        RaycastHit2D hit = Physics2D.CircleCast(from, clearanceRadius * 0.85f, delta / dist, dist, wallLayer);
        return hit.collider == null;
    }

    private void FollowCurrentPath(Vector2 currentPos)
    {
        if (currentPath.Count == 0 || currentWaypointIndex >= currentPath.Count)
        {
            return;
        }

        float waypointReachDist = Mathf.Max(0.12f, gridCellSize * 0.6f);
        while (currentWaypointIndex < currentPath.Count - 1 &&
               Vector2.Distance(currentPos, currentPath[currentWaypointIndex]) <= waypointReachDist)
        {
            currentWaypointIndex++;
        }

        Vector2 waypoint = currentPath[currentWaypointIndex];
        Vector2 delta = waypoint - currentPos;
        if (delta.sqrMagnitude > 0.0001f)
        {
            currentMoveDir = delta.normalized;
        }
    }

    private void RebuildPathAStar(Vector2 startWorld, Vector2 goalWorld)
    {
        Vector2Int startCell = WorldToCell(startWorld);
        Vector2Int goalCell = WorldToCell(goalWorld);

        if (!IsCellWalkable(startCell)) startCell = FindNearestWalkableCell(startCell, 3);
        if (!IsCellWalkable(goalCell)) goalCell = FindNearestWalkableCell(goalCell, 3);

        if (startCell == goalCell)
        {
            currentPath.Clear();
            currentPath.Add(goalWorld);
            currentWaypointIndex = 0;
            return;
        }

        List<PathNode> openSet = new List<PathNode>(64);
        HashSet<Vector2Int> closedSet = new HashSet<Vector2Int>();
        Dictionary<Vector2Int, Vector2Int> cameFrom = new Dictionary<Vector2Int, Vector2Int>();
        Dictionary<Vector2Int, float> gScore = new Dictionary<Vector2Int, float>();

        gScore[startCell] = 0f;
        openSet.Add(new PathNode { Coord = startCell, G = 0f, F = Heuristic(startCell, goalCell) });

        Vector2Int closestCell = startCell;
        float closestH = Heuristic(startCell, goalCell);
        int expanded = 0;
        bool reachedGoal = false;

        while (openSet.Count > 0 && expanded < maxSearchNodes)
        {
            int bestIdx = 0;
            for (int i = 1; i < openSet.Count; i++)
            {
                if (openSet[i].F < openSet[bestIdx].F) bestIdx = i;
            }

            PathNode current = openSet[bestIdx];
            int lastIdx = openSet.Count - 1;
            openSet[bestIdx] = openSet[lastIdx];
            openSet.RemoveAt(lastIdx);

            if (!closedSet.Add(current.Coord)) continue;
            expanded++;

            float currentH = Heuristic(current.Coord, goalCell);
            if (currentH < closestH)
            {
                closestH = currentH;
                closestCell = current.Coord;
            }

            if (current.Coord == goalCell)
            {
                reachedGoal = true;
                break;
            }

            for (int i = 0; i < NeighborDirs.Length; i++)
            {
                Vector2Int offset = NeighborDirs[i];
                Vector2Int neighbor = current.Coord + offset;

                if (closedSet.Contains(neighbor) || !IsCellWalkable(neighbor)) continue;

                bool isDiagonal = offset.x != 0 && offset.y != 0;
                if (isDiagonal)
                {
                    if (!IsCellWalkable(new Vector2Int(current.Coord.x + offset.x, current.Coord.y)) ||
                        !IsCellWalkable(new Vector2Int(current.Coord.x, current.Coord.y + offset.y)))
                    {
                        continue;
                    }
                }

                float stepCost = isDiagonal ? 1.4142f : 1f;
                float tentativeG = current.G + stepCost;

                if (!gScore.TryGetValue(neighbor, out float existingG) || tentativeG < existingG)
                {
                    cameFrom[neighbor] = current.Coord;
                    gScore[neighbor] = tentativeG;
                    openSet.Add(new PathNode
                    {
                        Coord = neighbor,
                        G = tentativeG,
                        F = tentativeG + Heuristic(neighbor, goalCell)
                    });
                }
            }
        }

        Vector2Int targetTraceCell = reachedGoal ? goalCell : closestCell;
        if (targetTraceCell == startCell) return;

        currentPath.Clear();
        Vector2Int step = targetTraceCell;
        while (step != startCell && cameFrom.TryGetValue(step, out Vector2Int parent))
        {
            currentPath.Add(CellToWorld(step));
            step = parent;
        }

        currentPath.Reverse();
        if (reachedGoal) currentPath.Add(goalWorld);
        currentWaypointIndex = 0;
    }

    private static float Heuristic(Vector2Int a, Vector2Int b)
    {
        int dx = Mathf.Abs(a.x - b.x);
        int dy = Mathf.Abs(a.y - b.y);
        int min = Mathf.Min(dx, dy);
        int max = Mathf.Max(dx, dy);
        return 1.4142f * min + (max - min);
    }

    private Vector2Int WorldToCell(Vector2 worldPos)
    {
        return new Vector2Int(Mathf.RoundToInt(worldPos.x / gridCellSize), Mathf.RoundToInt(worldPos.y / gridCellSize));
    }

    private Vector2 CellToWorld(Vector2Int cell)
    {
        return new Vector2(cell.x * gridCellSize, cell.y * gridCellSize);
    }

    private bool IsCellWalkable(Vector2Int cell)
    {
        Vector2 pos = CellToWorld(cell);
        Collider2D hit = Physics2D.OverlapCircle(pos, clearanceRadius, wallLayer);
        return hit == null || hit.isTrigger || hit.gameObject == gameObject || hit.CompareTag("Player");
    }

    private Vector2Int FindNearestWalkableCell(Vector2Int origin, int maxRadius)
    {
        for (int r = 1; r <= maxRadius; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                    Vector2Int candidate = new Vector2Int(origin.x + dx, origin.y + dy);
                    if (IsCellWalkable(candidate)) return candidate;
                }
            }
        }
        return origin;
    }

    private void PickRandomCardinalDirection()
    {
        Vector2[] directions = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
        currentMoveDir = directions[Random.Range(0, directions.Length)];
    }

    private void PickOpenCardinalDirection()
    {
        Vector2[] directions = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
        float bestDist = -1f;
        Vector2 bestDir = directions[Random.Range(0, directions.Length)];

        for (int i = 0; i < directions.Length; i++)
        {
            RaycastHit2D hit = Physics2D.CircleCast(rb.position, clearanceRadius * 0.8f, directions[i], 2f, wallLayer);
            float openDist = hit.collider == null ? 2f : hit.distance;
            if (openDist > bestDist)
            {
                bestDist = openDist;
                bestDir = directions[i];
            }
        }

        currentMoveDir = bestDir;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            HandlePlayerCaught();
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            HandlePlayerCaught();
            return;
        }

        if (collision.contactCount > 0)
        {
            Vector2 normal = collision.GetContact(0).normal;
            if (Vector2.Dot(currentMoveDir, normal) < -0.1f)
            {
                Vector2 slide = currentMoveDir - Vector2.Dot(currentMoveDir, normal) * normal;
                if (slide.sqrMagnitude > 0.04f)
                {
                    currentMoveDir = slide.normalized;
                }
                else
                {
                    PickOpenCardinalDirection();
                }
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            HandlePlayerCaught();
        }
    }

    private static void HandlePlayerCaught()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayHazardHit();
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.GameOver("Wróg");
        }
        else
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (patrolWaypoints != null && patrolWaypoints.Length > 1)
        {
            Gizmos.color = Color.red;
            for (int i = 0; i < patrolWaypoints.Length; i++)
            {
                Transform a = patrolWaypoints[i];
                Transform b = patrolWaypoints[(i + 1) % patrolWaypoints.Length];
                if (a != null && b != null)
                {
                    Gizmos.DrawLine(a.position, b.position);
                }
            }
        }
    }
}
