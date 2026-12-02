using System;
using System.Collections.Generic;
using UnityEngine;

public class MazeLevelGenerator : MonoBehaviour
{
    private const int CurrentBalanceVersion = 2;

    public static MazeLevelGenerator Instance { get; private set; }

    [Serializable]
    public class LevelDefinition
    {
        public string title = "Poziom 1";
        [Tooltip("Якщо увімкнено, залишає ручну розстановку стін на сцені замість генерації нового лабіринту.")]
        public bool keepSceneLayout;
        [Tooltip("Прибирає всі глухі кути (як у Pac-Man), щоб кожна клітинка мала щонайменше 2 виходи.")]
        public bool eliminateDeadEnds = true;
        [Tooltip("Створює просторий перехресток на 4 сторони навколо старту гравця замість спавну в кутку.")]
        public bool openStartHub = true;
        [Range(5, 25)] public int columns = 9;
        [Range(5, 19)] public int rows = 6;
        public float cellSize = 1.82f;
        [Range(0f, 0.5f)] public float loopChance = 0.36f;
        public int keysCount = 2;
        public float timeLimit = 70f;
        public int enemiesCount = 1;
        public float enemySpeed = 1.85f;
        public float enemyDetectionRange = 10.5f;
        public int minEnemySpawnDistance = 6;
        public int trapsCount = 1;
        public int bonusCoinsCount = 3;
        public Color wallColor = new Color(0.22f, 0.56f, 0.68f, 1f);
        public Color floorColor = new Color(0.09f, 0.13f, 0.20f, 1f);
    }

    [Header("Levels Progression (GDD §7)")]
    [SerializeField] private bool augmentHandcraftedSceneWithTrapsAndBonuses = true;
    [SerializeField, HideInInspector] private int balanceVersion;
    [SerializeField] private LevelDefinition[] levels = CreateDefaultLevels();

    public static LevelDefinition[] CreateDefaultLevels()
    {
        return new[]
        {
            new LevelDefinition
            {
                title = "Poziom 1 — Łatwy",
                keepSceneLayout = false,
                eliminateDeadEnds = true,
                openStartHub = true,
                columns = 9,
                rows = 6,
                cellSize = 1.82f,
                loopChance = 0.36f,
                keysCount = 2,
                timeLimit = 70f,
                enemiesCount = 1,
                enemySpeed = 1.85f,
                enemyDetectionRange = 10.5f,
                minEnemySpawnDistance = 6,
                trapsCount = 1,
                bonusCoinsCount = 3,
                wallColor = new Color(0.22f, 0.58f, 0.70f, 1f),
                floorColor = new Color(0.09f, 0.13f, 0.20f, 1f)
            },
            new LevelDefinition
            {
                title = "Poziom 2 — Średni",
                keepSceneLayout = false,
                eliminateDeadEnds = true,
                openStartHub = true,
                columns = 11,
                rows = 7,
                cellSize = 1.70f,
                loopChance = 0.38f,
                keysCount = 3,
                timeLimit = 80f,
                enemiesCount = 2,
                enemySpeed = 2.05f,
                enemyDetectionRange = 9.2f,
                minEnemySpawnDistance = 7,
                trapsCount = 2,
                bonusCoinsCount = 4,
                wallColor = new Color(0.68f, 0.46f, 0.20f, 1f),
                floorColor = new Color(0.12f, 0.11f, 0.17f, 1f)
            },
            new LevelDefinition
            {
                title = "Poziom 3 — Trudny",
                keepSceneLayout = false,
                eliminateDeadEnds = false,
                openStartHub = true,
                columns = 13,
                rows = 9,
                cellSize = 1.55f,
                loopChance = 0.28f,
                keysCount = 4,
                timeLimit = 95f,
                enemiesCount = 3,
                enemySpeed = 2.65f,
                enemyDetectionRange = 18f,
                minEnemySpawnDistance = 7,
                trapsCount = 3,
                bonusCoinsCount = 5,
                wallColor = new Color(0.66f, 0.24f, 0.38f, 1f),
                floorColor = new Color(0.13f, 0.09f, 0.14f, 1f)
            }
        };
    }

    [Header("Optional Prefab Overrides")]
    [SerializeField] private GameObject keyPrefab;
    [SerializeField] private GameObject goalPrefab;
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private GameObject trapPrefab;
    [SerializeField] private GameObject bonusPrefab;

    [Header("Object Palette")]
    [SerializeField] private Color keyColor = new Color(1f, 0.92f, 0.2f, 1f);
    [SerializeField] private Color bonusColor = new Color(0.25f, 0.88f, 1f, 1f);
    [SerializeField] private Color trapColor = new Color(1f, 0.38f, 0.12f, 1f);
    [SerializeField] private Color enemyColor = new Color(0.95f, 0.18f, 0.22f, 1f);

    private GameObject generatedRoot;
    private static Sprite cachedSquareSprite;
    private static Sprite cachedCircleSprite;

    public int LevelCount => levels != null && levels.Length > 0 ? levels.Length : 3;

    public string GetLevelTitle(int levelNumber)
    {
        return GetDefinition(levelNumber).title;
    }

