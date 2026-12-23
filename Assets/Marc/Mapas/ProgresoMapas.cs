using System.Collections.Generic;
using UnityEngine;

// Recuerda las puertas abiertas y la energía de cada mapa, para que sigan así si se vuelve a él en la misma partida.
// También lleva el nivel de la partida: 1 en el primer mapa normal, 2 en el segundo... Con él suben las ganancias y los precios.
// Va en el Player y ZonasMapa lo añade solo. Si el jugador muere se recarga la escena, así que se pierde.
public class ProgresoMapas : MonoBehaviour
{
    private readonly HashSet<string> hechos = new HashSet<string>();

    // Mapas normales jugados, contando el actual. Los bonus no suman
    public int Nivel { get; private set; } = 1;
    private bool primerMapa = true;

    public IEnumerable<string> Hechos => hechos;

    // Al continuar una partida guardada, antes de entrar en su mapa: ese mapa no vuelve a subir el nivel
    public void Restaurar(int nivel, IEnumerable<string> claves)
    {
        Nivel = Mathf.Max(1, nivel);
        primerMapa = true;
        hechos.Clear();
        hechos.UnionWith(claves);
    }

    public void EntrarEnMapaNormal()
    {
        if (primerMapa) primerMapa = false;
        else Nivel++;
    }

    public static int NivelDe(GameObject jugador)
    {
        ProgresoMapas p = jugador != null ? jugador.GetComponent<ProgresoMapas>() : null;
        return p != null ? p.Nivel : 1;
    }

    public void Guardar(string clave) => hechos.Add(clave);
    public void Quitar(string clave) => hechos.Remove(clave);
    public bool Tiene(string clave) => hechos.Contains(clave);

    // Busca (o añade) el componente en el jugador
    public static ProgresoMapas DelJugador(GameObject jugador)
    {
        if (jugador == null) return null;
        ProgresoMapas p = jugador.GetComponent<ProgresoMapas>();
        if (p == null) p = jugador.AddComponent<ProgresoMapas>();
        return p;
    }
}
