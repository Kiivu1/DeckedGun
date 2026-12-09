using UnityEngine;

// Arma que se recoge al llegar a su sitio (por ejemplo, el cañón en lo alto de la Armería).
// Necesita un Collider con "Is Trigger". Al tocarla el jugador, se añade la carta a su inventario.
// Se puede recoger una vez cada vez que se entra en el mapa (MapaJugable llama a Reiniciar).
[RequireComponent(typeof(Collider))]
public class RecogerArma : MonoBehaviour
{
    public CardWeapon arma;
    public float velocidadGiro = 90f; // Grados por segundo, para que se vea que se puede coger

    private bool recogida = false;
    private Renderer[] modelos;

    void Awake()
    {
        modelos = GetComponentsInChildren<Renderer>(true);
    }

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void Update()
    {
        if (!recogida) transform.Rotate(0f, velocidadGiro * Time.deltaTime, 0f, Space.World);
    }

    void OnTriggerEnter(Collider other)
    {
        // Solo el CharacterController del jugador
        if (recogida || !(other is CharacterController)) return;

        InventoryCard inventario = other.GetComponentInChildren<InventoryCard>();
        if (inventario == null || arma == null) return;

        inventario.AnadirCarta(arma);
        recogida = true;
        foreach (Renderer r in modelos) r.enabled = false;
        Debug.Log($"Has conseguido {arma.cardName}");
    }

    public void Reiniciar()
    {
        recogida = false;
        if (modelos == null) modelos = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in modelos) r.enabled = true;
    }
}
