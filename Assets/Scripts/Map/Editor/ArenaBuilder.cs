using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Construye la arena de casino (60x60 m) y coloca en la escena abierta todo lo demás.
//
// Tools > DeckedGun > Mapa > Construir arena:
//   1. Crea los materiales (Assets/Art/Materials) con las texturas de Assets/Art/Textures/Casino.
//   2. Crea el prefab Assets/Prefabs/Arena.prefab: suelo, muros del perímetro y obstáculos.
//   3. En la escena abierta: quita el suelo y el muro antiguos, pone la Arena, recoloca la tienda,
//      las plataformas roja y verde, los puntos de spawn y al jugador, y hornea el NavMesh.
//   Todo se puede deshacer con Ctrl+Z. Se puede volver a ejecutar: rehace la arena desde cero.
//
// Tools > DeckedGun > Mapa > Ajustar textura de los cubos seleccionados:
//   Para obstáculos nuevos hechos con un Cube escalado: convierte la escala en una malla con las
//   medidas reales, así la textura no se estira.
//
// Los bloques usan mallas propias con las UV en metros (no cubos escalados): la textura tiene siempre
// el mismo tamaño en todos los bloques, y cada material decide cada cuántos metros se repite.
public static class ArenaBuilder
{
    private const string TextureFolder = "Assets/Art/Textures/Casino";
    private const string MaterialFolder = "Assets/Art/Materials";
    private const string MeshFolder = "Assets/Art/Meshes";
    private const string ArenaMeshesPath = MeshFolder + "/ArenaMeshes.asset";
    private const string PrefabPath = "Assets/Prefabs/Arena.prefab";
    private const string ArenaName = "Arena";

    private const float WallHeight = 4f;     // Perímetro
    private const float BlockHeight = 3f;    // Muros interiores y bloques (no se pueden saltar)
    private const float LowHeight = 0.8f;    // Coberturas bajas (se pueden saltar: el salto llega a ~1 m)
    private const float CrateSize = 1.6f;    // Cajas (no se pueden saltar)

    // ---------- Distribución ----------
    // Posiciones en el suelo (x, z). El suelo está en y = 0 y la arena va de -30 a 30 en x y en z

    private static readonly Vector3 PlayerSpawn = new Vector3(0f, 0f, 0f);
    private static readonly Vector3 ShopPosition = new Vector3(0f, 0f, -25f);    // En el nicho del lado sur
    private static readonly Vector3 GreenPosition = new Vector3(18f, 0f, 18f);   // Zona abierta y expuesta
    private static readonly Vector3[] RedPositions =
    {
        new Vector3(-22f, 0f, -4f),  // Paso del oeste
        new Vector3(20f, 0f, -15f),  // Paso del sudeste
    };

    // Cerca del perímetro, lejos del centro y de la tienda
    private static readonly Vector3[] SpawnPositions =
    {
        new Vector3(0f, 0f, 26f),     // Norte
        new Vector3(25f, 0f, 25f),    // Noreste
        new Vector3(26f, 0f, 2f),     // Este
        new Vector3(25f, 0f, -25f),   // Sudeste
        new Vector3(14f, 0f, -26f),   // Sur (a la derecha de la tienda)
        new Vector3(-25f, 0f, -25f),  // Sudoeste
        new Vector3(-26f, 0f, 6f),    // Oeste
        new Vector3(-25f, 0f, 25f),   // Noroeste
    };

    private enum Surface { Carpet, WallWood, CrateWood, Felt, ChipStack }

    private struct Block
    {
        public string name;
        public Vector3 center; // Centro en x y z; la altura se calcula para que apoye en el suelo
        public Vector3 size;
        public Surface surface;

        public Block(string name, float x, float z, float sx, float sy, float sz, Surface surface)
        {
            this.name = name;
            center = new Vector3(x, sy / 2f, z);
            size = new Vector3(sx, sy, sz);
            this.surface = surface;
        }
    }

