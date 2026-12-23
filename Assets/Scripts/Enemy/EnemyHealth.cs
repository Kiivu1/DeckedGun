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
    private float vecesVida = 1f;

    // Se lanza al morir. Lo usará el gestor de oleadas para contar las bajas
    public event Action<EnemyHealth> OnDeath;

    // Event triggered when the enemy takes damage.
    public event Action OnDamaged;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;

    void Awake()
    {
        currentHealth = maxHealth;
    }

    // Más vida para los mapas avanzados. La llama EntradasEnemigos al salir el enemigo
    public void MultiplicarVida(float veces)
    {
        float cambio = veces / vecesVida; // Si ya se había llamado, no se acumula
        vecesVida = veces;
        maxHealth *= cambio;
        currentHealth *= cambio;
    }

    public void TakeDamage(float amount)
    {

        // Notify the hitbox when the enemy loses health.
        if (amount > 0f)
        {
            OnDamaged?.Invoke();
        }
        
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
        OnDeath?.Invoke(this);
        Destroy(gameObject);
    }
}
