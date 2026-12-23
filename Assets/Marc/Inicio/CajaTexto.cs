using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Una caja oscura detrás de un texto que sale encima del juego, para que se lea bien. Se ajusta sola a lo que ponga
// y desaparece si está vacío. Se añade con CajaTexto.Poner(texto, margen).
public class CajaTexto : MonoBehaviour
{
    private TMP_Text texto;
    private Image caja;
    private Vector2 margen;
    private float opacidad;
    private string medido;
    private Bounds medida;

    // Con "dibujo" usa el marco de los menús en vez de una caja lisa
    public static void Poner(TMP_Text texto, Vector2 margen, bool conMarco = false)
    {
        CajaTexto c = texto.gameObject.AddComponent<CajaTexto>();
        c.texto = texto;
        c.margen = margen;
        c.caja = Interfaz.Imagen(texto.transform.parent, "Caja", conMarco ? Color.white : Interfaz.Oscuro, Vector2.zero, Vector2.zero);
        if (conMarco) Interfaz.Dibujar(c.caja, EstiloMenus.Actual.marco, 2.6f);
        c.opacidad = c.caja.color.a;
        c.caja.raycastTarget = false;
        c.caja.transform.SetSiblingIndex(texto.transform.GetSiblingIndex());
        c.caja.enabled = false;
    }

    void OnDisable()
    {
        if (caja != null) caja.enabled = false;
    }

    void LateUpdate()
    {
        bool visible = !string.IsNullOrEmpty(texto.text) && texto.alpha > 0.01f;
        caja.enabled = visible;
        if (!visible) return;

        if (medido != texto.text)
        {
            medido = texto.text;
            texto.ForceMeshUpdate();
            medida = texto.textBounds;
        }
        caja.rectTransform.position = texto.transform.TransformPoint(medida.center);
        caja.rectTransform.sizeDelta = (Vector2)medida.size + margen * 2f;
        Color color = caja.color;
        color.a = opacidad * texto.alpha;
        caja.color = color;
    }
}
