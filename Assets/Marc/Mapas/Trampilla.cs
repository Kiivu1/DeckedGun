using UnityEngine;

// Trampilla del suelo por la que entran los enemigos. Las hojas se abren cuando sale alguno y se cierran después.
// La maneja EntradasEnemigos.
public class Trampilla : MonoBehaviour
{
    public Transform hojaIzquierda;      // Giran sobre su eje Z (el objeto tiene que estar en la bisagra)
    public Transform hojaDerecha;
    public float anguloAbierta = 115f;
    [Min(0.05f)] public float tiempoHojas = 0.2f;

    public SoundData sonido;             // Al abrirse (opcional)

    private int saliendo;     // Cuántos enemigos están saliendo ahora mismo
    private float apertura;   // De 0 (cerrada) a 1 (abierta)

    public void EmpiezaASalir()
    {
        if (saliendo == 0) AudioManager.PlayAt(sonido, transform.position);
        saliendo++;
    }

    public void HaSalido() => saliendo = Mathf.Max(0, saliendo - 1);

    void Update()
    {
        float objetivo = saliendo > 0 ? 1f : 0f;
        if (Mathf.Approximately(apertura, objetivo)) return;

        apertura = Mathf.MoveTowards(apertura, objetivo, Time.deltaTime / tiempoHojas);
        hojaIzquierda.localRotation = Quaternion.Euler(0f, 0f, anguloAbierta * apertura);
        hojaDerecha.localRotation = Quaternion.Euler(0f, 0f, -anguloAbierta * apertura);
    }
}