    private static readonly Block[] Obstacles =
    {
        // Nicho de la tienda (lado sur)
        new Block("NichoTienda_O", -5f, -25f, 1f, BlockHeight, 10f, Surface.WallWood),
        new Block("NichoTienda_E", 5f, -25f, 1f, BlockHeight, 10f, Surface.WallWood),

        // Noroeste: muro en L
        new Block("MuroL_NO_A", -14f, 10f, 8f, BlockHeight, 1f, Surface.WallWood),
        new Block("MuroL_NO_B", -18f, 14f, 1f, BlockHeight, 8f, Surface.WallWood),

        // Sudeste: muro en L
        new Block("MuroL_SE_A", 16f, -8f, 8f, BlockHeight, 1f, Surface.WallWood),
        new Block("MuroL_SE_B", 12f, -11f, 1f, BlockHeight, 6f, Surface.WallWood),

        // Bloques grandes
        new Block("Bloque_NE", 10f, 13f, 4f, BlockHeight, 4f, Surface.CrateWood),
        new Block("Bloque_SO", -14f, -12f, 5f, BlockHeight, 3f, Surface.CrateWood),

        // Coberturas bajas (mesas de tapete)
        new Block("Cobertura_N", 0f, 14f, 6f, LowHeight, 1f, Surface.Felt),
        new Block("Cobertura_O", -14f, 0f, 1f, LowHeight, 6f, Surface.Felt),
        new Block("Cobertura_E", 14f, 0f, 1f, LowHeight, 6f, Surface.Felt),
        new Block("Cobertura_NE", 22f, 8f, 5f, LowHeight, 1f, Surface.Felt),
        new Block("Cobertura_SO", -8f, -17f, 4f, LowHeight, 1f, Surface.Felt),

        // Cajas
        new Block("Caja_1", -8f, 20f, CrateSize, CrateSize, CrateSize, Surface.CrateWood),
        new Block("Caja_2", -6.4f, 20f, CrateSize, CrateSize, CrateSize, Surface.CrateWood),
        new Block("Caja_3", 11f, 23f, CrateSize, CrateSize, CrateSize, Surface.CrateWood),
        new Block("Caja_4", -22f, -18f, CrateSize, CrateSize, CrateSize, Surface.CrateWood),
        new Block("Caja_5", 8f, -18f, CrateSize, CrateSize, CrateSize, Surface.CrateWood),
        new Block("Caja_6", 24f, -5f, CrateSize, CrateSize, CrateSize, Surface.CrateWood),
    };

    // Pilares de fichas alrededor del punto de aparición del jugador
    private static readonly Vector3[] PillarPositions =
    {
        new Vector3(5f, 0f, 5f), new Vector3(-5f, 0f, 5f), new Vector3(5f, 0f, -5f), new Vector3(-5f, 0f, -5f),
    };
    private const float PillarDiameter = 2f;
    private const float PillarHeight = 4f;

    // ---------- Menús ----------

    [MenuItem("Tools/DeckedGun/Mapa/Construir arena")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("ArenaBuilder: sal del modo Play antes de construir la arena.");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Construir arena");
        int undoGroup = Undo.GetCurrentGroup();

        Dictionary<Surface, Material> materials = CreateMaterials();

        // Si ya había una arena en la escena, se quita para rehacerla
        GameObject oldArena = GameObject.Find(ArenaName);
        if (oldArena != null && oldArena.transform.parent == null) Undo.DestroyObjectImmediate(oldArena);

        GameObject arena = BuildArena(materials);
        Undo.RegisterCreatedObjectUndo(arena, "Construir arena");

        RemoveOldMap();
        PlaceShop();
        PlacePlatforms();
        PlaceSpawnPoints();
        PlacePlayer();
        BakeNavMesh();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = arena;

        Debug.Log("ArenaBuilder: arena construida, escena guardada y NavMesh horneado.");
    }

    [MenuItem("Tools/DeckedGun/Mapa/Ajustar textura de los cubos seleccionados")]
    public static void FitSelectedCubes()
    {
        EnsureFolder(MeshFolder + "/Custom");

        foreach (GameObject go in Selection.gameObjects)
        {
            MeshFilter filter = go.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            // Medidas reales = tamaño de la malla x escala. Se pasan a la malla y la escala vuelve a 1
            Vector3 size = Vector3.Scale(filter.sharedMesh.bounds.size, go.transform.localScale);
            Mesh mesh = BuildBoxMesh(size, Vector3.zero);
            mesh.name = go.name;
            AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath($"{MeshFolder}/Custom/{go.name}.asset"));

            Undo.RecordObject(go.transform, "Ajustar textura");
            Undo.RecordObject(filter, "Ajustar textura");
            go.transform.localScale = Vector3.one;
            filter.sharedMesh = mesh;

            BoxCollider box = go.GetComponent<BoxCollider>();
            if (box != null)
            {
                Undo.RecordObject(box, "Ajustar textura");
                box.center = Vector3.zero;
                box.size = size;
            }
        }

        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/DeckedGun/Mapa/Ajustar textura de los cubos seleccionados", true)]
    static bool CanFitSelectedCubes() => Selection.gameObjects.Length > 0;

