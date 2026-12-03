using UnityEngine;

// Golpea al jugador cuando está a menos de attackRange, como mucho una vez cada attackCooldown.
// Con modelo animado, el daño llega a mitad de la animación de ataque (EnemyAnimator.attackHitMoment):
// primero se ve cómo prepara el golpe, y si el jugador se aleja a tiempo lo esquiva.
// Se usa la distancia y no colisiones: el collider del enemigo es trigger y el jugador usa CharacterController.
public class EnemyAttack : MonoBehaviour
{
    [Header("Attack")]
    [SerializeField] private float damage = 10f;
    [SerializeField] private float attackRange = 2.5f;      // Debe ser mayor que el Stopping Distance del NavMeshAgent (2)
    [SerializeField] private float attackCooldown = 1.2f;   // Segundos entre golpes de ESTE enemigo
    [SerializeField] private float maxFirstAttackDelay = 0.5f; // Retraso aleatorio al entrar en rango, para que no golpeen todos a la vez

    [Tooltip("Metros de más sobre attackRange que se permiten en el momento del impacto. " +
             "Si el jugador se ha alejado más durante la preparación del golpe, lo esquiva")]
    [SerializeField, Min(0f)] private float hitRangeMargin = 0.5f;

    [Header("Sonido (opcional: si está vacío se usa el del AudioConfig)")]
    [SerializeField] private SoundData attackSound;

    private Transform player;
    private PlayerHealth playerHealth;
    private EnemyAnimator enemyAnimator; // Opcional: animación de ataque del modelo
    private float nextAttackTime;
    private bool wasInRange;

    // Golpe en preparación: la animación ya ha empezado y el daño llega en hitTime.
    // Se hace en Update (no con una corrutina) para que, si el enemigo muere y se desactiva este script,
    // el golpe no llegue
    private bool hitPending;
    private float hitTime;

    void Awake()
    {
        enemyAnimator = GetComponent<EnemyAnimator>();

        // Busca al jugador por su tag (el Player.prefab ya tiene el tag "Player")
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerHealth = playerObj.GetComponent<PlayerHealth>();
        }
    }

    void Update()
    {
        if (player == null || playerHealth == null) return;

        // Mientras prepara el golpe no empieza otro
        if (hitPending)
        {
            if (Time.time >= hitTime) LandHit();
            return;
        }

        bool inRange = FlatDistanceToPlayer() <= attackRange;

        // Al entrar en rango, espera un poco antes del primer golpe
        if (inRange && !wasInRange)
        {
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + Random.Range(0f, maxFirstAttackDelay));
        }
        wasInRange = inRange;

        if (inRange && Time.time >= nextAttackTime) StartAttack();
    }

    // Empieza la animación; el daño llega en el momento del impacto de la animación (preparación del golpe).
    // Sin animación de ataque, golpea al momento
    void StartAttack()
    {
        float windup = 0f;
        if (enemyAnimator != null)
        {
            enemyAnimator.PlayAttack();
            windup = enemyAnimator.AttackHitDelay;
        }

        // El siguiente ataque cuenta desde que empieza este, pero nunca antes de que acabe la preparación
        nextAttackTime = Time.time + Mathf.Max(attackCooldown, windup + 0.1f);

        if (windup <= 0f)
        {
            LandHit();
            return;
        }

        hitPending = true;
        hitTime = Time.time + windup;
    }

    // Momento del impacto: suena el zarpazo y, si el jugador sigue cerca, recibe el daño
    void LandHit()
    {
        hitPending = false;
        AudioManager.PlayAt(attackSound != null ? attackSound : AudioManager.Sounds.enemyAttack, transform.position);

        if (FlatDistanceToPlayer() <= attackRange + hitRangeMargin)
        {
            playerHealth.TakeDamage(damage);
        }
    }

    // Distancia en el plano XZ, para que la altura del pivote de cada uno no influya
    float FlatDistanceToPlayer()
    {
        Vector3 offset = player.position - transform.position;
        offset.y = 0f;
        return offset.magnitude;
    }

    // Dibuja el rango de ataque en la vista Scene al seleccionar el enemigo
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
