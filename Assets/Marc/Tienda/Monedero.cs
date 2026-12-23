using System;
using UnityEngine;

// Monedero del jugador: las monedas para gastar en la tienda y los puntos que dan los enemigos.
// Matar enemigos da puntos; cada vez que se juntan puntosPorPago puntos, se convierten en monedasPorPago monedas.
// Los puntos que sobran se guardan para el siguiente pago.
public class Monedero : MonoBehaviour
{
    [Header("Monedas")]
    public int monedasIniciales = 100;

    [Header("Puntos")]
    [Min(1)] public int puntosPorPago = 20;  // Puntos que hay que juntar para cobrar
    [Min(0)] public int monedasPorPago = 5;  // Monedas que se cobran cada vez

    [Min(0)] public int extraPorMapa = 1;    // Monedas de más en cada pago por cada mapa superado

    public int Monedas { get; private set; }
    public int Puntos { get; private set; } // Puntos acumulados hacia el siguiente pago (de 0 a puntosPorPago - 1)

    public int MultiplicadorPuntos { get; set; } = 1; // Lo sube a 2 el buff de doble de monedas (BuffsJugador)

    // Se lanza cada vez que cambia la cantidad de monedas (para actualizar la UI)
    public event Action<int> AlCambiarMonedas;

    void Awake()
    {
        Monedas = monedasIniciales;
    }

    // Al continuar una partida guardada (GestorPartida)
    public void Restaurar(int monedas, int puntos)
    {
        Monedas = Mathf.Max(0, monedas);
        Puntos = Mathf.Max(0, puntos);
        AlCambiarMonedas?.Invoke(Monedas);
    }

    // Intenta gastar monedas. Devuelve false si no hay suficientes
    public bool Gastar(int cantidad)
    {
        if (cantidad < 0 || cantidad > Monedas) return false;

        Monedas -= cantidad;
        AlCambiarMonedas?.Invoke(Monedas);
        return true;
    }

    // Da monedas directamente (por ejemplo, la recompensa por acabar una oleada)
    public void Anadir(int cantidad)
    {
        if (cantidad <= 0) return;

        Monedas += cantidad;
        AlCambiarMonedas?.Invoke(Monedas);
        AudioManager.Play(AudioManager.Sounds.coinsGained);
    }

    // Suma puntos (al matar enemigos). Por cada puntosPorPago puntos se cobran monedasPorPago monedas
    public void AnadirPuntos(int cantidad)
    {
        if (cantidad <= 0) return;

        Puntos += cantidad * MultiplicadorPuntos;

        int pagos = Puntos / puntosPorPago;
        if (pagos > 0)
        {
            Puntos -= pagos * puntosPorPago; // Los puntos que sobran se quedan para el siguiente pago
            Anadir(pagos * (monedasPorPago + extraPorMapa * (ProgresoMapas.NivelDe(gameObject) - 1)));
        }
    }
}
