using TMPro;
using UnityEngine;

/// <summary>
/// Moves the player relative to the camera, handles sprint stamina, and smoothly turns the player
/// toward the direction of travel. Put this component on a player with a CharacterController.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class Movement : MonoBehaviour
{
    // Optional UI and gameplay references. The camera is found automatically if left unassigned.
    [SerializeField] private TextMeshProUGUI txtObj;
    [SerializeField] private InventoryUI inventory;
    [SerializeField] private Transform movementCamera;

    // Movement tuning. Turn Speed is measured in degrees per second.
    [Header("Movement")]
    public float walkSpeed = 5f;
    public float runMultiplier = 2f;
    [SerializeField] private float turnSpeed = 540f;
    public float maxStamina = 100f;
    public float stamina;

    private CharacterController controller;
    private float verticalSpeed;
    private bool sprintExhausted;
    private Animator animator;
    private bool grabAnimationLocked;
    private bool grabAnimationWasActive;
    private static readonly int GrabStateHash = Animator.StringToHash("grab");

    public bool IsRunning { get; private set; }
    public float MoveAmount { get; private set; }

    private void Start()
    {
        // Cache the controller and find the camera used to orient movement input.
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        if (movementCamera == null)
        {
            Camera childCamera = GetComponentInChildren<Camera>();
            movementCamera = childCamera != null ? childCamera.transform : Camera.main?.transform;
        }
        stamina = maxStamina;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update()
    {
        UpdateGrabAnimationLock();
        Move(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"), Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
    }

    public void LockForGrabAnimation()
    {
        if (animator == null || animator.runtimeAnimatorController == null || !animator.HasState(0, GrabStateHash))
            return;

        grabAnimationLocked = true;
        grabAnimationWasActive = false;
    }

    private void UpdateGrabAnimationLock()
    {
        if (!grabAnimationLocked)
            return;

        if (animator == null || !animator.isActiveAndEnabled)
        {
            grabAnimationLocked = false;
            return;
        }

        bool currentIsGrab = animator.GetCurrentAnimatorStateInfo(0).shortNameHash == GrabStateHash;
        bool nextIsGrab = animator.IsInTransition(0) &&
                          animator.GetNextAnimatorStateInfo(0).shortNameHash == GrabStateHash;
        if (currentIsGrab || nextIsGrab)
            grabAnimationWasActive = true;
        else if (grabAnimationWasActive)
            grabAnimationLocked = false;
    }

    private void Move(float horizontal, float vertical, bool sprintHeld)
    {
        // Stop gameplay movement while paused or while the inventory blocks input.
        if (grabAnimationLocked || Time.timeScale == 0f || (inventory != null && inventory.GameplayInputBlocked))
        {
            MoveAmount = 0f;
            IsRunning = false;
            return;
        }

        // Convert horizontal and vertical input into directions on the camera's ground plane.
        Vector3 move;
        if (movementCamera != null)
        {
            // Use the camera's ground-plane right and screen-up directions for camera-relative controls.
            Vector3 cameraRight = Vector3.ProjectOnPlane(movementCamera.right, Vector3.up).normalized;
            Vector3 cameraForward = Vector3.ProjectOnPlane(movementCamera.up, Vector3.up).normalized;
            move = cameraRight * horizontal + cameraForward * vertical;
        }
        else
        {
            move = new Vector3(horizontal, 0f, vertical);
        }
        move = Vector3.ClampMagnitude(move, 1f);
        MoveAmount = move.magnitude;
        if (MoveAmount > 0.01f)
        {
            // Face the movement direction gradually instead of snapping to it.
            Quaternion targetRotation = Quaternion.LookRotation(move);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
        }
        // Drain stamina while sprinting; recover it while walking or standing still.
        UpdateStamina(sprintHeld, Time.deltaTime);

        float speed = IsRunning ? walkSpeed * runMultiplier : walkSpeed;
        if (controller.isGrounded && verticalSpeed < 0f)
            verticalSpeed = -2f;
        verticalSpeed += Physics.gravity.y * Time.deltaTime;
        controller.Move((move * speed + Vector3.up * verticalSpeed) * Time.deltaTime);

        // Update the optional debug/status label.
        if (txtObj != null)
            txtObj.text = $"is Running? = {IsRunning}, Stamina = {stamina}";
    }

    private void UpdateStamina(bool sprintHeld, float deltaTime)
    {
        if (!sprintHeld) sprintExhausted = false;
        IsRunning = sprintHeld && !sprintExhausted && MoveAmount > 0.1f && stamina > 0f;
        stamina = Mathf.Clamp(stamina + (IsRunning ? -20f : 10f) * deltaTime, 0f, maxStamina);
        if (IsRunning && stamina <= 0f) sprintExhausted = true;
    }
}
