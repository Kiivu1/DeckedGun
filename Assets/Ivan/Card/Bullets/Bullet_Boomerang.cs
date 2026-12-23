using UnityEngine;
using System.Collections.Generic;

public class Bullet_Boomerang : BulletParent
{
    [Header("Outbound")]
    [SerializeField, Min(0.01f)] private float outboundDistance = 12f;
    [SerializeField, Min(0.01f)] private float outboundDuration = 0.6f;

    [Header("Return")]
    [SerializeField, Min(0.01f)] private float returnSpeed = 24f;
    [SerializeField, Min(0.01f)] private float catchDistance = 0.25f;

    [Header("Piercing")]
    [SerializeField] private int pierceCount = 3;

    [Header("Model")]
    [SerializeField] private float spedSpin = 720f;
    [SerializeField] private Transform modelSpinTransform;
    private Vector3 spinAxis = Vector3.up;


    private Transform returnTarget;
    private CardInst firingCard;
    private Vector3 outboundDirection;
    private float outboundElapsed;
    private int totalHits;
    private bool isReturning;
    // Indicates whether the player has recovered the boomerang.
    private bool isCaught = false;

    private readonly HashSet<EnemyHealth> enemiesHit = new HashSet<EnemyHealth>();

    public void HitEnemy(EnemyHealth enemy)
    {
        // Count each enemy once per leg, even if it has several hitboxes.
        if (enemy == null || totalHits > pierceCount || !enemiesHit.Add(enemy))
        {
            return;
        }

        totalHits++;
        enemy.TakeDamage(Damage);

        // Keep counting hits across both legs of the flight.
        if (totalHits > pierceCount)
        {
            BeginReturn();
        }
    }

    public void Initialize(Transform target, CardInst card)
    {
        returnTarget = target;
        firingCard = card;
        outboundDirection = transform.forward;
    }

   protected override void MoveBullet()
    {
        // Stop moving if the boomerang has already been caught.
        if (isCaught) return;

        // Destroy the projectile if the return target no longer exists.
        if (returnTarget == null)
        {
            Destroy(gameObject);
            return;
        }

        float remainingTime = Time.deltaTime;

        // Outbound phase.
        if (!isReturning)
        {
            float stepTime = Mathf.Min(
                remainingTime, outboundDuration - outboundElapsed);

            float outboundSpeed = outboundDistance / outboundDuration;

            // Move the boomerang forward.
            transform.position += outboundDirection * outboundSpeed * stepTime;

            outboundElapsed += stepTime;
            remainingTime -= stepTime;

            // Start returning when the outbound duration ends.
            if (outboundElapsed >= outboundDuration)
            {
                BeginReturn();
            }

            if (!isReturning || remainingTime <= 0f) return;
        }

        // Return phase.
        Vector3 targetPosition = returnTarget.position;
        Vector3 toTarget = targetPosition - transform.position;

        // Move the boomerang towards the player.
        if (toTarget.sqrMagnitude > catchDistance * catchDistance)
        {
            transform.rotation = Quaternion.LookRotation(toTarget);

            transform.position = Vector3.MoveTowards(
                transform.position,
                targetPosition,
                returnSpeed * remainingTime
            );
        }

        SpinBullet(remainingTime);

        // Recover the boomerang when it reaches the player.
        if ((targetPosition - transform.position).sqrMagnitude
            <= catchDistance * catchDistance)
        {
            CatchBoomerang();
        }
    }

    private void CatchBoomerang()
    {
        // Prevent recovering the same projectile twice.
        if (isCaught) return;

        isCaught = true;

        // Restore the original weapon's ammunition.
        if (firingCard != null)
            firingCard.currAmmo = 1;

        // Remove the recovered projectile from the scene.
        Destroy(gameObject);
    }
    
    public override void HandleImpact(Vector3 impactPoint)
{
    // Return to the player instead of being destroyed on impact.
    BeginReturn();
}

    private void BeginReturn()
    {
        // Do nothing if the boomerang is already returning.
        if (isReturning) return;

        // Start the return phase.
        isReturning = true;

        // Allow enemies to be hit again during the return.
        enemiesHit.Clear();
    }

    private void SpinBullet(float dt){
        if(modelSpinTransform == null || dt <= 0f){  return;}
        modelSpinTransform.Rotate(spinAxis, spedSpin*dt, Space.Self);
    }
}