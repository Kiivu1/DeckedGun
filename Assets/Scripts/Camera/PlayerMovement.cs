using UnityEngine;
using UnityEngine.InputSystem;


[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    public float velocity = 5f;
    public float sprintMultiplier = 2f;
    public float jumpForce = 1f;
    public float gravity = -15f;

    public InputAction moveAction;
    public InputAction sprintAction;
    public InputAction jumpAction;

    [Header("Sounds")]
    public float stepDistance = 2.2f;           // Metres walked between footsteps (sprinting makes them faster)
    public float minAirTimeForLanding = 0.25f;  // Shorter falls (small bumps, slopes) do not play the landing sound

    private CharacterController controller;
    private float verticalVelocity;
    private float stepProgress;
    private float airTime;
    private bool wasGrounded = true;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        moveAction.Enable();
        sprintAction.Enable();
        jumpAction.Enable();
    }

    private void OnDisable()
    {
        moveAction.Disable();
        sprintAction.Disable();
        jumpAction.Disable();
    }

    void Update()
    {

        Vector2 input = moveAction.ReadValue<Vector2>();

        float currentVelocity = velocity;
        if (sprintAction.IsPressed())
        {
            currentVelocity *= sprintMultiplier; // Double the speed when sprinting
        }

        Vector3 move = (transform.right * input.x + transform.forward * input.y) * currentVelocity;

        if (controller.isGrounded && verticalVelocity < 0)
        {
            verticalVelocity = -2f; // Small negative value to keep the player grounded
        }
        if (controller.isGrounded && jumpAction.WasPressedThisFrame())
        {
            verticalVelocity = Mathf.Sqrt(jumpForce * -2f * gravity);
            AudioManager.Play(AudioManager.Sounds.playerJump);
        }

        verticalVelocity += gravity * Time.deltaTime;
        move.y = verticalVelocity;

        controller.Move(move * Time.deltaTime);

        UpdateMovementSounds();
    }

    // Footsteps while walking on the ground and a sound when landing after a jump or fall
    void UpdateMovementSounds()
    {
        bool grounded = controller.isGrounded;

        if (!grounded)
        {
            airTime += Time.deltaTime;
            wasGrounded = false;
            return;
        }

        if (!wasGrounded && airTime >= minAirTimeForLanding)
        {
            AudioManager.Play(AudioManager.Sounds.playerLand);
            stepProgress = 0f;
        }
        airTime = 0f;
        wasGrounded = true;

        // Real horizontal speed (0 when walking into a wall)
        Vector3 horizontalVelocity = controller.velocity;
        horizontalVelocity.y = 0f;
        float speed = horizontalVelocity.magnitude;

        if (speed < 0.1f)
        {
            // When standing still, the first step comes soon after starting to move
            stepProgress = stepDistance * 0.6f;
            return;
        }

        stepProgress += speed * Time.deltaTime;
        if (stepProgress >= stepDistance)
        {
            stepProgress = 0f;
            AudioManager.Play(AudioManager.Sounds.playerFootstep);
        }
    }
}