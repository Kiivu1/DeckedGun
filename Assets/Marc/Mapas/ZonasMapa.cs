using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Mapa dividido en zonas con puertas. Va en la raíz del mapa, junto a MapaJugable.
//  - Con E se abre la puerta más cercana (si hay monedas), se da la energía en el interruptor, se activa la prensa, se mejora un arma en la reimpresión,
//    se gira el anillo, se vacía la caja fuerte, se recogen los ases o se hace girar la ruleta.
//  - Las puertas compradas se cierran y se abren gratis, y si los enemigos las rompen se arreglan pagando.
//  - Si el mapa tiene luces por salas, cada una se enciende en su interruptor y abre las puertas que tenga asignadas.
//    Con todas encendidas hay energía.
//  - Los enemigos solo salen en las zonas a las que se puede llegar, y en los puntos más cercanos al jugador.
//  - Lo que se abre queda guardado en ProgresoMapas, por si se vuelve a este mapa.
// El aviso en pantalla se crea solo por código.
[RequireComponent(typeof(MapaJugable))]
public class ZonasMapa : MonoBehaviour
{
    [Serializable]
    public class Zona
    {
        public string nombre;
        public Transform[] puntosSpawn;
    }

    // Una sala a oscuras hasta que se enciende su luz
    [Serializable]
    public class LuzSala
    {
        public string nombre;                 // Para los avisos: "Enciende la luz de ..."
        public Collider interruptor;
        public Light[] luces;
        public Renderer[] bombillas;
        public Renderer piloto;               // Rojo apagada, verde encendida
        public PuertaMapa[] abre;             // Puertas que se abren al encenderla
        [NonSerialized] public bool encendida;
        [NonSerialized] public Material[] materiales; // Los de las bombillas encendidas
    }

    [Header("Zonas (la primera es donde empieza el jugador)")]
    public List<Zona> zonas = new List<Zona>();

    [Tooltip("Los enemigos salen de estos puntos más cercanos al jugador, para que no crucen todo el mapa. 0 = de todos")]
    [Min(0)] public int spawnsCercanos = 4;

    [Header("Puertas y energía")]
    public List<PuertaMapa> puertas = new List<PuertaMapa>();
    public Collider interruptor;              // Da la energía. Vacío si el mapa no tiene
    public List<LuzSala> luces = new List<LuzSala>(); // En lugar del interruptor, si la energía va por salas
    public Material bombillaApagada;
    public Prensa prensa;                     // Trampa con palancas. Vacío si el mapa no tiene
    public Reimpresion reimpresion;           // Máquina que mejora armas. Vacío si el mapa no tiene
    public AnilloBlindado anillo;             // Tapa una salida distinta en cada giro. Vacío si el mapa no tiene
    public CajaFuerte cajaFuerte;             // Vacío si el mapa no tiene
    public CuatroAses ases;                   // En lugar del interruptor, si la energía se da colocándolos en la ruleta
    public Ruleta ruleta;                     // Vacío si el mapa no tiene
    public SalidaMapa salida;                 // Sala que lleva al siguiente mapa. Vacío si el mapa no tiene
    [Min(0f)] public float distanciaUso = 2.5f; // A cuántos metros se puede usar una puerta o el interruptor

    [Header("Sonidos (opcional)")]
    public SoundData sonidoLuz;
    public SoundData sonidoEnergia;

    private MapaJugable mapa;
    private WaveManager oleadas;
    private GameObject jugador;
    private Monedero monedero;
    private InventoryCard inventario;
    private ProgresoMapas progreso;

    private TMP_Text aviso;
    private string mensaje;        // Mensaje temporal ("Te faltan 5 monedas"), tapa al aviso normal
    private float finMensaje;
    private float siguienteSpawns;

    public bool HayEnergia { get; private set; }

    // En Awake: SelectorMapas lee los spawns del mapa justo después de cargarlo
    void Awake()
    {
        mapa = GetComponent<MapaJugable>();
        oleadas = FindFirstObjectByType<WaveManager>();
        jugador = GameObject.FindGameObjectWithTag("Player");
        if (jugador != null) 
        {
            monedero = jugador.GetComponent<Monedero>();
            inventario = jugador.GetComponent<InventoryCard>();
        }
        progreso = ProgresoMapas.DelJugador(jugador);

        CrearAviso();
        RecuperarProgreso();
        mapa.puntosSpawn = SpawnsAccesibles();
        if (ruleta != null) ruleta.AlTerminar += texto => Avisar(texto, 4f);
    }

