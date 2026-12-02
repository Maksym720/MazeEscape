using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

public static class GameSceneSetupEditor
{
    private const string PrefabsFolder = "Assets/Prefabs";
    private const string ScenesFolder = "Assets/Scenes";
    private const string SpritesFolder = "Assets/Sprites";

    private static readonly Color ScrimColor = new Color(0.06f, 0.09f, 0.14f, 0.88f);
    private static readonly Color CardColor = new Color(0.11f, 0.16f, 0.24f, 0.96f);
    private static readonly Color PrimaryButtonColor = new Color(0.18f, 0.68f, 0.38f, 1f);
    private static readonly Color SecondaryButtonColor = new Color(0.22f, 0.45f, 0.78f, 1f);
    private static readonly Color DangerButtonColor = new Color(0.78f, 0.24f, 0.24f, 1f);
    private static readonly Color AccentGoldColor = new Color(1f, 0.84f, 0.25f, 1f);

    [MenuItem("Tools/Setup Game Scene")]
    public static void SetupGameScene()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(
                "Вимкни Play Mode",
                "Спочатку зупини гру (натисни кнопку Play зверху, щоб вийти з Play Mode), а потім знову натисни Tools -> Setup Game Scene. Інакше Unity не дозволить зберегти зміни в Hierarchy!",
                "Зрозуміло");
            return;
        }

        EnsureWallLayerExists();
        EnsureFolderExists("Assets", "Prefabs");
        EnsureFolderExists("Assets", "Scenes");
        EnsureFolderExists("Assets", "Sprites");

        Sprite squareSprite = EnsureSquareSpriteAsset();
        Sprite circleSprite = EnsureCircleSpriteAsset();

        // 1. Оновлюємо та створюємо всі 5 префабів у Assets/Prefabs/
        GameObject keyPrefab = EnsureKeyPrefab(squareSprite);
        GameObject goalPrefab = EnsureGoalPrefab(squareSprite);
        GameObject enemyPrefab = EnsureAndSyncEnemyPrefab(circleSprite);
        GameObject trapPrefab = EnsureTrapPrefab(squareSprite);
        GameObject bonusPrefab = EnsureBonusPrefab(circleSprite);

        // 2. Очищуємо старі тимчасові об'єкти (старі Wall..Wall (9) тощо) та будуємо чисту ієрархію рівня прямо в сцені
        PlayerMovement player = SetupPlayerObject(squareSprite);
        Camera mainCam = SetupMainCamera(player != null ? player.transform : null);

        BuildSceneMazeHierarchy(
            squareSprite,
            circleSprite,
            keyPrefab,
            goalPrefab,
            enemyPrefab,
            trapPrefab,
            bonusPrefab,
            player,
            mainCam);

        // 3. Створюємо або оновлюємо системні менеджери сцени у Hierarchy
        AudioManager audioManager = GetOrCreateRootComponent<AudioManager>("AudioManager");
        MazeLevelGenerator levelGenerator = GetOrCreateRootComponent<MazeLevelGenerator>("MazeLevelGenerator");
        GameManager gameManager = GetOrCreateRootComponent<GameManager>("GameManager");
        UIManager uiManager = GetOrCreateRootComponent<UIManager>("UIManager");

        EditorUtility.SetDirty(audioManager);

        levelGenerator.ResetToDefaultLevels();
        SerializedObject genSo = new SerializedObject(levelGenerator);
        genSo.Update();
        SetObjectRef(genSo, "keyPrefab", keyPrefab);
        SetObjectRef(genSo, "goalPrefab", goalPrefab);
        SetObjectRef(genSo, "enemyPrefab", enemyPrefab);
        SetObjectRef(genSo, "trapPrefab", trapPrefab);
        SetObjectRef(genSo, "bonusPrefab", bonusPrefab);
        genSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(levelGenerator);

        // 4. Створюємо / оновлюємо Canvas, EventSystem, HUD та всі UI-екрани польською мовою
        SetupEventSystem();
        Canvas canvas = SetupCanvas(mainCam);
        BuildAndWireAllUI(canvas, gameManager, uiManager);

        // 5. Зберігаємо сцену та реєструємо її в Build Settings
        Scene activeScene = SceneManager.GetActiveScene();
        string scenePath = activeScene.path;
        if (string.IsNullOrEmpty(scenePath))
        {
            scenePath = $"{ScenesFolder}/MainScene.unity";
            EditorSceneManager.SaveScene(activeScene, scenePath);
        }
        else
        {
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
        }

        RegisterSceneInBuildSettings(scenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[Setup Game Scene] Готово! Сцену '{scenePath}', лабіринт у Hierarchy, префаби та UI успішно створено й збережено.");
    }

    private static void BuildSceneMazeHierarchy(
        Sprite squareSprite,
        Sprite circleSprite,
        GameObject keyPrefab,
        GameObject goalPrefab,
        GameObject enemyPrefab,
        GameObject trapPrefab,
        GameObject bonusPrefab,
        PlayerMovement player,
        Camera mainCam)
    {
        // Видаляємо старі розрізнені об'єкти зі сцени, щоб оновити ієрархію начисто
        string[] groupsToClear = { "MazeFloor", "MazeWalls", "StartPad", "Keys", "Enemies", "Traps", "Bonuses" };
        for (int i = 0; i < groupsToClear.Length; i++)
        {
            GameObject oldGroup = GameObject.Find(groupsToClear[i]);
            if (oldGroup != null)
            {
                UnityEngine.Object.DestroyImmediate(oldGroup);
            }
        }

        KeyItem[] oldKeys = UnityEngine.Object.FindObjectsByType<KeyItem>();
        for (int i = 0; i < oldKeys.Length; i++) UnityEngine.Object.DestroyImmediate(oldKeys[i].gameObject);

        GoalExit[] oldGoals = UnityEngine.Object.FindObjectsByType<GoalExit>();
        for (int i = 0; i < oldGoals.Length; i++) UnityEngine.Object.DestroyImmediate(oldGoals[i].gameObject);

        EnemyPatrol[] oldEnemies = UnityEngine.Object.FindObjectsByType<EnemyPatrol>();
        for (int i = 0; i < oldEnemies.Length; i++) UnityEngine.Object.DestroyImmediate(oldEnemies[i].gameObject);

        MovingTrap[] oldTraps = UnityEngine.Object.FindObjectsByType<MovingTrap>();
        for (int i = 0; i < oldTraps.Length; i++) UnityEngine.Object.DestroyImmediate(oldTraps[i].gameObject);

        BonusCollectible[] oldBonuses = UnityEngine.Object.FindObjectsByType<BonusCollectible>();
        for (int i = 0; i < oldBonuses.Length; i++) UnityEngine.Object.DestroyImmediate(oldBonuses[i].gameObject);

        int wallLayer = LayerMask.NameToLayer("Wall");
        SpriteRenderer[] allSprites = UnityEngine.Object.FindObjectsByType<SpriteRenderer>();
        for (int i = allSprites.Length - 1; i >= 0; i--)
        {
            if (allSprites[i] == null) continue;
            GameObject go = allSprites[i].gameObject;
            if ((wallLayer >= 0 && go.layer == wallLayer) || go.name.StartsWith("Wall", StringComparison.OrdinalIgnoreCase))
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // Параметри стартового рівня (Poziom 1 — Łatwy) у сцені — без глухих кутів та з 4-стороннім стартом
        const int cols = 9;
        const int rows = 6;
        const float cell = 1.82f;
        const float wallThickness = 0.20f;
        Color wallColor = new Color(0.22f, 0.58f, 0.70f, 1f);
        Color floorColor = new Color(0.09f, 0.13f, 0.20f, 1f);
        Color altFloor = Color.Lerp(floorColor, Color.white, 0.045f);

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
        System.Random rng = new System.Random(Environment.TickCount ^ 430638);

        Vector2Int startCell = new Vector2Int(1, rows / 2);
        visited[startCell.x, startCell.y] = true;
        stack.Push(startCell);

        Vector2Int[] dirs =
        {
            new Vector2Int(0, 1),
            new Vector2Int(0, -1),
            new Vector2Int(1, 0),
            new Vector2Int(-1, 0)
        };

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
                if (chosen.x == current.x + 1) vWalls[chosen.x, current.y] = false;
                else if (chosen.x == current.x - 1) vWalls[current.x, current.y] = false;
                else if (chosen.y == current.y + 1) hWalls[current.x, chosen.y] = false;
                else if (chosen.y == current.y - 1) hWalls[current.x, current.y] = false;

                visited[chosen.x, chosen.y] = true;
                stack.Push(chosen);
            }
            else
            {
                stack.Pop();
            }
        }

        // 4-сторонній стартовий перехресток
        vWalls[startCell.x, startCell.y] = false;
        vWalls[startCell.x + 1, startCell.y] = false;
        hWalls[startCell.x, startCell.y] = false;
        hWalls[startCell.x, startCell.y + 1] = false;
        hWalls[0, startCell.y] = false;
        hWalls[0, startCell.y + 1] = false;

        // Кільцеві проходи та усунення всіх глухих кутів
        for (int x = 1; x < cols - 1; x++)
        {
            for (int y = 1; y < rows - 1; y++)
            {
                if (rng.NextDouble() < 0.36)
                {
                    if (rng.Next(2) == 0) hWalls[x, y] = false;
                    else vWalls[x, y] = false;
                }
            }
        }

        bool deadEndRemoved = true;
        int safety = cols * rows * 4;
        while (deadEndRemoved && safety-- > 0)
        {
            deadEndRemoved = false;
            for (int x = 0; x < cols; x++)
            {
                for (int y = 0; y < rows; y++)
                {
                    int openCount = 0;
                    if (x + 1 < cols && !vWalls[x + 1, y]) openCount++;
                    if (x - 1 >= 0 && !vWalls[x, y]) openCount++;
                    if (y + 1 < rows && !hWalls[x, y + 1]) openCount++;
                    if (y - 1 >= 0 && !hWalls[x, y]) openCount++;
                    if (openCount >= 2) continue;

                    List<Vector2Int> closed = new List<Vector2Int>(4);
                    if (x + 1 < cols && vWalls[x + 1, y]) closed.Add(new Vector2Int(x + 1, y));
                    if (x - 1 >= 0 && vWalls[x, y]) closed.Add(new Vector2Int(x - 1, y));
                    if (y + 1 < rows && hWalls[x, y + 1]) closed.Add(new Vector2Int(x, y + 1));
                    if (y - 1 >= 0 && hWalls[x, y]) closed.Add(new Vector2Int(x, y - 1));
                    if (closed.Count == 0) continue;

                    Vector2Int pick = closed[rng.Next(closed.Count)];
                    if (pick.x == x + 1) vWalls[x + 1, y] = false;
                    else if (pick.x == x - 1) vWalls[x, y] = false;
                    else if (pick.y == y + 1) hWalls[x, y + 1] = false;
                    else if (pick.y == y - 1) hWalls[x, y] = false;
                    deadEndRemoved = true;
                }
            }
        }

        Vector2 origin = new Vector2(-cols * cell * 0.5f, -rows * cell * 0.5f);

        // 1. Група MazeFloor
        GameObject floorRoot = new GameObject("MazeFloor");
        for (int x = 0; x < cols; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                GameObject tile = new GameObject($"Tile_{x}_{y}");
                tile.transform.SetParent(floorRoot.transform, false);
                tile.transform.position = origin + new Vector2((x + 0.5f) * cell, (y + 0.5f) * cell);
                tile.transform.localScale = new Vector3(cell * 0.98f, cell * 0.98f, 1f);

                SpriteRenderer sr = tile.AddComponent<SpriteRenderer>();
                sr.sprite = squareSprite;
                sr.color = ((x + y) & 1) == 0 ? floorColor : altFloor;
                sr.sortingOrder = -5;
            }
        }

        // 2. Група MazeWalls
        GameObject wallsRoot = new GameObject("MazeWalls");
        int wallIndex = 1;
        for (int x = 0; x < cols; x++)
        {
            for (int y = 0; y <= rows; y++)
            {
                if (!hWalls[x, y]) continue;
                Vector2 pos = origin + new Vector2((x + 0.5f) * cell, y * cell);
                CreateStyledEditorWall(wallsRoot.transform, $"Wall_H_{wallIndex++}", pos, new Vector2(cell + wallThickness, wallThickness), wallColor, squareSprite, wallLayer);
            }
        }

        for (int x = 0; x <= cols; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                if (!vWalls[x, y]) continue;
                Vector2 pos = origin + new Vector2(x * cell, (y + 0.5f) * cell);
                CreateStyledEditorWall(wallsRoot.transform, $"Wall_V_{wallIndex++}", pos, new Vector2(wallThickness, cell + wallThickness), wallColor, squareSprite, wallLayer);
            }
        }

        // 3. Відстані клітинок від старту гравця
        int[,] dist = new int[cols, rows];
        for (int x = 0; x < cols; x++)
            for (int y = 0; y < rows; y++)
                dist[x, y] = -1;

        Queue<Vector2Int> q = new Queue<Vector2Int>();
        dist[startCell.x, startCell.y] = 0;
        q.Enqueue(startCell);

        while (q.Count > 0)
        {
            Vector2Int c = q.Dequeue();
            int nd = dist[c.x, c.y] + 1;
            if (c.x + 1 < cols && !vWalls[c.x + 1, c.y] && dist[c.x + 1, c.y] < 0) { dist[c.x + 1, c.y] = nd; q.Enqueue(new Vector2Int(c.x + 1, c.y)); }
            if (c.x - 1 >= 0 && !vWalls[c.x, c.y] && dist[c.x - 1, c.y] < 0) { dist[c.x - 1, c.y] = nd; q.Enqueue(new Vector2Int(c.x - 1, c.y)); }
            if (c.y + 1 < rows && !hWalls[c.x, c.y + 1] && dist[c.x, c.y + 1] < 0) { dist[c.x, c.y + 1] = nd; q.Enqueue(new Vector2Int(c.x, c.y + 1)); }
            if (c.y - 1 >= 0 && !hWalls[c.x, c.y] && dist[c.x, c.y - 1] < 0) { dist[c.x, c.y - 1] = nd; q.Enqueue(new Vector2Int(c.x, c.y - 1)); }
        }

        List<Vector2Int> cellsByDist = new List<Vector2Int>(cols * rows);
        for (int x = 0; x < cols; x++)
            for (int y = 0; y < rows; y++)
                if (dist[x, y] >= 0)
                    cellsByDist.Add(new Vector2Int(x, y));

        cellsByDist.Sort((a, b) => dist[b.x, b.y].CompareTo(dist[a.x, a.y]));
        HashSet<Vector2Int> occupied = new HashSet<Vector2Int> { startCell };

        // Стартова платформа та позиція Player
        Vector2 startWorld = CellCenter(origin, cell, startCell);
        GameObject startPad = new GameObject("StartPad");
        startPad.transform.position = startWorld;
        startPad.transform.localScale = new Vector3(cell * 0.65f, cell * 0.65f, 1f);
        SpriteRenderer padSr = startPad.AddComponent<SpriteRenderer>();
        padSr.sprite = circleSprite;
        padSr.color = new Color(0.2f, 0.75f, 1f, 0.22f);
        padSr.sortingOrder = -3;

        if (player != null)
        {
            player.transform.position = startWorld;
            EditorUtility.SetDirty(player.gameObject);
        }

        // Goal у найдальшій клітинці
        Vector2Int goalCell = cellsByDist[0];
        occupied.Add(goalCell);
        GameObject goalInst = (GameObject)PrefabUtility.InstantiatePrefab(goalPrefab);
        goalInst.name = "Goal";
        goalInst.transform.position = CellCenter(origin, cell, goalCell);

        // Keys (2 ключі у різних зонах лабіринту)
        GameObject keysRoot = new GameObject("Keys");
        int[] keyPickIndices = { cellsByDist.Count / 3, (cellsByDist.Count * 2) / 3 };
        for (int i = 0; i < keyPickIndices.Length; i++)
        {
            Vector2Int kc = cellsByDist[Mathf.Clamp(keyPickIndices[i], 1, cellsByDist.Count - 1)];
            if (occupied.Add(kc))
            {
                GameObject keyInst = (GameObject)PrefabUtility.InstantiatePrefab(keyPrefab, keysRoot.transform);
                keyInst.name = $"Key_{i + 1}";
                keyInst.transform.position = CellCenter(origin, cell, kc);
            }
        }

        // Enemies (1 охоронець на Легкому рівні на далекій дистанції від гравця)
        GameObject enemiesRoot = new GameObject("Enemies");
        for (int i = 1; i < cellsByDist.Count; i++)
        {
            Vector2Int ec = cellsByDist[i];
            if (dist[ec.x, ec.y] >= 5 && occupied.Add(ec))
            {
                GameObject enemyInst = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab, enemiesRoot.transform);
                enemyInst.name = "Enemy_1";
                enemyInst.transform.position = CellCenter(origin, cell, ec);
                EnemyPatrol ep = enemyInst.GetComponent<EnemyPatrol>();
                if (ep != null)
                {
                    ep.ConfigureAI(1.85f, 10.5f);
                    EditorUtility.SetDirty(ep);
                }
                break;
            }
        }

        // Traps (рухома пастка між двома суміжними клітинками подалі від старту)
        GameObject trapsRoot = new GameObject("Traps");
        for (int i = 2; i < cellsByDist.Count; i++)
        {
            Vector2Int tc = cellsByDist[i];
            if (dist[tc.x, tc.y] < 4 || occupied.Contains(tc)) continue;

            Vector2Int neighbor = tc;
            bool foundNeighbor = false;
            if (tc.x + 1 < cols && !vWalls[tc.x + 1, tc.y] && !occupied.Contains(new Vector2Int(tc.x + 1, tc.y)))
            {
                neighbor = new Vector2Int(tc.x + 1, tc.y);
                foundNeighbor = true;
            }
            else if (tc.y + 1 < rows && !hWalls[tc.x, tc.y + 1] && !occupied.Contains(new Vector2Int(tc.x, tc.y + 1)))
            {
                neighbor = new Vector2Int(tc.x, tc.y + 1);
                foundNeighbor = true;
            }

            if (foundNeighbor)
            {
                occupied.Add(tc);
                occupied.Add(neighbor);
                Vector2 posA = CellCenter(origin, cell, tc);
                Vector2 posB = CellCenter(origin, cell, neighbor);

                GameObject trapInst = (GameObject)PrefabUtility.InstantiatePrefab(trapPrefab, trapsRoot.transform);
                trapInst.name = "MovingTrap_1";
                trapInst.transform.position = posA;

                MovingTrap mt = trapInst.GetComponent<MovingTrap>();
                if (mt != null)
                {
                    SerializedObject trapSo = new SerializedObject(mt);
                    SerializedProperty offsetProp = trapSo.FindProperty("localMoveOffset");
                    if (offsetProp != null)
                    {
                        offsetProp.vector2Value = posB - posA;
                        trapSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                    EditorUtility.SetDirty(mt);
                }
                break;
            }
        }

        // Bonuses (3 бонусні зірочки)
        GameObject bonusesRoot = new GameObject("Bonuses");
        int bonusesSpawned = 0;
        for (int i = cellsByDist.Count - 1; i >= 0 && bonusesSpawned < 3; i--)
        {
            Vector2Int bc = cellsByDist[i];
            if (dist[bc.x, bc.y] >= 2 && occupied.Add(bc))
            {
                GameObject bonusInst = (GameObject)PrefabUtility.InstantiatePrefab(bonusPrefab, bonusesRoot.transform);
                bonusInst.name = $"BonusStar_{bonusesSpawned + 1}";
                bonusInst.transform.position = CellCenter(origin, cell, bc);
                bonusesSpawned++;
            }
        }

        // Налаштовуємо камеру під розмір лабіринту в сцені
        if (mainCam != null)
        {
            mainCam.backgroundColor = Color.Lerp(floorColor, Color.black, 0.45f);
            Bounds mazeBounds = new Bounds(new Vector3(0f, 0.35f, 0f), new Vector3(cols * cell + 0.8f, rows * cell + 1.4f, 1f));
            TopDownCameraFollow follow = mainCam.GetComponent<TopDownCameraFollow>();
            if (follow != null)
            {
                follow.FrameBounds(mazeBounds, 0.9f);
                EditorUtility.SetDirty(follow);
            }
            EditorUtility.SetDirty(mainCam);
        }
    }

    private static void CreateStyledEditorWall(Transform parent, string name, Vector2 pos, Vector2 size, Color fillColor, Sprite squareSprite, int wallLayer)
    {
        GameObject wall = new GameObject(name);
        wall.transform.SetParent(parent, false);
        wall.transform.position = pos;
        wall.transform.localScale = new Vector3(size.x, size.y, 1f);
        if (wallLayer >= 0) wall.layer = wallLayer;

        SpriteRenderer borderSr = wall.AddComponent<SpriteRenderer>();
        borderSr.sprite = squareSprite;
        borderSr.color = Color.Lerp(fillColor, Color.black, 0.48f);
        borderSr.sortingOrder = 0;

        wall.AddComponent<BoxCollider2D>();

        GameObject inner = new GameObject("WallCore");
        inner.transform.SetParent(wall.transform, false);
        float insetX = Mathf.Clamp01(1f - 0.08f / Mathf.Max(0.1f, size.x));
        float insetY = Mathf.Clamp01(1f - 0.08f / Mathf.Max(0.1f, size.y));
        inner.transform.localScale = new Vector3(insetX, insetY, 1f);

        SpriteRenderer innerSr = inner.AddComponent<SpriteRenderer>();
        innerSr.sprite = squareSprite;
        innerSr.color = fillColor;
        innerSr.sortingOrder = 1;
    }

    private static Vector2 CellCenter(Vector2 origin, float cellSize, Vector2Int cell)
    {
        return origin + new Vector2((cell.x + 0.5f) * cellSize, (cell.y + 0.5f) * cellSize);
    }

    private static void EnsureWallLayerExists()
    {
        if (LayerMask.NameToLayer("Wall") >= 0) return;

        UnityEngine.Object[] tagAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (tagAssets == null || tagAssets.Length == 0) return;

        SerializedObject tagManager = new SerializedObject(tagAssets[0]);
        SerializedProperty layersProp = tagManager.FindProperty("layers");
        if (layersProp == null) return;

        for (int i = 3; i < layersProp.arraySize; i++)
        {
            SerializedProperty sp = layersProp.GetArrayElementAtIndex(i);
            if (sp != null && string.IsNullOrEmpty(sp.stringValue))
            {
                sp.stringValue = "Wall";
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                break;
            }
        }
    }

    private static void EnsureFolderExists(string parent, string folderName)
    {
        string full = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(full))
        {
            AssetDatabase.CreateFolder(parent, folderName);
        }
    }

    private static Sprite EnsureSquareSpriteAsset()
    {
        Sprite builtIn2D = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath("311925a002f4447b3a28927169b83ea6"));
        if (builtIn2D != null) return builtIn2D;

        string path = $"{SpritesFolder}/SquareGenerated.png";
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;

        Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[256];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply();

        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 16f;
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Sprite EnsureCircleSpriteAsset()
    {
        string path = $"{SpritesFolder}/CircleGenerated.png";
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = (size - 1) * 0.5f;
        float radius = size * 0.46f;
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                float alpha = Mathf.Clamp01(radius - d + 0.8f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = size;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static GameObject EnsureKeyPrefab(Sprite squareSprite)
    {
        string path = $"{PrefabsFolder}/Key.prefab";
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            root.transform.localScale = new Vector3(0.36f, 0.36f, 1f);
            root.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            SpriteRenderer srExisting = GetOrAdd<SpriteRenderer>(root);
            if (srExisting.sprite == null) srExisting.sprite = squareSprite;
            srExisting.sortingOrder = 3;
            BoxCollider2D col = GetOrAdd<BoxCollider2D>(root);
            col.isTrigger = true;
            GetOrAdd<KeyItem>(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        GameObject temp = new GameObject("Key");
        temp.transform.localScale = new Vector3(0.36f, 0.36f, 1f);
        temp.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
        SpriteRenderer sr = temp.AddComponent<SpriteRenderer>();
        sr.sprite = squareSprite;
        sr.color = new Color(1f, 0.92f, 0.2f, 1f);
        sr.sortingOrder = 3;

        BoxCollider2D box = temp.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        temp.AddComponent<KeyItem>();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, path);
        UnityEngine.Object.DestroyImmediate(temp);
        return saved;
    }

    private static GameObject EnsureGoalPrefab(Sprite squareSprite)
    {
        string path = $"{PrefabsFolder}/Goal.prefab";
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            root.transform.localScale = new Vector3(0.92f, 0.92f, 1f);
            SpriteRenderer srExisting = GetOrAdd<SpriteRenderer>(root);
            if (srExisting.sprite == null) srExisting.sprite = squareSprite;
            srExisting.sortingOrder = 2;
            BoxCollider2D col = GetOrAdd<BoxCollider2D>(root);
            col.isTrigger = true;
            GetOrAdd<GoalExit>(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        GameObject temp = new GameObject("Goal");
        temp.transform.localScale = new Vector3(0.92f, 0.92f, 1f);
        SpriteRenderer sr = temp.AddComponent<SpriteRenderer>();
        sr.sprite = squareSprite;
        sr.color = new Color(0.85f, 0.22f, 0.18f, 1f);
        sr.sortingOrder = 2;

        BoxCollider2D box = temp.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        temp.AddComponent<GoalExit>();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, path);
        UnityEngine.Object.DestroyImmediate(temp);
        return saved;
    }

    private static GameObject EnsureAndSyncEnemyPrefab(Sprite circleSprite)
    {
        string path = $"{PrefabsFolder}/Enemy.prefab";
        GameObject existingAsset = AssetDatabase.LoadAssetAtPath<GameObject>(path);

        if (existingAsset != null)
        {
            Transform[] allTransforms = UnityEngine.Object.FindObjectsByType<Transform>();
            for (int i = allTransforms.Length - 1; i >= 0; i--)
            {
                if (allTransforms[i] == null) continue;
                GameObject go = allTransforms[i].gameObject;
                if (PrefabUtility.GetCorrespondingObjectFromSource(go) == existingAsset)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            root.transform.localScale = new Vector3(0.64f, 0.64f, 1f);

            SpriteRenderer srExisting = GetOrAdd<SpriteRenderer>(root);
            srExisting.sprite = circleSprite;
            srExisting.color = new Color(0.95f, 0.18f, 0.22f, 1f);
            srExisting.sortingOrder = 4;

            BoxCollider2D oldBox = root.GetComponent<BoxCollider2D>();
            if (oldBox != null) UnityEngine.Object.DestroyImmediate(oldBox);

            CircleCollider2D circle = GetOrAdd<CircleCollider2D>(root);
            circle.isTrigger = false;
            circle.radius = 0.48f;

            Rigidbody2D rb = GetOrAdd<Rigidbody2D>(root);
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            GetOrAdd<EnemyPatrol>(root);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        GameObject temp = new GameObject("Enemy");
        temp.transform.localScale = new Vector3(0.64f, 0.64f, 1f);
        SpriteRenderer sr = temp.AddComponent<SpriteRenderer>();
        sr.sprite = circleSprite;
        sr.color = new Color(0.95f, 0.18f, 0.22f, 1f);
        sr.sortingOrder = 4;

        CircleCollider2D col = temp.AddComponent<CircleCollider2D>();
        col.isTrigger = false;
        col.radius = 0.48f;

        Rigidbody2D body = temp.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;

        temp.AddComponent<EnemyPatrol>();

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
        UnityEngine.Object.DestroyImmediate(temp);
        return savedPrefab;
    }

    private static GameObject EnsureTrapPrefab(Sprite squareSprite)
    {
        string path = $"{PrefabsFolder}/MovingTrap.prefab";
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        GameObject temp = new GameObject("MovingTrap");
        temp.transform.localScale = new Vector3(0.46f, 0.46f, 1f);

        SpriteRenderer sr = temp.AddComponent<SpriteRenderer>();
        sr.sprite = squareSprite;
        sr.color = new Color(1f, 0.38f, 0.12f, 1f);
        sr.sortingOrder = 3;

        CircleCollider2D col = temp.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.5f;

        temp.AddComponent<MovingTrap>();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, path);
        UnityEngine.Object.DestroyImmediate(temp);
        return saved;
    }

    private static GameObject EnsureBonusPrefab(Sprite circleSprite)
    {
        string path = $"{PrefabsFolder}/BonusStar.prefab";
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        GameObject temp = new GameObject("BonusStar");
        temp.transform.localScale = new Vector3(0.28f, 0.28f, 1f);

        SpriteRenderer sr = temp.AddComponent<SpriteRenderer>();
        sr.sprite = circleSprite;
        sr.color = new Color(0.25f, 0.88f, 1f, 1f);
        sr.sortingOrder = 3;

        CircleCollider2D col = temp.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.5f;

        temp.AddComponent<BonusCollectible>();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, path);
        UnityEngine.Object.DestroyImmediate(temp);
        return saved;
    }

    private static PlayerMovement SetupPlayerObject(Sprite squareSprite)
    {
        GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
        if (playerGo == null) playerGo = GameObject.Find("Player");

        if (playerGo == null)
        {
            playerGo = new GameObject("Player");
            playerGo.transform.position = Vector3.zero;
        }

        playerGo.tag = "Player";
        playerGo.transform.localScale = new Vector3(0.65f, 0.65f, 1f);

        SpriteRenderer sr = GetOrAdd<SpriteRenderer>(playerGo);
        if (sr.sprite == null) sr.sprite = squareSprite;
        sr.sortingOrder = 4;

        Rigidbody2D rb = GetOrAdd<Rigidbody2D>(playerGo);
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 0f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        BoxCollider2D col = GetOrAdd<BoxCollider2D>(playerGo);
        col.isTrigger = false;

        PlayerMovement[] movements = playerGo.GetComponents<PlayerMovement>();
        for (int i = movements.Length - 1; i >= 1; i--)
        {
            UnityEngine.Object.DestroyImmediate(movements[i]);
        }

        PlayerMovement pm = GetOrAdd<PlayerMovement>(playerGo);
        EditorUtility.SetDirty(playerGo);
        return pm;
    }

    private static Camera SetupMainCamera(Transform playerTransform)
    {
        Camera cam = Camera.main;
        if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();

        GameObject camGo;
        if (cam == null)
        {
            camGo = new GameObject("Main Camera");
            cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
        }
        else
        {
            camGo = cam.gameObject;
        }

        camGo.tag = "MainCamera";

        Transform childCanvas = camGo.transform.Find("Canvas");
        if (childCanvas != null)
        {
            childCanvas.SetParent(null, false);
        }

        PlayerMovement[] strayPm = camGo.GetComponents<PlayerMovement>();
        for (int i = 0; i < strayPm.Length; i++)
        {
            UnityEngine.Object.DestroyImmediate(strayPm[i]);
        }

        camGo.transform.position = new Vector3(0f, 0.35f, -10f);
        camGo.transform.localScale = Vector3.one;
        cam.orthographic = true;
        cam.orthographicSize = 6.2f;
        cam.backgroundColor = new Color(0.05f, 0.08f, 0.13f, 1f);

        TopDownCameraFollow camFollow = GetOrAdd<TopDownCameraFollow>(camGo);
        if (playerTransform != null)
        {
            SerializedObject camSo = new SerializedObject(camFollow);
            SetObjectRef(camSo, "target", playerTransform);
            camSo.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorUtility.SetDirty(camGo);
        return cam;
    }

    private static void SetupEventSystem()
    {
        EventSystem es = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
        if (es == null)
        {
            GameObject esGo = new GameObject("EventSystem");
            es = esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
            EditorUtility.SetDirty(esGo);
            return;
        }

        StandaloneInputModule legacyModule = es.GetComponent<StandaloneInputModule>();
        if (legacyModule != null)
        {
            UnityEngine.Object.DestroyImmediate(legacyModule);
        }

        GetOrAdd<InputSystemUIInputModule>(es.gameObject);
        EditorUtility.SetDirty(es.gameObject);
    }

    private static Canvas SetupCanvas(Camera mainCam)
    {
        Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
        GameObject canvasGo;
        if (canvas == null)
        {
            canvasGo = new GameObject("Canvas");
            canvas = canvasGo.AddComponent<Canvas>();
        }
        else
        {
            canvasGo = canvas.gameObject;
        }

        canvasGo.transform.SetParent(null, false);
        canvasGo.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 5;

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.worldCamera = mainCam;

        UnityEngine.UI.CanvasScaler scaler = GetOrAdd<UnityEngine.UI.CanvasScaler>(canvasGo);
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        GetOrAdd<UnityEngine.UI.GraphicRaycaster>(canvasGo);
        EditorUtility.SetDirty(canvasGo);
        return canvas;
    }

    private static void BuildAndWireAllUI(Canvas canvas, GameManager gameManager, UIManager uiManager)
    {
        Transform canvasTr = canvas.transform;

        string[] managedPanels = { "HUD_TopBar", "MainMenuPanel", "LevelSelectPanel", "AuthorPanel", "PausePanel", "WinPanel", "LosePanel" };
        for (int i = 0; i < managedPanels.Length; i++)
        {
            Transform old = canvasTr.Find(managedPanels[i]);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        }

        Transform looseKeys = canvasTr.Find("KeysText");
        if (looseKeys != null) UnityEngine.Object.DestroyImmediate(looseKeys.gameObject);
        Transform looseTimer = canvasTr.Find("TimerText");
        if (looseTimer != null) UnityEngine.Object.DestroyImmediate(looseTimer.gameObject);

        GameObject hudBar = new GameObject("HUD_TopBar");
        RectTransform hudRect = hudBar.AddComponent<RectTransform>();
        hudRect.SetParent(canvasTr, false);
        hudRect.anchorMin = new Vector2(0f, 1f);
        hudRect.anchorMax = new Vector2(1f, 1f);
        hudRect.pivot = new Vector2(0.5f, 1f);
        hudRect.anchoredPosition = Vector2.zero;
        hudRect.sizeDelta = new Vector2(0f, 68f);

        UnityEngine.UI.Image hudBg = hudBar.AddComponent<UnityEngine.UI.Image>();
        hudBg.color = new Color(0.05f, 0.08f, 0.13f, 0.78f);
        hudBg.raycastTarget = false;

        TextMeshProUGUI keysTmp = CreateHudLabel("KeysText", hudRect, new Vector2(0f, 0.5f), new Vector2(28f, 0f), "Klucze: 0/2", TextAlignmentOptions.MidlineLeft);
        TextMeshProUGUI timerTmp = CreateHudLabel("TimerText", hudRect, new Vector2(0.27f, 0.5f), Vector2.zero, "Czas: 70s", TextAlignmentOptions.MidlineLeft);
        TextMeshProUGUI scoreTmp = CreateHudLabel("ScoreText", hudRect, new Vector2(0.52f, 0.5f), Vector2.zero, "Wynik: 0", TextAlignmentOptions.MidlineLeft);
        TextMeshProUGUI levelTmp = CreateHudLabel("LevelAndHintText", hudRect, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), "Poziom 1  |  [Esc] Pauza  [R] Restart", TextAlignmentOptions.MidlineRight);

        GameObject mainMenuPanel = CreateOverlayCard(canvasTr, "MainMenuPanel", "MAZE ESCAPE", "Zbierz wszystkie klucze i ucieknij z labiryntu przed upływem czasu!", AccentGoldColor, out RectTransform menuCard);
        UnityEngine.UI.Button startBtn = CreateInspectorButton(menuCard, "StartButton", "Start", PrimaryButtonColor, uiManager.StartFromMenu);
        UnityEngine.UI.Button levelSelectBtn = CreateInspectorButton(menuCard, "LevelSelectButton", "Wybór Poziomu", SecondaryButtonColor, uiManager.OpenLevelSelect);
        UnityEngine.UI.Button authorBtn = CreateInspectorButton(menuCard, "AuthorButton", "Autor", SecondaryButtonColor, uiManager.OpenAuthorScreen);
        UnityEngine.UI.Button quitBtn = CreateInspectorButton(menuCard, "QuitButton", "Wyjście", DangerButtonColor, uiManager.QuitGame);
        mainMenuPanel.SetActive(false);

        GameObject levelSelectPanel = CreateOverlayCard(canvasTr, "LevelSelectPanel", "WYBÓR POZIOMU", "Wybierz poziom trudności labiryntu:", AccentGoldColor, out RectTransform levelCard);
        CreateInspectorButton(levelCard, "Level_1_Button", "Poziom 1 — Łatwy", SecondaryButtonColor, uiManager.SelectLevel1);
        CreateInspectorButton(levelCard, "Level_2_Button", "Poziom 2 — Średni", SecondaryButtonColor, uiManager.SelectLevel2);
        CreateInspectorButton(levelCard, "Level_3_Button", "Poziom 3 — Trudny", SecondaryButtonColor, uiManager.SelectLevel3);
        CreateInspectorButton(levelCard, "BackToMenuButton", "Powrót", DangerButtonColor, uiManager.CloseLevelSelect);
        levelSelectPanel.SetActive(false);

        GameObject authorPanel = CreateOverlayCard(canvasTr, "AuthorPanel", "AUTOR", null, AccentGoldColor, out RectTransform authorCard);
        authorCard.sizeDelta = new Vector2(760f, 470f);
        TMP_Text authorInfoTmp = CreateCardLabel(authorCard, "AuthorInfoText", UIManager.DefaultAuthorCredits, 28f);
        authorInfoTmp.textWrappingMode = TextWrappingModes.Normal;
        authorInfoTmp.lineSpacing = 18f;
        authorInfoTmp.rectTransform.sizeDelta = new Vector2(660f, 185f);
        UnityEngine.UI.Button authorBackBtn = CreateInspectorButton(authorCard, "AuthorBackButton", "Powrót", DangerButtonColor, uiManager.CloseAuthorScreen);
        authorPanel.SetActive(false);

        GameObject pausePanel = CreateOverlayCard(canvasTr, "PausePanel", "PAUZA", "Gra wstrzymana", Color.white, out RectTransform pauseCard);
        UnityEngine.UI.Button resumeBtn = CreateInspectorButton(pauseCard, "ResumeButton", "Wznów", PrimaryButtonColor, uiManager.ResumeFromPause);
        UnityEngine.UI.Button pauseRestartBtn = CreateInspectorButton(pauseCard, "PauseRestartButton", "Spróbuj Ponownie", SecondaryButtonColor, uiManager.RestartLevel);
        UnityEngine.UI.Button pauseMenuBtn = CreateInspectorButton(pauseCard, "PauseMenuButton", "Menu Główne", DangerButtonColor, uiManager.ReturnToMainMenu);
        pausePanel.SetActive(false);

        GameObject winPanel = CreateOverlayCard(canvasTr, "WinPanel", "ZWYCIĘSTWO!", "Udało Ci się wydostać z labiryntu!", new Color(0.25f, 0.95f, 0.45f, 1f), out RectTransform winCard);
        TMP_Text winScoreTmp = CreateCardLabel(winCard, "WinScoreText", "Wynik: 0", 36f);
        TMP_Text winTimeTmp = CreateCardLabel(winCard, "WinTimeText", "Czas: 0s", 30f);
        UnityEngine.UI.Button nextLevelBtn = CreateInspectorButton(winCard, "NextLevelButton", "Następny Poziom", PrimaryButtonColor, uiManager.NextLevel);
        CreateInspectorButton(winCard, "WinMenuButton", "Menu Główne", SecondaryButtonColor, uiManager.ReturnToMainMenu);
        winPanel.SetActive(false);

        GameObject losePanel = CreateOverlayCard(canvasTr, "LosePanel", "PRZEGRANA!", "Nie udało się ukończyć poziomu.", new Color(1f, 0.35f, 0.35f, 1f), out RectTransform loseCard);
        TMP_Text loseReasonTmp = CreateCardLabel(loseCard, "LoseReasonText", "Powód porażki: Wróg", 34f);
        TMP_Text loseScoreTmp = CreateCardLabel(loseCard, "LoseScoreText", "Wynik: 0", 28f);
        UnityEngine.UI.Button retryBtn = CreateInspectorButton(loseCard, "RetryButton", "Spróbuj Ponownie", PrimaryButtonColor, uiManager.RestartLevel);
        UnityEngine.UI.Button returnMenuBtn = CreateInspectorButton(loseCard, "LoseMenuButton", "Menu Główne", SecondaryButtonColor, uiManager.ReturnToMainMenu);
        losePanel.SetActive(false);

        SerializedObject gmSo = new SerializedObject(gameManager);
        SetObjectRef(gmSo, "keysText", keysTmp);
        SetObjectRef(gmSo, "timerText", timerTmp);
        SetObjectRef(gmSo, "scoreText", scoreTmp);
        gmSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(gameManager);

        SerializedObject uiSo = new SerializedObject(uiManager);
        SetObjectRef(uiSo, "hudContainer", hudBar);
        SetObjectRef(uiSo, "hudLevelText", levelTmp);
        SetObjectRef(uiSo, "hudScoreText", scoreTmp);
        SetObjectRef(uiSo, "mainMenuPanel", mainMenuPanel);
        SetObjectRef(uiSo, "startButton", startBtn);
        SetObjectRef(uiSo, "levelSelectButton", levelSelectBtn);
        SetObjectRef(uiSo, "authorButton", authorBtn);
        SetObjectRef(uiSo, "quitButton", quitBtn);
        SetObjectRef(uiSo, "levelSelectPanel", levelSelectPanel);
        SetObjectRef(uiSo, "authorPanel", authorPanel);
        SetObjectRef(uiSo, "authorInfoText", authorInfoTmp);
        SetObjectRef(uiSo, "authorBackButton", authorBackBtn);
        SetObjectRef(uiSo, "pausePanel", pausePanel);
        SetObjectRef(uiSo, "resumeButton", resumeBtn);
        SetObjectRef(uiSo, "pauseRestartButton", pauseRestartBtn);
        SetObjectRef(uiSo, "pauseMainMenuButton", pauseMenuBtn);
        SetObjectRef(uiSo, "winPanel", winPanel);
        SetObjectRef(uiSo, "winScoreText", winScoreTmp);
        SetObjectRef(uiSo, "winTimeText", winTimeTmp);
        SetObjectRef(uiSo, "nextLevelButton", nextLevelBtn);
        SetObjectRef(uiSo, "losePanel", losePanel);
        SetObjectRef(uiSo, "loseReasonText", loseReasonTmp);
        SetObjectRef(uiSo, "loseScoreText", loseScoreTmp);
        SetObjectRef(uiSo, "retryButton", retryBtn);
        SetObjectRef(uiSo, "returnMenuButton", returnMenuBtn);
        uiSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(uiManager);
    }

    private static TextMeshProUGUI CreateHudLabel(string name, RectTransform parent, Vector2 anchor, Vector2 pos, string text, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(460f, 56f);

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        AssignDefaultTmpFont(tmp);
        tmp.text = text;
        tmp.fontSize = 30f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static GameObject CreateOverlayCard(Transform canvasTr, string panelName, string title, string subtitle, Color titleColor, out RectTransform cardContent)
    {
        GameObject overlay = new GameObject(panelName);
        RectTransform overlayRect = overlay.AddComponent<RectTransform>();
        overlayRect.SetParent(canvasTr, false);
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        UnityEngine.UI.Image scrim = overlay.AddComponent<UnityEngine.UI.Image>();
        scrim.color = ScrimColor;
        scrim.raycastTarget = true;

        GameObject card = new GameObject("Card");
        cardContent = card.AddComponent<RectTransform>();
        cardContent.SetParent(overlayRect, false);
        cardContent.anchorMin = new Vector2(0.5f, 0.5f);
        cardContent.anchorMax = new Vector2(0.5f, 0.5f);
        cardContent.pivot = new Vector2(0.5f, 0.5f);
        cardContent.sizeDelta = new Vector2(720f, 660f);

        UnityEngine.UI.Image cardBg = card.AddComponent<UnityEngine.UI.Image>();
        cardBg.color = CardColor;

        UnityEngine.UI.VerticalLayoutGroup layout = card.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        layout.padding = new RectOffset(44, 44, 34, 34);
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        TMP_Text header = CreateCardLabel(cardContent, "HeaderTitle", title, 50f);
        header.fontStyle = FontStyles.Bold;
        header.color = titleColor;
        header.rectTransform.sizeDelta = new Vector2(580f, 66f);

        if (!string.IsNullOrEmpty(subtitle))
        {
            TMP_Text sub = CreateCardLabel(cardContent, "Subtitle", subtitle, 23f);
            sub.color = new Color(0.82f, 0.87f, 0.94f, 0.9f);
            sub.textWrappingMode = TextWrappingModes.Normal;
            sub.rectTransform.sizeDelta = new Vector2(580f, 56f);
        }

        return overlay;
    }

    private static TMP_Text CreateCardLabel(RectTransform parent, string name, string text, float fontSize)
    {
        GameObject go = new GameObject(name);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(560f, 46f);

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        AssignDefaultTmpFont(tmp);
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static UnityEngine.UI.Button CreateInspectorButton(RectTransform parent, string name, string label, Color bgColor, UnityAction persistentAction)
    {
        GameObject btnGo = new GameObject(name);
        RectTransform rt = btnGo.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(460f, 68f);

        UnityEngine.UI.Image img = btnGo.AddComponent<UnityEngine.UI.Image>();
        img.color = bgColor;
        img.raycastTarget = true;

        UnityEngine.UI.Button btn = btnGo.AddComponent<UnityEngine.UI.Button>();
        btn.targetGraphic = img;

        UnityEngine.UI.ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1f, 1f, 1f, 0.9f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        btn.colors = cb;

        if (persistentAction != null)
        {
            UnityEventTools.AddPersistentListener(btn.onClick, persistentAction);
        }

        GameObject txtGo = new GameObject("Label");
        RectTransform txtRt = txtGo.AddComponent<RectTransform>();
        txtRt.SetParent(rt, false);
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = txtGo.AddComponent<TextMeshProUGUI>();
        AssignDefaultTmpFont(tmp);
        tmp.text = label;
        tmp.fontSize = 29f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        return btn;
    }

    private static void AssignDefaultTmpFont(TMP_Text tmp)
    {
        if (TMP_Settings.defaultFontAsset != null)
        {
            tmp.font = TMP_Settings.defaultFontAsset;
            return;
        }

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        if (font != null)
        {
            tmp.font = font;
        }
    }

    private static T GetOrCreateRootComponent<T>(string objectName) where T : Component
    {
        T existing = UnityEngine.Object.FindAnyObjectByType<T>();
        if (existing != null) return existing;

        GameObject go = GameObject.Find(objectName);
        if (go == null) go = new GameObject(objectName);

        return GetOrAdd<T>(go);
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T comp = go.GetComponent<T>();
        return comp != null ? comp : go.AddComponent<T>();
    }

    private static void SetObjectRef(SerializedObject so, string propName, UnityEngine.Object value)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop != null) prop.objectReferenceValue = value;
    }

    private static void RegisterSceneInBuildSettings(string scenePath)
    {
        EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
        List<EditorBuildSettingsScene> updated = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(scenePath, true)
        };

        for (int i = 0; i < current.Length; i++)
        {
            if (current[i].path != scenePath && current[i].path != "Assets/Scenes/SampleScene.unity")
            {
                updated.Add(current[i]);
            }
        }

        EditorBuildSettings.scenes = updated.ToArray();
    }
}
