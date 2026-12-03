using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Hace capturas de la arena y de los enemigos para revisar el resultado sin entrar en Play.
// Tools > DeckedGun > Capturas de revisión. Se guardan en Temp/DeckedGunSetup (no se suben a git).
public static class SetupSnapshots
{
    public const string OutputFolder = "Temp/DeckedGunSetup";
    private const int Size = 900;

    [MenuItem("Tools/DeckedGun/Capturas de revisión")]
    public static void Capture()
    {
        Directory.CreateDirectory(OutputFolder);
        CaptureArena();
        CaptureEnemy("Assets/Prefabs/Enemy.prefab", "enemy_normal");
        CaptureEnemy("Assets/Prefabs/EnemigoRapido.prefab", "enemy_rapido");
        CaptureEnemy("Assets/Prefabs/EnemigoVolador.prefab", "enemy_volador");
        CaptureWeapons();
        Debug.Log($"SetupSnapshots: capturas guardadas en {Path.GetFullPath(OutputFolder)}");
    }

    // Vistas de la escena abierta: desde arriba y a la altura de los ojos del jugador
    static void CaptureArena()
    {
        // El jugador taparía las vistas desde su posición: se oculta mientras se hacen las capturas
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        GameObject playerRoot = player != null ? player.transform.root.gameObject : null;
        if (playerRoot != null) playerRoot.SetActive(false);

        try
        {
            // El primer render de la sesión a veces sale vacío: se hace uno de calentamiento que no se guarda
            Render(null, new Vector3(0f, 62f, -46f), new Vector3(0f, 0f, -2f), 50f, null);

            Render(null, new Vector3(0f, 62f, -46f), new Vector3(0f, 0f, -2f), 50f, "arena_aerea");
            Render(null, new Vector3(0f, 1.7f, 0f), new Vector3(0f, 1.4f, 20f), 70f, "arena_jugador_norte");
            Render(null, new Vector3(0f, 1.7f, 0f), new Vector3(0f, 1.2f, -20f), 70f, "arena_jugador_sur");
            Render(null, new Vector3(-27f, 6f, -27f), new Vector3(0f, 0f, 0f), 60f, "arena_esquina");
        }
        finally
        {
            if (playerRoot != null) playerRoot.SetActive(true);
        }
    }

    // Cada arma vista desde la cámara del jugador, como se verá al jugar
    static void CaptureWeapons()
    {
        WeaponController controller = Object.FindAnyObjectByType<WeaponController>(FindObjectsInactive.Include);
        Camera playerCamera = controller != null ? controller.GetComponentInParent<Camera>() : null;
        if (playerCamera == null) playerCamera = Camera.main;
        if (controller == null || playerCamera == null) return;

        SerializedObject serialized = new SerializedObject(controller);
        string[] fields = { "pistolModel", "gunModel", "revolverModel", "shotgunModel" };
        List<(GameObject model, bool wasActive)> models = new List<(GameObject, bool)>();
        foreach (string field in fields)
        {
            GameObject model = serialized.FindProperty(field)?.objectReferenceValue as GameObject;
            if (model != null) models.Add((model, model.activeSelf));
        }

        try
        {
            foreach (string field in fields)
            {
                GameObject shown = serialized.FindProperty(field)?.objectReferenceValue as GameObject;
                if (shown == null) continue;

                foreach (var entry in models) entry.model.SetActive(entry.model == shown);
                Transform t = playerCamera.transform;
                Render(null, t.position, t.position + t.forward * 10f, playerCamera.fieldOfView, "weapon_" + field);
            }
        }
        finally
        {
            foreach (var entry in models) entry.model.SetActive(entry.wasActive);
        }
    }

    // El enemigo en una escena aparte, de frente (mirando a la cámara si mira a +Z) y de lado,
    // junto a un poste de 2 m como referencia de tamaño
    static void CaptureEnemy(string prefabPath, string fileName)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) return;

        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject light = new GameObject("Light", typeof(Light));
            light.GetComponent<Light>().type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(40f, 160f, 0f);
            SceneManager.MoveGameObjectToScene(light, scene);

            // Los de suelo a su altura (los pies en y = 0); los voladores a la altura de la cámara
            GameObject enemy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            bool flying = prefab.GetComponent<EnemigoVolador>() != null;
            enemy.transform.position = new Vector3(0f, flying ? 1.2f : prefab.transform.position.y, 0f);

            // Pose de reposo (en el editor el Animator no se actualiza solo)
            Animator animator = enemy.GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController is UnityEditor.Animations.AnimatorController controller
                && controller.layers[0].stateMachine.defaultState?.motion is AnimationClip idle)
            {
                idle.SampleAnimation(animator.gameObject, 0.2f);
            }

            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pole.transform.localScale = new Vector3(0.1f, 2f, 0.1f);
            pole.transform.position = new Vector3(1.2f, 1f, 0f);
            SceneManager.MoveGameObjectToScene(pole, scene);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 0.5f;
            SceneManager.MoveGameObjectToScene(floor, scene);

            Vector3 target = new Vector3(0.4f, 1f, 0f);
            Render(scene, new Vector3(0.4f, 1.4f, 4.5f), target, 40f, fileName + "_frente");
            Render(scene, new Vector3(4.5f, 1.4f, 0f), target, 40f, fileName + "_lado");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    static void Render(Scene? scene, Vector3 position, Vector3 lookAt, float fov, string fileName)
    {
        GameObject cameraObject = new GameObject("SnapshotCamera") { hideFlags = HideFlags.HideAndDontSave };
        RenderTexture target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
        try
        {
            Camera camera = cameraObject.AddComponent<Camera>();
            if (scene.HasValue)
            {
                SceneManager.MoveGameObjectToScene(cameraObject, scene.Value);
                camera.scene = scene.Value;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.25f, 0.27f, 0.3f);
            }

            camera.transform.position = position;
            camera.transform.LookAt(lookAt);
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 300f;
            camera.targetTexture = target;
            camera.Render();

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            Texture2D image = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            image.Apply();
            RenderTexture.active = previous;

            if (fileName != null) File.WriteAllBytes(Path.Combine(OutputFolder, fileName + ".png"), image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }
        finally
        {
            Object.DestroyImmediate(cameraObject);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }
}
