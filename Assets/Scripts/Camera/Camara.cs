using UnityEngine;
using UnityEngine.InputSystem;

public class Camara : MonoBehaviour
{
    [Tooltip("Sensibilidad del ratón")]
    public float sensitivity = 0.1f;

    [Tooltip("Velocidad de giro con el stick derecho del mando, en grados por segundo")]
    public float gamepadSpeed = 180f;

    public Transform playerBody;

    private float xRotation = 0f;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // Update is called once per frame
    void Update()
    {
        // Controles en Assets/InputSystem_Actions.inputactions (acción Player/Look)
        Vector2 look = GameInput.Look.ReadValue<Vector2>();

        // El ratón da cuánto se ha movido en este frame; el stick del mando, hacia dónde se inclina (-1 a 1),
        // así que se convierte en grados por segundo para que no dependa de los FPS
        bool fromGamepad = GameInput.Look.activeControl?.device is Gamepad;
        Vector2 turn = fromGamepad ? look * gamepadSpeed * Time.deltaTime : look * sensitivity;
        // Las que elige el jugador en el menú de ajustes: X para girar a los lados, Y para mirar arriba y abajo
        turn.x *= GameControlSettings.SensitivityX;
        turn.y *= GameControlSettings.SensitivityY;

        xRotation -= turn.y;

        xRotation = Mathf.Clamp(xRotation, -90, 90);

        transform.localRotation = Quaternion.Euler(xRotation, 0, 0);

        playerBody.Rotate(Vector3.up * turn.x);
    }
}
