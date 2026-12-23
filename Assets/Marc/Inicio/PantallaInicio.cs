using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Pantalla de inicio: el título, los botones y el fondo de Ivan están en la escena.
// Start enseña las partidas (continuar, empezar o borrar) y Settings, los mismos ajustes que en el juego.
// El panel de las partidas se crea solo por código.
public class PantallaInicio : MonoBehaviour
{
    public const string EscenaJuego = "SampleScene";

    public GameObject menu;               // Lo que se esconde al abrir las partidas o los ajustes
    public Button botonJugar;
    public Button botonAjustes;
    public Button botonSalir;

    private GameObject panelPartidas;
    private Transform filaPartidas;
    private TMP_Text avisoPartidas;
    private int porBorrar;                // Ranura que está esperando el segundo clic para borrarse

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Partidas.Actual = 0;

        botonJugar.onClick.AddListener(AbrirPartidas);
        botonAjustes.onClick.AddListener(SoundSettingsMenu.Open);
        botonSalir.onClick.AddListener(Salir);
        CrearPanelPartidas(Interfaz.Lienzo("PartidasCanvas", transform, 10).transform);
        SoundSettingsMenu.OnClosed += MostrarMenu;
        MostrarMenu();
    }

    void OnDestroy() => SoundSettingsMenu.OnClosed -= MostrarMenu;

    void Update()
    {
        // Los ajustes también se abren con Esc: el menú se esconde mientras tanto
        if (SoundSettingsMenu.IsOpen && (menu.activeSelf || panelPartidas.activeSelf))
        {
            menu.SetActive(false);
            panelPartidas.SetActive(false);
        }
    }

    // ---------- Acciones ----------

    void MostrarMenu()
    {
        panelPartidas.SetActive(false);
        menu.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(botonJugar.gameObject);
    }

    void AbrirPartidas() => MostrarPartidas("");

    void MostrarPartidas(string aviso)
    {
        porBorrar = 0;
        menu.SetActive(false);
        panelPartidas.SetActive(true);
        RehacerPartidas(aviso);
    }

    public void Jugar(int ranura)
    {
        if (ranura < 1 || PantallaCarga.Activa) return;
        if (Partidas.Leer(ranura) == null) Partidas.Guardar(ranura, new DatosPartida());
        Partidas.Actual = ranura;
        PantallaCarga.Cargar(EscenaJuego);
    }

    // Hacen falta dos clics para no borrar sin querer
    void Borrar(int ranura)
    {
        if (porBorrar != ranura)
        {
            porBorrar = ranura;
            RehacerPartidas($"¿Borrar la partida {ranura}? No se puede deshacer");
            return;
        }
        porBorrar = 0;
        Partidas.Borrar(ranura);
        RehacerPartidas($"Partida {ranura} borrada");
    }

    void Salir()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Para poder usar el menú también con teclado
    void Seleccionar(GameObject grupo)
    {
        Button primero = grupo.GetComponentInChildren<Button>();
        if (primero != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(primero.gameObject);
    }

    // ---------- Interfaz ----------

    void CrearPanelPartidas(Transform padre)
    {
        panelPartidas = Interfaz.Imagen(padre, "Partidas", new Color(0.05f, 0.03f, 0.16f, 0.35f), Vector2.zero, Vector2.zero).gameObject;
        Interfaz.Estirar((RectTransform)panelPartidas.transform);

        Interfaz.Texto(panelPartidas.transform, "PARTIDAS", 96f, new Vector2(0f, 440f), new Vector2(1200f, 120f));
        avisoPartidas = Interfaz.Texto(panelPartidas.transform, "", 34f, new Vector2(0f, 360f), new Vector2(1600f, 50f));
        avisoPartidas.color = Interfaz.Amarillo;

        filaPartidas = new GameObject("Fila", typeof(RectTransform)).transform;
        filaPartidas.SetParent(panelPartidas.transform, false);

        Interfaz.Boton(panelPartidas.transform, "VOLVER", EstiloMenus.Actual.botonRojo, new Vector2(0f, -452f), new Vector2(380f, 104f), 42f).onClick.AddListener(MostrarMenu);
        panelPartidas.SetActive(false);
    }

    void RehacerPartidas(string aviso)
    {
        avisoPartidas.text = aviso;
        List<GameObject> viejas = new List<GameObject>();
        foreach (Transform hijo in filaPartidas) viejas.Add(hijo.gameObject);
        foreach (GameObject vieja in viejas)
        {
            vieja.SetActive(false);
            Destroy(vieja);
        }

        for (int i = 1; i <= Partidas.Ranuras; i++) CrearCarta(i, Partidas.Leer(i));
        Seleccionar(filaPartidas.gameObject);
    }

    // Cada ranura es una carta: arriba el número, en medio cómo va la partida y abajo los botones
    void CrearCarta(int ranura, DatosPartida datos)
    {
        Vector2 posicion = new Vector2((ranura - 2) * 560f, -20f);
        Image marco = Interfaz.Marco(filaPartidas, $"Partida {ranura}", posicion, new Vector2(540f, 720f), 2.2f);
        if (datos == null) marco.color = new Color(1f, 1f, 1f, 0.75f);
        Transform carta = marco.transform;

        Interfaz.Texto(carta, $"PARTIDA {ranura}", 54f, new Vector2(0f, 245f), new Vector2(430f, 70f));

        string resumen;
        if (datos == null) resumen = "<size=44>Vacía</size>";
        else if (!datos.enCurso) resumen = "<size=44>Sin empezar</size>";
        else
        {
            resumen = $"<color=#FFE354>{datos.nombreMapa}</color>\n<size=58>Ronda {datos.ronda + 1}</size>\n{datos.monedas} monedas\n"
                + $"{datos.cartas.Count} {(datos.cartas.Count == 1 ? "carta" : "cartas")} · {Mathf.CeilToInt(datos.vida)} de vida\n<size=26><color=#FFFFFFB0>{Tiempo(datos.segundosJugados)} · {Fecha(datos.fecha)}</color></size>";
        }
        Interfaz.Texto(carta, resumen, 33f, new Vector2(0f, 72f), new Vector2(430f, 290f));
        if (datos != null && datos.record > 0)
        {
            Interfaz.Texto(carta, $"Récord: {datos.record} {(datos.record == 1 ? "ronda" : "rondas")}", 32f, new Vector2(0f, -98f), new Vector2(430f, 44f)).color = Interfaz.Amarillo;
        }

        Interfaz.Boton(carta, datos != null && datos.enCurso ? "CONTINUAR" : "NUEVA", EstiloMenus.Actual.botonVerde, new Vector2(0f, -178f), new Vector2(470f, 108f), 42f)
            .onClick.AddListener(() => Jugar(ranura));
        if (datos != null)
        {
            bool seguro = porBorrar == ranura;
            Interfaz.Boton(carta, seguro ? "SÍ, BORRAR" : "BORRAR", seguro ? EstiloMenus.Actual.botonRojo : EstiloMenus.Actual.botonNaranja, new Vector2(0f, -268f), new Vector2(seguro ? 340f : 250f, 84f), 32f)
                .onClick.AddListener(() => Borrar(ranura));
        }
    }

    static string Tiempo(float segundos)
    {
        int minutos = Mathf.FloorToInt(segundos / 60f);
        return minutos < 60 ? $"{minutos} min" : $"{minutos / 60} h {minutos % 60} min";
    }

    static string Fecha(string iso) => DateTime.TryParse(iso, out DateTime fecha) ? fecha.ToString("dd/MM/yyyy HH:mm") : "";
}
