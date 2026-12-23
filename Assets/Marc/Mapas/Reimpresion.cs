using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Máquina que reimprime la carta que llevas en la mano y le multiplica el daño. Una sola vez por arma.
// No toca el CardWeapon original: le da al jugador una copia, que dura hasta que muere (la escena se recarga).
// De cobrar y del aviso en pantalla se encarga ZonasMapa.
[RequireComponent(typeof(Collider))]
public class Reimpresion : MonoBehaviour
{
    [Min(0)] public int precio = 75;
    [Min(1f)] public float multiplicador = 2f;

    [Header("Animación")]
    [Min(0.1f)] public float duracion = 2.5f;
    public Transform hoja;               // Naipe que sale por la ranura
    public Vector3 recorridoHoja = new Vector3(0f, 0f, -0.75f);
    public Transform[] rodillos;         // Giran sobre su eje Y
    public float velocidadRodillos = 540f;
    public Light luz;
    public SoundData sonido;

    // De cada carta reimpresa, la original. Así la tienda sabe que ya tienes esa arma
    private static readonly Dictionary<CardWeapon, CardWeapon> originales = new Dictionary<CardWeapon, CardWeapon>();

    private Vector3 hojaDentro;

    public bool EnMarcha { get; private set; }

    void Awake()
    {
        if (hoja != null)
        {
            hojaDentro = hoja.localPosition;
            hoja.gameObject.SetActive(false);
        }
        if (luz != null) luz.enabled = false;
    }

    public static bool EstaReimpresa(CardWeapon carta) => carta != null && originales.ContainsKey(carta);

    // La carta de la que salió, o ella misma si no está reimpresa
    public static CardWeapon Original(CardWeapon carta)
    {
        return carta != null && originales.TryGetValue(carta, out CardWeapon original) ? original : carta;
    }

    // Cambia el arma de esa carta del mazo por la mejorada. Las balas del cargador se quedan como estaban
    public void Reimprimir(CardInst carta)
    {
        if (EnMarcha || carta == null || carta.weapon == null || EstaReimpresa(carta.weapon)) return;

        // La mejora es inmediata; lo demás es solo animación, así no se pierde si se cambia de mapa a medias
        Mejorar(carta, multiplicador);
        StartCoroutine(Imprimir());
    }

    // También la usa GestorPartida al continuar una partida
    public static void Mejorar(CardInst carta, float multiplicador)
    {
        CardWeapon mejorada = Instantiate(carta.weapon);
        mejorada.name = carta.weapon.name + " (reimpresa)";
        mejorada.cardName = $"<color=#FFD54A>{carta.weapon.cardName} x{multiplicador:0.#}</color>";
        mejorada.damage *= multiplicador;
        originales[mejorada] = carta.weapon;
        carta.weapon = mejorada;
    }

    IEnumerator Imprimir()
    {
        EnMarcha = true;
        AudioManager.PlayAt(sonido, transform.position);
        if (luz != null) luz.enabled = true;
        if (hoja != null) hoja.gameObject.SetActive(true);

        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            foreach (Transform rodillo in rodillos) rodillo.Rotate(0f, velocidadRodillos * Time.deltaTime, 0f, Space.Self);
            // Sale durante los primeros dos tercios y luego se queda a la vista
            if (hoja != null) hoja.localPosition = hojaDentro + recorridoHoja * Mathf.Clamp01(t / (duracion * 0.66f));
            yield return null;
        }

        if (hoja != null)
        {
            hoja.gameObject.SetActive(false);
            hoja.localPosition = hojaDentro;
        }
        if (luz != null) luz.enabled = false;
        EnMarcha = false;
    }
}
