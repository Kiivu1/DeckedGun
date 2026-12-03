using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Pone los modelos animados (Assets/Art/Models/Enemies, pack CC0 de Quaternius) en los prefabs de enemigo.
// Tools > DeckedGun > Enemigos > Montar modelos. Se puede volver a ejecutar: rehace todo.
//
// Para cada enemigo:
//  1. Configura la importación del FBX: animaciones con nombres cortos y en bucle las de moverse.
//  2. Crea su Animator Controller (Assets/Art/Animations) con los parámetros que usa EnemyAnimator:
//     Speed (reposo <-> moverse), Attack y Die.
//  3. En el prefab: quita la cápsula/esfera, añade el modelo como hijo "Model" (escalado y apoyado en el suelo,
//     mirando hacia delante), ajusta la hitbox al tamaño del modelo y añade EnemyAnimator.
// La lógica (pivote, NavMeshAgent, velocidad, ataque) no cambia.
public static class EnemyModelSetup
{
    private const string ModelFolder = "Assets/Art/Models/Enemies";
    private const string AnimationFolder = "Assets/Art/Animations";
    private const string ModelChildName = "Model";

    private class EnemyModel
    {
        public string prefabPath;
        public string modelName;
        public float worldSize;      // Altura en metros (en los voladores, la medida más grande)
        public bool flying;          // Sin suelo: el modelo se centra en el pivote
        public string idleClip;      // Reposo (en el volador, el aleteo)
        public string moveClip;      // Moverse (null si no tiene)
        public float moveAnimSpeed;  // Velocidad de reproducción de la animación de moverse
        public string attackClip;
        public string deathClip;
        public float? yaw;           // Giro fijo para que mire a +Z. Si es null, se detecta por los ojos del modelo
        public string attachPart;    // Pieza con esqueleto propio sin animar que hay que colgar de un hueso (AttachToBone)
        public string attachBone;
    }

    private static readonly EnemyModel[] Enemies =
    {
        new EnemyModel { prefabPath = "Assets/Prefabs/Enemy.prefab", modelName = "Skeleton", worldSize = 1.9f,
            idleClip = "Idle", moveClip = "Running", moveAnimSpeed = 0.6f, attackClip = "Attack", deathClip = "Death",
            yaw = 0f },
        // Los giros están comprobados a mano en el editor: no todos los modelos del pack se exportaron igual
        new EnemyModel { prefabPath = "Assets/Prefabs/EnemigoRapido.prefab", modelName = "Slime", worldSize = 0.9f,
            idleClip = "Idle", moveClip = "Walk", moveAnimSpeed = 2f, attackClip = "Attack", deathClip = "Death",
            yaw = 90f },
        new EnemyModel { prefabPath = "Assets/Prefabs/EnemigoVolador.prefab", modelName = "Bat", worldSize = 1.3f, flying = true,
            idleClip = "Flying", attackClip = "Attack", deathClip = "Death",
            yaw = 0f, attachPart = "EyeArmature", attachBone = "Head" }, // Los ojos van en un esqueleto sin animar
    };

    private static readonly string[] LoopingClips = { "Idle", "Running", "Walk", "Flying" };