    public void ResetToDefaultLevels()
    {
        levels = CreateDefaultLevels();
        balanceVersion = CurrentBalanceVersion;
    }

    private void Reset()
    {
        ResetToDefaultLevels();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        EnsureBalanceUpgraded();
    }

    private void EnsureBalanceUpgraded()
    {
        if (balanceVersion < CurrentBalanceVersion || levels == null || levels.Length == 0)
        {
            levels = CreateDefaultLevels();
            balanceVersion = CurrentBalanceVersion;
        }
    }

    public LevelDefinition GetDefinition(int levelNumber)
    {
        EnsureBalanceUpgraded();
        if (levels == null || levels.Length == 0)
        {
            return new LevelDefinition();
        }

        int idx = Mathf.Clamp(levelNumber - 1, 0, levels.Length - 1);
        return levels[idx];
    }

    public void BuildLevel(int levelNumber)
    {
        LevelDefinition def = GetDefinition(levelNumber);

        if (generatedRoot != null)
        {
            generatedRoot.SetActive(false);
            Destroy(generatedRoot);
        }

        generatedRoot = new GameObject($"GeneratedLevel_{levelNumber}");

        if (def.keepSceneLayout)
        {
            SetupHandcraftedSceneLevel(def);
        }
        else
        {
            ClearExistingDynamicLevelObjects();
            GenerateProceduralMaze(def, levelNumber);
        }
    }

    private void SetupHandcraftedSceneLevel(LevelDefinition def)
    {
        int existingKeys = FindObjectsByType<KeyItem>().Length;

        if (augmentHandcraftedSceneWithTrapsAndBonuses)
        {
            int wallMask = GetWallLayerMask();

            if (existingKeys < def.keysCount)
            {
                Vector2[] extraKeyCandidates =
                {
                    new Vector2(3.5f, -3.2f),
                    new Vector2(5.5f, 0.5f),
                    new Vector2(2.0f, 3.2f)
                };

                int toSpawn = def.keysCount - existingKeys;
                for (int i = 0; i < extraKeyCandidates.Length && toSpawn > 0; i++)
                {
                    if (IsAreaClear(extraKeyCandidates[i], 0.45f, wallMask))
                    {
                        SpawnKey(extraKeyCandidates[i]);
                        existingKeys++;
                        toSpawn--;
                    }
                }
            }

            if (FindObjectsByType<MovingTrap>().Length == 0 && def.trapsCount > 0)
            {
                Vector2 trapA = new Vector2(3.2f, -2.5f);
                Vector2 trapB = new Vector2(3.2f, 2.5f);
                if (IsAreaClear(trapA, 0.45f, wallMask) && IsAreaClear(trapB, 0.45f, wallMask))
                {
                    SpawnTrap(trapA, trapB, 2.8f);
                }
            }

            if (FindObjectsByType<BonusCollectible>().Length == 0 && def.bonusCoinsCount > 0)
            {
                Vector2[] bonusSpots =
                {
                    new Vector2(-6.95f, -3.8f),
                    new Vector2(1.8f, 3.6f),
                    new Vector2(6.5f, -3.5f)
                };

                int spawned = 0;
                for (int i = 0; i < bonusSpots.Length && spawned < def.bonusCoinsCount; i++)
                {
                    if (IsAreaClear(bonusSpots[i], 0.35f, wallMask))
                    {
                        SpawnBonus(bonusSpots[i]);
                        spawned++;
                    }
                }
            }
        }

        EnemyPatrol[] enemies = FindObjectsByType<EnemyPatrol>();
        for (int i = 0; i < enemies.Length; i++)
        {
            enemies[i].ConfigureAI(def.enemySpeed, def.enemyDetectionRange);
        }

        if (GameManager.Instance != null)
        {
            int finalKeys = FindObjectsByType<KeyItem>().Length;
            GameManager.Instance.ConfigureForLevel(finalKeys, def.timeLimit);
        }
    }

