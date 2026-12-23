using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Los enemigos rompen las puertas cerradas que les separan del jugador. Va en la raíz del mapa, junto a ZonasMapa.
// Si hay otro camino y no es mucho más largo, dan la vuelta; si no, van a la puerta que más les conviene y la golpean.
// No cambia EnemyChase: lo apaga mientras el enemigo está con la puerta y lo vuelve a encender después.
[RequireComponent(typeof(ZonasMapa))]
public class AsaltoPuertas : MonoBehaviour
{
    [Min(0f)] public float danoGolpe = 10f;
    [Min(0.1f)] public float tiempoEntreGolpes = 1.2f;
    [Min(0.5f)] public float alcance = 2.5f;          // Metros hasta la puerta desde los que la golpea
    [Min(0f)] public float rodeoMaximo = 12f;         // Si dar la vuelta cuesta más metros de más que estos, prefiere romper
    [Min(0.1f)] public float tiempoEntreDecisiones = 0.4f;

    private const float SeparacionPuerta = 1.2f;      // Del centro de la puerta al punto donde se colocan

    private class Atacante
    {
        public EnemyHealth vida;
        public NavMeshAgent agente;        // Los de suelo
        public EnemyChase persecucion;
        public float paradaNormal;
        public EnemigoVolador volador;     // Los voladores
        public PuertaMapa puerta;          // La que está atacando. null si persigue al jugador
        public Vector3 sitio;
        public float siguienteGolpe;
    }

    private readonly List<Atacante> atacantes = new List<Atacante>();
    private ZonasMapa zonas;
    private Transform jugador;
    private NavMeshPath ruta;
    private float siguienteDecision;

    void Awake()
    {
        zonas = GetComponent<ZonasMapa>();
        GameObject j = GameObject.FindGameObjectWithTag("Player");
        if (j != null) jugador = j.transform;
        ruta = new NavMeshPath();
    }

    void OnDisable()
    {
        foreach (Atacante a in atacantes) Soltar(a);
    }

    void Update()
    {
        if (jugador == null) return;

        atacantes.RemoveAll(a => a.vida == null);

        if (Time.time >= siguienteDecision)
        {
            siguienteDecision = Time.time + tiempoEntreDecisiones;
            BuscarNuevos();
            Decidir();
        }

        foreach (Atacante a in atacantes)
        {
            if (a.puerta == null) continue;
            if (!a.puerta.SePuedeRomper) Soltar(a); // Ya está rota o la han abierto
            else Golpear(a);
        }
    }

    void BuscarNuevos()
    {
        foreach (EnemyHealth vida in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (atacantes.Exists(a => a.vida == vida)) continue;
            NavMeshAgent agente = vida.GetComponent<NavMeshAgent>();
            atacantes.Add(new Atacante
            {
                vida = vida,
                agente = agente,
                persecucion = vida.GetComponent<EnemyChase>(),
                paradaNormal = agente != null ? agente.stoppingDistance : 0f,
                volador = vida.GetComponent<EnemigoVolador>()
            });
        }
    }

    // Todavía está saliendo de la trampilla: no se le toca
    static bool Activo(Atacante a)
    {
        if (a.volador != null) return a.volador.enabled;
        return a.agente != null && a.agente.enabled && a.agente.isOnNavMesh;
    }

    // ---------- A qué puerta va cada uno ----------

    private struct Opcion
    {
        public PuertaMapa puerta;
        public Vector3 delante;     // Donde se coloca el enemigo
        public float resto;         // Metros desde el otro lado de la puerta hasta el jugador
    }

