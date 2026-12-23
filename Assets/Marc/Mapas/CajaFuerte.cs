using System;
using UnityEngine;

// Caja fuerte de La Cámara Acorazada. La primera vez se abre con todas las luces encendidas y un giro de la palanca del anillo.
// Después, cada cierto número de giros. Dentro hay monedas y un buff al azar.
// Al recogerlo se vuelve a cerrar y la cuenta empieza de cero. Del aviso en pantalla se encarga ZonasMapa.
[RequireComponent(typeof(Collider))]
public class CajaFuerte : MonoBehaviour
{
    [Min(1)] public int girosParaAbrir = 4;

    [Header("Premio")]
    // Menos de lo que cuesta abrirla pagando todos los giros, para que no salga a cuenta girar sin parar
    [Min(0)] public int monedas = 40;
    [Min(0)] public int monedasPrimeraVez = 100;
    [Min(0f)] public float duracionBuff = 150f;

    [Header("Piezas")]
    public Transform puerta;                 // Gira sobre su eje Y (el objeto tiene que estar en la bisagra)
    public float anguloAbierta = 110f;
    [Min(0.05f)] public float tiempoPuerta = 1f;
    public Light luz;                        // Solo encendida con la caja abierta
    public GameObject tesoro;                // Lo que se ve dentro hasta que se recoge
    public Renderer[] pilotos;               // La primera vez, uno por cada luz encendida. Después, uno por giro

    [Header("Sonidos (opcional)")]
    public SoundData sonidoAbrir;
    public SoundData sonidoRecoger;

    [Header("Pilotos")]
    public Color pilotoApagado = new Color(0.12f, 0.1f, 0.05f);
    public Color pilotoEncendido = new Color(1f, 0.8f, 0.25f);

    private int giros;
    private int luces;                       // Salas con la luz encendida
    private float apertura;                  // De 0 (cerrada) a 1 (abierta)

    public bool Abierta { get; private set; }
    public bool Estrenada { get; private set; } // Ya se ha vaciado alguna vez
    public int GirosQueFaltan => Mathf.Max(0, (Estrenada ? girosParaAbrir : 1) - giros);

    void Awake() => Actualizar();

    public void MostrarLuces(int encendidas)
    {
        luces = encendidas;
        Actualizar();
    }

    // Al volver a un mapa en el que ya se había vaciado
    public void Estrenar()
    {
        Estrenada = true;
        Actualizar();
    }

    // Con la caja abierta no cuenta: primero hay que recoger lo que hay
    public void ContarGiro()
    {
        if (Abierta) return;
        giros++;
        if (GirosQueFaltan == 0)
        {
            Abierta = true;
            AudioManager.PlayAt(sonidoAbrir, transform.position);
        }
        Actualizar();
    }

    // Da el premio y devuelve el texto para enseñarlo
    public string Recoger(GameObject jugador)
    {
        if (!Abierta || jugador == null) return "";

        int premio = Estrenada ? monedas : monedasPrimeraVez;
        Monedero monedero = jugador.GetComponent<Monedero>();
        if (monedero != null) monedero.Anadir(premio);

        Array tipos = Enum.GetValues(typeof(TipoBuff));
        TipoBuff buff = (TipoBuff)tipos.GetValue(UnityEngine.Random.Range(0, tipos.Length));
        BuffsJugador.Del(jugador).Dar(buff, duracionBuff);

        AudioManager.PlayAt(sonidoRecoger, transform.position);
        Abierta = false;
        Estrenada = true;
        giros = 0;
        Actualizar();
        return $"+{premio} monedas y {BuffsJugador.Nombre(buff)}";
    }

    void Actualizar()
    {
        if (luz != null) luz.enabled = Abierta;
        if (tesoro != null) tesoro.SetActive(Abierta);
        int encendidos = Abierta ? pilotos.Length : Estrenada ? giros : luces;
        for (int i = 0; i < pilotos.Length; i++)
        {
            if (pilotos[i] != null) pilotos[i].material.color = i < encendidos ? pilotoEncendido : pilotoApagado;
        }
    }

    void Update()
    {
        float objetivo = Abierta ? 1f : 0f;
        if (puerta == null || Mathf.Approximately(apertura, objetivo)) return;
        apertura = Mathf.MoveTowards(apertura, objetivo, Time.deltaTime / tiempoPuerta);
        puerta.localRotation = Quaternion.Euler(0f, anguloAbierta * Mathf.SmoothStep(0f, 1f, apertura), 0f);
    }
}
