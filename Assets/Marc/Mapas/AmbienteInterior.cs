using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Para mapas con techo: apaga el sol de la escena principal y pone una luz ambiente cálida mientras se juega en ellos.
// Al salir del mapa lo deja todo como estaba. Va en la raíz del mapa.
public class AmbienteInterior : MonoBehaviour
{
    [ColorUsage(false, true)] public Color luzAmbiente = new Color(0.42f, 0.38f, 0.36f);
    [Range(0f, 1f)] public float reflejosDelCielo = 0.2f;

    private readonly List<Light> soles = new List<Light>();
    private AmbientMode modoAntes;
    private Color colorAntes;
    private float reflejosAntes;

    void OnEnable()
    {
        modoAntes = RenderSettings.ambientMode;
        colorAntes = RenderSettings.ambientLight;
        reflejosAntes = RenderSettings.reflectionIntensity;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = luzAmbiente;
        RenderSettings.reflectionIntensity = reflejosDelCielo;

        foreach (Light luz in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (luz.type != LightType.Directional || !luz.enabled) continue;
            luz.enabled = false;
            soles.Add(luz);
        }
    }

    void OnDisable()
    {
        RenderSettings.ambientMode = modoAntes;
        RenderSettings.ambientLight = colorAntes;
        RenderSettings.reflectionIntensity = reflejosAntes;

        foreach (Light luz in soles)
        {
            if (luz != null) luz.enabled = true;
        }
        soles.Clear();
    }
}
