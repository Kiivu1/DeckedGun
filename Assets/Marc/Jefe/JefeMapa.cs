using TMPro;
using UnityEngine;

// Jefe de la última ronda de cada mapa. De momento solo aguanta golpes: las habilidades están en IDEAS.md.
// La vida se cambia en EnemyHealth, en el prefab. Lo crea SalidaMapa, que es quien da la llave cuando muere.
// Este componente también sirve para reconocerlo: las trampillas, la prensa y la ruleta no le afectan.
[RequireComponent(typeof(EnemyHealth))]
public class JefeMapa : MonoBehaviour
{
    public string nombre = "JEFE";
    public Transform modelo;               // Se gira despacio para mirar al jugador
    [Min(0f)] public float giro = 60f;     // Grados por segundo

    private const float AnchoBarra = 580f;

    private EnemyHealth vida;
    private RectTransform barra;
    private Transform jugador;

    void Awake()
    {
        vida = GetComponent<EnemyHealth>();
        GameObject go = GameObject.FindGameObjectWithTag("Player");
        if (go != null) jugador = go.transform;
        CrearBarra();
    }

    void Update()
    {
        barra.sizeDelta = new Vector2(AnchoBarra * Mathf.Clamp01(vida.CurrentHealth / vida.MaxHealth), barra.sizeDelta.y);

        if (modelo == null || jugador == null) return;
        Vector3 hacia = jugador.position - transform.position;
        hacia.y = 0f;
        if (hacia.sqrMagnitude > 0.01f)
            modelo.rotation = Quaternion.RotateTowards(modelo.rotation, Quaternion.LookRotation(hacia), giro * Time.deltaTime);
    }

    // Arriba en el centro. Es hija del jefe, así que desaparece con él
    void CrearBarra()
    {
        Canvas canvas = Interfaz.Lienzo("VidaJefeCanvas", transform, 15);
        TMP_Text texto = Interfaz.Texto(canvas.transform, nombre, 34f, new Vector2(0f, 500f), new Vector2(AnchoBarra, 44f));
        texto.color = Interfaz.Amarillo;
        barra = Interfaz.Barra(canvas.transform, new Vector2(0f, 462f), AnchoBarra, 24f);
    }
}
