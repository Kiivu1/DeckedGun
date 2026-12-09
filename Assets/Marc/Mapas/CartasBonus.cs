using System;
using System.Collections.Generic;
using UnityEngine;

// Cartas de mapa bonus que tiene el jugador. Se compran en la tienda y se gastan al elegirlas
// en el selector de mapas. Si el jugador muere se recarga la escena, así que se pierden.
// Va en el Player; si no lo tiene, la tienda o el selector lo añaden solos.
public class CartasBonus : MonoBehaviour
{
    private readonly List<CardMapa> cartas = new List<CardMapa>();

    public IReadOnlyList<CardMapa> Cartas => cartas;

    public event Action AlCambiar;

    public void Anadir(CardMapa carta)
    {
        if (carta == null) return;
        cartas.Add(carta);
        AlCambiar?.Invoke();
    }

    public bool Gastar(CardMapa carta)
    {
        bool gastada = cartas.Remove(carta);
        if (gastada) AlCambiar?.Invoke();
        return gastada;
    }

    public int Cuantas(CardMapa carta)
    {
        int n = 0;
        foreach (CardMapa c in cartas) if (c == carta) n++;
        return n;
    }

    // Busca (o añade) el componente en el jugador
    public static CartasBonus DelJugador(GameObject jugador)
    {
        if (jugador == null) return null;
        CartasBonus c = jugador.GetComponent<CartasBonus>();
        if (c == null) c = jugador.AddComponent<CartasBonus>();
        return c;
    }
}
