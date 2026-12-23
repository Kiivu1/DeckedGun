using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Guarda y recupera la partida de la ranura elegida en la pantalla de inicio. Va en GestorMapas, en la escena del juego.
//  - Guarda sola al acabar cada ronda, al cambiar de mapa y al salir. Si se sale a mitad de una ronda, esa ronda se repite.
//  - Al morir la partida vuelve a empezar, como hasta ahora: solo se conserva el récord.
//  - Con los ajustes abiertos (Esc) enseña un botón para volver a la pantalla de inicio.
// Si se abre la escena del juego directamente en el editor no hay ranura y no guarda nada.
[RequireComponent(typeof(SelectorMapas))]
public class GestorPartida : MonoBehaviour
{
    public const string EscenaInicio = "PantallaInicio";

    [Tooltip("Todas las armas del juego, para encontrar por su nombre las que hay guardadas")]
    public CardWeapon[] armas;

    private SelectorMapas selector;
    private WaveManager oleadas;
    private GameObject jugador;
    private PlayerHealth vida;
    private Monedero monedero;
    private InventoryCard inventario;
    private ProgresoMapas progreso;

    private DatosPartida datos;
    private bool lista;                   // Ya se ha recuperado todo: antes no se puede guardar
    private bool cerrada;                 // El jugador ha muerto o ha salido: ya no se guarda más
    private GameObject botonSalir;

    // En Awake lo que otros leen en su Start: el mapa, el progreso, la vida y la primera oleada
    void Awake()
    {
        selector = GetComponent<SelectorMapas>();
        oleadas = FindFirstObjectByType<WaveManager>();
        jugador = GameObject.FindGameObjectWithTag("Player");
        vida = jugador.GetComponentInChildren<PlayerHealth>();
        monedero = jugador.GetComponent<Monedero>();
        inventario = jugador.GetComponentInChildren<InventoryCard>();
        progreso = ProgresoMapas.DelJugador(jugador);

        if (Partidas.Actual == 0) return;
        datos = Partidas.Leer(Partidas.Actual) ?? new DatosPartida();

        if (datos.enCurso)
        {
            CardMapa mapa = selector.mapas.Find(m => m.escena == datos.escenaMapa);
            if (mapa != null)
            {
                selector.mapaInicial = mapa;
                selector.RondasAlEntrar = datos.rondasEnMapa;
            }
            progreso.Restaurar(datos.nivel, datos.hechos);
            vida.vidaActual = Mathf.Clamp(datos.vida, 1f, vida.vidaMaxima);
            oleadas.PrimeraOleada = datos.ronda + 1;
        }
        else datos = new DatosPartida { record = datos.record };

        oleadas.OnWaveCompleted += AlAcabarRonda;
        selector.AlCambiarMapa += Guardar;
        vida.OnPlayerDeath += AlMorir;
    }

    // El dinero y las cartas, cuando el monedero y el inventario ya se han preparado
    IEnumerator Start()
    {
        yield return null;
        if (datos == null) yield break;
        if (datos.enCurso) RecuperarJugador();
        lista = true;
        if (selector.MapaActual != null && !selector.Cargando) Guardar();
    }

    void OnDestroy()
    {
        if (oleadas != null) oleadas.OnWaveCompleted -= AlAcabarRonda;
        if (selector != null) selector.AlCambiarMapa -= Guardar;
        if (vida != null) vida.OnPlayerDeath -= AlMorir;
    }

    void OnApplicationQuit() => Guardar();

    void Update()
    {
        if (datos != null && Time.timeScale > 0f) datos.segundosJugados += Time.unscaledDeltaTime;

        if (SoundSettingsMenu.IsOpen && botonSalir == null) CrearBotonSalir();
        if (botonSalir != null && botonSalir.activeSelf != SoundSettingsMenu.IsOpen) botonSalir.SetActive(SoundSettingsMenu.IsOpen);
    }

