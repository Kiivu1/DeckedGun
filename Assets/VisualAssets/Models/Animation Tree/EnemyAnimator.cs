using UnityEngine;
using UnityEngine.AI;

public class EnemyAnimator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private EnemyAttack attacker;
    [SerializeField] private EnemyChase chaser;
    [SerializeField] private NavMeshAgent agent;

    [Header("Parameters")]
    public bool hasAttack;
    public bool hasWalk;
    [SerializeField] private float walkSpeedThreshold = 0.1f;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (attacker == null) attacker = GetComponent<EnemyAttack>();
        if (chaser == null) chaser = GetComponent<EnemyChase>();
        if (agent == null && chaser != null) agent = chaser.GetComponent<NavMeshAgent>();
        if (agent == null) agent = GetComponent<NavMeshAgent>();
    }

    public void Update()
    {
        if (animator == null) return;

        if (hasAttack && attacker != null)
        {
            animator.SetBool("isAttack", attacker.wasInRange); // or make wasInRange public/property
        }

        if (hasWalk)
        {
            bool isWalking = agent != null
                && agent.isOnNavMesh // Al salir de una trampilla el agente está apagado
                && !agent.isStopped
                && agent.velocity.sqrMagnitude > walkSpeedThreshold * walkSpeedThreshold;

            animator.SetBool("isWalking", isWalking);
        }
    }
}