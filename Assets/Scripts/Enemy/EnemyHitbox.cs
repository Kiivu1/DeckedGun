using System.Collections;
using UnityEngine;

// Detects projectile collisions and shows damage feedback.
public class EnemyHitbox : MonoBehaviour
{
    [Header("Feedback")]
    [SerializeField] private Color hitColor = Color.red;
    [SerializeField] private float flashTime = 0.1f;

    private Material hitMaterial;
    private Color baseColor;
    private string colorProperty;
    private EnemyHealth health;
    private Coroutine flashCoroutine;

    void Awake()
    {
        // Find the enemy health component.
        health = GetComponentInParent<EnemyHealth>();

        // Find the enemy renderer.
        Renderer rend = health != null
            ? health.GetComponentInChildren<Renderer>()
            : GetComponentInChildren<Renderer>();

        // Store the material and its original color.
        if (rend != null && rend.sharedMaterial != null)
        {
            hitMaterial = rend.material;
            // Los shaders nuevos no usan _Color: se busca la propiedad que tenga este material
            colorProperty = hitMaterial.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
            if (hitMaterial.HasProperty(colorProperty)) baseColor = hitMaterial.GetColor(colorProperty);
            else
            {
                Destroy(hitMaterial);
                hitMaterial = null;
            }
        }
    }

    void OnEnable()
    {
        // Subscribe to the damage event.
        if (health != null)
            health.OnDamaged += Flash;
    }

    void OnDisable()
    {
        // Unsubscribe from the damage event.
        if (health != null)
            health.OnDamaged -= Flash;

        // Stop the current flash.
        if (flashCoroutine != null)
            StopCoroutine(flashCoroutine);

        flashCoroutine = null;

        // Restore the original color.
        if (hitMaterial != null)
            hitMaterial.SetColor(colorProperty, baseColor);
    }

    void OnDestroy()
    {
        // Release the material created in Awake.
        if (hitMaterial != null)
            Destroy(hitMaterial);
    }

    void OnTriggerEnter(Collider other)
    {
        // Find the bullet component.
        BulletParent bullet = other.GetComponentInParent<BulletParent>();

        // Ignore objects that are not bullets.
        if (bullet == null) return;

        // Handle explosive bullets.
        if (bullet is Bullet_Explode explosiveBullet)
        {
            explosiveBullet.HandleImpact(bullet.transform.position);
            return;
        }

        // Handle boomerang bullets.
        if (bullet is Bullet_Boomerang boomerang)
        {
            boomerang.HitEnemy(health);
            return;
        }

        // Handle normal bullets.
        OnHit(bullet.gameObject, bullet.Damage);
    }

    public void OnHit(GameObject bullet, float damage)
    {
        Debug.Log($"{name} hit by {bullet.name}");

        // Destroy the bullet after impact.
        Destroy(bullet);

        // Apply damage to the enemy.
        if (health != null)
            health.TakeDamage(damage);
    }

    private void Flash()
    {
        if (hitMaterial == null) return;

        // Stop the previous flash if it is still running.
        if (flashCoroutine != null)
            StopCoroutine(flashCoroutine);

        // Start a new flash.
        flashCoroutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        // Change the enemy color.
        hitMaterial.SetColor(colorProperty, hitColor);

        // Wait for the flash duration.
        yield return new WaitForSeconds(flashTime);

        // Restore the original color.
        hitMaterial.SetColor(colorProperty, baseColor);

        flashCoroutine = null;
    }
}