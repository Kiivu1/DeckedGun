using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Jefe de la última ronda de cada mapa. De momento solo aguanta golpes: las habilidades están en IDEAS.md.
// La vida se cambia en EnemyHealth, en el prefab. Lo crea SalidaMapa, que es quien da la llave cuando muere.
// Este componente también sirve para reconocerlo: las trampillas, la prensa y la ruleta no le afectan.
[RequireComponent(typeof(EnemyHealth))]
public class JefeMapa : MonoBehaviour
{
    public string nombre = "JEFE";

    private const float AnchoBarra = 700f;

    private EnemyHealth vida;
    private RectTransform barra;

    void Awake()
    {
        vida = GetComponent<EnemyHealth>();
        CrearBarra();
    }

    void Update()
    {
        barra.sizeDelta = new Vector2(AnchoBarra * Mathf.Clamp01(vida.CurrentHealth / vida.MaxHealth), barra.sizeDelta.y);
    }

    // Arriba en el centro. Es hija del jefe, así que desaparece con él
    void CrearBarra()
    {
        Canvas canvas = Interfaz.Lienzo("VidaJefeCanvas", transform, 15);
        TMP_Text texto = Interfaz.Texto(canvas.transform, nombre, 34f, new Vector2(0f, 500f), new Vector2(AnchoBarra, 44f));
        texto.fontStyle = FontStyles.Bold;

        Image fondo = Interfaz.Imagen(canvas.transform, "Vida", Interfaz.Ventana, new Vector2(0f, 462f), new Vector2(AnchoBarra + 8f, 30f));
        Image relleno = Interfaz.Imagen(fondo.transform, "Relleno", new Color(0.85f, 0.08f, 0.08f), Vector2.zero, new Vector2(AnchoBarra, 22f));
        barra = relleno.rectTransform;
        barra.anchorMin = barra.anchorMax = barra.pivot = new Vector2(0f, 0.5f);
        barra.anchoredPosition = new Vector2(4f, 0f);
    }
}
