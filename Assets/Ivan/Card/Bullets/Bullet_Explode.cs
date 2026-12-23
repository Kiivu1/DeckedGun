using System.Collections.Generic;
using UnityEngine;

public class Bullet_Explode : BulletParent
{

    [Header("Movement")]
    [SerializeField] private float speed = 10f;
    [SerializeField] private float gravityScale = 1f;
    [SerializeField] private LayerMask groundLayers;
    [SerializeField, Min(0.01f)] private float groundCheckRadius = 1f;

    // Current projectile velocity in world space.
    private Vector3 velocity;

    [Header("Explosion")]
    [SerializeField] private float explosionRadius = 100f;

    private bool hasExploded;
    public SoundData sonidoExplosion; // Opcional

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

        // Calculate how far the projectile will travel this frame,
        // accounting for its current velocity and gravity.
        Vector3 displacement = velocity * deltaTime +
            acceleration * (0.5f * deltaTime * deltaTime);

        // A sphere cast can miss surfaces that already overlap the projectile.
        if (Physics.CheckSphere(
                transform.position,
                groundCheckRadius,
                groundLayers,
                QueryTriggerInteraction.Ignore))
        {
            // Use the projectile's current position when it already overlaps a surface.
            HandleImpact(transform.position);
            return;
        }

        float distance = displacement.magnitude;

        // Sweep a sphere along the movement path before moving the projectile.
        // Only check the selected layers and ignore trigger colliders.
        if (distance > 0f && Physics.SphereCast(
                transform.position,
                groundCheckRadius,
                displacement / distance,
                out RaycastHit hit,
                distance,
                groundLayers,
                QueryTriggerInteraction.Ignore))
        {
            // Explode at the point where the projectile touches the surface.
            HandleImpact(hit.point);
            return;
        }

        // Move the projectile when the path is clear.
        transform.position += displacement;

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
        AudioManager.PlayAt(sonidoExplosion, impactPoint);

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