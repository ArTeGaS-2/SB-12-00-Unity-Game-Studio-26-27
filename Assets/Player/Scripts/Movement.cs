using TMPro;
using UnityEngine;

/// <summary>
/// Moves the player relative to the camera, handles sprint stamina, and smoothly turns the player
/// toward the direction of travel. Put this component on a player with a CharacterController.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class Movement : MonoBehaviour
{
    // The current grab clip and its two blends take less than one second.
    private const double GrabLockTimeout = 1.25;
    private static readonly int GrabStateHash = Animator.StringToHash("Base Layer.grab");
    private static readonly int GrabTriggerHash = Animator.StringToHash("Grab");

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
    private double grabLockDeadline;

    public bool IsRunning { get; private set; }
    public float MoveAmount { get; private set; }
    internal bool IsGrabbing => grabAnimationLocked;
    internal bool GameplayInputBlocked => Time.timeScale == 0f || (inventory != null && inventory.GameplayInputBlocked);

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

    internal void PlayGrabAnimation()
    {
        if (animator == null || !animator.isActiveAndEnabled ||
            animator.runtimeAnimatorController == null || !animator.HasState(0, GrabStateHash))
            return;

        animator.SetTrigger(GrabTriggerHash);
        grabAnimationLocked = true;
        grabAnimationWasActive = false;
        grabLockDeadline = Time.timeAsDouble + GrabLockTimeout;
    }

    private void UpdateGrabAnimationLock()
    {
        if (!grabAnimationLocked)
            return;

        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
        {
            grabAnimationLocked = false;
            return;
        }

        if (Time.timeAsDouble >= grabLockDeadline)
        {
            // The trigger can go unconsumed when the animator stops evaluating.
            animator.ResetTrigger(GrabTriggerHash);
            grabAnimationLocked = false;
            return;
        }

        bool currentIsGrab = animator.GetCurrentAnimatorStateInfo(0).fullPathHash == GrabStateHash;
        bool nextIsGrab = animator.IsInTransition(0) &&
                          animator.GetNextAnimatorStateInfo(0).fullPathHash == GrabStateHash;
        if (currentIsGrab || nextIsGrab)
            grabAnimationWasActive = true;
        else if (grabAnimationWasActive)
            grabAnimationLocked = false;
    }

    private void Move(float horizontal, float vertical, bool sprintHeld)
    {
        // A grab or the backpack blocks input, but the world is still simulating.
        if (grabAnimationLocked || GameplayInputBlocked)
        {
            MoveAmount = 0f;
            IsRunning = false;
            if (Time.timeScale > 0f && (inventory == null || !inventory.MenuInputBlocked))
                MoveWithGravity(Vector3.zero);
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
        if (!sprintHeld) sprintExhausted = false;
        bool wantsSprint = sprintHeld && !sprintExhausted && MoveAmount > 0.1f && stamina > 0f;
        float speed = wantsSprint ? walkSpeed * runMultiplier : walkSpeed;
        MoveWithGravity(move * speed);

        // Ignore gravity and tiny collision corrections when the capsule is pushing against a wall.
        Vector3 actual = controller.velocity;
        actual.y = 0f;
        if (actual.sqrMagnitude < 0.01f) MoveAmount = 0f;
        IsRunning = wantsSprint && MoveAmount > 0f;
        stamina = Mathf.Clamp(stamina + (IsRunning ? -20f : 10f) * Time.deltaTime, 0f, maxStamina);
        if (IsRunning && stamina <= 0f) sprintExhausted = true;

        // Update the optional debug/status label.
        if (txtObj != null)
            txtObj.text = $"is Running? = {IsRunning}, Stamina = {stamina}";
    }

    private void MoveWithGravity(Vector3 horizontalVelocity)
    {
        if (controller.isGrounded && verticalSpeed < 0f)
            verticalSpeed = -2f;
        verticalSpeed += Physics.gravity.y * Time.deltaTime;
        controller.Move((horizontalVelocity + Vector3.up * verticalSpeed) * Time.deltaTime);
    }
}
