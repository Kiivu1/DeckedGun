using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Anillo de La Cámara Acorazada: lleva un blindaje que siempre tapa una de las salidas de la sala.
// Se pone en marcha la primera vez que se acciona la palanca (hace falta energía). Desde entonces también gira solo al empezar
// cada ronda, y el jugador lo puede girar cuando quiera pagando.
// Para no atrapar a nadie, primero sube, gira por encima de las cabezas y vuelve a bajar. Si hay alguien debajo, espera.
// Va en el objeto que gira, con el pivote en el centro de la sala. De cobrar y del aviso en pantalla se encarga ZonasMapa.
public class AnilloBlindado : MonoBehaviour
{
    [Header("Piezas")]
    public BoxCollider blindaje;             // Hijo con el collider y el obstáculo, delante de la salida que tapa al empezar
    public NavMeshObstacle obstaculo;
    public Collider palanca;
    public Transform brazoPalanca;           // Baja mientras el anillo está en marcha (opcional)
    public CajaFuerte cajaFuerte;            // Se abre cada ciertos giros (opcional)
    public Light[] lucesAviso;
    public Renderer[] pilotos;

    [Header("Giro")]
    [Min(0)] public int precio = 25;
    public float gradosPorGiro = 90f;
    [Min(0f)] public float subida = 4.3f;    // Metros que sube antes de girar
    [Min(0f)] public float tiempoAviso = 2f; // La alarma suena este tiempo antes de moverse
    [Min(0.1f)] public float tiempoSubir = 1.2f;
    [Min(0.1f)] public float tiempoGirar = 2.5f;
    [Min(0.1f)] public float tiempoBajar = 1.2f;
    [Min(0f)] public float recarga = 15f;    // Segundos de espera de la palanca al terminar

    [Header("Sonidos (opcional)")]
    public SoundData sonidoAlarma;
    public SoundData sonidoMover;
    public SoundData sonidoCerrar;

    [Header("Pilotos")]
    public Color pilotoApagado = new Color(0.25f, 0.03f, 0.04f);
    public Color pilotoEncendido = new Color(1f, 0.12f, 0.08f);

    private const float AlturaLibre = 2.8f;  // Si hay alguien debajo, el blindaje se queda como poco a esta altura

    private ZonasMapa zonas;
    private WaveManager oleadas;
    private Vector3 reposo;
    private float finRecarga;

    public bool Activado { get; set; }       // Ya se ha usado la palanca alguna vez
    public bool EnMarcha { get; private set; }
    public int Giros { get; private set; }
    public float SegundosRecarga => Mathf.Max(0f, finRecarga - Time.time);
    public bool Listo => !EnMarcha && SegundosRecarga <= 0f;

    void Awake()
    {
        reposo = transform.position;
        zonas = GetComponentInParent<ZonasMapa>();
        oleadas = FindFirstObjectByType<WaveManager>();
        Aviso(false);
    }

    void OnEnable()
    {
        if (oleadas != null) oleadas.OnWaveStarted += AlEmpezarRonda;
    }

    void OnDisable()
    {
        if (oleadas != null) oleadas.OnWaveStarted -= AlEmpezarRonda;
    }

    void AlEmpezarRonda(int ronda)
    {
        if (Activado && zonas != null && zonas.HayEnergia) Girar();
    }

    public void Girar()
    {
        if (!EnMarcha) StartCoroutine(Funcionar());
    }

    IEnumerator Funcionar()
    {
        EnMarcha = true;
        Aviso(true);
        AudioManager.PlayAt(sonidoAlarma, transform.position);
        if (brazoPalanca != null) brazoPalanca.localRotation = Quaternion.Euler(60f, 0f, 0f);
        yield return new WaitForSeconds(tiempoAviso);

        // La salida que tapaba queda libre en cuanto empieza a subir
        AudioManager.PlayAt(sonidoMover, blindaje.transform.position);
        blindaje.enabled = false;
        obstaculo.enabled = false;
        for (float t = 0f; t < tiempoSubir; t += Time.deltaTime)
        {
            Altura(subida * Mathf.SmoothStep(0f, 1f, t / tiempoSubir));
            yield return null;
        }
        Altura(subida);

        Quaternion desde = transform.rotation;
        Quaternion hasta = desde * Quaternion.Euler(0f, gradosPorGiro, 0f);
        for (float t = 0f; t < tiempoGirar; t += Time.deltaTime)
        {
            transform.rotation = Quaternion.Slerp(desde, hasta, Mathf.SmoothStep(0f, 1f, t / tiempoGirar));
            yield return null;
        }
        transform.rotation = hasta;

        // Los enemigos dejan de contar con esa salida desde que empieza a bajar, para que no se queden entrando sin parar
        obstaculo.enabled = true;
        float altura = subida;
        while (altura > 0f || Ocupado())
        {
            float minimo = Ocupado() ? Mathf.Min(AlturaLibre, subida) : 0f;
            altura = Mathf.MoveTowards(altura, minimo, subida / tiempoBajar * Time.deltaTime);
            Altura(altura);
            yield return null;
        }

        blindaje.enabled = true;
        AudioManager.PlayAt(sonidoCerrar, blindaje.transform.position);
        Aviso(false);
        if (brazoPalanca != null) brazoPalanca.localRotation = Quaternion.identity;

        Giros++;
        finRecarga = Time.time + recarga;
        EnMarcha = false;
        if (cajaFuerte != null) cajaFuerte.ContarGiro();
    }

    void Altura(float y) => transform.position = reposo + Vector3.up * y;

    // Hay alguien en el sitio donde va a quedar el blindaje, contando un poco de margen
    bool Ocupado()
    {
        Transform b = blindaje.transform;
        Vector3 centro = b.TransformPoint(blindaje.center);
        centro.y -= transform.position.y - reposo.y;
        Vector3 mitad = Vector3.Scale(blindaje.size, b.lossyScale) * 0.5f + new Vector3(0.2f, 0f, 0.3f);
        foreach (Collider c in Physics.OverlapBox(centro, mitad, b.rotation, Physics.AllLayers, QueryTriggerInteraction.Collide))
        {
            if (c is CharacterController || c.GetComponentInParent<EnemyHealth>() != null) return true;
        }
        return false;
    }

    void Aviso(bool encendido)
    {
        foreach (Light luz in lucesAviso)
        {
            if (luz != null) luz.enabled = encendido;
        }
        foreach (Renderer piloto in pilotos)
        {
            if (piloto != null) piloto.material.color = encendido ? pilotoEncendido : pilotoApagado;
        }
    }
}
