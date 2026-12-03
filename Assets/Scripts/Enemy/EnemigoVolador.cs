using System.Collections.Generic;
using UnityEngine;

// Movimiento del enemigo volador: flota casi quieto y cada pocos segundos hace un dash rápido
// hacia el jugador. Vuela sin NavMesh, así que puede pasar por encima de obstáculos y plataformas.
// Es el equivalente a EnemyChase para los voladores.
// El resto lo hacen los scripts de los enemigos normales, que van en el mismo prefab:
//  - EnemyHealth: vida y muerte (y el evento OnDeath para las oleadas).
//  - EnemyHitbox: recibe las balas y parpadea al recibir un impacto.
//  - EnemyAttack: golpea al jugador cuando está cerca.
public class EnemigoVolador : MonoBehaviour
{
    [Header("Movimiento")]
    [SerializeField] private float velocidadLenta = 2f;        // Velocidad entre dashes (mucho más lenta que la del dash)
    [SerializeField] private float velocidadGiro = 5f;     // Lo rápido que se gira para mirar al jugador
    [SerializeField] private float distanciaParada = 1.8f;  // Se queda a esta distancia (debe ser menor que el attackRange de EnemyAttack, 2.5)

    [Header("Dash")]
    [SerializeField] private float velocidadDash = 12f;      // Velocidad durante el dash
    [SerializeField] private float duracionDash = 0.35f;     // Segundos que dura cada dash
    [SerializeField] private float tiempoEntreDashes = 2f;   // Segundos de espera entre un dash y el siguiente
    [SerializeField] private float variacionTiempo = 0.5f;   // +- segundos al azar, para que no hagan el dash todos a la vez

    [Header("Altura")]
    [SerializeField] private float alturaVuelo = 3f;        // Altura sobre el jugador mientras se acerca
    [SerializeField] private float alturaAtaque = 0.5f;     // Altura sobre el jugador cuando ya está cerca (para golpearle)
    [SerializeField] private float distanciaBajada = 6f;    // A partir de esta distancia empieza a bajar hacia el jugador

    [Header("Balanceo")]
    [SerializeField] private float amplitudBalanceo = 0.25f; // Sube y baja un poco para que parezca que flota
    [SerializeField] private float frecuenciaBalanceo = 2f;

    [Header("Separación")]
    [SerializeField] private float radioSeparacion = 1.5f;  // Se apartan de otros voladores para no amontonarse en el mismo punto

    // Todos los voladores vivos, para poder separarse entre ellos
    private static readonly List<EnemigoVolador> voladores = new List<EnemigoVolador>();

    private Transform player;
    private float desfaseBalanceo; // Cada volador se balancea a su ritmo
    private float finDash;         // Time.time en el que acaba el dash actual
    private float siguienteDash;   // Time.time en el que empieza el siguiente dash

    public bool EnDash => Time.time < finDash;

    void Awake()
    {
        // Busca al jugador por su tag, igual que EnemyChase y EnemyAttack
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) player = playerObj.transform;

        desfaseBalanceo = Random.Range(0f, Mathf.PI * 2f);

        // El primer dash llega a un tiempo distinto en cada volador
        siguienteDash = Time.time + Random.Range(0.5f, tiempoEntreDashes);
    }

    void OnEnable()
    {
        voladores.Add(this);
    }

    void OnDisable()
    {
        voladores.Remove(this);
    }

    void Update()
    {
        if (player == null) return;

        Vector3 haciaJugador = player.position - transform.position;
        haciaJugador.y = 0f;
        float distanciaPlana = haciaJugador.magnitude;

        // Lejos vuela alto; al acercarse baja hasta la altura de ataque
        float altura = distanciaPlana > distanciaBajada ? alturaVuelo : alturaAtaque;
        altura += Mathf.Sin(Time.time * frecuenciaBalanceo + desfaseBalanceo) * amplitudBalanceo;

        // Punto al que quiere llegar: a distanciaParada del jugador, a la altura que toca
        Vector3 objetivo = player.position + Vector3.up * altura;
        if (distanciaPlana > 0.01f)
        {
            objetivo -= haciaJugador.normalized * Mathf.Min(distanciaParada, distanciaPlana);
        }

        objetivo += Separacion();

        // Cada cierto tiempo hace un dash rápido; el resto del tiempo casi no se mueve
        if (!EnDash && Time.time >= siguienteDash)
        {
            finDash = Time.time + duracionDash;
            siguienteDash = finDash + tiempoEntreDashes + Random.Range(-variacionTiempo, variacionTiempo);
        }

        float velocidad = EnDash ? velocidadDash : velocidadLenta;
        transform.position = Vector3.MoveTowards(transform.position, objetivo, velocidad * Time.deltaTime);

        // Mira al jugador (solo gira en horizontal)
        if (distanciaPlana > 0.01f)
        {
            Quaternion rotacion = Quaternion.LookRotation(haciaJugador);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotacion, velocidadGiro * Time.deltaTime);
        }
    }

    // Empujón para alejarse de los voladores que estén demasiado cerca
    Vector3 Separacion()
    {
        Vector3 empuje = Vector3.zero;

        foreach (EnemigoVolador otro in voladores)
        {
            if (otro == this) continue;

            Vector3 lejos = transform.position - otro.transform.position;
            float distancia = lejos.magnitude;
            if (distancia > 0.001f && distancia < radioSeparacion)
            {
                // Cuanto más cerca, más fuerte el empujón
                empuje += lejos.normalized * (radioSeparacion - distancia);
            }
        }

        return empuje;
    }

    // Dibuja en la vista Scene la distancia a la que empieza a bajar
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, distanciaBajada);
    }
}
