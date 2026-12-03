using System.Collections;
using UnityEngine;

// Detecta cuando una bala toca al enemigo.
// Requisitos en el GameObject:
//  - Un Collider con "Is Trigger" activado (la hitbox).
//  - Un Rigidbody en modo Kinematic y sin gravedad. Unity solo lanza OnTriggerEnter si
//    al menos uno de los dos objetos tiene Rigidbody, y las balas no lo tienen.
public class EnemyHitbox : MonoBehaviour
{
    [Header("Feedback")]
    [SerializeField] private Color hitColor = Color.red; // Color al que cambia el enemigo al recibir un impacto
    [SerializeField] private float flashTime = 0.1f;     // Segundos que se queda con hitColor tras el impacto

    // Todas las piezas visibles del enemigo (un modelo puede tener varias mallas)
    private Renderer[] renderers;
    private MaterialPropertyBlock flashBlock;
    private EnemyHealth health; // Vida del enemigo (puede estar en este objeto o en un padre)

    void Awake()
    {
        health = GetComponentInParent<EnemyHealth>();

        // Busca las mallas en el enemigo entero (el modelo suele estar en un hijo)
        GameObject enemyRoot = health != null ? health.gameObject : gameObject;
        renderers = enemyRoot.GetComponentsInChildren<Renderer>();

        // El parpadeo tiñe los materiales con un MaterialPropertyBlock: no crea copias de los materiales
        // y, al quitarlo, cada pieza recupera su color y su textura originales
        flashBlock = new MaterialPropertyBlock();
        flashBlock.SetColor("_BaseColor", hitColor); // Materiales URP (Lit, Unlit...)
        flashBlock.SetColor("_Color", hitColor);     // Materiales de modelos importados con otros shaders
    }

    // Unity llama a este método automáticamente cuando otro collider entra en nuestro trigger
    void OnTriggerEnter(Collider other)
    {
        // El collider de la bala está en un hijo (BulletBasic) y el script en el padre (BulletDebug),
        // por eso se busca el componente hacia arriba en la jerarquía
        BulletParent bullet = other.GetComponentInParent<BulletParent>();

        // Si lo que ha entrado no es una bala (suelo, jugador...), lo ignoramos
        if (bullet == null) return;

        OnHit(bullet.gameObject, bullet.Damage);
    }

    // Qué pasa cuando una bala impacta. Es público para poder llamarlo desde otros scripts
    // (por ejemplo, si más adelante se dispara con raycast).
    public void OnHit(GameObject bullet, float damage)
    {
        Debug.Log($"{name} hit by {bullet.name}");

        // La bala desaparece al impactar
        Destroy(bullet);

        // La vida la gestiona EnemyHealth; si muere, destruye el enemigo
        if (health != null) health.TakeDamage(damage);

        if (renderers.Length > 0)
        {
            // Si ya había un parpadeo en curso lo cortamos para que no se solapen
            StopAllCoroutines();
            StartCoroutine(FlashRoutine());
        }
    }

    // Corrutina: tiñe el enemigo de hitColor, espera flashTime segundos y vuelve a sus colores originales
    IEnumerator FlashRoutine()
    {
        SetFlash(true);
        yield return new WaitForSeconds(flashTime);
        SetFlash(false);
    }

    void SetFlash(bool on)
    {
        foreach (Renderer r in renderers)
        {
            if (r != null) r.SetPropertyBlock(on ? flashBlock : null);
        }
    }
}
