using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Pone los modelos de arma (Assets/Art/Models/Weapons, pack CC0 de Quaternius) en el jugador.
// Tools > DeckedGun > Armas > Montar modelos. Se puede volver a ejecutar: rehace todo.
//
//  1. Crea un prefab por tipo de arma (Assets/Prefabs/Weapons/ViewModel_<Tipo>.prefab) con el modelo
//     orientado con el cañón hacia delante (+Z) y la empuñadura hacia abajo, a la escala indicada,
//     y un hijo "Muzzle" en la boca del cañón (de ahí salen las balas).
//  2. En la escena abierta: en los objetos de arma del WeaponController (Pistol, ShotGun...) quita el cubo
//     de prueba y pone el prefab. Crea los de Gun y Revolver si no existían.
public static class WeaponModelSetup
{
    private const string ModelFolder = "Assets/Art/Models/Weapons";
    private const string PrefabFolder = "Assets/Prefabs/Weapons";
    private const string ViewModelChild = "ViewModel";

    private class WeaponModel
    {
        public WeaponType type;
        public string modelName;   // FBX en ModelFolder
        public float length;       // Largo en metros (los cubos de prueba medían 0.5 la pistola y 0.9 la escopeta)
        public string field;       // Campo del WeaponController
        public string objectName;  // Nombre del objeto en la escena (si hay que crearlo)
    }

    private static readonly WeaponModel[] Weapons =
    {
        new WeaponModel { type = WeaponType.Pistol, modelName = "Pistol_1", length = 0.42f, field = "pistolModel", objectName = "Pistol" },
        new WeaponModel { type = WeaponType.Gun, modelName = "Pistol_6", length = 0.5f, field = "gunModel", objectName = "Gun" },
        new WeaponModel { type = WeaponType.Revolver, modelName = "Revolver_4", length = 0.45f, field = "revolverModel", objectName = "Revolver" },
        new WeaponModel { type = WeaponType.Shotgun, modelName = "Shotgun_SawedOff", length = 0.85f, field = "shotgunModel", objectName = "ShotGun" },
    };

    [MenuItem("Tools/DeckedGun/Armas/Montar modelos")]
    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/Prefabs", "Weapons");

        WeaponController controller = Object.FindAnyObjectByType<WeaponController>(FindObjectsInactive.Include);
        if (controller == null)
        {
            Debug.LogError("WeaponModelSetup: no hay WeaponController en la escena abierta");
            return;
        }

        SerializedObject serialized = new SerializedObject(controller);
        GameObject pistolHolder = serialized.FindProperty("pistolModel").objectReferenceValue as GameObject;
        Transform weaponRoot = pistolHolder != null ? pistolHolder.transform.parent : controller.transform;

        foreach (WeaponModel weapon in Weapons)
        {
            GameObject prefab = BuildPrefab(weapon);
            if (prefab == null) continue;

            SerializedProperty property = serialized.FindProperty(weapon.field);
            GameObject holder = property.objectReferenceValue as GameObject;
            if (holder == null)
            {
                holder = new GameObject(weapon.objectName);
                Undo.RegisterCreatedObjectUndo(holder, "Montar armas");
                holder.transform.SetParent(weaponRoot, false);
                holder.SetActive(false); // WeaponController enseña solo el arma actual
                property.objectReferenceValue = holder;
            }

            PrepareHolder(holder);
            GameObject viewModel = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
            viewModel.name = ViewModelChild;
            Undo.RegisterCreatedObjectUndo(viewModel, "Montar armas");
        }

