using UnityEngine;

// Ajustes de control que elige el jugador, guardados en PlayerPrefs (como los volúmenes en GameAudioSettings).
// La sensibilidad multiplica lo que gira la cámara, con el ratón y con el mando: 1 = la del prefab del jugador.
// Hay una para girar a los lados (X) y otra para mirar arriba y abajo (Y):
//     giro.x *= GameControlSettings.SensitivityX;
//     giro.y *= GameControlSettings.SensitivityY;
public static class GameControlSettings
{
    public const float MinSensitivity = 0.2f;
    public const float MaxSensitivity = 3f;
    public const float DefaultSensitivity = 1f;
    public const float SensitivityStep = 0.1f;   // Lo que cambia en el menú cada pulsación del mando o de las flechas

    private const string SensitivityXKey = "Controls.SensitivityX";
    private const string SensitivityYKey = "Controls.SensitivityY";

    public static float SensitivityX { get; private set; } = DefaultSensitivity;
    public static float SensitivityY { get; private set; } = DefaultSensitivity;

    // Cambian y guardan la sensibilidad. Se aplica al momento. Se escribe en disco con GameAudioSettings.Save (PlayerPrefs.Save)
    public static void SetSensitivityX(float value)
    {
        SensitivityX = Clamp(value);
        PlayerPrefs.SetFloat(SensitivityXKey, SensitivityX);
    }

    public static void SetSensitivityY(float value)
    {
        SensitivityY = Clamp(value);
        PlayerPrefs.SetFloat(SensitivityYKey, SensitivityY);
    }

    static float Clamp(float value) => Mathf.Clamp(value, MinSensitivity, MaxSensitivity);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Load()
    {
        SensitivityX = Clamp(PlayerPrefs.GetFloat(SensitivityXKey, DefaultSensitivity));
        SensitivityY = Clamp(PlayerPrefs.GetFloat(SensitivityYKey, DefaultSensitivity));
    }
}