    [MenuItem("Tools/DeckedGun/Enemigos/Montar modelos")]
    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder(AnimationFolder)) AssetDatabase.CreateFolder("Assets/Art", "Animations");

        foreach (EnemyModel enemy in Enemies)
        {
            Setup(enemy);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("EnemyModelSetup: modelos montados en los prefabs de enemigo.");
    }

    static void Setup(EnemyModel enemy)
    {
        string modelPath = $"{ModelFolder}/{enemy.modelName}.fbx";
        Dictionary<string, AnimationClip> clips = ConfigureImport(modelPath);
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (modelAsset == null || clips.Count == 0)
        {
            Debug.LogError($"EnemyModelSetup: no se pudo cargar {modelPath} o no tiene animaciones");
            return;
        }

        AnimatorController controller = CreateController(enemy, clips);
        Measure(modelAsset, clips.TryGetValue(enemy.idleClip, out AnimationClip pose) ? pose : null, enemy.yaw, out Bounds bounds, out float yaw);

        GameObject root = PrefabUtility.LoadPrefabContents(enemy.prefabPath);
        try
        {
            BuildPrefab(root, enemy, modelAsset, controller, clips, bounds, yaw);
            PrefabUtility.SaveAsPrefabAsset(root, enemy.prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------- Importación ----------

    // Animaciones "SkeletonArmature|Skeleton_Running" pasan a llamarse "Running"
    static Dictionary<string, AnimationClip> ConfigureImport(string path)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) return new Dictionary<string, AnimationClip>();

        importer.animationType = ModelImporterAnimationType.Generic;
        importer.importAnimation = true;

        ModelImporterClipAnimation[] clipSettings = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clipSettings)
        {
            string shortName = clip.takeName.Substring(clip.takeName.LastIndexOf('_') + 1);
            clip.name = shortName;
            clip.loopTime = LoopingClips.Contains(shortName);
        }
        importer.clipAnimations = clipSettings;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__"))
            .ToDictionary(c => c.name, c => c);
    }

    // ---------- Animator Controller ----------

    static AnimatorController CreateController(EnemyModel enemy, Dictionary<string, AnimationClip> clips)
    {
        string path = $"{AnimationFolder}/{enemy.modelName}.controller";
        if (AssetDatabase.LoadAssetAtPath<Object>(path) != null) AssetDatabase.DeleteAsset(path);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;

        AnimatorState idle = machine.AddState("Idle", new Vector3(300, 0));
        idle.motion = Clip(clips, enemy.idleClip);
        machine.defaultState = idle;

        AnimatorState move = null;
        if (enemy.moveClip != null)
        {
            move = machine.AddState("Move", new Vector3(300, 120));
            move.motion = Clip(clips, enemy.moveClip);
            move.speed = enemy.moveAnimSpeed;

            AnimatorStateTransition toMove = idle.AddTransition(move);
            toMove.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            toMove.hasExitTime = false;
            toMove.duration = 0.15f;

            AnimatorStateTransition toIdle = move.AddTransition(idle);
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            toIdle.hasExitTime = false;
            toIdle.duration = 0.15f;
        }

        // Ataque: desde cualquier estado; al acabar vuelve a reposo (y de ahí a moverse si se mueve)
        AnimatorState attack = machine.AddState("Attack", new Vector3(600, 0));
        attack.motion = Clip(clips, enemy.attackClip);
        AnimatorStateTransition toAttack = machine.AddAnyStateTransition(attack);
        toAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
        toAttack.hasExitTime = false;
        toAttack.duration = 0.05f;
        toAttack.canTransitionToSelf = false;

        AnimatorStateTransition attackEnd = attack.AddTransition(idle);
        attackEnd.hasExitTime = true;
        attackEnd.exitTime = 0.9f;
        attackEnd.duration = 0.1f;

        // Muerte: desde cualquier estado y sin salida
        AnimatorState death = machine.AddState("Death", new Vector3(600, 120));
        death.motion = Clip(clips, enemy.deathClip);
        AnimatorStateTransition toDeath = machine.AddAnyStateTransition(death);
        toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Die");
        toDeath.hasExitTime = false;
        toDeath.duration = 0.05f;
        toDeath.canTransitionToSelf = false;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    static AnimationClip Clip(Dictionary<string, AnimationClip> clips, string name)
    {
        if (name != null && clips.TryGetValue(name, out AnimationClip clip)) return clip;
        Debug.LogWarning($"EnemyModelSetup: no se encuentra la animación '{name}'");
        return null;
    }

    // ---------- Medidas del modelo ----------

    // Mide el modelo en una escena aparte, en la pose de reposo y ya girado para mirar a +Z
    static void Measure(GameObject modelAsset, AnimationClip pose, float? fixedYaw, out Bounds bounds, out float yaw)
    {
        Scene scene = EditorSceneManager.NewPreviewScene();
        GameObject model = (GameObject)Object.Instantiate(modelAsset);
        SceneManager.MoveGameObjectToScene(model, scene);
        try
        {
            if (pose != null) pose.SampleAnimation(model, 0f);

            yaw = fixedYaw ?? DetectFacing(model) ?? 0f;
            Debug.Log($"EnemyModelSetup: {modelAsset.name} se gira {yaw:0}° para mirar a +Z" +
                      (fixedYaw.HasValue ? " (giro fijo)" : " (detectado por los ojos)"));
            model.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            bounds = WorldBounds(model);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    // Dirección de los ojos respecto al centro del modelo -> giro para que miren a +Z
    static float? DetectFacing(GameObject model)
    {
        List<Vector3> all = new List<Vector3>();
        List<Vector3> eyes = new List<Vector3>();

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
        {
            Mesh mesh = BakedMesh(renderer, out Matrix4x4 toWorld);
            if (mesh == null) continue;

            Material[] materials = renderer.sharedMaterials;
            Vector3[] vertices = mesh.vertices; // Copia: se lee una vez fuera del bucle
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                bool isEye = sub < materials.Length && materials[sub] != null && materials[sub].name.ToLower().Contains("eye");
                foreach (int index in mesh.GetTriangles(sub))
                {
                    Vector3 p = toWorld.MultiplyPoint3x4(vertices[index]);
                    all.Add(p);
                    if (isEye) eyes.Add(p);
                }
            }
        }

        if (eyes.Count == 0 || all.Count == 0) return null;

        Vector3 center = Average(all);
        Vector3 eyeCenter = Average(eyes);
        Vector3 dir = eyeCenter - center;
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-6f) return null;

        // Giro que lleva "dir" a +Z
        return -Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
    }

    static Bounds WorldBounds(GameObject model)
    {
        bool first = true;
        Bounds bounds = new Bounds();
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
        {
            Mesh mesh = BakedMesh(renderer, out Matrix4x4 toWorld);
            if (mesh == null) continue;

            foreach (Vector3 v in mesh.vertices)
            {
                Vector3 p = toWorld.MultiplyPoint3x4(v);
                if (first) { bounds = new Bounds(p, Vector3.zero); first = false; }
                else bounds.Encapsulate(p);
            }
        }
        return bounds;
    }

    // Malla en su pose de reposo y la matriz para pasarla a coordenadas del mundo. En las mallas animadas
    // los vértices de la malla están en el espacio local del renderer, así que basta con su matriz completa
    // (hornear la pose con BakeMesh daba escalas incorrectas con estos FBX)
    static Mesh BakedMesh(Renderer renderer, out Matrix4x4 toWorld)
    {
        toWorld = renderer.transform.localToWorldMatrix;

        if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;

        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        return filter != null ? filter.sharedMesh : null;
    }

    static Vector3 Average(List<Vector3> points)
    {
        Vector3 sum = Vector3.zero;
        foreach (Vector3 p in points) sum += p;
        return sum / points.Count;
    }

    // ---------- Prefab ----------

    static void BuildPrefab(GameObject root, EnemyModel enemy, GameObject modelAsset, AnimatorController controller,
        Dictionary<string, AnimationClip> clips, Bounds bounds, float yaw)
    {
        // Quita la cápsula/esfera de prueba y el modelo anterior si se vuelve a ejecutar
        Object.DestroyImmediate(root.GetComponent<MeshRenderer>());
        Object.DestroyImmediate(root.GetComponent<MeshFilter>());
        Transform oldModel = root.transform.Find(ModelChildName);
        if (oldModel != null) Object.DestroyImmediate(oldModel.gameObject);

        // Medidas en unidades locales de la raíz (EnemigoRapido tiene la raíz a escala 0.5)
        float rootScale = root.transform.localScale.y;
        float targetLocal = enemy.worldSize / rootScale;
        float measured = enemy.flying ? Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) : bounds.size.y;
        float scale = targetLocal / measured;

        Debug.Log($"EnemyModelSetup: {enemy.modelName} mide {bounds.size} a escala 1 (centro {bounds.center}); " +
                  $"escala aplicada {scale:0.###} para {enemy.worldSize} m");

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
        model.name = ModelChildName;
        model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        model.transform.localScale = Vector3.one * scale;

        // Los de suelo apoyan los pies donde acababa la cápsula (y = -1 local); el volador se centra en el pivote
        Vector3 center = bounds.center * scale;
        float bottom = bounds.min.y * scale;
        model.transform.localPosition = enemy.flying
            ? -center
            : new Vector3(-center.x, -1f - bottom, -center.z);

        Animator animator = model.GetComponent<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false; // Lo mueve el NavMeshAgent o EnemigoVolador, no la animación

        FitHitbox(root, enemy, bounds.size * scale, rootScale);

        if (enemy.attachPart != null)
        {
            AttachToBone attach = root.GetComponent<AttachToBone>();
            if (attach == null) attach = root.AddComponent<AttachToBone>();
            SerializedObject attachSettings = new SerializedObject(attach);
            attachSettings.FindProperty("part").stringValue = enemy.attachPart;
            attachSettings.FindProperty("bone").stringValue = enemy.attachBone;
            attachSettings.ApplyModifiedPropertiesWithoutUndo();
        }

        EnemyAnimator enemyAnimator = root.GetComponent<EnemyAnimator>();
        if (enemyAnimator == null) enemyAnimator = root.AddComponent<EnemyAnimator>();
        SerializedObject serialized = new SerializedObject(enemyAnimator);
        serialized.FindProperty("animator").objectReferenceValue = animator;
        AnimationClip death = Clip(clips, enemy.deathClip);
        serialized.FindProperty("deathDuration").floatValue = death != null ? death.length + 0.4f : 1.5f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // La hitbox (trigger que reciben las balas) se ajusta al tamaño del modelo, para que apuntar sea justo
    static void FitHitbox(GameObject root, EnemyModel enemy, Vector3 size, float rootScale)
    {
        if (enemy.flying)
        {
            SphereCollider sphere = root.GetComponent<SphereCollider>();
            if (sphere != null)
            {
                sphere.center = Vector3.zero;
                sphere.radius = Mathf.Max(size.x, size.y, size.z) * 0.4f;
            }
            return;
        }

        CapsuleCollider capsule = root.GetComponent<CapsuleCollider>();
        if (capsule != null)
        {
            capsule.height = size.y;
            capsule.center = new Vector3(0f, -1f + size.y / 2f, 0f);
            capsule.radius = Mathf.Clamp((size.x + size.z) / 4f * 0.8f, 0.25f, size.y / 2f);
        }

        // El radio del agente decide cuánto se separan entre ellos. Como mucho 0,5 m reales, que es
        // el radio con el que está horneado el NavMesh
        NavMeshAgent agent = root.GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            float wanted = Mathf.Max(size.x, size.z) / 2f * 0.8f;
            agent.radius = Mathf.Clamp(wanted, 0.25f, 0.5f / rootScale);
        }
    }
}