    void RecuperarJugador()
    {
        monedero.Restaurar(datos.monedas, datos.puntos);

        List<CardInst> mazo = new List<CardInst>();
        foreach (DatosPartida.Carta c in datos.cartas)
        {
            CardWeapon arma = System.Array.Find(armas, a => a != null && a.name == c.arma);
            if (arma == null)
            {
                Debug.LogWarning($"La partida tiene un arma que ya no existe: {c.arma}");
                continue;
            }
            CardInst carta = new CardInst(arma);
            if (c.multiplicador > 1.001f) Reimpresion.Mejorar(carta, c.multiplicador);
            carta.currAmmo = Mathf.Clamp(c.balas, 0, carta.Cargador);
            if (arma.weaponType == WeaponType.Boomerang) carta.currAmmo = 1; // Si se guardó mientras volaba, no se pierde
            mazo.Add(carta);
        }

        Dictionary<TipoMunicion, int> reserva = new Dictionary<TipoMunicion, int>();
        foreach (DatosPartida.Municion m in datos.municion) reserva[m.tipo] = m.balas;
        inventario.Restaurar(mazo, reserva, datos.cartaElegida);

        foreach (DatosPartida.Buff b in datos.buffs) BuffsJugador.Del(jugador).Dar(b.tipo, b.segundos);
    }

    void AlAcabarRonda(int ronda)
    {
        datos.ronda = ronda;
        datos.record = Mathf.Max(datos.record, ronda);
        StartCoroutine(GuardarDespues());
    }

    // Un frame después, para que ya estén las monedas de la ronda
    IEnumerator GuardarDespues()
    {
        yield return null;
        Guardar();
    }

    public void Guardar()
    {
        if (!lista || cerrada || datos == null || selector.MapaActual == null || selector.Cargando) return;

        datos.enCurso = true;
        datos.escenaMapa = selector.MapaActual.escena;
        datos.nombreMapa = selector.MapaActual.cardName;
        datos.rondasEnMapa = selector.RondasEnMapa;
        datos.nivel = progreso.Nivel;
        datos.hechos = new List<string>(progreso.Hechos);
        datos.vida = vida.vidaActual;
        datos.monedas = monedero.Monedas;
        datos.puntos = monedero.Puntos;
        datos.cartaElegida = inventario.ArmaElegida;

        datos.cartas.Clear();
        foreach (CardInst c in inventario.Mazo)
        {
            if (c == null || c.weapon == null) continue;
            CardWeapon original = Reimpresion.Original(c.weapon);
            datos.cartas.Add(new DatosPartida.Carta
            {
                arma = original.name,
                balas = c.currAmmo,
                multiplicador = original != c.weapon && original.damage > 0f ? c.weapon.damage / original.damage : 1f
            });
        }

        datos.municion.Clear();
        foreach (TipoMunicion tipo in System.Enum.GetValues(typeof(TipoMunicion)))
        {
            int balas = inventario.GetMunicion(tipo);
            if (balas > 0) datos.municion.Add(new DatosPartida.Municion { tipo = tipo, balas = balas });
        }

        datos.buffs.Clear();
        BuffsJugador buffs = jugador.GetComponent<BuffsJugador>();
        foreach (TipoBuff tipo in System.Enum.GetValues(typeof(TipoBuff)))
        {
            float quedan = buffs != null ? buffs.Restante(tipo) : 0f;
            if (quedan > 0f) datos.buffs.Add(new DatosPartida.Buff { tipo = tipo, segundos = quedan });
        }

        Partidas.Guardar(Partidas.Actual, datos);
    }

    void AlMorir()
    {
        if (cerrada) return;
        cerrada = true;
        Partidas.Guardar(Partidas.Actual, new DatosPartida { record = datos.record });
    }

    // ---------- Volver a la pantalla de inicio ----------

    public void Salir()
    {
        Guardar();
        cerrada = true;
        SoundSettingsMenu.Close();
        Time.timeScale = 0f; // Al cerrar los ajustes se reanuda: que no pase nada mientras se funde la pantalla
        PantallaCarga.Cargar(EscenaInicio);
    }

    // Debajo de la ventana de ajustes, por encima de su fondo
    void CrearBotonSalir()
    {
        Canvas canvas = Interfaz.Lienzo("SalirCanvas", transform, 210);
        string texto = datos != null ? "GUARDAR Y SALIR" : "SALIR AL MENÚ";
        Button boton = Interfaz.Boton(canvas.transform, texto, EstiloMenus.Actual.botonRojo, new Vector2(-20f, -424f), new Vector2(620f, 96f), 32f);
        boton.onClick.AddListener(Salir);
        botonSalir = canvas.gameObject;
    }
}
