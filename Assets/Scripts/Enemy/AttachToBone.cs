using UnityEngine;

// Cuelga una pieza del modelo de un hueso para que siga sus animaciones.
// Algunos modelos traen piezas con su propio esqueleto sin animar (por ejemplo, los ojos del murciélago
// van en "EyeArmature"): sin esto se quedarían quietas en el aire mientras el cuerpo se mueve.
// Va en la raíz del enemigo; busca las dos piezas por nombre entre sus hijos.
public class AttachToBone : MonoBehaviour
{
    [Tooltip("Objeto que no sigue las animaciones (en el murciélago, EyeArmature)")]
    [SerializeField] private string part = "EyeArmature";

    [Tooltip("Hueso del que se cuelga (en el murciélago, Head)")]
    [SerializeField] private string bone = "Head";

    void Awake()
    {
        Transform partTransform = FindDeep(transform, part);
        Transform boneTransform = FindDeep(transform, bone);
        if (partTransform == null || boneTransform == null)
        {
            Debug.LogWarning($"{name}: AttachToBone no encuentra '{part}' o '{bone}'", this);
            return;
        }

        // En Awake el modelo aún está en su pose de reposo, así que la pieza queda bien colocada
        // y a partir de aquí se mueve con el hueso
        partTransform.SetParent(boneTransform, true);
    }

    static Transform FindDeep(Transform parent, string objectName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == objectName) return child;
            Transform found = FindDeep(child, objectName);
            if (found != null) return found;
        }
        return null;
    }
}
