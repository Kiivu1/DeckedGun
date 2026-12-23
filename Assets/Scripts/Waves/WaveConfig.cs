using System;
using System.Collections.Generic;
using UnityEngine;

// Configuración de las oleadas. Se crea con: clic derecho ▸ Create ▸ DeckedGun ▸ Wave Config.
// Entre oleadas crecen el total de enemigos y cuántos puede haber vivos a la vez; el resto de valores es igual en todas.
[CreateAssetMenu(fileName = "WaveConfig", menuName = "DeckedGun/Wave Config")]
public class WaveConfig : ScriptableObject
{
    // Otro tipo de enemigo que se mezcla con el principal en las oleadas
    [Serializable]
    public class ExtraEnemy
    {
        public GameObject prefab;                   // Debe tener EnemyHealth
        [Min(0f)] public float weight = 0.5f;       // Probabilidad relativa al enemigo principal (que vale 1). 0.5 = la mitad de a menudo
        [Min(1)] public int fromWave = 1;           // Oleada a partir de la que empieza a salir
        [Min(0f)] public float spawnHeight = 0f;    // Altura sobre el suelo a la que aparece (para los voladores)
    }

    [Header("Enemigos")]
    public GameObject enemyPrefab;                  // Enemigo principal. Debe tener EnemyHealth
    public List<ExtraEnemy> extraEnemies = new List<ExtraEnemy>(); // Otros tipos que se mezclan con el principal

    [Header("Total de enemigos (crece en cada oleada)")]
    [Min(0)] public int firstWaveEnemies = 5;      // Total de la oleada 1
    [Min(0)] public int enemiesPerWave = 3;         // Enemigos extra en cada oleada
    [Min(0)] public int maxTotalEnemies = 0;        // Tope del total (0 = sin tope)

    [Header("Vivos a la vez (crece en cada oleada)")]
    public int[] maxAlivePerWave = { 3, 5, 9, 12, 15, 18 }; // El primero es el de la oleada 1, el segundo el de la 2...
    [Min(1)] public int maxAlive = 20;              // El de las oleadas que no están en la lista. También es el tope de las demás

    [Header("Tandas (iguales en todas las oleadas)")]
    [Min(0f)] public float timeBetweenBatches = 5f; // Cada cuántos segundos sale una tanda, que repone hasta el máximo de vivos
    [Min(0.05f)] public float spawnInterval = 0.5f; // Segundos entre los enemigos de una misma tanda, para que no salgan todos de golpe

    [Header("Tiempos")]
    [Min(0f)] public float timeBeforeFirstWave = 2f;
    [Min(0f)] public float timeBetweenWaves = 5f;

    // Total de enemigos de la oleada waveNumber (empieza en 1)
    public int GetTotalEnemies(int waveNumber)
    {
        return ComputeTotalEnemies(firstWaveEnemies, enemiesPerWave, maxTotalEnemies, waveNumber);
    }

    // Máximo de enemigos vivos a la vez en la oleada waveNumber (empieza en 1)
    public int GetMaxAlive(int waveNumber)
    {
        int i = Mathf.Max(1, waveNumber) - 1;
        if (maxAlivePerWave == null || i >= maxAlivePerWave.Length) return maxAlive;
        return Mathf.Clamp(maxAlivePerWave[i], 1, maxAlive);
    }

    // Elige qué enemigo sale ahora en la oleada waveNumber. El principal pesa 1 y cada extra su weight,
    // así que con un extra de weight 0.5 sale 1 volador de cada 3 enemigos, más o menos.
    // Devuelve null si toca el enemigo principal, o el ExtraEnemy elegido.
    public ExtraEnemy PickEnemy(int waveNumber, System.Random random)
    {
        float total = 1f;
        foreach (ExtraEnemy extra in extraEnemies)
        {
            if (IsAvailable(extra, waveNumber)) total += extra.weight;
        }

        // Número al azar entre 0 y total: si cae en el primer tramo (0-1) es el principal
        float roll = (float)random.NextDouble() * total;
        if (roll < 1f) return null;

        roll -= 1f;
        foreach (ExtraEnemy extra in extraEnemies)
        {
            if (!IsAvailable(extra, waveNumber)) continue;
            if (roll < extra.weight) return extra;
            roll -= extra.weight;
        }

        return null; // Por redondeos, en el peor caso sale el principal
    }

    static bool IsAvailable(ExtraEnemy extra, int waveNumber)
    {
        return extra != null && extra.prefab != null && extra.weight > 0f && waveNumber >= extra.fromWave;
    }

    // La fórmula, separada para poder probarla sin crear el asset
    public static int ComputeTotalEnemies(int firstWave, int perWave, int maxTotal, int waveNumber)
    {
        if (waveNumber < 1) waveNumber = 1;

        int total = firstWave + perWave * (waveNumber - 1);
        if (maxTotal > 0) total = Mathf.Min(total, maxTotal);
        return total;
    }
}
