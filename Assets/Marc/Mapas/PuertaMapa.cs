using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Puerta que separa dos zonas de un mapa. Se compra con monedas o, si necesitaEnergia, se abre al dar la energía.
// Una vez comprada se puede cerrar y abrir gratis para frenar a los enemigos, pero ellos la pueden romper (AsaltoPuertas).
// Rota deja pasar a todos hasta que se arregla pagando precioArreglo. Las que no se han comprado no se pueden romper.
// Cerrada, corta el paso al jugador (Collider) y a los enemigos (NavMeshObstacle con Carve).
// De usarla y de cobrar se encarga ZonasMapa, que va en la raíz del mapa.
[RequireComponent(typeof(BoxCollider), typeof(NavMeshObstacle))]
public class PuertaMapa : MonoBehaviour
{
    public string zonaA;                 // Las dos zonas que une (los mismos nombres que en ZonasMapa)
    public string zonaB;
    [Min(0)] public int precio = 20;     // En monedas. No se usa si necesita energía
    public bool necesitaEnergia = false; // Estas no se pueden cerrar ni romper: una vez abiertas, se quedan así
    [Min(0f)] public float duracionApertura = 0.6f; // Segundos que tarda en hundirse en el suelo o en volver a subir

    [Header("Romper y arreglar")]
    [Min(1f)] public float vidaMaxima = 100f;
    [Min(0)] public int precioArreglo = 5;
    public GameObject[] grietas;         // Aparecen una a una según pierde vida
    public GameObject tablones;          // Remiendo que se ve después de arreglarla
    public GameObject restos;            // Trozos en el suelo mientras está rota (fuera de la puerta, para que no se hundan con ella)

    [Header("Sonidos (opcional)")]
    public SoundData sonidoMover;        // Al abrirse
    public SoundData sonidoCerrar;
    public SoundData sonidoArreglar;
    public SoundData sonidoGolpe;
    public SoundData sonidoRotura;

    public bool Comprada { get; private set; }
    public bool Abierta { get; private set; }     // Se puede pasar, porque está abierta o porque está rota
    public bool Rota { get; private set; }
    public bool EnMovimiento { get; private set; }
    public float Vida { get; private set; }

    public bool SePuedeCerrar => Comprada && Abierta && !Rota && !necesitaEnergia && !EnMovimiento;
    public bool SePuedeRomper => Comprada && !Abierta && !necesitaEnergia && !EnMovimiento;

    // En metros, contando la escala del objeto (en los mapas grandes las puertas van ampliadas)
    private Vector3 Tamano => Vector3.Scale(caja.size, transform.lossyScale);

    private BoxCollider caja;
    private NavMeshObstacle obstaculo;
    private Renderer[] piezas;
    private Vector3 posCerrada;
    private float finTemblor;

    void Awake()
    {
        Preparar();
    }

    // Aparte de Awake porque ZonasMapa puede abrir la puerta en su propio Awake, antes que el de aquí
    void Preparar()
    {
        if (caja != null) return;
        caja = GetComponent<BoxCollider>();
        obstaculo = GetComponent<NavMeshObstacle>();
        piezas = GetComponentsInChildren<Renderer>(true);
        posCerrada = transform.position;
        Vida = vidaMaxima;
        ActualizarAspecto();
    }

    // La abre. La primera vez también queda comprada
    public void Abrir(bool alInstante = false)
    {
        Preparar();
        Comprada = true;
        if (Abierta) return;
        Abierta = true;

        // Se puede pasar desde el primer momento, aunque todavía se esté hundiendo
        Bloquear(false);
        Mover(false, alInstante, sonidoMover);
    }

    public void Cerrar()
    {
        if (!SePuedeCerrar) return;
        Mover(true, false, sonidoCerrar);
    }

    // Con la vida al máximo y cerrada
    public void Arreglar()
    {
        if (!Rota || EnMovimiento) return;
        Rota = false;
        Vida = vidaMaxima;
        if (tablones != null) tablones.SetActive(true);
        ActualizarAspecto();
        Mover(true, false, sonidoArreglar);
    }

