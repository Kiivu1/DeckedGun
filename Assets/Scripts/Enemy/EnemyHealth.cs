using System;
using UnityEngine;

// Vida del enemigo. EnemyHitbox detecta el impacto y llama a TakeDamage.
public class EnemyHealth : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private float maxHealth = 30f;

    [Header("Sonidos (opcional: si están vacíos se usan los del AudioConfig)")]
    [SerializeField] private SoundData hurtSound;
    [SerializeField] private SoundData deathSound;

    private float currentHealth;
    private bool isDead; // Evita morir dos veces si llegan varias balas en el mismo frame

    // Se lanza al morir. Lo usará el gestor de oleadas para contar las bajas
    public event Action<EnemyHealth> OnDeath;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;

    void Awake()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(float amount)
    {
        if (isDead) return;

        currentHealth -= amount;
        Debug.Log($"{name} took {amount} damage ({currentHealth}/{maxHealth})");

        if (currentHealth <= 0f) Die();
        else AudioManager.PlayAt(hurtSound != null ? hurtSound : AudioManager.Sounds.enemyHurt, transform.position);
    }

    void Die()
    {
        isDead = true;
        // Suena desde el AudioManager, así no se corta al destruir el enemigo
        AudioManager.PlayAt(deathSound != null ? deathSound : AudioManager.Sounds.enemyDeath, transform.position);

        // La oleada cuenta la baja ya, aunque el cuerpo tarde un poco en desaparecer
        OnDeath?.Invoke(this);

        // Sin animación de muerte desaparece al momento; con ella, se queda quieto hasta que termina
        EnemyAnimator enemyAnimator = GetComponent<EnemyAnimator>();
        float delay = enemyAnimator != null ? enemyAnimator.DeathDuration : 0f;
        if (delay <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        StopBehaviour();
        enemyAnimator.PlayDeath();
        Destroy(gameObject, delay);
    }

    // Un enemigo muerto no se mueve, no ataca, no recibe balas ni bloquea el paso
    void StopBehaviour()
    {
        foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
        {
            if (behaviour != this && !(behaviour is EnemyAnimator)) behaviour.enabled = false;
        }

        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            col.enabled = false;
        }

        UnityEngine.AI.NavMeshAgent agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null) agent.enabled = false;
    }
}