    void Update()
    {
        // En pausa (tienda, selector de mapa...) no se puede usar nada
        if (jugador == null || Time.timeScale == 0f)
        {
            aviso.text = "";
            return;
        }

        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) Usar();

        if (Time.time >= siguienteSpawns)
        {
            siguienteSpawns = Time.time + 1f;
            AcercarSpawns();
        }

        aviso.text = Time.time < finMensaje ? mensaje : TextoAviso();
    }

    // Usa lo que haya más cerca: el interruptor o una puerta
    public void Usar()
    {
        if (InterruptorCerca())
        {
            DarEnergia();
            return;
        }

        LuzSala luz = LuzCerca();
        if (luz != null)
        {
            EncenderLuz(luz);
            return;
        }

        if (PalancaCerca())
        {
            UsarPrensa();
            return;
        }

        if (ReimpresionCerca())
        {
            UsarReimpresion();
            return;
        }

        if (PalancaAnilloCerca())
        {
            UsarAnillo();
            return;
        }

        if (CajaFuerteCerca())
        {
            if (cajaFuerte.Abierta)
            {
                Avisar(cajaFuerte.Recoger(jugador));
                if (progreso != null) progreso.Guardar(Clave("caja fuerte"));
            }
            return;
        }

        CuatroAses.As carta = AsCerca();
        if (carta != null)
        {
            ases.Recoger(carta);
            if (progreso != null) progreso.Guardar(Clave(carta.nombre));
            int n = ases.Recogidos;
            Avisar(n == ases.ases.Length ? "Ya tienes los cuatro ases: llévalos a la ruleta" : $"Tienes el {carta.nombre} ({n} de {ases.ases.Length})");
            return;
        }

        if (RuletaCerca())
        {
            UsarRuleta();
            return;
        }

        if (SalidaCerca())
        {
            if (salida.SePuedeAbrir) salida.puerta.Abrir();
            else AudioManager.Play(AudioManager.Sounds.purchaseFail); // El aviso ya dice por qué
            return;
        }

        PuertaMapa puerta = PuertaCerca();
        if (puerta == null) return;

        if (puerta.necesitaEnergia)
        {
            Avisar(TextoSinEnergia(puerta));
            AudioManager.Play(AudioManager.Sounds.purchaseFail);
            return;
        }

        if (!puerta.Comprada)
        {
            if (!Pagar(puerta.precio)) return;
            Abrir(puerta);
            ActualizarSpawns();
        }
        else if (puerta.EnMovimiento) return;
        else if (puerta.Abierta && puerta.Ocupada()) Avisar("Hay alguien en medio");
        else if (puerta.Rota)
        {
            if (Pagar(puerta.precioArreglo)) puerta.Arreglar();
        }
        else
        {
            if (puerta.Abierta) puerta.Cerrar();
            else puerta.Abrir();
        }
    }

    void UsarPrensa()
    {
        // Si está en marcha o recargando, el aviso ya lo dice
        if (prensa.Lista && Pagar(prensa.precio)) prensa.Activar();
    }

    void UsarAnillo()
    {
        if (!HayEnergia)
        {
            Avisar(TextoSinEnergia(null));
            AudioManager.Play(AudioManager.Sounds.purchaseFail);
        }
        else if (anillo.Listo && Pagar(anillo.precio))
        {
            anillo.Activado = true;
            if (progreso != null) progreso.Guardar(Clave("palanca"));
            anillo.Girar();
        }
    }

    void UsarRuleta()
    {
        if (HayEnergia)
        {
            if (ruleta.Lista && Pagar(ruleta.precio)) ruleta.Girar();
        }
        else if (ases != null && ases.Recogidos == ases.ases.Length)
        {
            ases.Colocar();
            DarEnergia();
            Avisar("Los cuatro ases en la mesa: la ruleta funciona y la sala VIP está abierta", 4f);
        }
        else
        {
            Avisar(TextoSinEnergia(null));
            AudioManager.Play(AudioManager.Sounds.purchaseFail);
        }
    }

    // Mejora el arma que se lleva en la mano. Si no se puede, el aviso ya dice por qué
    void UsarReimpresion()
    {
        CardInst carta = inventario != null ? inventario.GetCurrentCard() : null;
        if (reimpresion.EnMarcha || carta == null || carta.weapon == null || Reimpresion.EstaReimpresa(carta.weapon)) return;
        if (Pagar(reimpresion.precio)) reimpresion.Reimprimir(carta);
    }

    // Cobra y suena. Si no llega, dice cuántas monedas faltan
    bool Pagar(int precio)
    {
        if (monedero != null && monedero.Gastar(precio))
        {
            AudioManager.Play(AudioManager.Sounds.purchaseSuccess);
            return true;
        }

        int faltan = precio - (monedero != null ? monedero.Monedas : 0);
        Avisar($"Te faltan {faltan} monedas");
        AudioManager.Play(AudioManager.Sounds.purchaseFail);
        return false;
    }

    void DarEnergia()
    {
        HayEnergia = true;
        if (progreso != null) progreso.Guardar(Clave("energia"));

        foreach (PuertaMapa puerta in puertas)
        {
            if (puerta != null && puerta.necesitaEnergia) Abrir(puerta);
        }

        ActualizarSpawns();
        Avisar("Energía activada");
        AudioManager.Play(sonidoEnergia);
    }

    void EncenderLuz(LuzSala luz)
    {
        PonerLuz(luz, true);
        if (progreso != null) progreso.Guardar(Clave("luz " + luz.nombre));
        foreach (PuertaMapa puerta in luz.abre) Abrir(puerta);

        int encendidas = LucesEncendidas();
        if (cajaFuerte != null) cajaFuerte.MostrarLuces(encendidas);
        if (encendidas == luces.Count)
        {
            DarEnergia();
            Avisar(anillo != null ? "Todas las luces encendidas: ya funciona la palanca del anillo" : "Todas las luces encendidas");
            return;
        }

        ActualizarSpawns();
        Avisar($"Luz encendida ({encendidas} de {luces.Count}): se abre otra puerta");
        AudioManager.Play(sonidoLuz);
    }

    void PonerLuz(LuzSala luz, bool si)
    {
        luz.encendida = si;
        foreach (Light l in luz.luces) l.enabled = si;

        if (luz.materiales == null) luz.materiales = Array.ConvertAll(luz.bombillas, b => b.sharedMaterial);
        for (int i = 0; i < luz.bombillas.Length; i++) luz.bombillas[i].sharedMaterial = si ? luz.materiales[i] : bombillaApagada;
        if (luz.piloto != null) luz.piloto.material.color = si ? new Color(0.2f, 1f, 0.3f) : new Color(1f, 0.12f, 0.08f);
    }

    int LucesEncendidas()
    {
        int n = 0;
        foreach (LuzSala luz in luces) if (luz.encendida) n++;
        return n;
    }

    void Abrir(PuertaMapa puerta)
    {
        puerta.Abrir();
        if (progreso != null) progreso.Guardar(Clave(puerta.name));
    }

    // ---------- Progreso guardado ----------

    string Clave(string cosa) => $"{gameObject.scene.name}/{cosa}";

    void RecuperarProgreso()
    {
        foreach (LuzSala luz in luces) PonerLuz(luz, progreso != null && progreso.Tiene(Clave("luz " + luz.nombre)));
        if (cajaFuerte != null) cajaFuerte.MostrarLuces(LucesEncendidas());
        if (progreso == null) return;

        HayEnergia = progreso.Tiene(Clave("energia"));
        if (ases != null)
        {
            foreach (CuatroAses.As carta in ases.ases) if (progreso.Tiene(Clave(carta.nombre))) ases.Recoger(carta, true);
            if (HayEnergia) ases.Colocar();
        }
        if (anillo != null) anillo.Activado = progreso.Tiene(Clave("palanca"));
        if (cajaFuerte != null && progreso.Tiene(Clave("caja fuerte"))) cajaFuerte.Estrenar();
        foreach (PuertaMapa puerta in puertas)
        {
            if (puerta != null && progreso.Tiene(Clave(puerta.name))) puerta.Abrir(true);
        }
    }

    // ---------- Zonas y spawns ----------

    void ActualizarSpawns()
    {
        mapa.puntosSpawn = SpawnsAccesibles();
        AcercarSpawns();
    }

    // De los spawns accesibles, usa solo los más cercanos al jugador (sin contar los que tiene encima)
    void AcercarSpawns()
    {
        if (oleadas == null) return;

        Transform[] puntos = mapa.puntosSpawn;
        if (spawnsCercanos > 0 && jugador != null && puntos.Length > spawnsCercanos)
        {
            Vector3 pos = jugador.transform.position;
            List<Transform> cerca = new List<Transform>(puntos);
            cerca.RemoveAll(p => (p.position - pos).sqrMagnitude < 100f);
            cerca.Sort((a, b) => (a.position - pos).sqrMagnitude.CompareTo((b.position - pos).sqrMagnitude));
            if (cerca.Count > spawnsCercanos) cerca.RemoveRange(spawnsCercanos, cerca.Count - spawnsCercanos);
            puntos = cerca.ToArray();
        }
        oleadas.CambiarPuntosDeSpawn(puntos);
    }

    // Spawns de las zonas a las que se llega desde la primera por puertas compradas. Da igual que ahora estén cerradas: quien
    // se quede al otro lado puede romperlas
    Transform[] SpawnsAccesibles()
    {
        HashSet<string> accesibles = new HashSet<string>();
        if (zonas.Count > 0) accesibles.Add(zonas[0].nombre);

        bool cambio = true;
        while (cambio)
        {
            cambio = false;
            foreach (PuertaMapa puerta in puertas)
            {
                if (puerta == null || !puerta.Comprada) continue;
                if (accesibles.Contains(puerta.zonaA) && accesibles.Add(puerta.zonaB)) cambio = true;
                if (accesibles.Contains(puerta.zonaB) && accesibles.Add(puerta.zonaA)) cambio = true;
            }
        }

        List<Transform> puntos = new List<Transform>();
        foreach (Zona zona in zonas)
        {
            if (accesibles.Contains(zona.nombre)) puntos.AddRange(zona.puntosSpawn);
        }
        return puntos.ToArray();
    }

    // ---------- Qué hay cerca ----------

    bool InterruptorCerca() => !HayEnergia && interruptor != null && Distancia(interruptor) <= distanciaUso;

    LuzSala LuzCerca()
    {
        foreach (LuzSala luz in luces)
        {
            if (!luz.encendida && luz.interruptor != null && Distancia(luz.interruptor) <= distanciaUso) return luz;
        }
        return null;
    }

    bool PalancaCerca()
    {
        if (prensa == null) return false;
        foreach (Collider palanca in prensa.palancas)
        {
            if (palanca != null && Distancia(palanca) <= distanciaUso) return true;
        }
        return false;
    }

    bool ReimpresionCerca() => reimpresion != null && Distancia(reimpresion.GetComponent<Collider>()) <= distanciaUso;

    bool PalancaAnilloCerca() => anillo != null && anillo.palanca != null && Distancia(anillo.palanca) <= distanciaUso;

    bool CajaFuerteCerca() => cajaFuerte != null && Distancia(cajaFuerte.GetComponent<Collider>()) <= distanciaUso;

    CuatroAses.As AsCerca()
    {
        if (ases == null) return null;
        foreach (CuatroAses.As carta in ases.ases)
        {
            if (!carta.recogido && Distancia(carta.pedestal) <= distanciaUso) return carta;
        }
        return null;
    }

    bool RuletaCerca() => ruleta != null && Distancia(ruleta.GetComponent<Collider>()) <= distanciaUso;

    bool SalidaCerca() => salida != null && !salida.puerta.Abierta && salida.puerta.Distancia(jugador.transform.position) <= distanciaUso;

    PuertaMapa PuertaCerca()
    {
        PuertaMapa mejor = null;
        float menor = distanciaUso;
        foreach (PuertaMapa puerta in puertas)
        {
            if (puerta == null || (puerta.necesitaEnergia && puerta.Abierta)) continue;
            float d = puerta.Distancia(jugador.transform.position);
            if (d > menor) continue;
            menor = d;
            mejor = puerta;
        }
        return mejor;
    }

    float Distancia(Collider c)
    {
        Vector3 pos = jugador.transform.position;
        return Vector3.Distance(pos, c.ClosestPoint(pos));
    }

    // ---------- Aviso en pantalla ----------

    // Qué falta para que funcione: esa puerta o, si es null, la palanca del anillo
    string TextoSinEnergia(PuertaMapa puerta)
    {
        if (ases != null) return $"Reúne los cuatro ases y llévalos a la ruleta ({ases.Recogidos} de {ases.ases.Length})";
        if (luces.Count == 0) return "Necesita energía";
        foreach (LuzSala luz in luces)
        {
            if (puerta != null && Array.IndexOf(luz.abre, puerta) >= 0) return $"Se abre con la luz de {luz.nombre}";
        }
        return $"Enciende todas las luces ({LucesEncendidas()} de {luces.Count})";
    }

    string TextoAviso()
    {
        if (InterruptorCerca()) return "Pulsa <b>E</b> para dar la energía";

        LuzSala luzCerca = LuzCerca();
        if (luzCerca != null) return $"Pulsa <b>E</b> para encender la luz de {luzCerca.nombre}";

        if (PalancaCerca())
        {
            if (prensa.EnMarcha) return "Prensa en marcha";
            if (!prensa.Lista) return $"Prensa recargando: {Mathf.CeilToInt(prensa.SegundosRecarga)} s";
            return $"Pulsa <b>E</b> para activar la Prensa · <color=#FFD54A><b>{prensa.precio} monedas</b></color>";
        }

        if (ReimpresionCerca())
        {
            CardInst carta = inventario != null ? inventario.GetCurrentCard() : null;
            if (carta == null || carta.weapon == null) return "";
            if (reimpresion.EnMarcha) return "Reimprimiendo...";
            if (Reimpresion.EstaReimpresa(carta.weapon)) return $"{carta.weapon.cardName} ya está reimpresa";
            return $"Pulsa <b>E</b> para reimprimir {carta.weapon.cardName}: daño x{reimpresion.multiplicador:0.#} · <color=#FFD54A><b>{reimpresion.precio} monedas</b></color>";
        }

        if (PalancaAnilloCerca())
        {
            if (!HayEnergia) return TextoSinEnergia(null);
            if (anillo.EnMarcha) return "Anillo en marcha";
            if (!anillo.Listo) return $"Anillo recargando: {Mathf.CeilToInt(anillo.SegundosRecarga)} s";
            return $"Pulsa <b>E</b> para girar el anillo · <color=#FFD54A><b>{anillo.precio} monedas</b></color>";
        }

        if (CajaFuerteCerca())
        {
            if (cajaFuerte.Abierta) return "Pulsa <b>E</b> para vaciar la caja fuerte";
            if (!cajaFuerte.Estrenada) return HayEnergia ? "Acciona la palanca del anillo para abrirla" : TextoSinEnergia(null);
            int faltan = cajaFuerte.GirosQueFaltan;
            return faltan == 1 ? "Se abre en 1 giro del anillo" : $"Se abre en {faltan} giros del anillo";
        }

        CuatroAses.As cartaCerca = AsCerca();
        if (cartaCerca != null) return $"Pulsa <b>E</b> para coger el {cartaCerca.nombre}";

        if (RuletaCerca())
        {
            if (!HayEnergia) return ases != null && ases.Recogidos == ases.ases.Length ? "Pulsa <b>E</b> para colocar los cuatro ases" : TextoSinEnergia(null);
            if (ruleta.EnMarcha) return "No va más...";
            if (!ruleta.Lista) return $"Ruleta recargando: {Mathf.CeilToInt(ruleta.SegundosRecarga)} s";
            return $"Pulsa <b>E</b> para girar la ruleta · <color=#FFD54A><b>{ruleta.precio} monedas</b></color>";
        }

        if (SalidaCerca()) return salida.TextoPuerta();

        PuertaMapa puerta = PuertaCerca();
        if (puerta == null) return "";
        if (puerta.necesitaEnergia) return TextoSinEnergia(puerta);
        if (!puerta.Comprada) return $"Pulsa <b>E</b> para abrir · <color=#FFD54A><b>{puerta.precio} monedas</b></color>";
        if (puerta.EnMovimiento) return "";
        if (puerta.Rota) return $"Pulsa <b>E</b> para arreglar la puerta · <color=#FFD54A><b>{puerta.precioArreglo} monedas</b></color>";

        string estado = puerta.Vida < puerta.vidaMaxima ? $" · Puerta al {Mathf.CeilToInt(100f * puerta.Vida / puerta.vidaMaxima)} %" : "";
        return (puerta.Abierta ? "Pulsa <b>E</b> para cerrar" : "Pulsa <b>E</b> para abrir") + estado;
    }

    void Avisar(string texto, float segundos = 2f)
    {
        mensaje = texto;
        finMensaje = Time.time + segundos;
    }

    void CrearAviso()
    {
        GameObject canvasGO = new GameObject("AvisoPuertasCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);

        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject go = new GameObject("Aviso", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(canvasGO.transform, false);

        aviso = go.GetComponent<TextMeshProUGUI>();
        aviso.text = "";
        aviso.fontSize = 36;
        aviso.alignment = TextAlignmentOptions.Center;
        aviso.raycastTarget = false;

        // Un poco por debajo de la mira
        RectTransform rt = aviso.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -140f);
        rt.sizeDelta = new Vector2(1500f, 60f);
    }
}
