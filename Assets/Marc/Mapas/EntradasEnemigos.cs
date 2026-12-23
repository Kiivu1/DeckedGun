using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Para mapas de interior. Va en la raíz del mapa y se ocupa de tres cosas:
//  - Los enemigos de las oleadas entran por la trampilla más cercana a su punto de spawn, en vez de aparecer de la nada.
//  - No pueden golpear al jugador a través de una pared o de una puerta cerrada.
//  - Tienen más vida cuantos más mapas se han superado. Al jefe no le afecta.
public class EntradasEnemigos : MonoBehaviour
{
    public Trampilla[] trampillas;
    [Min(0.1f)] public float tiempoSalida = 0.7f;
    [Min(0f)] public float profundidad = 1.3f;     // Metros bajo el suelo desde los que empieza a subir
    public float alturaVoladores = 1.6f;           // Altura a la que salen los voladores, antes de echar a volar
    [Min(0f)] public float vidaExtraPorMapa = 1f;  // Con 1: el doble en el segundo mapa, el triple en el tercero...

    private class Enemigo
    {
        public EnemyHealth vida;
        public EnemyAttack ataque;
        public bool fuera; // Ya ha salido de la trampilla
    }

    private readonly List<Enemigo> enemigos = new List<Enemigo>();
    private WaveManager oleadas;
    private Transform jugador;
    private WaveSpawnQueue cola;
    private int porSalir;

    void Awake()
    {
        oleadas = FindFirstObjectByType<WaveManager>();
        GameObject j = GameObject.FindGameObjectWithTag("Player");
        if (j != null) jugador = j.transform;
    }

    // En LateUpdate: WaveManager crea al enemigo antes, en este mismo frame, así que no se llega a ver fuera de sitio
    void LateUpdate()
    {
        if (oleadas == null || jugador == null) return;

        if (oleadas.Queue != null && (oleadas.Queue != cola || oleadas.Queue.Remaining != porSalir))
        {
            cola = oleadas.Queue;
            porSalir = cola.Remaining;
            BuscarNuevos();
        }

        enemigos.RemoveAll(e => e.vida == null);
        foreach (Enemigo e in enemigos)
        {
            if (e.fuera && e.ataque != null) e.ataque.enabled = PuedeGolpear(e.vida.transform.position);
        }
    }

    void BuscarNuevos()
    {
        foreach (EnemyHealth vida in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (enemigos.Exists(e => e.vida == vida) || vida.GetComponent<JefeMapa>() != null) continue;

            Enemigo nuevo = new Enemigo { vida = vida, ataque = vida.GetComponent<EnemyAttack>() };
            enemigos.Add(nuevo);
            vida.MultiplicarVida(1f + vidaExtraPorMapa * (ProgresoMapas.NivelDe(jugador.gameObject) - 1));

            Trampilla trampilla = MasCercana(vida.transform.position);
            if (trampilla != null) StartCoroutine(Salir(nuevo, trampilla));
            else nuevo.fuera = true;
        }
    }

    Trampilla MasCercana(Vector3 pos)
    {
        Trampilla mejor = null;
        float menor = float.MaxValue;
        foreach (Trampilla t in trampillas)
        {
            if (t == null) continue;
            Vector3 d = t.transform.position - pos;
            d.y = 0f;
            if (d.sqrMagnitude >= menor) continue;
            menor = d.sqrMagnitude;
            mejor = t;
        }
        return mejor;
    }

    // Sube desde debajo del suelo con el movimiento y el ataque apagados, y al llegar arriba los enciende
    IEnumerator Salir(Enemigo e, Trampilla trampilla)
    {
        Transform t = e.vida.transform;
        NavMeshAgent agente = t.GetComponent<NavMeshAgent>();
        EnemyChase persecucion = t.GetComponent<EnemyChase>();
        EnemigoVolador volador = t.GetComponent<EnemigoVolador>();

        float altura = agente != null ? agente.baseOffset * t.lossyScale.y : alturaVoladores;
        if (persecucion != null) persecucion.enabled = false;
        if (agente != null) agente.enabled = false;
        if (volador != null) volador.enabled = false;
        if (e.ataque != null) e.ataque.enabled = false;

        // Un poco de desvío para que dos seguidos no salgan uno dentro del otro
        Vector2 desvio = Random.insideUnitCircle * 0.35f;
        Vector3 arriba = trampilla.transform.position + new Vector3(desvio.x, altura, desvio.y);
        Vector3 abajo = arriba + Vector3.down * (altura + profundidad);

        trampilla.EmpiezaASalir();
        for (float s = 0f; s < tiempoSalida; s += Time.deltaTime)
        {
            if (t == null) break; // Lo han matado mientras salía
            t.position = Vector3.Lerp(abajo, arriba, Mathf.SmoothStep(0f, 1f, s / tiempoSalida));
            yield return null;
        }
        trampilla.HaSalido();
        if (t == null) yield break;

        t.position = arriba;
        if (agente != null) agente.enabled = true;
        if (persecucion != null) persecucion.enabled = true;
        if (volador != null) volador.enabled = true;
        e.fuera = true;
    }

    // Hay línea recta hasta el jugador, sin paredes, puertas ni obstáculos en medio
    bool PuedeGolpear(Vector3 desde)
    {
        return !Physics.Linecast(desde, jugador.position, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.collider.transform.root == jugador.root;
    }
}