    // ---------- Materiales ----------

    static Dictionary<Surface, Material> CreateMaterials()
    {
        EnsureFolder(MaterialFolder);

        return new Dictionary<Surface, Material>
        {
            { Surface.Carpet, CreateMaterial("Carpet", 4f, 0.05f, 0.8f) },
            { Surface.WallWood, CreateMaterial("WallWood", 2f, 0.35f, 1f) },
            { Surface.CrateWood, CreateMaterial("CrateWood", 1.5f, 0.25f, 1f) },
            { Surface.Felt, CreateMaterial("Felt", 2f, 0.05f, 0.6f) },
            { Surface.ChipStack, CreateMaterial("ChipStack", 0f, 0.55f, 1f) },
        };
    }

    // tileMeters: cada cuántos metros se repite la textura (0 = una vez por cara, para los pilares)
    static Material CreateMaterial(string textureName, float tileMeters, float smoothness, float bumpScale)
    {
        string path = $"{MaterialFolder}/M_{textureName}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetTexture("_BaseMap", LoadTexture(textureName + "_Albedo", false));
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Smoothness", smoothness);

        Texture2D normal = LoadTexture(textureName + "_Normal", true);
        if (normal != null)
        {
            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_BumpScale", bumpScale);
            material.EnableKeyword("_NORMALMAP");
        }

        // En URP Lit todas las texturas usan el tiling de _BaseMap
        Vector2 tiling = tileMeters > 0f ? Vector2.one / tileMeters : Vector2.one;
        material.SetTextureScale("_BaseMap", tiling);

        EditorUtility.SetDirty(material);
        return material;
    }