        serialized.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
        EditorSceneManager.SaveScene(controller.gameObject.scene);
        Debug.Log("WeaponModelSetup: modelos de arma montados y escena guardada.");
    }

    // El objeto del arma deja de ser un cubo: sin malla ni collider y a escala 1 (el prefab ya trae su tamaño)
    static void PrepareHolder(GameObject holder)
    {
        foreach (Component component in new Component[] { holder.GetComponent<MeshRenderer>(), holder.GetComponent<MeshFilter>(), holder.GetComponent<Collider>() })
        {
            if (component != null) Undo.DestroyObjectImmediate(component);
        }

        Undo.RecordObject(holder.transform, "Montar armas");
        holder.transform.localRotation = Quaternion.identity;
        holder.transform.localScale = Vector3.one;

        Transform old = holder.transform.Find(ViewModelChild);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
    }

    // ---------- Prefab del arma ----------

    static GameObject BuildPrefab(WeaponModel weapon)
    {
        string modelPath = $"{ModelFolder}/{weapon.modelName}.fbx";
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (modelAsset == null)
        {
            Debug.LogError($"WeaponModelSetup: no se encuentra {modelPath}");
            return null;
        }

        GameObject root = new GameObject($"ViewModel_{weapon.type}");
        try
        {
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
            model.name = "Model";

            // Orientación: con el modelo sin girar se miden sus vértices y se calcula el giro que deja
            // el cañón mirando a +Z y la empuñadura hacia abajo
            List<Vector3> vertices = Vertices(model, root.transform);
            Quaternion rotation = Orientation(vertices);
            model.transform.localRotation = rotation * model.transform.localRotation;

            // Escala y centrado, ya girado
            vertices = Vertices(model, root.transform);
            Bounds bounds = BoundsOf(vertices);
            float scale = weapon.length / bounds.size.z;
            model.transform.localScale *= scale;
            model.transform.localPosition = -bounds.center * scale;

            // Boca del cañón: el extremo delantero, a la altura media de los vértices de ese extremo
            vertices = Vertices(model, root.transform);
            GameObject muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = MuzzlePosition(vertices);

            // Un arma en primera persona no proyecta sombra (se vería una sombra flotando delante del jugador)
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (Collider collider in model.GetComponentsInChildren<Collider>())
            {
                Object.DestroyImmediate(collider);
            }

            string path = $"{PrefabFolder}/ViewModel_{weapon.type}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log($"WeaponModelSetup: {weapon.type} = {weapon.modelName}, escala {scale:0.###}, boca del cañón en {muzzle.transform.localPosition}");
            return prefab;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // Vértices de todas las mallas del modelo, en coordenadas locales de "space"
    static List<Vector3> Vertices(GameObject model, Transform space)
    {
        List<Vector3> result = new List<Vector3>();
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null) continue;
            Matrix4x4 toSpace = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            foreach (Vector3 v in filter.sharedMesh.vertices) result.Add(toSpace.MultiplyPoint3x4(v));
        }
        foreach (SkinnedMeshRenderer skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (skinned.sharedMesh == null) continue;
            Matrix4x4 toSpace = space.worldToLocalMatrix * skinned.transform.localToWorldMatrix;
            foreach (Vector3 v in skinned.sharedMesh.vertices) result.Add(toSpace.MultiplyPoint3x4(v));
        }
        return result;
    }

    // El eje más largo es el cañón y el segundo, la altura (las armas son planas).
    // La boca es el extremo más estrecho (detrás están la empuñadura o la culata) y la empuñadura cuelga
    // hacia abajo en la parte de atrás. Comprobado con los modelos del pack antes de usarlo
    static Quaternion Orientation(List<Vector3> vertices)
    {
        Bounds bounds = BoundsOf(vertices);
        int[] axes = { 0, 1, 2 };
        System.Array.Sort(axes, (a, b) => bounds.size[b].CompareTo(bounds.size[a]));
        int barrel = axes[0];
        int height = axes[1];

        float min = bounds.min[barrel], max = bounds.max[barrel], length = max - min, middle = (min + max) / 2f;

        float frontLow = float.MaxValue, frontHigh = float.MinValue, backLow = float.MaxValue, backHigh = float.MinValue;
        float endALow = float.MaxValue, endAHigh = float.MinValue, endBLow = float.MaxValue, endBHigh = float.MinValue;
        foreach (Vector3 v in vertices)
        {
            float t = v[barrel], h = v[height];
            if (t > max - 0.25f * length) { endALow = Mathf.Min(endALow, h); endAHigh = Mathf.Max(endAHigh, h); }
            if (t < min + 0.25f * length) { endBLow = Mathf.Min(endBLow, h); endBHigh = Mathf.Max(endBHigh, h); }
        }
        float muzzleSign = (endAHigh - endALow) < (endBHigh - endBLow) ? 1f : -1f;

        foreach (Vector3 v in vertices)
        {
            float h = v[height];
            if ((v[barrel] - middle) * muzzleSign > 0f) { frontLow = Mathf.Min(frontLow, h); frontHigh = Mathf.Max(frontHigh, h); }
            else { backLow = Mathf.Min(backLow, h); backHigh = Mathf.Max(backHigh, h); }
        }
        float upSign = (frontLow - backLow) > (backHigh - frontHigh) ? 1f : -1f;

        Vector3 forward = Vector3.zero;
        forward[barrel] = muzzleSign;
        Vector3 up = Vector3.zero;
        up[height] = upSign;

        // Giro que lleva "forward" a +Z y "up" a +Y
        return Quaternion.Inverse(Quaternion.LookRotation(forward, up));
    }

    static Vector3 MuzzlePosition(List<Vector3> vertices)
    {
        Bounds bounds = BoundsOf(vertices);
        float front = bounds.max.z - bounds.size.z * 0.05f;
        float heightSum = 0f, sideSum = 0f;
        int count = 0;
        foreach (Vector3 v in vertices)
        {
            if (v.z < front) continue;
            heightSum += v.y;
            sideSum += v.x;
            count++;
        }
        return count > 0
            ? new Vector3(sideSum / count, heightSum / count, bounds.max.z)
            : new Vector3(bounds.center.x, bounds.center.y, bounds.max.z);
    }

    static Bounds BoundsOf(List<Vector3> points)
    {
        Bounds bounds = new Bounds(points.Count > 0 ? points[0] : Vector3.zero, Vector3.zero);
        foreach (Vector3 p in points) bounds.Encapsulate(p);
        return bounds;
    }
}
