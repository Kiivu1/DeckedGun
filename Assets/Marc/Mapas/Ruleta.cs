using System;
using System.Collections;
using UnityEngine;

// La ruleta gigante de El Gran Casino. Pagando, gira y la bola cae en una de 20 casillas:
//  - Rojo (9): quema a los enemigos que haya en el Gran Salón.
//  - Negro (9): da un buff al azar.
//  - Verde (2): premio gordo, monedas y caen todos los enemigos del mapa.
// Las bajas de la ruleta no dan puntos, igual que las de la prensa. De cobrar y de los avisos se encarga ZonasMapa.
[RequireComponent(typeof(Collider))]
public class Ruleta : MonoBehaviour
{
    public enum Resultado { Rojo, Negro, Verde }
    public const int Casillas = 20;

    [Header("Piezas")]
    public Transform rueda;               // Gira sobre su eje Y. La casilla 0 está en su eje Z
    public Transform bola;                // Hija de la rueda
    public Light[] luces;                 // Se encienden con el color del resultado

    [Header("Uso")]
    [Min(0)] public int precio = 30;
    [Min(0f)] public float recarga = 45f;
    [Min(0.5f)] public float duracion = 5f;

    [Header("Bola")]
    public float radioFuera = 4.7f;       // Por donde corre
    public float radioCasilla = 3.5f;     // Donde se para
    public float alturaFuera = 0.45f;
    public float alturaCasilla = 0.2f;

    [Header("Premios")]
    public Vector3 centroSalon = new Vector3(0f, 3f, 0f);    // Zona que quema el rojo, respecto a este objeto
    public Vector3 tamanoSalon = new Vector3(78f, 10f, 42f);
    [Min(0f)] public float duracionBuff = 60f;
    [Min(0)] public int monedasVerde = 200;

    [Header("Sonidos (opcional)")]
    public SoundData sonidoGirar;
    public SoundData sonidoRojo;
    public SoundData sonidoNegro;
    public SoundData sonidoVerde;

    private float finRecarga;

    // Al pararse la bola, con el texto para el aviso
    public event Action<string> AlTerminar;

    public bool EnMarcha { get; private set; }
    public float SegundosRecarga => Mathf.Max(0f, finRecarga - Time.time);
    public bool Lista => !EnMarcha && SegundosRecarga <= 0f;

    void Awake()
    {
        Iluminar(false, Color.white);
        PonerBola(0f, 1f);
    }

    // Verdes la 0 y la 10. El resto alterna, y a cada lado empieza un color distinto para que haya los mismos
    public static Resultado ColorDe(int casilla)
    {
        if (casilla % 10 == 0) return Resultado.Verde;
        return (casilla % 2 == 1) == (casilla < 10) ? Resultado.Rojo : Resultado.Negro;
    }

    public void Girar() => Girar(UnityEngine.Random.Range(0, Casillas));

    public void Girar(int casilla)
    {
        if (Lista) StartCoroutine(Funcionar(casilla));
    }

    IEnumerator Funcionar(int casilla)
    {
        EnMarcha = true;
        AudioManager.PlayAt(sonidoGirar, transform.position);
        float giroRueda = rueda.localEulerAngles.y;
        float destino = casilla * 360f / Casillas;

        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            float k = t / duracion;
            float frenada = 1f - (1f - k) * (1f - k);
            rueda.localRotation = Quaternion.Euler(0f, giroRueda + 540f * frenada, 0f);
            // La bola va al revés que la rueda y cae hacia las casillas al final
            PonerBola(destino + 2520f * (1f - frenada), Mathf.SmoothStep(0f, 1f, (k - 0.65f) / 0.3f));
            yield return null;
        }
        rueda.localRotation = Quaternion.Euler(0f, giroRueda + 540f, 0f);
        PonerBola(destino, 1f);

        Resultado r = ColorDe(casilla);
        string texto = Premiar(r);
        AlTerminar?.Invoke(texto);

        Color color = r == Resultado.Rojo ? new Color(1f, 0.12f, 0.05f) : r == Resultado.Verde ? new Color(0.1f, 1f, 0.3f) : new Color(0.55f, 0.35f, 1f);
        Iluminar(true, color);
        finRecarga = Time.time + recarga;
        EnMarcha = false;
        yield return new WaitForSeconds(3f);
        Iluminar(false, color);
    }

    // caida: 0 corriendo por fuera, 1 metida en la casilla
    void PonerBola(float grados, float caida)
    {
        Vector3 dir = Quaternion.Euler(0f, grados, 0f) * Vector3.forward;
        bola.localPosition = dir * Mathf.Lerp(radioFuera, radioCasilla, caida) + Vector3.up * Mathf.Lerp(alturaFuera, alturaCasilla, caida);
    }

    string Premiar(Resultado r)
    {
        GameObject jugador = GameObject.FindGameObjectWithTag("Player");
        switch (r)
        {
            case Resultado.Rojo:
                AudioManager.PlayAt(sonidoRojo, transform.position);
                Bounds salon = new Bounds(transform.position + centroSalon, tamanoSalon);
                int quemados = Eliminar(e => salon.Contains(e.transform.position));
                return $"<color=#FF5A4A>Rojo</color>: el Gran Salón arde ({quemados} enemigos)";

            case Resultado.Negro:
                AudioManager.PlayAt(sonidoNegro, transform.position);
                Array tipos = Enum.GetValues(typeof(TipoBuff));
                TipoBuff buff = (TipoBuff)tipos.GetValue(UnityEngine.Random.Range(0, tipos.Length));
                if (jugador != null) BuffsJugador.Del(jugador).Dar(buff, duracionBuff);
                return $"<color=#B9A4FF>Negro</color>: {BuffsJugador.Nombre(buff)}";

            default:
                AudioManager.PlayAt(sonidoVerde, transform.position);
                Eliminar(e => true);
                Monedero monedero = jugador != null ? jugador.GetComponent<Monedero>() : null;
                if (monedero != null) monedero.Anadir(monedasVerde);
                return $"<color=#5CFF8A>¡Verde!</color> +{monedasVerde} monedas y cae todo el mapa";
        }
    }

    static int Eliminar(Predicate<EnemyHealth> cuales)
    {
        int n = 0;
        foreach (EnemyHealth enemigo in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (!cuales(enemigo) || enemigo.GetComponent<JefeMapa>() != null) continue;
            RecompensaPuntos recompensa = enemigo.GetComponent<RecompensaPuntos>();
            if (recompensa != null) recompensa.enabled = false;
            enemigo.TakeDamage(enemigo.CurrentHealth);
            n++;
        }
        return n;
    }

    void Iluminar(bool si, Color color)
    {
        foreach (Light luz in luces)
        {
            luz.color = color;
            luz.enabled = si;
        }
    }

    // Dibuja la zona que quema el rojo en la vista Scene
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(transform.position + centroSalon, tamanoSalon);
    }
}