    static Texture2D LoadTexture(string name, bool isNormalMap)
    {
        string path = $"{TextureFolder}/{name}.png";
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"ArenaBuilder: falta la textura {path} (genera las texturas con Tools/texture_generator)");
            return null;
        }

        TextureImporterType type = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != type || importer.wrapMode != TextureWrapMode.Repeat || importer.anisoLevel != 8)
        {
            importer.textureType = type;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 8; // El suelo se ve muy inclinado: sin esto se emborrona a lo lejos
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- Arena (prefab) ----------

    static GameObject BuildArena(Dictionary<Surface, Material> materials)
    {
        EnsureFolder(MeshFolder);
        List<Mesh> meshes = new List<Mesh>();

        GameObject arena = new GameObject(ArenaName);
        Transform floorGroup = CreateGroup(arena.transform, "Suelo");
        Transform wallGroup = CreateGroup(arena.transform, "Perimetro");
        Transform obstacleGroup = CreateGroup(arena.transform, "Obstaculos");

        // Suelo: un bloque de 1 m de grosor con la cara de arriba en y = 0
        AddBox(floorGroup, "Suelo", new Vector3(0f, -0.5f, 0f), new Vector3(62f, 1f, 62f), materials[Surface.Carpet], meshes);

        // Perímetro
        float half = 30.5f;
        AddBox(wallGroup, "Muro_N", new Vector3(0f, WallHeight / 2f, half), new Vector3(62f, WallHeight, 1f), materials[Surface.WallWood], meshes);
        AddBox(wallGroup, "Muro_S", new Vector3(0f, WallHeight / 2f, -half), new Vector3(62f, WallHeight, 1f), materials[Surface.WallWood], meshes);
        AddBox(wallGroup, "Muro_E", new Vector3(half, WallHeight / 2f, 0f), new Vector3(1f, WallHeight, 60f), materials[Surface.WallWood], meshes);
        AddBox(wallGroup, "Muro_O", new Vector3(-half, WallHeight / 2f, 0f), new Vector3(1f, WallHeight, 60f), materials[Surface.WallWood], meshes);

        foreach (Block block in Obstacles)
        {
            AddBox(obstacleGroup, block.name, block.center, block.size, materials[block.surface], meshes);
        }

        for (int i = 0; i < PillarPositions.Length; i++)
        {
            AddPillar(obstacleGroup, $"PilarFichas_{i + 1}", PillarPositions[i], materials[Surface.ChipStack]);
        }

        SaveMeshes(meshes);
        PrefabUtility.SaveAsPrefabAssetAndConnect(arena, PrefabPath, InteractionMode.AutomatedAction);
        return arena;
    }

    static Transform CreateGroup(Transform parent, string name)
    {
        GameObject group = new GameObject(name);
        group.transform.SetParent(parent, false);
        return group.transform;
    }

    static void AddBox(Transform parent, string name, Vector3 center, Vector3 size, Material material, List<Mesh> meshes)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center;

        // UV a partir de la posición en el mundo: los bloques que se tocan continúan la textura
        Mesh mesh = BuildBoxMesh(size, center);
        mesh.name = name;
        meshes.Add(mesh);

        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        go.AddComponent<BoxCollider>().size = size;
        MarkStatic(go);
    }

    static void AddPillar(Transform parent, string name, Vector3 groundPosition, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); // Ya trae su CapsuleCollider
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = groundPosition + Vector3.up * (PillarHeight / 2f);
        go.transform.localScale = new Vector3(PillarDiameter, PillarHeight / 2f, PillarDiameter); // El cilindro mide 2 de alto
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        MarkStatic(go);
    }

    static void MarkStatic(GameObject go)
    {
        GameObjectUtility.SetStaticEditorFlags(go,
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI |
            StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic |
            StaticEditorFlags.ReflectionProbeStatic);
    }

    // Todas las mallas de la arena se guardan en un único asset
    static void SaveMeshes(List<Mesh> meshes)
    {
        if (AssetDatabase.LoadAssetAtPath<Object>(ArenaMeshesPath) != null) AssetDatabase.DeleteAsset(ArenaMeshesPath);

        AssetDatabase.CreateAsset(meshes[0], ArenaMeshesPath);
        for (int i = 1; i < meshes.Count; i++)
        {
            AssetDatabase.AddObjectToAsset(meshes[i], ArenaMeshesPath);
        }
        AssetDatabase.SaveAssets();
    }

    // Caja centrada en el origen con las UV en metros. worldOffset desplaza las UV para que
    // dos bloques contiguos continúen la textura
    public static Mesh BuildBoxMesh(Vector3 size, Vector3 worldOffset)
    {
        Vector3 half = size / 2f;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();

        // Cada cara: su normal y su eje "arriba" en la textura (en las paredes laterales, arriba de verdad)
        (Vector3 normal, Vector3 up)[] faces =
        {
            (Vector3.right, Vector3.up), (Vector3.left, Vector3.up),
            (Vector3.forward, Vector3.up), (Vector3.back, Vector3.up),
            (Vector3.up, Vector3.forward), (Vector3.down, Vector3.forward),
        };

        foreach (var (normal, up) in faces)
        {
            // Visto desde fuera, "derecha" es Cross(normal, up) en el sistema de Unity
            Vector3 right = Vector3.Cross(normal, up);
            int start = vertices.Count;

            foreach (Vector2 corner in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) })
            {
                Vector3 p = Vector3.Scale(normal + right * corner.x + up * corner.y, half);
                vertices.Add(p);
                normals.Add(normal);
                Vector3 world = p + worldOffset;
                uvs.Add(new Vector2(Vector3.Dot(world, right), Vector3.Dot(world, up)));
            }

            // Sentido de las agujas del reloj visto desde fuera: es la cara visible en Unity
            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        Mesh mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateTangents(); // Necesarias para los normal maps
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---------- Escena ----------

    // Quita el suelo (Plane) y el muro (Cube) del mapa antiguo. Solo si son objetos sueltos sin scripts
    static void RemoveOldMap()
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            bool isOldFloor = root.name == "Plane" && root.GetComponent<MeshCollider>() != null;
            bool isOldWall = root.name == "Cube" && root.GetComponent<BoxCollider>() != null;
            if (!isOldFloor && !isOldWall) continue;
            if (root.GetComponents<MonoBehaviour>().Length > 0 || root.transform.childCount > 0) continue;

            Debug.Log($"ArenaBuilder: se quita '{root.name}' del mapa antiguo");
            Undo.DestroyObjectImmediate(root);
        }
    }

    static void PlaceShop()
    {
        Tienda[] shops = Object.FindObjectsByType<Tienda>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (shops.Length == 0)
        {
            Debug.LogWarning("ArenaBuilder: no hay ninguna Tienda en la escena");
            return;
        }

        MoveOnGround(shops[0].transform, ShopPosition);
    }

    // Las plataformas funcionan por tag (Roja / Verde), así que puede haber varias
    static void PlacePlatforms()
    {
        GameObject[] greens = GameObject.FindGameObjectsWithTag("Verde");
        if (greens.Length > 0) MoveOnGround(greens[0].transform, GreenPosition);
        else Debug.LogWarning("ArenaBuilder: no hay ninguna plataforma con el tag Verde");

        List<GameObject> reds = new List<GameObject>(GameObject.FindGameObjectsWithTag("Roja"));
        if (reds.Count == 0)
        {
            Debug.LogWarning("ArenaBuilder: no hay ninguna plataforma con el tag Roja");
            return;
        }

        // Faltan plataformas rojas: se duplica la que hay (mismo tamaño, material y tag)
        while (reds.Count < RedPositions.Length)
        {
            GameObject copy = Object.Instantiate(reds[0], reds[0].transform.parent);
            copy.name = $"PlataformaRoja ({reds.Count + 1})";
            Undo.RegisterCreatedObjectUndo(copy, "Construir arena");
            reds.Add(copy);
        }

        for (int i = 0; i < RedPositions.Length; i++)
        {
            MoveOnGround(reds[i].transform, RedPositions[i]);
        }
    }

    // Cambia x y z, y mantiene la altura que ya tenía (las plataformas y la tienda ya están ajustadas al suelo)
    static void MoveOnGround(Transform t, Vector3 groundPosition)
    {
        Undo.RecordObject(t, "Construir arena");
        t.position = new Vector3(groundPosition.x, t.position.y, groundPosition.z);
    }

    static void PlaceSpawnPoints()
    {
        WaveManager waves = Object.FindAnyObjectByType<WaveManager>();
        if (waves == null)
        {
            Debug.LogWarning("ArenaBuilder: no hay WaveManager en la escena");
            return;
        }

        SerializedObject serialized = new SerializedObject(waves);
        SerializedProperty array = serialized.FindProperty("spawnPoints");

        // Reutiliza los puntos que ya había y crea los que falten, como hijos del mismo objeto
        List<Transform> points = new List<Transform>();
        for (int i = 0; i < array.arraySize; i++)
        {
            Transform t = array.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
            if (t != null) points.Add(t);
        }

        Transform parent = points.Count > 0 ? points[0].parent : waves.transform;
        while (points.Count < SpawnPositions.Length)
        {
            GameObject point = new GameObject($"SpawnPoint_{points.Count + 1}");
            point.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(point, "Construir arena");
            points.Add(point.transform);
        }

        array.arraySize = SpawnPositions.Length;
        for (int i = 0; i < SpawnPositions.Length; i++)
        {
            Undo.RecordObject(points[i], "Construir arena");
            points[i].position = SpawnPositions[i];
            array.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
        }
        serialized.ApplyModifiedProperties();

        // Los puntos que sobren (si había más de 8) se quedan fuera del array: se borran
        for (int i = SpawnPositions.Length; i < points.Count; i++)
        {
            Undo.DestroyObjectImmediate(points[i].gameObject);
        }
    }

    static void PlacePlayer()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        Transform root = player.transform.root;
        Undo.RecordObject(root, "Construir arena");
        root.position = new Vector3(PlayerSpawn.x, root.position.y, PlayerSpawn.z);
        root.rotation = Quaternion.identity; // Mirando al norte
    }

    static void BakeNavMesh()
    {
        NavMeshSurface surface = Object.FindAnyObjectByType<NavMeshSurface>();
        if (surface == null)
        {
            Debug.LogWarning("ArenaBuilder: no hay NavMeshSurface en la escena; hornea el NavMesh a mano");
            return;
        }

        // El jugador no debe formar parte del NavMesh (dejaría un hueco donde aparece)
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        GameObject playerRoot = player != null ? player.transform.root.gameObject : null;
        if (playerRoot != null) playerRoot.SetActive(false);

        string path = surface.navMeshData != null ? AssetDatabase.GetAssetPath(surface.navMeshData) : "";
        if (string.IsNullOrEmpty(path))
        {
            string scenePath = SceneManager.GetActiveScene().path;
            string folder = scenePath.Substring(0, scenePath.Length - ".unity".Length);
            EnsureFolder(folder);
            path = $"{folder}/NavMesh-{surface.gameObject.name}.asset";
        }

        try
        {
            Undo.RecordObject(surface, "Construir arena");
            surface.BuildNavMesh();

            // Se sustituye el asset del NavMesh anterior por el nuevo, en la misma ruta
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            EditorUtility.SetDirty(surface);
        }
        finally
        {
            if (playerRoot != null) playerRoot.SetActive(true);
        }
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        int slash = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
