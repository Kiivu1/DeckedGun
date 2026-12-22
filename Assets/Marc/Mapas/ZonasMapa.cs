using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Mapa dividido en zonas con puertas. Va en la raíz del mapa, junto a MapaJugable.
//  - Con E se abre la puerta más cercana (si hay monedas), se da la energía en el interruptor, se activa la prensa o se mejora un arma en la reimpresión.
//  - Las puertas compradas se cierran y se abren gratis, y si los enemigos las rompen se arreglan pagando.
//  - Los enemigos solo salen en las zonas a las que se puede llegar.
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

    [Header("Zonas (la primera es donde empieza el jugador)")]
    public List<Zona> zonas = new List<Zona>();

    [Header("Puertas y energía")]
    public List<PuertaMapa> puertas = new List<PuertaMapa>();
    public Collider interruptor;              // Da la energía. Vacío si el mapa no tiene
    public Prensa prensa;                     // Trampa con palancas. Vacío si el mapa no tiene
    public Reimpresion reimpresion;           // Máquina que mejora armas. Vacío si el mapa no tiene
    [Min(0f)] public float distanciaUso = 2.5f; // A cuántos metros se puede usar una puerta o el interruptor

    private MapaJugable mapa;
    private WaveManager oleadas;
    private GameObject jugador;
    private Monedero monedero;
    private InventoryCard inventario;
    private ProgresoMapas progreso;

    private TMP_Text aviso;
    private string mensaje;        // Mensaje temporal ("Te faltan 5 monedas"), tapa al aviso normal
    private float finMensaje;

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

        PuertaMapa puerta = PuertaCerca();
        if (puerta == null) return;

        if (puerta.necesitaEnergia)
        {
            Avisar("Necesita energía");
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
        AudioManager.Play(AudioManager.Sounds.purchaseSuccess);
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
        if (progreso == null) return;

        HayEnergia = progreso.Tiene(Clave("energia"));
        foreach (PuertaMapa puerta in puertas)
        {
            if (puerta != null && progreso.Tiene(Clave(puerta.name))) puerta.Abrir(true);
        }
    }

    // ---------- Zonas y spawns ----------

    void ActualizarSpawns()
    {
        mapa.puntosSpawn = SpawnsAccesibles();
        if (oleadas != null) oleadas.CambiarPuntosDeSpawn(mapa.puntosSpawn);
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

    string TextoAviso()
    {
        if (InterruptorCerca()) return "Pulsa <b>E</b> para dar la energía";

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

        PuertaMapa puerta = PuertaCerca();
        if (puerta == null) return "";
        if (puerta.necesitaEnergia) return "Necesita energía";
        if (!puerta.Comprada) return $"Pulsa <b>E</b> para abrir · <color=#FFD54A><b>{puerta.precio} monedas</b></color>";
        if (puerta.EnMovimiento) return "";
        if (puerta.Rota) return $"Pulsa <b>E</b> para arreglar la puerta · <color=#FFD54A><b>{puerta.precioArreglo} monedas</b></color>";

        string estado = puerta.Vida < puerta.vidaMaxima ? $" · Puerta al {Mathf.CeilToInt(100f * puerta.Vida / puerta.vidaMaxima)} %" : "";
        return (puerta.Abierta ? "Pulsa <b>E</b> para cerrar" : "Pulsa <b>E</b> para abrir") + estado;
    }

    void Avisar(string texto)
    {
        mensaje = texto;
        finMensaje = Time.time + 2f;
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
        rt.sizeDelta = new Vector2(1000f, 60f);
    }
}
