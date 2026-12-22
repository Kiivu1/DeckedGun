using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Movimiento del enemigo volador: flota casi quieto y cada pocos segundos hace un dash rápido
// hacia el jugador. Vuela sin NavMesh, así que puede pasar por encima de obstáculos y plataformas.
// En los mapas de interior (MapaJugable.esInterior) usa el NavMesh para rodear paredes y puertas cerradas, y baja en los túneles.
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

    [Header("Interiores")]
    [SerializeField] private float radioCuerpo = 0.45f;     // Para medir si cabe por los arcos (menor que el radio del NavMesh, 0.5)
    [SerializeField] private float margenTecho = 0.3f;      // Hueco que deja con el techo

    // Todos los voladores vivos, para poder separarse entre ellos
    private static readonly List<EnemigoVolador> voladores = new List<EnemigoVolador>();

    private Transform player;
    private float desfaseBalanceo; // Cada volador se balancea a su ritmo
    private float finDash;         // Time.time en el que acaba el dash actual
    private float siguienteDash;   // Time.time en el que empieza el siguiente dash

    private bool interior;         // El mapa actual tiene techo
    private NavMeshPath ruta;
    private float siguienteRuta;   // Time.time en el que vuelve a calcular la ruta

    // Punto del suelo al que va en vez de al jugador (una puerta que está rompiendo). Solo en interiores; lo pone AsaltoPuertas
    public Vector3? Desvio { get; set; }

    public bool EnDash => Time.time < finDash;

    void Awake()
    {
        // Busca al jugador por su tag, igual que EnemyChase y EnemyAttack
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) player = playerObj.transform;

        desfaseBalanceo = Random.Range(0f, Mathf.PI * 2f);

        MapaJugable mapa = FindFirstObjectByType<MapaJugable>();
        interior = mapa != null && mapa.esInterior;
        ruta = new NavMeshPath();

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
        if (interior) MoverEnInterior(altura, velocidad);
        else transform.position = Vector3.MoveTowards(transform.position, objetivo, velocidad * Time.deltaTime);

        // Mira al jugador (solo gira en horizontal)
        if (distanciaPlana > 0.01f)
        {
            Quaternion rotacion = Quaternion.LookRotation(haciaJugador);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotacion, velocidadGiro * Time.deltaTime);
        }
    }

    // ---------- Interiores ----------

    // El NavMesh dice por dónde se puede pasar (las puertas cerradas lo cortan) y el techo, a qué altura
    void MoverEnInterior(float altura, float velocidad)
    {
        if (!EnElSuelo(transform.position, 2.5f, out Vector3 yo) || !EnElSuelo(Desvio ?? player.position, 2.5f, out Vector3 jugador)) return;
        float parada = Desvio.HasValue ? 0.5f : distanciaParada;
        if (Desvio.HasValue) altura = alturaAtaque;

        // Con el camino libre va directo; si hay algo en medio, a la siguiente esquina de la ruta
        Vector3 destino;
        bool tapado = NavMesh.Raycast(yo, jugador, out _, NavMesh.AllAreas);
        if (tapado)
        {
            destino = SiguienteEsquina(yo, jugador);
            altura = alturaVuelo;
        }
        else
        {
            Vector3 hacia = jugador - yo;
            destino = hacia.magnitude > parada ? jugador - hacia.normalized * parada : yo;
        }

        Vector3 separacion = Separacion();
        separacion.y = 0f;
        destino += separacion;

        // Pasos cortos y siempre dentro del NavMesh: así nunca cruza una pared, ni con pocos FPS
        Vector3 paso = Vector3.MoveTowards(yo, destino, Mathf.Min(velocidad * Time.deltaTime, 0.5f));
        if (NavMesh.Raycast(yo, paso, out _, NavMesh.AllAreas) && !EnElSuelo(paso, 0.5f, out paso)) paso = yo;

        // Altura: la de siempre, pero por debajo del techo de aquí y del de un poco más adelante
        Vector3 delante = Vector3.MoveTowards(paso, destino, 1.2f);
        float maxima = Mathf.Min(AlturaMaxima(paso), AlturaMaxima(delante));
        float deseada = Mathf.Max(Mathf.Min(player.position.y + altura, maxima), yo.y + 0.9f);
        float y = Mathf.MoveTowards(transform.position.y, deseada, Mathf.Max(velocidad, 3f) * Time.deltaTime);

        // Si todavía no cabe por debajo, primero baja y luego avanza
        if (y > AlturaMaxima(paso) + 0.05f)
        {
            paso = transform.position;
        }

        transform.position = new Vector3(paso.x, y, paso.z);
    }

    Vector3 SiguienteEsquina(Vector3 yo, Vector3 jugador)
    {
        if (Time.time >= siguienteRuta)
        {
            siguienteRuta = Time.time + 0.2f;
            NavMesh.CalculatePath(yo, jugador, NavMesh.AllAreas, ruta);
        }

        // La primera esquina que no esté ya aquí mismo
        Vector3[] esquinas = ruta.corners;
        for (int i = 1; i < esquinas.Length; i++)
        {
            Vector3 hacia = esquinas[i] - yo;
            hacia.y = 0f;
            if (hacia.magnitude > 0.25f) return esquinas[i];
        }
        return yo;
    }

    // Punto del NavMesh que hay debajo (o al lado, como mucho a "margen" metros)
    bool EnElSuelo(Vector3 pos, float margen, out Vector3 suelo)
    {
        pos.y = player.position.y - 1f;
        bool hay = NavMesh.SamplePosition(pos, out NavMeshHit hit, margen, NavMesh.AllAreas);
        suelo = hay ? hit.position : pos;
        return hay;
    }

    // Hasta dónde puede subir su cuerpo en este punto. Con una esfera y no un rayo, para que cuente la curva de los arcos
    float AlturaMaxima(Vector3 suelo)
    {
        Vector3 origen = suelo + Vector3.up * (radioCuerpo + 0.15f);
        if (!Physics.SphereCast(origen, radioCuerpo, Vector3.up, out RaycastHit techo, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return float.MaxValue;
        return origen.y + techo.distance - margenTecho;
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