    void Decidir()
    {
        List<Opcion> opciones = new List<Opcion>();
        if (NavMesh.SamplePosition(jugador.position + Vector3.down, out NavMeshHit meta, 2.5f, NavMesh.AllAreas))
        {
            foreach (PuertaMapa puerta in zonas.puertas)
            {
                if (puerta == null || !puerta.SePuedeRomper) continue;
                AnadirOpcion(opciones, puerta, 1, meta.position);
                AnadirOpcion(opciones, puerta, -1, meta.position);
            }
        }

        foreach (Atacante a in atacantes)
        {
            if (!Activo(a)) continue;

            if (opciones.Count == 0 || !NavMesh.SamplePosition(EnElSuelo(a), out NavMeshHit yo, 2.5f, NavMesh.AllAreas))
            {
                Soltar(a);
                continue;
            }

            // Los metros que hace andando sin romper nada (infinito si no hay camino)
            float mejor = Longitud(yo.position, meta.position);
            Opcion? elegida = null;
            foreach (Opcion o in opciones)
            {
                // A quien ya está con una puerta no se le penaliza seguir con ella, para que no cambie de idea a cada rato
                float extra = a.puerta == o.puerta ? 0f : rodeoMaximo;
                float total = Longitud(yo.position, o.delante) + 2f * SeparacionPuerta + o.resto + (elegida == null ? extra : 0f);
                if (total >= mejor) continue;
                mejor = total - (elegida == null ? extra : 0f);
                elegida = o;
            }

            if (elegida == null) Soltar(a);
            else Atacar(a, elegida.Value);
        }
    }

    void AnadirOpcion(List<Opcion> opciones, PuertaMapa puerta, int lado, Vector3 meta)
    {
        if (!NavMesh.SamplePosition(puerta.Lado(lado, SeparacionPuerta), out NavMeshHit delante, 0.8f, NavMesh.AllAreas)) return;
        if (!NavMesh.SamplePosition(puerta.Lado(-lado, SeparacionPuerta), out NavMeshHit detras, 0.8f, NavMesh.AllAreas)) return;

        // Si detrás hay otra puerta cerrada, vale como opción, pero es peor que cualquiera que llegue del todo
        float resto = Longitud(detras.position, meta);
        if (float.IsInfinity(resto)) resto = 1000f + Vector3.Distance(detras.position, meta);
        opciones.Add(new Opcion { puerta = puerta, delante = delante.position, resto = resto });
    }

    Vector3 EnElSuelo(Atacante a)
    {
        Vector3 pos = a.vida.transform.position;
        if (a.volador != null) pos.y = jugador.position.y - 1f;
        return pos;
    }

    // Metros andando por el NavMesh, o infinito si no se puede llegar
    float Longitud(Vector3 desde, Vector3 hasta)
    {
        if (!NavMesh.CalculatePath(desde, hasta, NavMesh.AllAreas, ruta) || ruta.status != NavMeshPathStatus.PathComplete) return float.PositiveInfinity;

        float metros = 0f;
        Vector3[] esquinas = ruta.corners;
        for (int i = 1; i < esquinas.Length; i++) metros += Vector3.Distance(esquinas[i - 1], esquinas[i]);
        return metros;
    }

    // ---------- Atacar y soltar ----------

    void Atacar(Atacante a, Opcion o)
    {
        if (a.puerta != o.puerta) a.siguienteGolpe = Time.time + Random.Range(0.3f, tiempoEntreGolpes);
        a.puerta = o.puerta;
        a.sitio = o.delante;

        if (a.volador != null)
        {
            a.volador.Desvio = a.sitio;
            return;
        }

        if (a.persecucion != null) a.persecucion.enabled = false;
        a.agente.stoppingDistance = 0.5f;
        a.agente.SetDestination(a.sitio);
    }

    void Soltar(Atacante a)
    {
        if (a.puerta == null) return;
        a.puerta = null;
        if (a.vida == null) return;

        if (a.volador != null) a.volador.Desvio = null;
        if (a.agente != null) a.agente.stoppingDistance = a.paradaNormal;
        if (a.persecucion != null) a.persecucion.enabled = true;
    }

    void Golpear(Atacante a)
    {
        if (Time.time < a.siguienteGolpe) return;

        // Cerca de la puerta y en su lado, no a través de una pared
        Vector3 pos = EnElSuelo(a);
        Vector3 hasta = a.sitio - pos;
        hasta.y = 0f;
        if (hasta.magnitude > alcance) return;

        a.siguienteGolpe = Time.time + tiempoEntreGolpes;
        a.puerta.Golpear(danoGolpe);
    }
}
