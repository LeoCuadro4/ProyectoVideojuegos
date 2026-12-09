using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Construye la escena de un nivel a partir de un mapa de texto (Assets/Levels/*.txt).
///
/// Cada carácter es una celda de 0,5 unidades:
///   #  seto (pared)          .  suelo
///   S  inicio (helicóptero)  G  meta
///   D  señal en rombo (obstáculo)   O  barril (obstáculo)
///   T  trampolín: casillas de suelo junto a una pared; varias T seguidas forman uno más largo.
///      Mira hacia el lado contrario a la pared e invierte el sentido de giro del helicóptero.
///   M  plataforma móvil: un bloque de M es una plataforma de ese tamaño.
///   I  hielo resbaladizo: suelo donde el helicóptero conserva el impulso (IceZone).
///   R  barra giratoria en sentido horario; L  en sentido antihorario. La casilla es el eje y
///      la barra mide 3 u: deja al menos 3 u libres alrededor (RotatingBar).
///   > < ^ v  cinta transportadora: arrastra al helicóptero hacia la derecha, izquierda,
///      arriba o abajo mientras está encima (ConveyorZone).
///   =  riel horizontal     !  riel vertical
///      La plataforma va y viene por todo su riel (las = o ! pegadas al bloque de M).
/// Las líneas que empiezan por ';' son comentarios.
/// "@theme marine" (arena, arrecife, boyas) o "@theme snow" (nieve, hielo, muñecos) cambian la
/// ambientación; "@theme volcano" (ceniza, lava, rocas; el suelo I es obsidiana); "@theme crimson"
/// (losas granate, roca de rubí, esferas de cristal; el suelo I es cristal rojo). Sin directiva, jardín.
/// "@barspeed 90" cambia la velocidad de las barras R/L (grados/s) y "@platformspeed 3" la de las
/// plataformas M (u/s).
///
/// Las esquinas en escalera se convierten en diagonales con colisión exacta, el contorno
/// oscuro se dibuja sobre la colisión real (lo que se ve es lo que choca) y la decoración
/// se reparte automáticamente sobre los setos.
///
/// No hace falta ejecutar nada: cada mapa nuevo o modificado se convierte solo en su escena
/// (Assets/Levels/Level01.txt -> Assets/Scenes/Level01.unity) al abrir Unity o al guardar el mapa.
/// La huella del mapa ya construido se guarda en su .meta, así que un mapa sin cambios no se
/// vuelve a construir (tampoco al clonar el repositorio).
/// </summary>
[InitializeOnLoad]
public static class LevelBuilder
{
    private const float Cell = 0.5f;
    private const int PixelsPerUnit = 128;

    // Súbelo cuando cambie lo que genera este script: todos los niveles se reconstruyen solos.
    // 2: el jugador incluye PlayerLives.
    private const int BuilderVersion = 2;

    internal const string LevelsFolder = "Assets/Levels";
    private const string ScenesFolder = "Assets/Scenes";
    private const string ArtFolder = "Assets/Art/Vector";
    private const string TileFolder = "Assets/Art/Vector/Tiles";
    private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
    private const string FontPath = "Assets/Art/Menu/Fonts/Silkscreen-Regular.ttf";
    private const string LineMaterialPath =
        "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

    private const string FloorChars = ".SGDOTM=!IRL<>^v";

    private static readonly Color HedgeColor = new Color32(118, 196, 74, 255);
    private static readonly Color InkColor = new Color32(74, 46, 32, 255);

    private enum Corner { None, NW, NE, SW, SE }

    /// <summary>
    /// Ambientación visual de un nivel. Se elige con una línea "@theme nombre" en el mapa;
    /// sin ella se usa el jardín de siempre. Solo cambia sprites y colores, nunca la colisión.
    /// Los sprites se generan con Tools/generate_marine_art.py, generate_snow_art.py y generate_volcano_art.py.
    /// </summary>
    private sealed class Theme
    {
        public string WallTile;       // nombre base de los Tile (.asset) en TileFolder
        public string WallSprite;     // sprite de la pared; las diagonales añaden _Diag_NW, etc.
        public string FloorSprite;
        public string RoundObstacle;  // 'O'
        public string BigDecor;
        public string[] SmallDecor;
        public Color Background;
        public string SlipperyTile = "IceFloor";        // suelo resbaladizo 'I' (Tile .asset)
        public string SlipperySprite = "Tile_IceFloor";
    }

    private static readonly Theme GardenTheme = new Theme
    {
        WallTile = "Hedge", WallSprite = "Tile_Hedge", FloorSprite = "Floor_Tile",
        RoundObstacle = "Obstacle_Barrel", BigDecor = "Bush_Flowers",
        SmallDecor = new[] { "Flower_White", "Flower_Pink", "Flower_Blue", "Flower_Orange" },
        Background = HedgeColor,
    };

    private static readonly Theme MarineTheme = new Theme
    {
        WallTile = "Reef", WallSprite = "Tile_Reef", FloorSprite = "Floor_Sand",
        RoundObstacle = "Obstacle_Buoy", BigDecor = "Decor_Coral",
        SmallDecor = new[] { "Decor_Starfish", "Decor_Shell", "Decor_Seaweed", "Decor_Bubbles" },
        Background = new Color32(56, 184, 196, 255),
    };

    private static readonly Theme SnowTheme = new Theme
    {
        WallTile = "Ice", WallSprite = "Tile_Ice", FloorSprite = "Floor_Snow",
        RoundObstacle = "Obstacle_Snowman", BigDecor = "Decor_Pine",
        SmallDecor = new[] { "Decor_Crystal", "Decor_SnowRock", "Decor_Snowflake", "Decor_Tuft" },
        Background = new Color32(122, 188, 230, 255),
    };

    private static readonly Theme VolcanoTheme = new Theme
    {
        WallTile = "Lava", WallSprite = "Tile_Lava", FloorSprite = "Floor_Ash",
        RoundObstacle = "Obstacle_Boulder", BigDecor = "Decor_LavaRock",
        SmallDecor = new[] { "Decor_Ember", "Decor_Smoke", "Decor_ObsidianShard", "Decor_Bubble" },
        Background = new Color32(246, 112, 38, 255),
        SlipperyTile = "Obsidian", SlipperySprite = "Tile_Obsidian",
    };

    // Sprites: Tools/generate_crimson_art.py
    private static readonly Theme CrimsonTheme = new Theme
    {
        WallTile = "Ruby", WallSprite = "Tile_Ruby", FloorSprite = "Floor_Garnet",
        RoundObstacle = "Obstacle_Orb", BigDecor = "Decor_RubyCluster",
        SmallDecor = new[] { "Decor_Mushroom", "Decor_Gem", "Decor_Pebble", "Decor_Spark" },
        Background = new Color32(120, 18, 34, 255),
        SlipperyTile = "RedGlass", SlipperySprite = "Tile_RedGlass",
    };

    // Sprites: Tools/generate_night_art.py
    private static readonly Theme NightTheme = new Theme
    {
        WallTile = "Night", WallSprite = "Tile_Night", FloorSprite = "Floor_Dusk",
        RoundObstacle = "Obstacle_Moon", BigDecor = "Decor_Lantern",
        SmallDecor = new[] { "Decor_Star", "Decor_Firefly", "Decor_Crescent", "Decor_Pebble_Night" },
        Background = new Color32(12, 14, 38, 255),
        SlipperyTile = "Moonglass", SlipperySprite = "Tile_Moonglass",
    };

    /// <summary>Valor numérico de una directiva "@nombre valor" del mapa, o el valor por defecto.</summary>
    private static float DirectiveFloat(IEnumerable<string> directives, string name, float fallback, string mapPath)
    {
        foreach (string directive in directives)
        {
            string[] parts = directive.Substring(1).Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || parts[0] != name)
                continue;
            if (float.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float value))
                return value;
            Debug.LogWarning($"[LevelBuilder] Valor no válido en '{directive}' ({mapPath}); se usa {fallback}.");
        }
        return fallback;
    }

    private static Theme ThemeFor(IEnumerable<string> directives, string mapPath)
    {
        foreach (string directive in directives)
        {
            string[] parts = directive.Substring(1).Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || parts[0] != "theme")
                continue;
            if (parts[1] == "marine")
                return MarineTheme;
            if (parts[1] == "snow")
                return SnowTheme;
            if (parts[1] == "volcano")
                return VolcanoTheme;
            if (parts[1] == "crimson")
                return CrimsonTheme;
            if (parts[1] == "night")
                return NightTheme;
            if (parts[1] != "garden")
                Debug.LogWarning($"[LevelBuilder] Tema desconocido '{parts[1]}' en {mapPath}; se usa el jardín.");
        }
        return GardenTheme;
    }

    // ------------------------------------------------------------------ construcción automática

    private static readonly HashSet<string> PendingMaps = new HashSet<string>();

    // Se ejecuta cada vez que Unity carga los scripts (al abrir el proyecto o tras compilar).
    static LevelBuilder()
    {
        EditorApplication.delayCall += QueueOutdatedMaps;
    }

    private static void QueueOutdatedMaps()
    {
        if (!AssetDatabase.IsValidFolder(LevelsFolder))
            return;

        foreach (string guid in AssetDatabase.FindAssets("t:TextAsset", new[] { LevelsFolder }))
            QueueIfOutdated(AssetDatabase.GUIDToAssetPath(guid));
    }

    internal static void QueueIfOutdated(string mapPath)
    {
        if (!mapPath.StartsWith(LevelsFolder + "/") || !mapPath.EndsWith(".txt") || !NeedsBuild(mapPath))
            return;

        if (PendingMaps.Count == 0)
            EditorApplication.delayCall += BuildPendingMaps;
        PendingMaps.Add(mapPath);
    }

    private static void BuildPendingMaps()
    {
        // Nunca se construye en modo Play ni mientras Unity importa o compila: se espera.
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged -= RetryAfterPlayMode;
            EditorApplication.playModeStateChanged += RetryAfterPlayMode;
            return;
        }

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += BuildPendingMaps;
            return;
        }

        string[] maps = PendingMaps.ToArray();
        PendingMaps.Clear();
        foreach (string map in maps)
            BuildFromText(map, SceneFor(map));
    }

    private static void RetryAfterPlayMode(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode)
            return;

        EditorApplication.playModeStateChanged -= RetryAfterPlayMode;
        BuildPendingMaps();
    }

    private static string SceneFor(string mapPath) =>
        $"{ScenesFolder}/{Path.GetFileNameWithoutExtension(mapPath)}.unity";

    /// <summary>
    /// Huella del mapa. Ignora el tipo de salto de línea (Git usa uno distinto en cada ordenador):
    /// si no, el mismo mapa parecería cambiado y su escena se reconstruiría en cada equipo.
    /// </summary>
    private static string MapHash(string mapPath) =>
        Hash128.Compute($"v{BuilderVersion}|{File.ReadAllText(mapPath).Replace("\r", "")}").ToString();

    private static bool NeedsBuild(string mapPath)
    {
        if (!File.Exists(mapPath))
            return false;

        AssetImporter importer = AssetImporter.GetAtPath(mapPath);
        return !File.Exists(SceneFor(mapPath)) || importer == null || importer.userData != MapHash(mapPath);
    }

    private static void MarkBuilt(string mapPath)
    {
        AssetImporter importer = AssetImporter.GetAtPath(mapPath);
        if (importer == null)
            return;

        importer.userData = MapHash(mapPath);
        importer.SaveAndReimport();
    }

    // ------------------------------------------------------------------ construcción

    public static void BuildFromText(string mapPath, string scenePath)
    {
        if (!File.Exists(mapPath))
        {
            Debug.LogError($"[LevelBuilder] No existe el mapa {mapPath}");
            return;
        }

        // Nunca se pisan cambios sin guardar de la escena del nivel.
        Scene open = SceneManager.GetSceneByPath(scenePath);
        if (open.isLoaded && open.isDirty)
        {
            Debug.LogWarning($"[LevelBuilder] {scenePath} tiene cambios sin guardar; no se reconstruye. " +
                             "Guarda o descarta esos cambios y vuelve a guardar el mapa.");
            return;
        }

        // Si la escena del nivel es la única abierta se reemplaza en pantalla; si no, el nivel se
        // construye aparte y se cierra al guardarlo, sin cambiar lo que tengas abierto.
        bool replaceOpen = open.isLoaded && SceneManager.sceneCount == 1;
        if (open.isLoaded && !replaceOpen)
            EditorSceneManager.CloseScene(open, true);
        Scene previous = SceneManager.GetActiveScene();

        ConfigureArtImporters();

        // La escena se crea ANTES de cargar recursos: NewScene descarga los assets que no usa
        // ninguna escena y dejaría las baldosas a null (tilemaps vacíos).
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
            replaceOpen ? NewSceneMode.Single : NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        string summary = null;
        try
        {
            summary = Populate(scene, mapPath);
            if (summary != null && EditorSceneManager.SaveScene(scene, scenePath))
            {
                MarkBuilt(mapPath);
                AddToBuildSettings(scenePath);
                Debug.Log($"[LevelBuilder] Nivel construido: {scenePath} ({summary})");
            }
        }
        finally
        {
            if (!replaceOpen)
            {
                if (previous.IsValid() && previous.isLoaded)
                    SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            else if (summary == null && File.Exists(scenePath))
            {
                EditorSceneManager.OpenScene(scenePath);
            }
        }
    }

    /// <summary>Añade la escena a la lista de escenas del juego para que el menú y la victoria puedan cargarla.</summary>
    private static void AddToBuildSettings(string scenePath)
    {
        // Solo los niveles de verdad (Level01, Level02...); los mapas de prueba no.
        if (!Path.GetFileNameWithoutExtension(scenePath).StartsWith("Level"))
            return;

        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == scenePath))
            return;

        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log($"[LevelBuilder] {scenePath} añadida a las escenas del juego (Build Settings).");
    }

    /// <summary>Rellena la escena con el nivel. Devuelve un resumen, o null si algo falló.</summary>
    private static string Populate(Scene scene, string mapPath)
    {
        string[] allLines = File.ReadAllLines(mapPath)
            .Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith(";"))
            .Select(l => l.TrimEnd())
            .ToArray();
        // Las líneas "@..." son directivas (igual que en Tools/verify_level.py), no filas del mapa.
        string[] directives = allLines.Where(l => l.TrimStart().StartsWith("@")).Select(l => l.Trim()).ToArray();
        Theme theme = ThemeFor(directives, mapPath);
        float barSpeed = DirectiveFloat(directives, "barspeed", DefaultRotatingBarSpeed, mapPath);
        float platformSpeed = DirectiveFloat(directives, "platformspeed", DefaultPlatformSpeed, mapPath);
        string[] lines = allLines.Where(l => !l.TrimStart().StartsWith("@")).ToArray();
        int rows = lines.Length;
        int cols = lines.Max(l => l.Length);
        char At(int col, int row) =>
            row < 0 || row >= rows || col < 0 || col >= lines[row].Length ? '#' : lines[row][col];
        bool IsFloor(int col, int row) => FloorChars.IndexOf(At(col, row)) >= 0;
        Vector3 CellCenter(int col, int row) => new Vector3((col + 0.5f) * Cell, (rows - 1 - row + 0.5f) * Cell, 0f);

        Tile hedge = GetOrCreateTile(theme.WallTile, theme.WallSprite);
        Dictionary<Corner, Tile> diagonals = new Dictionary<Corner, Tile>();
        foreach (Corner diag in new[] { Corner.NW, Corner.NE, Corner.SW, Corner.SE })
            diagonals[diag] = GetOrCreateTile($"{theme.WallTile}_Diag_{diag}", $"{theme.WallSprite}_Diag_{diag}");
        AssetDatabase.SaveAssets();
        GameObject playerPrefab = BuildPlayerPrefab();

        GameObject levelRoot = new GameObject("Level", typeof(Grid));
        levelRoot.GetComponent<Grid>().cellSize = new Vector3(Cell, Cell, 0f);

        // Suelo: un único sprite de baldosas repetido. También marca los límites de la cámara.
        Vector2 levelSize = new Vector2(cols * Cell, rows * Cell);
        SpriteRenderer floor = PlaceSprite("Floor", theme.FloorSprite, levelSize / 2f, -20, levelRoot.transform);
        floor.drawMode = SpriteDrawMode.Tiled;
        floor.tileMode = SpriteTileMode.Continuous;
        floor.size = levelSize;

        // Setos
        GameObject wallsObject = new GameObject("Walls", typeof(Tilemap), typeof(TilemapRenderer));
        wallsObject.transform.SetParent(levelRoot.transform, false);
        wallsObject.GetComponent<TilemapRenderer>().sortingOrder = -10;
        Tilemap walls = wallsObject.GetComponent<Tilemap>();
        List<Vector2[]> triangles = new List<Vector2[]>();

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                if (IsFloor(col, row))
                    continue;

                Vector3Int cell = new Vector3Int(col, rows - 1 - row, 0);
                Corner corner = DetectCorner(col, row, IsFloor);
                walls.SetTile(cell, corner == Corner.None ? hedge : diagonals[corner]);
                if (corner != Corner.None)
                    triangles.Add(Triangle(walls.CellToLocal(cell), corner));
            }
        }

        if (walls.GetUsedTilesCount() == 0)
        {
            Debug.LogError("[LevelBuilder] No se pintó ningún seto: revisa los tiles en " + TileFolder);
            return null;
        }

        int outlines = BuildWallPhysicsAndOutline(walls, triangles);
        int iceCount = BuildIce(rows, cols, At, levelRoot.transform, theme);
        int conveyorCount = BuildConveyors(rows, cols, At, levelRoot.transform);

        // Objetos del nivel
        Transform objects = new GameObject("Objects").transform;
        objects.SetParent(levelRoot.transform, false);
        GameObject player = null;
        List<(Vector2 position, float radius)> occupied = new List<(Vector2, float)>();

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                Vector3 position = CellCenter(col, row);
                Vector3 signOffset = new Vector3(0f, 2.2f, 0f);
                switch (At(col, row))
                {
                    case 'S':
                        PlaceSprite("Start Pad", "Pad_Start", position, -15, objects);
                        PlaceSprite("Start Sign", "Sign_Start", position + signOffset, 5, objects);
                        player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
                        player.transform.position = position;
                        occupied.Add((position, 2.2f));
                        break;
                    case 'G':
                        SpriteRenderer goal = PlaceSprite("Goal", "Pad_Goal", position, -15, objects);
                        BoxCollider2D trigger = goal.gameObject.AddComponent<BoxCollider2D>();
                        trigger.isTrigger = true;
                        trigger.size = new Vector2(2.4f, 2.4f);
                        goal.gameObject.AddComponent<GoalVictory>();
                        PlaceSprite("Goal Sign", "Sign_Goal", position + signOffset, 5, objects);
                        occupied.Add((position, 2.2f));
                        break;
                    case 'D':
                        SpriteRenderer diamond = PlaceSprite("Obstacle Diamond", "Obstacle_Diamond", position, 0, objects);
                        const float r = 0.92f;
                        diamond.gameObject.AddComponent<PolygonCollider2D>().SetPath(0, new[]
                        {
                            new Vector2(0f, r), new Vector2(r, 0f), new Vector2(0f, -r), new Vector2(-r, 0f)
                        });
                        occupied.Add((position, 1.1f));
                        break;
                    case 'O':
                        SpriteRenderer barrel = PlaceSprite("Obstacle Barrel", theme.RoundObstacle, position, 0, objects);
                        barrel.gameObject.AddComponent<CircleCollider2D>().radius = 0.75f;
                        occupied.Add((position, 1.1f));
                        break;
                    case 'R':
                    case 'L':
                        CreateRotatingBar(position, At(col, row) == 'R' ? -barSpeed : barSpeed, objects);
                        occupied.Add((position, 1.6f));
                        break;
                }
            }
        }

        int trampolineCount = BuildTrampolines(rows, cols, At, IsFloor, CellCenter, objects, occupied);
        int platformCount = BuildPlatforms(rows, cols, At, CellCenter, objects, occupied, platformSpeed);

        int decorCount = ScatterDecor(rows, cols, IsFloor, CellCenter, occupied, levelRoot.transform, StableSeed(mapPath), theme);

        if (player == null)
            Debug.LogWarning($"[LevelBuilder] El mapa {mapPath} no tiene inicio 'S'.");

        CreateCamera(player != null ? player.transform : null, floor, theme.Background);
        CreateHud();

        return $"{levelSize.x}x{levelSize.y} u, {triangles.Count} diagonales, {outlines} contornos, {trampolineCount} trampolines, {platformCount} plataformas, {iceCount} casillas de hielo, {conveyorCount} de cinta, {decorCount} adornos";
    }

    /// <summary>
    /// Cada bloque rectangular de M es una plataforma que va y viene por su riel
    /// (= a los lados para moverse en horizontal, ! arriba y abajo para moverse en vertical).
    /// </summary>
    private static int BuildPlatforms(int rows, int cols, System.Func<int, int, char> at,
        System.Func<int, int, Vector3> cellCenter, Transform parent, List<(Vector2 position, float radius)> occupied,
        float speed)
    {
        bool[,] used = new bool[rows, cols];
        int count = 0;

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                if (at(col, row) != 'M' || used[row, col])
                    continue;

                // Tamaño del bloque de M.
                int c1 = col;
                while (at(c1 + 1, row) == 'M') c1++;
                int r1 = row;
                while (Enumerable.Range(col, c1 - col + 1).All(c => at(c, r1 + 1) == 'M')) r1++;
                for (int r = row; r <= r1; r++)
                for (int c = col; c <= c1; c++)
                    used[r, c] = true;

                // Hasta dónde llega el riel por cada lado (en casillas).
                int left = 0, right = 0, up = 0, down = 0;
                for (int r = row; r <= r1; r++)
                {
                    int n = 0; while (at(col - 1 - n, r) == '=') n++; left = Mathf.Max(left, n);
                    n = 0; while (at(c1 + 1 + n, r) == '=') n++; right = Mathf.Max(right, n);
                }
                for (int c = col; c <= c1; c++)
                {
                    int n = 0; while (at(c, row - 1 - n) == '!') n++; up = Mathf.Max(up, n);
                    n = 0; while (at(c, r1 + 1 + n) == '!') n++; down = Mathf.Max(down, n);
                }

                Vector2 center = (cellCenter(col, row) + cellCenter(c1, r1)) / 2f;
                Vector2 size = new Vector2((c1 - col + 1) * Cell, (r1 - row + 1) * Cell);
                bool horizontal = left + right > 0;
                if (!horizontal && up + down == 0)
                    Debug.LogWarning($"[LevelBuilder] Plataforma sin riel en columna {col}, fila {row}: se queda quieta.");

                // Extremos del recorrido (las filas del mapa crecen hacia abajo).
                Vector2 from = horizontal ? center + Vector2.left * (left * Cell) : center + Vector2.up * (up * Cell);
                Vector2 to = horizontal ? center + Vector2.right * (right * Cell) : center + Vector2.down * (down * Cell);

                if (from != to)
                    CreateRail(from, to, horizontal ? size.x : size.y, parent);
                CreatePlatform(center, size, from, to, parent, speed);

                occupied.Add((center, Mathf.Max(size.x, size.y) * 0.5f));
                count++;
            }
        }

        return count;
    }

    /// <summary>Riel con traviesas desde el principio hasta el final del recorrido, con un tope en cada extremo.</summary>
    private static void CreateRail(Vector2 from, Vector2 to, float platformLength, Transform parent)
    {
        // El riel cubre todas sus casillas: los topes van en el centro de la primera y de la última.
        Vector2 axis = (to - from).normalized;
        float extra = platformLength * 0.5f - Cell * 0.5f;
        Vector2 start = from - axis * extra;
        Vector2 end = to + axis * extra;

        GameObject rail = new GameObject("Rail", typeof(SpriteRenderer));
        rail.transform.SetParent(parent, false);
        rail.transform.position = (start + end) / 2f;
        rail.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Abs(axis.y) > 0.5f ? 90f : 0f);
        SpriteRenderer renderer = rail.GetComponent<SpriteRenderer>();
        renderer.sprite = LoadSprite("Rail");
        renderer.drawMode = SpriteDrawMode.Tiled;
        renderer.tileMode = SpriteTileMode.Continuous;
        renderer.size = new Vector2(Vector2.Distance(start, end) + Cell, Cell);
        renderer.sortingOrder = -14;

        PlaceSprite("Rail End", "Rail_End", start, -13, rail.transform);
        PlaceSprite("Rail End", "Rail_End", end, -13, rail.transform);
    }

    // Grados/s de las barras giratorias (el helicóptero gira a 90). Cada mapa puede cambiarlo con "@barspeed 90".
    private const float DefaultRotatingBarSpeed = 70f;

    /// <summary>Barra giratoria de 2,9 x 0,3 u con su eje: lo que se ve es lo que choca.</summary>
    private static void CreateRotatingBar(Vector2 center, float degreesPerSecond, Transform parent)
    {
        GameObject bar = new GameObject(degreesPerSecond < 0f ? "Rotating Bar (R)" : "Rotating Bar (L)", typeof(SpriteRenderer));
        bar.transform.SetParent(parent, false);
        bar.transform.position = center;
        SpriteRenderer renderer = bar.GetComponent<SpriteRenderer>();
        renderer.sprite = LoadSprite("RotatingBar");
        renderer.sortingOrder = 2;

        Rigidbody2D body = bar.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        bar.AddComponent<BoxCollider2D>().size = new Vector2(2.9f, 0.3f);
        bar.AddComponent<CircleCollider2D>().radius = 0.22f; // eje central
        bar.AddComponent<RotatingBar>().Configure(degreesPerSecond);
    }

    // u/s de las plataformas móviles (el valor por defecto de MovingPlatform). Cada mapa: "@platformspeed 3".
    private const float DefaultPlatformSpeed = 2f;

    private static void CreatePlatform(Vector2 center, Vector2 size, Vector2 from, Vector2 to, Transform parent,
        float speed)
    {
        GameObject platform = new GameObject("Moving Platform", typeof(SpriteRenderer));
        platform.transform.SetParent(parent, false);
        platform.transform.position = center;

        SpriteRenderer renderer = platform.GetComponent<SpriteRenderer>();
        renderer.sprite = LoadSprite("Platform");
        renderer.drawMode = SpriteDrawMode.Sliced;
        renderer.size = size;
        renderer.sortingOrder = 1;

        Rigidbody2D body = platform.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        platform.AddComponent<BoxCollider2D>().size = size;
        MovingPlatform mover = platform.AddComponent<MovingPlatform>();
        mover.Configure(from, to);
        SerializedObject serializedMover = new SerializedObject(mover);
        serializedMover.FindProperty("speed").floatValue = speed;
        serializedMover.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// Une las T seguidas pegadas a la misma pared en un solo trampolín que mira hacia el pasillo.
    /// </summary>
    private static int BuildTrampolines(int rows, int cols, System.Func<int, int, char> at,
        System.Func<int, int, bool> isFloor, System.Func<int, int, Vector3> cellCenter, Transform parent,
        List<(Vector2 position, float radius)> occupied)
    {
        bool[,] used = new bool[rows, cols];
        Sprite sprite = LoadSprite("Trampoline");
        int count = 0;

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                if (at(col, row) != 'T' || used[row, col])
                    continue;

                // Dirección de la pared en el mapa (las filas crecen hacia abajo).
                Vector2Int wall;
                if (!isFloor(col, row + 1)) wall = new Vector2Int(0, 1);
                else if (!isFloor(col, row - 1)) wall = new Vector2Int(0, -1);
                else if (!isFloor(col - 1, row)) wall = new Vector2Int(-1, 0);
                else if (!isFloor(col + 1, row)) wall = new Vector2Int(1, 0);
                else
                {
                    Debug.LogWarning($"[LevelBuilder] Trampolín sin pared al lado en columna {col}, fila {row}: se ignora.");
                    used[row, col] = true;
                    continue;
                }

                Vector2Int step = wall.x == 0 ? new Vector2Int(1, 0) : new Vector2Int(0, 1);
                int length = 0;
                for (int c = col, r = row;
                     r < rows && c < cols && at(c, r) == 'T' && !used[r, c] && !isFloor(c + wall.x, r + wall.y);
                     c += step.x, r += step.y)
                {
                    used[r, c] = true;
                    length++;
                }

                Vector3 center = (cellCenter(col, row) +
                                  cellCenter(col + step.x * (length - 1), row + step.y * (length - 1))) / 2f;
                Vector2 facing = new Vector2(-wall.x, wall.y); // en el mundo, el eje Y va hacia arriba
                Vector2 size = new Vector2(length * Cell, Cell);

                GameObject trampoline = new GameObject("Trampoline");
                trampoline.transform.SetParent(parent, false);
                trampoline.transform.position = center;
                trampoline.transform.rotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.up, facing));
                trampoline.AddComponent<BoxCollider2D>().size = size;

                GameObject visual = new GameObject("Visual", typeof(SpriteRenderer));
                visual.transform.SetParent(trampoline.transform, false);
                SpriteRenderer renderer = visual.GetComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.drawMode = SpriteDrawMode.Tiled;
                renderer.tileMode = SpriteTileMode.Continuous;
                renderer.size = size;
                renderer.sortingOrder = 2;

                trampoline.AddComponent<Trampoline>();
                occupied.Add((center, size.x * 0.5f));
                count++;
            }
        }

        return count;
    }

    private static Corner DetectCorner(int col, int row, System.Func<int, int, bool> isFloor)
    {
        bool n = isFloor(col, row - 1), s = isFloor(col, row + 1);
        bool e = isFloor(col + 1, row), w = isFloor(col - 1, row);

        // Seto con suelo en dos lados contiguos -> diagonal; el seto queda en el lado opuesto.
        if (e && s && !n && !w && isFloor(col + 1, row + 1)) return Corner.NW;
        if (w && s && !n && !e && isFloor(col - 1, row + 1)) return Corner.NE;
        if (e && n && !s && !w && isFloor(col + 1, row - 1)) return Corner.SW;
        if (w && n && !s && !e && isFloor(col - 1, row - 1)) return Corner.SE;
        return Corner.None;
    }

    private static Vector2[] Triangle(Vector2 origin, Corner corner)
    {
        Vector2 a = origin + new Vector2(0f, Cell);   // arriba-izquierda
        Vector2 b = origin + new Vector2(Cell, Cell); // arriba-derecha
        Vector2 c = origin + new Vector2(Cell, 0f);   // abajo-derecha
        Vector2 d = origin;                            // abajo-izquierda
        switch (corner)
        {
            case Corner.NW: return new[] { a, b, d };
            case Corner.NE: return new[] { a, b, c };
            case Corner.SW: return new[] { a, c, d };
            default: return new[] { b, c, d };
        }
    }

    // ------------------------------------------------------------------ colisión y contorno

    private static int BuildWallPhysicsAndOutline(Tilemap walls, List<Vector2[]> triangles)
    {
        GameObject go = walls.gameObject;

        Rigidbody2D body = go.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Static;

        TilemapCollider2D tilemapCollider = go.AddComponent<TilemapCollider2D>();
        tilemapCollider.compositeOperation = Collider2D.CompositeOperation.Merge;

        PolygonCollider2D diagonalCollider = go.AddComponent<PolygonCollider2D>();
        diagonalCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
        diagonalCollider.pathCount = triangles.Count;
        for (int i = 0; i < triangles.Count; i++)
            diagonalCollider.SetPath(i, triangles[i]);

        CompositeCollider2D composite = go.AddComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        composite.generationType = CompositeCollider2D.GenerationType.Synchronous;

        tilemapCollider.ProcessTilemapChanges();
        composite.GenerateGeometry();

        Transform outlineRoot = new GameObject("Outline").transform;
        outlineRoot.SetParent(go.transform, false);
        walls.CompressBounds();
        Bounds local = walls.localBounds;
        Material lineMaterial = AssetDatabase.LoadAssetAtPath<Material>(LineMaterialPath);
        List<Vector2> points = new List<Vector2>();
        int created = 0;

        for (int i = 0; i < composite.pathCount; i++)
        {
            points.Clear();
            composite.GetPath(i, points);
            if (points.Count < 3 || IsOuterBorder(points, local))
                continue;

            CreateOutline(outlineRoot, $"Outline {created}", Simplify(points), lineMaterial);
            created++;
        }

        return created;
    }

    private static bool IsOuterBorder(List<Vector2> points, Bounds local)
    {
        const float eps = 0.05f;
        return Mathf.Abs(points.Min(p => p.x) - local.min.x) < eps && Mathf.Abs(points.Max(p => p.x) - local.max.x) < eps &&
               Mathf.Abs(points.Min(p => p.y) - local.min.y) < eps && Mathf.Abs(points.Max(p => p.y) - local.max.y) < eps;
    }

    private static Vector3[] Simplify(List<Vector2> points)
    {
        List<Vector3> result = new List<Vector3>();
        int count = points.Count;
        for (int i = 0; i < count; i++)
        {
            Vector2 d1 = (points[i] - points[(i - 1 + count) % count]).normalized;
            Vector2 d2 = (points[(i + 1) % count] - points[i]).normalized;
            if (Mathf.Abs(d1.x * d2.y - d1.y * d2.x) > 0.001f || Vector2.Dot(d1, d2) < 0f)
                result.Add(points[i]);
        }

        return result.ToArray();
    }

    private static void CreateOutline(Transform parent, string name, Vector3[] points, Material material)
    {
        GameObject go = new GameObject(name, typeof(LineRenderer));
        go.transform.SetParent(parent, false);
        LineRenderer line = go.GetComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = points.Length;
        line.SetPositions(points);
        line.widthMultiplier = 0.18f;
        line.numCornerVertices = 4;
        line.alignment = LineAlignment.TransformZ;
        line.startColor = InkColor;
        line.endColor = InkColor;
        line.sharedMaterial = material;
        line.sortingOrder = -6;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
    }

    // ------------------------------------------------------------------ decoración automática


    /// <summary>Reparte flores y arbustos sobre los setos, más densos junto al camino (lo que ve la cámara).</summary>
    private static int ScatterDecor(int rows, int cols, System.Func<int, int, bool> isFloor,
        System.Func<int, int, Vector3> cellCenter, List<(Vector2 position, float radius)> occupied,
        Transform levelRoot, int seed, Theme theme)
    {
        Transform parent = new GameObject("Decor").transform;
        parent.SetParent(levelRoot, false);
        System.Random random = new System.Random(seed);
        const int window = 8; // celdas (4 u)

        float Clearance(int col, int row)
        {
            float best = window * Cell;
            for (int dy = -window; dy <= window; dy++)
            for (int dx = -window; dx <= window; dx++)
            {
                if (!isFloor(col + dx, row + dy)) continue;
                float d = Mathf.Sqrt(dx * dx + dy * dy) * Cell;
                if (d < best) best = d;
            }
            return best - Cell * 0.5f;
        }

        List<(int col, int row)> cells = new List<(int, int)>();
        for (int row = 0; row < rows; row++)
        for (int col = 0; col < cols; col++)
            if (!isFloor(col, row)) cells.Add((col, row));
        for (int i = cells.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (cells[i], cells[j]) = (cells[j], cells[i]);
        }

        int placed = 0;
        foreach ((int col, int row) in cells)
        {
            float clearance = Clearance(col, row);
            if (clearance < 0.35f || clearance >= window * Cell - Cell)
                continue;
            if (random.NextDouble() > (clearance < 2f ? 0.45 : 0.18))
                continue;

            bool bush = clearance >= 1f && random.NextDouble() < 0.5;
            float radius = bush ? 0.55f : 0.22f;
            if (radius > clearance - 0.05f)
                continue;

            Vector2 jitter = new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 0.45f;
            Vector2 position = (Vector2)cellCenter(col, row) + jitter;
            if (occupied.Any(o => (o.position - position).sqrMagnitude < (o.radius + radius + 0.08f) * (o.radius + radius + 0.08f)))
                continue;

            string sprite = bush ? theme.BigDecor : theme.SmallDecor[random.Next(theme.SmallDecor.Length)];
            SpriteRenderer renderer = PlaceSprite(bush ? "Bush" : "Flower", sprite, position, -5, parent);
            renderer.flipX = random.Next(2) == 0;
            occupied.Add((position, radius));
            placed++;
        }

        return placed;
    }

    private static int StableSeed(string text)
    {
        unchecked
        {
            int hash = 17;
            foreach (char c in text)
                hash = hash * 31 + c;
            return hash;
        }
    }

    // ------------------------------------------------------------------ escena

    private static void CreateCamera(Transform target, SpriteRenderer bounds, Color background)
    {
        GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        Vector3 start = target != null ? target.position : bounds.transform.position;
        cameraObject.transform.position = new Vector3(start.x, start.y, -10f);

        Camera cam = cameraObject.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background;

        Level01CameraBoundsFollow follow = cameraObject.AddComponent<Level01CameraBoundsFollow>();
        follow.Configure(target, cam, bounds, 0.18f);
    }

    private static void CreateHud()
    {
        GameObject hud = new GameObject("Level01 HUD");
        Level01HudController controller = hud.AddComponent<Level01HudController>();
        SerializedObject serialized = new SerializedObject(controller);
        serialized.FindProperty("pixelFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ jugador

    private static GameObject BuildPlayerPrefab()
    {
        EnsureFolder(Path.GetDirectoryName(PlayerPrefabPath).Replace('\\', '/'));

        GameObject player = new GameObject("Player");
        player.tag = "Player";

        Rigidbody2D body = player.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.gravityScale = 0f;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        // Cápsula algo más estrecha que el dibujo: el contorno oscuro no cuenta como choque.
        CapsuleCollider2D capsule = player.AddComponent<CapsuleCollider2D>();
        capsule.direction = CapsuleDirection2D.Vertical;
        capsule.size = new Vector2(0.24f, 1.94f);

        GameObject bodySprite = new GameObject("HelicopterBody", typeof(SpriteRenderer));
        bodySprite.transform.SetParent(player.transform, false);
        SpriteRenderer renderer = bodySprite.GetComponent<SpriteRenderer>();
        renderer.sprite = LoadSprite("Helicopter");
        renderer.sortingOrder = 10;

        player.AddComponent<PlayerMovement>();
        HelicopterRotation rotation = player.AddComponent<HelicopterRotation>();
        player.AddComponent<PlayerCollision>();
        player.AddComponent<PlayerLives>();

        // Mismo sentido de giro que el jugador de la escena anterior (horario).
        SerializedObject serializedRotation = new SerializedObject(rotation);
        serializedRotation.FindProperty("rotationSpeed").floatValue = -90f;
        serializedRotation.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(player, PlayerPrefabPath);
        Object.DestroyImmediate(player);
        return prefab;
    }

    // ------------------------------------------------------------------ recursos

    private static void ConfigureArtImporters()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                continue;

            string file = Path.GetFileName(path);
            bool trampoline = file == "Trampoline.png";
            bool platform = file == "Platform.png";
            bool fullRect = file.StartsWith("Tile_") || file.StartsWith("Floor_") || trampoline || platform || file == "Rail.png";
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = file.StartsWith("Floor_") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = fullRect ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
            // El trampolín se estira en modo Tiled: los extremos (24 px) no se repiten.
            // La plataforma se estira en modo Sliced: el marco (32 px) no se deforma.
            settings.spriteBorder = trampoline ? new Vector4(24f, 0f, 24f, 0f)
                : platform ? new Vector4(32f, 32f, 32f, 32f) : Vector4.zero;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
    }

    /// <summary>Capa de cintas transportadoras (> < ^ v): un Tilemap animado sin colisión, con ConveyorZone.</summary>
    private static int BuildConveyors(int rows, int cols, System.Func<int, int, char> at, Transform levelRoot)
    {
        int count = 0;
        Tilemap belts = null;
        for (int row = 0; row < rows; row++)
        for (int col = 0; col < cols; col++)
        {
            char c = at(col, row);
            string name = c == '>' ? "Right" : c == '<' ? "Left" : c == '^' ? "Up" : c == 'v' ? "Down" : null;
            if (name == null)
                continue;
            if (belts == null)
            {
                GameObject beltObject = new GameObject("Conveyors", typeof(Tilemap), typeof(TilemapRenderer));
                beltObject.transform.SetParent(levelRoot, false);
                beltObject.GetComponent<TilemapRenderer>().sortingOrder = -17; // sobre el hielo, bajo las paredes
                belts = beltObject.GetComponent<Tilemap>();
                beltObject.AddComponent<ConveyorZone>();
            }
            belts.SetTile(new Vector3Int(col, rows - 1 - row, 0), GetOrCreateConveyorTile(name));
            count++;
        }
        return count;
    }

    private static ConveyorTile GetOrCreateConveyorTile(string direction)
    {
        EnsureFolder(TileFolder);
        string path = $"{TileFolder}/Conveyor_{direction}.asset";
        ConveyorTile tile = AssetDatabase.LoadAssetAtPath<ConveyorTile>(path);
        if (tile == null)
        {
            tile = ScriptableObject.CreateInstance<ConveyorTile>();
            AssetDatabase.CreateAsset(tile, path);
        }

        Sprite[] frames = Enumerable.Range(0, 4).Select(f => LoadSprite($"Tile_Conveyor_{direction}_{f}")).ToArray();
        Vector2 push = direction == "Right" ? Vector2.right : direction == "Left" ? Vector2.left
            : direction == "Up" ? Vector2.up : Vector2.down;
        tile.Configure(frames, push);
        EditorUtility.SetDirty(tile);
        return tile;
    }

    /// <summary>Capa de hielo resbaladizo: un Tilemap sin colisión sobre el suelo, con IceZone.</summary>
    private static int BuildIce(int rows, int cols, System.Func<int, int, char> at, Transform levelRoot, Theme theme)
    {
        int count = 0;
        Tilemap ice = null;
        for (int row = 0; row < rows; row++)
        for (int col = 0; col < cols; col++)
        {
            if (at(col, row) != 'I')
                continue;
            if (ice == null)
            {
                GameObject iceObject = new GameObject("Ice", typeof(Tilemap), typeof(TilemapRenderer));
                iceObject.transform.SetParent(levelRoot, false);
                iceObject.GetComponent<TilemapRenderer>().sortingOrder = -18; // sobre el suelo, bajo las paredes
                ice = iceObject.GetComponent<Tilemap>();
                iceObject.AddComponent<IceZone>();
            }
            ice.SetTile(new Vector3Int(col, rows - 1 - row, 0), GetOrCreateTile(theme.SlipperyTile, theme.SlipperySprite, false));
            count++;
        }
        return count;
    }

    private static Tile GetOrCreateTile(string tileName, string spriteName, bool solid = true)
    {
        EnsureFolder(TileFolder);
        string path = $"{TileFolder}/{tileName}.asset";
        Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (tile == null)
        {
            tile = ScriptableObject.CreateInstance<Tile>();
            AssetDatabase.CreateAsset(tile, path);
        }

        tile.sprite = LoadSprite(spriteName);
        // Los setos completos chocan como celda entera; las diagonales usan triángulos exactos.
        tile.colliderType = !solid || spriteName.Contains("_Diag_") ? Tile.ColliderType.None : Tile.ColliderType.Grid;
        tile.color = Color.white;
        EditorUtility.SetDirty(tile);
        return tile;
    }

    private static Sprite LoadSprite(string name)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtFolder}/{name}.png");
        if (sprite == null)
            Debug.LogError($"[LevelBuilder] Falta el sprite {ArtFolder}/{name}.png (ejecuta Tools/generate_vector_art.py)");
        return sprite;
    }

    private static SpriteRenderer PlaceSprite(string name, string spriteName, Vector3 position, int order, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(SpriteRenderer));
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        SpriteRenderer renderer = go.GetComponent<SpriteRenderer>();
        renderer.sprite = LoadSprite(spriteName);
        renderer.sortingOrder = order;
        return renderer;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}

/// <summary>Avisa al constructor cuando Unity importa un mapa nuevo o modificado de Assets/Levels.</summary>
internal sealed class LevelMapImportWatcher : AssetPostprocessor
{
    private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        foreach (string path in imported.Concat(moved))
            LevelBuilder.QueueIfOutdated(path);
    }
}
