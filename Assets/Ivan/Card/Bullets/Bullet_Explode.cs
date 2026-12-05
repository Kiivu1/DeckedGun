using System.Collections.Generic;
using UnityEngine;

public class Bullet_Explode : BulletParent
{

    [Header("Movement")]
    [SerializeField] private float speed = 10f;
    [SerializeField] private float gravityScale = 1f;

    // Current projectile velocity in world space.
    private Vector3 velocity;

    [Header("Explosion")]
    [SerializeField] private float explosionRadius = 100f;

    private bool hasExploded;

    private void Start()
    {
        // Launch the projectile in its initial forward direction.
        velocity = transform.forward * speed;

        StartCoroutine(DeleteBulletRoutine());
    }

    protected override void MoveBullet()
    {
        // Stop moving once the explosion has started.
        if (hasExploded) return;

        float deltaTime = Time.deltaTime;

        // Calculate acceleration using the project's gravity.
        Vector3 acceleration = Physics.gravity * gravityScale;

        // Move in world space using velocity and gravitational acceleration.
        transform.position +=
            velocity * deltaTime +
            acceleration * (0.5f * deltaTime * deltaTime);

        // Accumulate downward velocity over time.
        velocity += acceleration * deltaTime;

        // Rotate the projectile to follow its current flight direction.
        if (velocity.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(velocity);
        }
    }

    public override void HandleImpact(Vector3 impactPoint)
    {
        // Prevent multiple explosions from the same projectile.
        if (hasExploded) return;

        hasExploded = true;

        // Schedule removal before calling external damage handlers.
        Destroy(gameObject);

        // Include trigger colliders because enemies use trigger hitboxes.
        Collider[] nearbyColliders = Physics.OverlapSphere(
            impactPoint,
            explosionRadius,
            ~0,
            QueryTriggerInteraction.Collide
        );

        HashSet<EnemyHealth> damagedEnemies =
            new HashSet<EnemyHealth>();

        foreach (Collider nearbyCollider in nearbyColliders)
        {
            EnemyHealth enemy =
                nearbyCollider.GetComponentInParent<EnemyHealth>();

            // Skip non-enemies and enemies already damaged.
            if (enemy == null || !damagedEnemies.Add(enemy))
            {
                continue;
            }

            // Apply the projectile's damage once per enemy.
            enemy.TakeDamage(damage);
        }
    }

    private void OnDrawGizmosSelected()
    {
        // Display the explosion radius in the Scene view.
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}