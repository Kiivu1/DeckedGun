using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Lo que se guarda de una partida
[Serializable]
public class DatosPartida
{
    [Serializable]
    public class Carta
    {
        public string arma;               // Nombre del asset del CardWeapon original
        public int balas;                 // Las del cargador
        public float multiplicador = 1f;  // Más de 1 si está reimpresa
    }

    [Serializable]
    public class Municion
    {
        public TipoMunicion tipo;
        public int balas;
    }

    [Serializable]
    public class Buff
    {
        public TipoBuff tipo;
        public float segundos;
    }

    public bool enCurso;                  // false si está por empezar o si el jugador ha muerto
    public int record;                    // Más rondas completadas en esta ranura. No se pierde al morir
    public string fecha = "";             // La última vez que se guardó, en formato ISO

    public int ronda;                     // Rondas completadas
    public string escenaMapa = "";
    public string nombreMapa = "";
    public int rondasEnMapa;
    public int nivel = 1;
    public float vida = 100f;
    public int monedas;
    public int puntos;
    public float segundosJugados;
    public int cartaElegida;
    public List<Carta> cartas = new List<Carta>();
    public List<Municion> municion = new List<Municion>();
    public List<Buff> buffs = new List<Buff>();
    public List<string> hechos = new List<string>(); // Puertas, luces, ases... de cada mapa (ProgresoMapas)
}

// Las tres ranuras de guardado. Cada una es un archivo en la carpeta de datos del juego.
public static class Partidas
{
    public const int Ranuras = 3;

    // Ranura que se está jugando, de 1 a Ranuras. 0 si se ha abierto la escena del juego directamente en el editor: no se guarda nada
    public static int Actual { get; set; }

    // Se puede cambiar en las pruebas para no tocar las partidas de verdad
    public static string Carpeta { get; set; } = Path.Combine(Application.persistentDataPath, "Partidas");

    static string Ruta(int ranura) => Path.Combine(Carpeta, $"partida{ranura}.json");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reiniciar() => Actual = 0;

    // null si la ranura está vacía
    public static DatosPartida Leer(int ranura)
    {
        if (!File.Exists(Ruta(ranura))) return null;
        try
        {
            return JsonUtility.FromJson<DatosPartida>(File.ReadAllText(Ruta(ranura)));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"No se ha podido leer la partida {ranura}: {e.Message}");
            return null;
        }
    }

    // Escribe primero en otro archivo, para no estropear el bueno si el juego se cierra a medias
    public static void Guardar(int ranura, DatosPartida datos)
    {
        if (ranura < 1 || ranura > Ranuras) return;
        try
        {
            datos.fecha = DateTime.Now.ToString("o");
            Directory.CreateDirectory(Carpeta);
            string temporal = Ruta(ranura) + ".tmp";
            File.WriteAllText(temporal, JsonUtility.ToJson(datos, true));
            if (File.Exists(Ruta(ranura))) File.Replace(temporal, Ruta(ranura), null);
            else File.Move(temporal, Ruta(ranura));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"No se ha podido guardar la partida {ranura}: {e.Message}");
        }
    }

    public static void Borrar(int ranura)
    {
        if (File.Exists(Ruta(ranura))) File.Delete(Ruta(ranura));
    }

    // La primera ranura vacía, o 0 si están todas ocupadas
    public static int PrimeraLibre()
    {
        for (int i = 1; i <= Ranuras; i++) if (!File.Exists(Ruta(i))) return i;
        return 0;
    }

    // La ranura en curso que se guardó más tarde, o 0 si no hay ninguna
    public static int Ultima()
    {
        int mejor = 0;
        DateTime masReciente = DateTime.MinValue;
        for (int i = 1; i <= Ranuras; i++)
        {
            DatosPartida d = Leer(i);
            if (d == null || !d.enCurso || !DateTime.TryParse(d.fecha, out DateTime fecha) || fecha <= masReciente) continue;
            masReciente = fecha;
            mejor = i;
        }
        return mejor;
    }
}
