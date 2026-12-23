using UnityEditor;
using UnityEditor.SceneManagement;

// Al darle a Play en el editor, el juego empieza en la pantalla de inicio aunque esté abierta otra escena.
// Se quita y se pone en el menú DeckedGun, y cada uno lo tiene a su gusto en su ordenador
[InitializeOnLoad]
public static class ArrancarEnInicio
{
    const string Menu = "DeckedGun/Empezar en la pantalla de inicio";
    const string Escena = "Assets/Scenes/PantallaInicio.unity";
    const string Clave = "DeckedGun.ArrancarEnInicio";

    static ArrancarEnInicio() => EditorApplication.delayCall += Aplicar;

    static void Aplicar()
    {
        bool activo = EditorPrefs.GetBool(Clave, true);
        EditorSceneManager.playModeStartScene = activo ? AssetDatabase.LoadAssetAtPath<SceneAsset>(Escena) : null;
        UnityEditor.Menu.SetChecked(Menu, activo);
    }

    [MenuItem(Menu)]
    static void Cambiar()
    {
        EditorPrefs.SetBool(Clave, !EditorPrefs.GetBool(Clave, true));
        Aplicar();
    }
}