    private void ClearExistingDynamicLevelObjects()
    {
        KeyItem[] keys = FindObjectsByType<KeyItem>();
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i].gameObject.SetActive(false);
            Destroy(keys[i].gameObject);
        }

        GoalExit[] goals = FindObjectsByType<GoalExit>();
        for (int i = 0; i < goals.Length; i++)
        {
            goals[i].gameObject.SetActive(false);
            Destroy(goals[i].gameObject);
        }

        EnemyPatrol[] enemies = FindObjectsByType<EnemyPatrol>();
        for (int i = 0; i < enemies.Length; i++)
        {
            enemies[i].gameObject.SetActive(false);
            Destroy(enemies[i].gameObject);
        }

        MovingTrap[] traps = FindObjectsByType<MovingTrap>();
        for (int i = 0; i < traps.Length; i++)
        {
            traps[i].gameObject.SetActive(false);
            Destroy(traps[i].gameObject);
        }

        BonusCollectible[] bonuses = FindObjectsByType<BonusCollectible>();
        for (int i = 0; i < bonuses.Length; i++)
        {
            bonuses[i].gameObject.SetActive(false);
            Destroy(bonuses[i].gameObject);
        }

        string[] staticGroups = { "MazeWalls", "MazeFloor", "StartPad" };
        for (int i = 0; i < staticGroups.Length; i++)
        {
            GameObject group = GameObject.Find(staticGroups[i]);
            if (group != null)
            {
                group.SetActive(false);
            }
        }

        int wallLayer = LayerMask.NameToLayer("Wall");
        SpriteRenderer[] renderers = FindObjectsByType<SpriteRenderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            GameObject go = renderers[i].gameObject;
            if ((wallLayer >= 0 && go.layer == wallLayer) || go.name.StartsWith("Wall", StringComparison.OrdinalIgnoreCase))
            {
                go.SetActive(false);
            }
        }
    }

    private void GenerateProceduralMaze(LevelDefinition def, int seedSalt)
    {
        int cols = Mathf.Max(5, def.columns);
        int rows = Mathf.Max(5, def.rows);
        float cell = Mathf.Max(1.3f, def.cellSize);
        float wallThickness = 0.20f;

        bool[,] hWalls = new bool[cols, rows + 1];
        bool[,] vWalls = new bool[cols + 1, rows];

        for (int x = 0; x < cols; x++)
            for (int y = 0; y <= rows; y++)
                hWalls[x, y] = true;

        for (int x = 0; x <= cols; x++)
            for (int y = 0; y < rows; y++)
                vWalls[x, y] = true;

        bool[,] visited = new bool[cols, rows];
        Stack<Vector2Int> stack = new Stack<Vector2Int>();
        System.Random rng = new System.Random(Environment.TickCount ^ (seedSalt * 7919));

        Vector2Int startCell = def.openStartHub
            ? new Vector2Int(Mathf.Min(1, cols - 2), rows / 2)
            : new Vector2Int(0, 0);
        visited[startCell.x, startCell.y] = true;
        stack.Push(startCell);

        Vector2Int[] dirs =
        {
            new Vector2Int(0, 1),
            new Vector2Int(0, -1),
            new Vector2Int(1, 0),
            new Vector2Int(-1, 0)
        };

        // 1. Генеруємо зв'язний каркас лабіринту (Recursive Backtracker)
        while (stack.Count > 0)
        {
            Vector2Int current = stack.Peek();
            List<Vector2Int> unvisited = new List<Vector2Int>(4);

            for (int i = 0; i < dirs.Length; i++)
            {
                Vector2Int next = current + dirs[i];
                if (next.x >= 0 && next.x < cols && next.y >= 0 && next.y < rows && !visited[next.x, next.y])
                {
                    unvisited.Add(next);
                }
            }

            if (unvisited.Count > 0)
            {
                Vector2Int chosen = unvisited[rng.Next(unvisited.Count)];
                RemoveWallBetween(current, chosen, hWalls, vWalls);
                visited[chosen.x, chosen.y] = true;
                stack.Push(chosen);
            }
            else
            {
                stack.Pop();
            }
        }

        // 2. Створюємо відкритий перехресток на 4 напрямки біля старту гравця, щоб не було пастки на спавні
        if (def.openStartHub)
        {
            OpenStartCrossroads(startCell, cols, rows, hWalls, vWalls);
        }

        // 3. Відкриваємо додаткові кільцеві проходи (Pac-Man braiding) без утворення порожніх залів 2x2
        ApplyLoopBraiding(cols, rows, hWalls, vWalls, def.loopChance, rng);

        // 4. Прибираємо всі глухі кути (кожна клітинка включаючи кути та краї карти має >= 2 виходів)
        if (def.eliminateDeadEnds)
        {
            EliminateAllDeadEnds(cols, rows, hWalls, vWalls, rng);
        }

        Vector2 origin = new Vector2(-cols * cell * 0.5f, -rows * cell * 0.5f);

        // 5. Оновлюємо фон камери та будуємо шахову підлогу лабіринту для чіткої візуальної сітки
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.backgroundColor = Color.Lerp(def.floorColor, Color.black, 0.45f);
        }

        SpawnCheckerboardFloor(origin, cols, rows, cell, def.floorColor);

        // 6. Будуємо двошарові стіни з чітким контуром (GDD §6: czytelne krawędzie ścian)
        for (int x = 0; x < cols; x++)
        {
            for (int y = 0; y <= rows; y++)
            {
                if (!hWalls[x, y]) continue;
                Vector2 pos = origin + new Vector2((x + 0.5f) * cell, y * cell);
                SpawnStyledWall(pos, new Vector2(cell + wallThickness, wallThickness), def.wallColor);
            }
        }

        for (int x = 0; x <= cols; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                if (!vWalls[x, y]) continue;
                Vector2 pos = origin + new Vector2(x * cell, (y + 0.5f) * cell);
                SpawnStyledWall(pos, new Vector2(wallThickness, cell + wallThickness), def.wallColor);
            }
        }

        // 7. BFS-карта відстаней від старту гравця
        int[,] distMap = ComputeCellDistances(cols, rows, startCell, hWalls, vWalls);
        List<Vector2Int> allCellsByDist = new List<Vector2Int>(cols * rows);
        for (int x = 0; x < cols; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                if (distMap[x, y] >= 0)
                {
                    allCellsByDist.Add(new Vector2Int(x, y));
                }
            }
        }

        allCellsByDist.Sort((a, b) => distMap[b.x, b.y].CompareTo(distMap[a.x, a.y]));
        int maxDist = allCellsByDist.Count > 0 ? distMap[allCellsByDist[0].x, allCellsByDist[0].y] : 6;

        HashSet<Vector2Int> occupied = new HashSet<Vector2Int> { startCell };

        // Підсвітка стартової клітинки та розміщення гравця
        Vector2 startWorld = CellCenter(origin, cell, startCell);
        SpawnStartPad(startWorld, cell * 0.65f);
        PlaceOrCreatePlayer(startWorld);

        // Вихід — у найдальшій точці лабіринту
        Vector2Int goalCell = allCellsByDist[0];
        occupied.Add(goalCell);
        SpawnGoal(CellCenter(origin, cell, goalCell));

        // Ключі — рівномірно рознесені по різних секторах карти
        int keysToPlace = Mathf.Max(1, def.keysCount);
        List<Vector2Int> keyAnchors = new List<Vector2Int> { startCell, goalCell };
        int keysPlaced = 0;
        while (keysPlaced < keysToPlace)
        {
            Vector2Int bestKeyCell = startCell;
            int bestMinAnchorDist = -1;
            bool found = false;

            for (int i = 1; i < allCellsByDist.Count; i++)
            {
                Vector2Int candidate = allCellsByDist[i];
                if (occupied.Contains(candidate) || distMap[candidate.x, candidate.y] < 2) continue;

                int minAnchorDist = int.MaxValue;
                for (int a = 0; a < keyAnchors.Count; a++)
                {
                    int md = ManhattanDistance(candidate, keyAnchors[a]);
                    if (md < minAnchorDist) minAnchorDist = md;
                }

                if (minAnchorDist > bestMinAnchorDist)
                {
                    bestMinAnchorDist = minAnchorDist;
                    bestKeyCell = candidate;
                    found = true;
                }
            }

            if (!found) break;
            occupied.Add(bestKeyCell);
            keyAnchors.Add(bestKeyCell);
            SpawnKey(CellCenter(origin, cell, bestKeyCell));
            keysPlaced++;
        }

        // Вороги — далеко від гравця і максимально рознесені по протилежних частинах лабіринту, щоб не затискали в кут
        int minEnemyDist = Mathf.Min(Mathf.Max(4, def.minEnemySpawnDistance), Mathf.Max(4, maxDist - 1));
        List<Vector2Int> placedEnemies = new List<Vector2Int>(def.enemiesCount);
        for (int e = 0; e < def.enemiesCount; e++)
        {
            Vector2Int bestEnemyCell = startCell;
            int bestScore = -1;
            bool found = false;

            for (int i = 0; i < allCellsByDist.Count; i++)
            {
                Vector2Int candidate = allCellsByDist[i];
                if (occupied.Contains(candidate) || distMap[candidate.x, candidate.y] < minEnemyDist) continue;
                if (ManhattanDistance(candidate, goalCell) < 2 && maxDist >= 6) continue;

                int separationScore;
                if (placedEnemies.Count == 0)
                {
                    separationScore = distMap[candidate.x, candidate.y] * 10 + ManhattanDistance(candidate, startCell);
                }
                else
                {
                    int minToOtherEnemy = int.MaxValue;
                    for (int p = 0; p < placedEnemies.Count; p++)
                    {
                        int md = ManhattanDistance(candidate, placedEnemies[p]);
                        if (md < minToOtherEnemy) minToOtherEnemy = md;
                    }
                    separationScore = minToOtherEnemy * 20 + distMap[candidate.x, candidate.y];
                }

                if (separationScore > bestScore)
                {
                    bestScore = separationScore;
                    bestEnemyCell = candidate;
                    found = true;
                }
            }

            if (!found)
            {
                for (int i = 0; i < allCellsByDist.Count; i++)
                {
                    Vector2Int fallback = allCellsByDist[i];
                    if (!occupied.Contains(fallback) && distMap[fallback.x, fallback.y] >= 4)
                    {
                        bestEnemyCell = fallback;
                        found = true;
                        break;
                    }
                }
            }

            if (found)
            {
                occupied.Add(bestEnemyCell);
                placedEnemies.Add(bestEnemyCell);
                SpawnEnemy(CellCenter(origin, cell, bestEnemyCell), def.enemySpeed, def.enemyDetectionRange);
            }
        }

        // Рухомі пастки — у суміжних відкритих клітинках подалі від стартового перехрестка
        int trapsPlaced = 0;
        for (int i = 0; i < allCellsByDist.Count && trapsPlaced < def.trapsCount; i++)
        {
            Vector2Int c = allCellsByDist[(i * 7 + 3) % allCellsByDist.Count];
            if (distMap[c.x, c.y] < 4 || occupied.Contains(c)) continue;

            if (TryFindOpenNeighbor(c, cols, rows, hWalls, vWalls, occupied, out Vector2Int neighbor) &&
                distMap[neighbor.x, neighbor.y] >= 3)
            {
                occupied.Add(c);
                occupied.Add(neighbor);
                SpawnTrap(CellCenter(origin, cell, c), CellCenter(origin, cell, neighbor), 2.4f + seedSalt * 0.2f);
                trapsPlaced++;
            }
        }

        // Бонусні зірочки / монети
        int bonusesPlaced = 0;
        for (int i = allCellsByDist.Count - 1; i >= 0 && bonusesPlaced < def.bonusCoinsCount; i--)
        {
            Vector2Int c = allCellsByDist[i];
            if (distMap[c.x, c.y] >= 2 && occupied.Add(c))
            {
                SpawnBonus(CellCenter(origin, cell, c));
                bonusesPlaced++;
            }
        }

        // Кадруємо камеру з запасом під верхню панель HUD
        Bounds mazeBounds = new Bounds(new Vector3(0f, 0.35f, 0f), new Vector3(cols * cell + 0.8f, rows * cell + 1.4f, 1f));
        if (mainCam != null)
        {
            TopDownCameraFollow camFollow = mainCam.GetComponent<TopDownCameraFollow>();
            if (camFollow == null)
            {
                camFollow = mainCam.gameObject.AddComponent<TopDownCameraFollow>();
            }

            camFollow.FrameBounds(mazeBounds, 0.9f);
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ConfigureForLevel(keysPlaced, def.timeLimit);
        }
    }

    private void SpawnCheckerboardFloor(Vector2 origin, int cols, int rows, float cell, Color baseFloor)
    {
        Color altFloor = Color.Lerp(baseFloor, Color.white, 0.045f);
        GameObject floorGroup = new GameObject("MazeFloor");
        floorGroup.transform.SetParent(generatedRoot.transform, false);

        for (int x = 0; x < cols; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                GameObject tile = new GameObject($"Tile_{x}_{y}");
                tile.transform.SetParent(floorGroup.transform, false);
                tile.transform.position = origin + new Vector2((x + 0.5f) * cell, (y + 0.5f) * cell);
                tile.transform.localScale = new Vector3(cell * 0.98f, cell * 0.98f, 1f);

                SpriteRenderer sr = tile.AddComponent<SpriteRenderer>();
                sr.sprite = GetSquareSprite();
                sr.color = ((x + y) & 1) == 0 ? baseFloor : altFloor;
                sr.sortingOrder = -5;
            }
        }
    }

    private void SpawnStartPad(Vector2 pos, float size)
    {
        GameObject pad = new GameObject("StartPad");
        pad.transform.SetParent(generatedRoot.transform, false);
        pad.transform.position = pos;
        pad.transform.localScale = new Vector3(size, size, 1f);

        SpriteRenderer sr = pad.AddComponent<SpriteRenderer>();
        sr.sprite = GetCircleSprite();
        sr.color = new Color(0.2f, 0.75f, 1f, 0.22f);
        sr.sortingOrder = -3;
    }

    private void SpawnStyledWall(Vector2 pos, Vector2 size, Color fillColor)
    {
        GameObject wall = new GameObject("MazeWall");
        wall.transform.SetParent(generatedRoot.transform, false);
        wall.transform.position = pos;
        wall.transform.localScale = new Vector3(size.x, size.y, 1f);

        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer >= 0)
        {
            wall.layer = wallLayer;
        }

        // Темний контур стіни для чітких країв
        SpriteRenderer borderSr = wall.AddComponent<SpriteRenderer>();
        borderSr.sprite = GetSquareSprite();
        borderSr.color = Color.Lerp(fillColor, Color.black, 0.48f);
        borderSr.sortingOrder = 0;

        wall.AddComponent<BoxCollider2D>();

        // Світліша внутрішня грань стіни
        GameObject inner = new GameObject("WallCore");
        inner.transform.SetParent(wall.transform, false);
        float insetX = Mathf.Clamp01(1f - 0.08f / Mathf.Max(0.1f, size.x));
        float insetY = Mathf.Clamp01(1f - 0.08f / Mathf.Max(0.1f, size.y));
        inner.transform.localScale = new Vector3(insetX, insetY, 1f);

        SpriteRenderer innerSr = inner.AddComponent<SpriteRenderer>();
        innerSr.sprite = GetSquareSprite();
        innerSr.color = fillColor;
        innerSr.sortingOrder = 1;
    }

    private static void OpenStartCrossroads(Vector2Int start, int cols, int rows, bool[,] hWalls, bool[,] vWalls)
    {
        if (start.x > 0) vWalls[start.x, start.y] = false;
        if (start.x + 1 < cols) vWalls[start.x + 1, start.y] = false;
        if (start.y > 0) hWalls[start.x, start.y] = false;
        if (start.y + 1 < rows) hWalls[start.x, start.y + 1] = false;

        // Вертикальний обхід зліва від старту, щоб вихід ліворуч одразу розгалужувався вгору і вниз
        if (start.x > 0)
        {
            int leftX = start.x - 1;
            if (start.y > 0) hWalls[leftX, start.y] = false;
            if (start.y + 1 < rows) hWalls[leftX, start.y + 1] = false;
        }
    }

    private static void ApplyLoopBraiding(int cols, int rows, bool[,] hWalls, bool[,] vWalls, float loopChance, System.Random rng)
    {
        for (int x = 0; x < cols; x++)
        {
            for (int y = 1; y < rows; y++)
            {
                if (!hWalls[x, y] || rng.NextDouble() >= loopChance) continue;
                hWalls[x, y] = false;
                if ((x > 0 && !HasWallAtInternalVertex(x, y, hWalls, vWalls)) ||
                    (x + 1 < cols && !HasWallAtInternalVertex(x + 1, y, hWalls, vWalls)))
                {
                    hWalls[x, y] = true;
                }
            }
        }

        for (int x = 1; x < cols; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                if (!vWalls[x, y] || rng.NextDouble() >= loopChance) continue;
                vWalls[x, y] = false;
                if ((y > 0 && !HasWallAtInternalVertex(x, y, hWalls, vWalls)) ||
                    (y + 1 < rows && !HasWallAtInternalVertex(x, y + 1, hWalls, vWalls)))
                {
                    vWalls[x, y] = true;
                }
            }
        }
    }

    private static void EliminateAllDeadEnds(int cols, int rows, bool[,] hWalls, bool[,] vWalls, System.Random rng)
    {
        Vector2Int[] dirs =
        {
            new Vector2Int(1, 0),
            new Vector2Int(-1, 0),
            new Vector2Int(0, 1),
            new Vector2Int(0, -1)
        };

        bool changed = true;
        int safety = cols * rows * 4;
        while (changed && safety-- > 0)
        {
            changed = false;
            for (int x = 0; x < cols; x++)
            {
                for (int y = 0; y < rows; y++)
                {
                    if (CountOpenPassages(x, y, cols, rows, hWalls, vWalls) >= 2) continue;

                    Vector2Int current = new Vector2Int(x, y);
                    List<Vector2Int> closedNeighbors = new List<Vector2Int>(4);
                    for (int d = 0; d < dirs.Length; d++)
                    {
                        Vector2Int n = current + dirs[d];
                        if (n.x < 0 || n.x >= cols || n.y < 0 || n.y >= rows) continue;
                        if (!IsPassageOpen(current, n, hWalls, vWalls))
                        {
                            closedNeighbors.Add(n);
                        }
                    }

                    if (closedNeighbors.Count == 0) continue;

                    // Віддаємо перевагу сусіду, який теж є глухим кутом або не руйнує всі внутрішні опори 2x2
                    Vector2Int chosen = closedNeighbors[rng.Next(closedNeighbors.Count)];
                    int bestPriority = -100;
                    for (int i = 0; i < closedNeighbors.Count; i++)
                    {
                        Vector2Int n = closedNeighbors[i];
                        int openN = CountOpenPassages(n.x, n.y, cols, rows, hWalls, vWalls);
                        int priority = openN == 1 ? 20 : (4 - openN) * 3;
                        if (!WouldClearInternalVertex(current, n, cols, rows, hWalls, vWalls))
                        {
                            priority += 10;
                        }

                        if (priority > bestPriority)
                        {
                            bestPriority = priority;
                            chosen = n;
                        }
                    }

                    RemoveWallBetween(current, chosen, hWalls, vWalls);
                    changed = true;
                }
            }
        }
    }

    private static bool IsPassageOpen(Vector2Int a, Vector2Int b, bool[,] hWalls, bool[,] vWalls)
    {
        if (b.x == a.x + 1) return !vWalls[b.x, a.y];
        if (b.x == a.x - 1) return !vWalls[a.x, a.y];
        if (b.y == a.y + 1) return !hWalls[a.x, b.y];
        if (b.y == a.y - 1) return !hWalls[a.x, a.y];
        return false;
    }

    private static int CountOpenPassages(int x, int y, int cols, int rows, bool[,] hWalls, bool[,] vWalls)
    {
        int count = 0;
        if (x + 1 < cols && !vWalls[x + 1, y]) count++;
        if (x - 1 >= 0 && !vWalls[x, y]) count++;
        if (y + 1 < rows && !hWalls[x, y + 1]) count++;
        if (y - 1 >= 0 && !hWalls[x, y]) count++;
        return count;
    }

    private static bool HasWallAtInternalVertex(int vx, int vy, bool[,] hWalls, bool[,] vWalls)
    {
        return hWalls[vx - 1, vy] || hWalls[vx, vy] || vWalls[vx, vy - 1] || vWalls[vx, vy];
    }

    private static bool WouldClearInternalVertex(Vector2Int a, Vector2Int b, int cols, int rows, bool[,] hWalls, bool[,] vWalls)
    {
        RemoveWallBetween(a, b, hWalls, vWalls);
        bool cleared = false;

        if (a.x != b.x)
        {
            int vx = Mathf.Max(a.x, b.x);
            if (a.y > 0 && !HasWallAtInternalVertex(vx, a.y, hWalls, vWalls)) cleared = true;
            if (a.y + 1 < rows && !HasWallAtInternalVertex(vx, a.y + 1, hWalls, vWalls)) cleared = true;
            vWalls[vx, a.y] = true;
        }
        else
        {
            int vy = Mathf.Max(a.y, b.y);
            if (a.x > 0 && !HasWallAtInternalVertex(a.x, vy, hWalls, vWalls)) cleared = true;
            if (a.x + 1 < cols && !HasWallAtInternalVertex(a.x + 1, vy, hWalls, vWalls)) cleared = true;
            hWalls[a.x, vy] = true;
        }

        return cleared;
    }

    private static int ManhattanDistance(Vector2Int a, Vector2Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    private static void RemoveWallBetween(Vector2Int a, Vector2Int b, bool[,] hWalls, bool[,] vWalls)
    {
        if (b.x == a.x + 1) vWalls[b.x, a.y] = false;
        else if (b.x == a.x - 1) vWalls[a.x, a.y] = false;
        else if (b.y == a.y + 1) hWalls[a.x, b.y] = false;
        else if (b.y == a.y - 1) hWalls[a.x, a.y] = false;
    }

    private static int[,] ComputeCellDistances(int cols, int rows, Vector2Int start, bool[,] hWalls, bool[,] vWalls)
    {
        int[,] dist = new int[cols, rows];
        for (int x = 0; x < cols; x++)
            for (int y = 0; y < rows; y++)
                dist[x, y] = -1;

        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        dist[start.x, start.y] = 0;
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            Vector2Int c = queue.Dequeue();
            int nextDist = dist[c.x, c.y] + 1;

            if (c.x + 1 < cols && !vWalls[c.x + 1, c.y] && dist[c.x + 1, c.y] < 0)
            {
                dist[c.x + 1, c.y] = nextDist;
                queue.Enqueue(new Vector2Int(c.x + 1, c.y));
            }

            if (c.x - 1 >= 0 && !vWalls[c.x, c.y] && dist[c.x - 1, c.y] < 0)
            {
                dist[c.x - 1, c.y] = nextDist;
                queue.Enqueue(new Vector2Int(c.x - 1, c.y));
            }

            if (c.y + 1 < rows && !hWalls[c.x, c.y + 1] && dist[c.x, c.y + 1] < 0)
            {
                dist[c.x, c.y + 1] = nextDist;
                queue.Enqueue(new Vector2Int(c.x, c.y + 1));
            }

            if (c.y - 1 >= 0 && !hWalls[c.x, c.y] && dist[c.x, c.y - 1] < 0)
            {
                dist[c.x, c.y - 1] = nextDist;
                queue.Enqueue(new Vector2Int(c.x, c.y - 1));
            }
        }

        return dist;
    }

    private static bool TryFindOpenNeighbor(Vector2Int c, int cols, int rows, bool[,] hWalls, bool[,] vWalls, HashSet<Vector2Int> occupied, out Vector2Int neighbor)
    {
        if (c.x + 1 < cols && !vWalls[c.x + 1, c.y])
        {
            Vector2Int n = new Vector2Int(c.x + 1, c.y);
            if (!occupied.Contains(n)) { neighbor = n; return true; }
        }

        if (c.y + 1 < rows && !hWalls[c.x, c.y + 1])
        {
            Vector2Int n = new Vector2Int(c.x, c.y + 1);
            if (!occupied.Contains(n)) { neighbor = n; return true; }
        }

        neighbor = c;
        return false;
    }

    private static Vector2 CellCenter(Vector2 origin, float cellSize, Vector2Int cell)
    {
        return origin + new Vector2((cell.x + 0.5f) * cellSize, (cell.y + 0.5f) * cellSize);
    }

    private static int GetWallLayerMask()
    {
        int mask = LayerMask.GetMask("Wall");
        return mask != 0 ? mask : Physics2D.DefaultRaycastLayers;
    }

    private static bool IsAreaClear(Vector2 pos, float radius, int mask)
    {
        return Physics2D.OverlapCircle(pos, radius, mask) == null;
    }

    private void PlaceOrCreatePlayer(Vector2 pos)
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            SpriteRenderer existingSr = playerObj.GetComponent<SpriteRenderer>();
            if (existingSr != null)
            {
                existingSr.sortingOrder = 4;
            }

            PlayerMovement pm = playerObj.GetComponent<PlayerMovement>();
            if (pm != null)
            {
                pm.TeleportTo(pos);
            }
            else
            {
                playerObj.transform.position = pos;
            }
            return;
        }

        GameObject created = new GameObject("Player");
        created.tag = "Player";
        created.transform.position = pos;
        created.transform.localScale = new Vector3(0.62f, 0.62f, 1f);

        SpriteRenderer sr = created.AddComponent<SpriteRenderer>();
        sr.sprite = GetSquareSprite();
        sr.color = Color.white;
        sr.sortingOrder = 4;

        Rigidbody2D rb = created.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        created.AddComponent<BoxCollider2D>();
        created.AddComponent<PlayerMovement>();
    }

    private void SpawnKey(Vector2 pos)
    {
        if (keyPrefab != null)
        {
            Instantiate(keyPrefab, pos, Quaternion.identity, generatedRoot.transform);
            return;
        }

        GameObject key = new GameObject("Key");
        key.transform.SetParent(generatedRoot.transform, false);
        key.transform.position = pos;
        key.transform.localScale = new Vector3(0.36f, 0.36f, 1f);
        key.transform.rotation = Quaternion.Euler(0f, 0f, 45f);

        SpriteRenderer sr = key.AddComponent<SpriteRenderer>();
        sr.sprite = GetSquareSprite();
        sr.color = keyColor;
        sr.sortingOrder = 3;

        BoxCollider2D col = key.AddComponent<BoxCollider2D>();
        col.isTrigger = true;

        key.AddComponent<KeyItem>();
    }

    private void SpawnGoal(Vector2 pos)
    {
        if (goalPrefab != null)
        {
            Instantiate(goalPrefab, pos, Quaternion.identity, generatedRoot.transform);
            return;
        }

        GameObject goal = new GameObject("Goal");
        goal.transform.SetParent(generatedRoot.transform, false);
        goal.transform.position = pos;
        goal.transform.localScale = new Vector3(0.92f, 0.92f, 1f);

        SpriteRenderer sr = goal.AddComponent<SpriteRenderer>();
        sr.sprite = GetSquareSprite();
        sr.sortingOrder = 2;

        BoxCollider2D col = goal.AddComponent<BoxCollider2D>();
        col.isTrigger = true;

        goal.AddComponent<GoalExit>();
    }

    private void SpawnEnemy(Vector2 pos, float moveSpeed, float detectionRange = 12f)
    {
        GameObject enemy;
        if (enemyPrefab != null)
        {
            enemy = Instantiate(enemyPrefab, pos, Quaternion.identity, generatedRoot.transform);
        }
        else
        {
            enemy = new GameObject("Enemy");
            enemy.transform.SetParent(generatedRoot.transform, false);
            enemy.transform.position = pos;
            enemy.transform.localScale = new Vector3(0.64f, 0.64f, 1f);

            SpriteRenderer sr = enemy.AddComponent<SpriteRenderer>();
            sr.sprite = GetCircleSprite();
            sr.color = enemyColor;
            sr.sortingOrder = 4;
        }

        Rigidbody2D rb = enemy.GetComponent<Rigidbody2D>();
        if (rb == null) rb = enemy.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        Collider2D existingCol = enemy.GetComponent<Collider2D>();
        if (existingCol == null)
        {
            CircleCollider2D cc = enemy.AddComponent<CircleCollider2D>();
            cc.radius = 0.48f;
            cc.isTrigger = false;
        }
        else
        {
            existingCol.isTrigger = false;
        }

        EnemyPatrol patrol = enemy.GetComponent<EnemyPatrol>();
        if (patrol == null) patrol = enemy.AddComponent<EnemyPatrol>();
        patrol.ConfigureAI(moveSpeed, detectionRange);
    }

    private void SpawnTrap(Vector2 startPos, Vector2 endPos, float speed)
    {
        GameObject trap;
        if (trapPrefab != null)
        {
            trap = Instantiate(trapPrefab, startPos, Quaternion.identity, generatedRoot.transform);
        }
        else
        {
            trap = new GameObject("MovingTrap");
            trap.transform.SetParent(generatedRoot.transform, false);
            trap.transform.position = startPos;
            trap.transform.localScale = new Vector3(0.46f, 0.46f, 1f);

            SpriteRenderer sr = trap.AddComponent<SpriteRenderer>();
            sr.sprite = GetSquareSprite();
            sr.color = trapColor;
            sr.sortingOrder = 3;

            CircleCollider2D col = trap.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.5f;
        }

        MovingTrap mt = trap.GetComponent<MovingTrap>();
        if (mt == null) mt = trap.AddComponent<MovingTrap>();
        mt.ConfigurePath(startPos, endPos, speed);
    }

    private void SpawnBonus(Vector2 pos)
    {
        if (bonusPrefab != null)
        {
            Instantiate(bonusPrefab, pos, Quaternion.identity, generatedRoot.transform);
            return;
        }

        GameObject bonus = new GameObject("BonusStar");
        bonus.transform.SetParent(generatedRoot.transform, false);
        bonus.transform.position = pos;
        bonus.transform.localScale = new Vector3(0.28f, 0.28f, 1f);

        SpriteRenderer sr = bonus.AddComponent<SpriteRenderer>();
        sr.sprite = GetCircleSprite();
        sr.color = bonusColor;
        sr.sortingOrder = 3;

        CircleCollider2D col = bonus.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.5f;

        bonus.AddComponent<BonusCollectible>();
    }

    private static Sprite GetSquareSprite()
    {
        if (cachedSquareSprite != null) return cachedSquareSprite;

        Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] pixels = new Color[16];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply();

        cachedSquareSprite = Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
        return cachedSquareSprite;
    }

    private static Sprite GetCircleSprite()
    {
        if (cachedCircleSprite != null) return cachedCircleSprite;

        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        float center = (size - 1) * 0.5f;
        float radius = size * 0.46f;
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                float alpha = Mathf.Clamp01(radius - d + 0.75f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        cachedCircleSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedCircleSprite;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
