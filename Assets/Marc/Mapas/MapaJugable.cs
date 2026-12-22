using UnityEngine;

// Va en el objeto raíz de la escena de cada mapa. Dice dónde aparece el jugador
// y desde dónde salen los enemigos cuando se juega en él.
public class MapaJugable : MonoBehaviour
{
    public Transform puntoInicio;     // Dónde aparece el jugador al entrar en el mapa
    public Transform[] puntosSpawn;   // Desde dónde salen los enemigos en este mapa

    [Tooltip("Mapa con techo: los voladores respetan paredes, techos y puertas en vez de pasar por encima de todo")]
    public bool esInterior = false;

    void OnDrawGizmos()
    {
        if (puntoInicio != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(puntoInicio.position, 1f);
        }

        if (puntosSpawn == null) return;
        Gizmos.color = Color.red;
        foreach (Transform p in puntosSpawn)
        {
            if (p != null) Gizmos.DrawWireSphere(p.position, 1f);
        }
    }
}
