using UnityEngine;
using UnityEngine.AI;

// Conecta el comportamiento del enemigo con las animaciones de su modelo.
// Va en la raíz del prefab del enemigo; el Animator puede estar en el modelo (un hijo).
//
// Parámetros que usa del Animator Controller (los que no existan se ignoran):
//  - Speed  (float):   velocidad actual en m/s, para pasar de quieto a andar o correr
//  - Attack (trigger): al golpear al jugador (lo llama EnemyAttack)
//  - Die    (trigger): al morir (lo llama EnemyHealth)
//
// Si el enemigo no tiene Animator (por ejemplo, la cápsula de prueba), no hace nada
// y el enemigo desaparece al morir, como antes.
public class EnemyAnimator : MonoBehaviour
{
    [Tooltip("Si está vacío, se busca en los hijos")]
    [SerializeField] private Animator animator;

    [Tooltip("Segundos que se queda el cuerpo tras morir (lo que dura la animación de muerte)")]
    [SerializeField, Min(0f)] private float deathDuration = 1.5f;

    [Tooltip("Momento de la animación de ataque en el que el golpe llega al jugador (0 = al empezar, 1 = al acabar). " +
             "Lo de antes es la preparación del golpe")]
    [SerializeField, Range(0f, 1f)] private float attackHitMoment = 0.5f;

    [Tooltip("Nombre de la animación de ataque, para saber cuánto dura")]
    [SerializeField] private string attackClipName = "Attack";

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int DieHash = Animator.StringToHash("Die");

    private NavMeshAgent agent;
    private Vector3 lastPosition;
    private bool hasSpeed;
    private bool hasAttack;
    private bool hasDie;

    private float attackClipLength;

    // 0 si no hay Animator o no tiene animación de muerte: entonces el enemigo se destruye al momento
    public float DeathDuration => animator != null && hasDie ? deathDuration : 0f;

    // Segundos desde que empieza la animación de ataque hasta que el golpe llega (0 si no hay animación de ataque)
    public float AttackHitDelay => animator != null && hasAttack ? attackClipLength * attackHitMoment : 0f;

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        agent = GetComponent<NavMeshAgent>();
        lastPosition = transform.position;

        if (animator == null) return;

        // Se comprueba qué parámetros existen para no llenar la consola de avisos
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == SpeedHash) hasSpeed = true;
            else if (parameter.nameHash == AttackHash) hasAttack = true;
            else if (parameter.nameHash == DieHash) hasDie = true;
        }

        if (animator.runtimeAnimatorController != null)
        {
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            {
                if (clip.name == attackClipName) attackClipLength = clip.length;
            }
        }
    }

    void Update()
    {
        if (animator == null || !hasSpeed || Time.deltaTime <= 0f) return;

        // Los enemigos de suelo se mueven con el NavMeshAgent; el volador mueve su transform directamente
        float speed = agent != null && agent.enabled
            ? agent.velocity.magnitude
            : (transform.position - lastPosition).magnitude / Time.deltaTime;

        lastPosition = transform.position;
        animator.SetFloat(SpeedHash, speed);
    }

    public void PlayAttack()
    {
        if (animator != null && hasAttack) animator.SetTrigger(AttackHash);
    }

    public void PlayDeath()
    {
        if (animator == null) return;

        if (hasSpeed) animator.SetFloat(SpeedHash, 0f);
        if (hasDie) animator.SetTrigger(DieHash);
    }
}