    // Golpe de un enemigo
    public void Golpear(float dano)
    {
        if (!SePuedeRomper) return;

        Vida = Mathf.Max(0f, Vida - dano);
        finTemblor = Time.time + 0.15f;

        AudioManager.PlayAt(Vida > 0f ? sonidoGolpe : sonidoRotura, posCerrada);

        if (Vida <= 0f)
        {
            Rota = true;
            Abierta = true;
            Bloquear(false);
            Mostrar(false);
        }
        ActualizarAspecto();
    }

    // Hay alguien justo en el hueco: no se puede cerrar
    public bool Ocupada()
    {
        Vector3 centro = posCerrada + transform.rotation * caja.center;
        Vector3 mitad = new Vector3(Tamano.x * 0.5f, Tamano.y * 0.5f, Tamano.z * 0.5f + 0.3f);
        foreach (Collider c in Physics.OverlapBox(centro, mitad, transform.rotation, Physics.AllLayers, QueryTriggerInteraction.Collide))
        {
            if (c is CharacterController || c.GetComponentInParent<EnemyHealth>() != null) return true;
        }
        return false;
    }

    // Distancia a la puerta como si estuviera cerrada, para poder usarla también cuando está hundida
    public float Distancia(Vector3 punto)
    {
        Vector3 local = Quaternion.Inverse(transform.rotation) * (punto - posCerrada) - caja.center;
        Vector3 mitad = Tamano * 0.5f;
        Vector3 cerca = new Vector3(
            Mathf.Clamp(local.x, -mitad.x, mitad.x),
            Mathf.Clamp(local.y, -mitad.y, mitad.y),
            Mathf.Clamp(local.z, -mitad.z, mitad.z));
        return Vector3.Distance(local, cerca);
    }

    // Punto del suelo delante (lado 1) o detrás (lado -1) de la puerta
    public Vector3 Lado(int lado, float separacion)
    {
        Vector3 p = posCerrada + transform.forward * (lado * separacion);
        p.y = posCerrada.y - Tamano.y * 0.5f;
        return p;
    }

    void Bloquear(bool si)
    {
        caja.enabled = si;
        obstaculo.enabled = si;
    }

    void Mostrar(bool si)
    {
        foreach (Renderer r in piezas) r.enabled = si;
    }

    void ActualizarAspecto()
    {
        if (restos != null) restos.SetActive(Rota);
        if (grietas == null) return;

        // Con 2 grietas: la primera por debajo de 2/3 de la vida y la segunda por debajo de 1/3
        float perdida = 1f - Vida / vidaMaxima;
        for (int i = 0; i < grietas.Length; i++)
        {
            if (grietas[i] != null) grietas[i].SetActive(perdida >= (i + 1f) / (grietas.Length + 1f));
        }
    }

    void Mover(bool cerrar, bool alInstante, SoundData sonido)
    {
        StopAllCoroutines();
        if (alInstante || duracionApertura <= 0f)
        {
            transform.position = cerrar ? posCerrada : PosHundida();
            Terminar(cerrar);
        }
        else StartCoroutine(Moverse(cerrar, sonido));
    }

    Vector3 PosHundida() => posCerrada + Vector3.down * (Tamano.y + 0.1f);

    IEnumerator Moverse(bool cerrar, SoundData sonido)
    {
        EnMovimiento = true;
        AudioManager.PlayAt(sonido, posCerrada);
        Mostrar(true);
        Vector3 inicio = cerrar ? PosHundida() : posCerrada;
        Vector3 fin = cerrar ? posCerrada : PosHundida();

        for (float t = 0f; t < duracionApertura; t += Time.deltaTime)
        {
            transform.position = Vector3.Lerp(inicio, fin, t / duracionApertura);
            yield return null;
        }
        transform.position = fin;

        // Si alguien se ha metido en el último momento, espera a que salga para no dejarlo dentro de la puerta
        while (cerrar && Ocupada()) yield return null;
        Terminar(cerrar);
    }

    void Terminar(bool cerrada)
    {
        EnMovimiento = false;
        Abierta = !cerrada;
        Bloquear(cerrada);
        Mostrar(cerrada);
    }

    // Tiembla al recibir golpes. Solo los adornos, para no mover el collider ni rehacer el NavMesh en cada golpe
    void LateUpdate()
    {
        Vector3 temblor = Time.time < finTemblor ? transform.InverseTransformVector(Random.insideUnitSphere * 0.05f) : Vector3.zero;
        foreach (Transform hijo in transform) hijo.localPosition = temblor;
    }
}
