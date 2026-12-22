using UnityEngine;

// Da puntos al jugador cuando muere este enemigo. Los puntos se convierten en monedas en el Monedero
// (por defecto, cada 20 puntos dan 5 monedas). Se pone en el prefab de cada tipo de enemigo,
// junto a EnemyHealth, y en el Inspector se elige cuántos puntos da cada uno.
[RequireComponent(typeof(EnemyHealth))]
public class RecompensaPuntos : MonoBehaviour
{
    [SerializeField, Min(0)] private int puntos = 5;

    private EnemyHealth health;

    void Awake()
    {
        health = GetComponent<EnemyHealth>();
        health.OnDeath += DarPuntos;
    }

    void OnDestroy()
    {
        if (health != null) health.OnDeath -= DarPuntos;
    }

    void DarPuntos(EnemyHealth enemigo)
    {
        if (!enabled) return; // Desactivado: esta baja no da puntos (por ejemplo, la prensa de La Imprenta)

        // Busca al jugador por su tag, igual que el resto de scripts de enemigos
        GameObject jugador = GameObject.FindGameObjectWithTag("Player");
        if (jugador == null) return;

        Monedero monedero = jugador.GetComponent<Monedero>();
        if (monedero == null) monedero = jugador.AddComponent<Monedero>();

        monedero.AnadirPuntos(puntos);
    }
}
