using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Follows the player from a top-down view, rotates around the player with Q and E,
/// and adjusts for walls between the player and camera.
/// Put this component on a Camera that is a child of the player. The player needs a CharacterController.
/// </summary>
[RequireComponent(typeof(Camera))]
public sealed class TopDownCamera : MonoBehaviour
{
    // Small gap to keep the camera's near clip plane clear of walls.
    private const float ClipMargin = 0.12f;

    // Camera turn step (0 to 90 degrees) and time used to smooth each turn.
    [Range(0f, 90f)]
    [SerializeField] private float turnAngle = 90f;
    [Min(0.01f)]
    [SerializeField] private float turnSmoothTime = 0.2f;

    private Transform player;
    private Movement movement;
    private Camera view;
    private Vector3 offset;
    private Quaternion viewRotation;
    private Vector3 startingOffset;
    private Quaternion startingRotation;
    private float targetTurnAngle;
    private float currentTurnAngle;
    private float turnVelocity;
    private float defaultNearPlane;
    private float playerClearance;
    private float headHeight;
    private RaycastHit[] hits = new RaycastHit[8];
    private readonly List<Renderer> closeObstructions = new List<Renderer>();
    private readonly List<Renderer> hiddenByCamera = new List<Renderer>();

    private void Awake()
    {
        // Cache the player and camera, and remember the camera's starting offset and angle.
        player = transform.parent;
        movement = player.GetComponent<Movement>();
        view = GetComponent<Camera>();
        // Save the camera prefab offset so each turn is calculated from the original view.
        startingOffset = transform.localPosition;
        startingRotation = transform.localRotation;
        offset = startingOffset;
        viewRotation = startingRotation;
        defaultNearPlane = view.nearClipPlane;
        // Use the player's capsule size to avoid clipping the camera through the player.
        var controller = player.GetComponent<CharacterController>();
        headHeight = (controller.center.y + controller.height * 0.5f) * player.lossyScale.y;
        playerClearance = (controller.height * 0.5f + controller.radius) * player.lossyScale.y;
        FollowPlayer();
    }

    private static readonly Func<KeyCode, bool> KeyDown = Input.GetKeyDown;

    private void LateUpdate() => UpdateView(KeyDown);

    private void UpdateView(Func<KeyCode, bool> keyDown)
    {
        // Q and E add a turn step relative to the camera's current target angle.
        bool inputBlocked = movement != null ? movement.GameplayInputBlocked : Time.timeScale == 0f;
        if (!inputBlocked)
        {
            if (keyDown(KeyCode.Q))
                targetTurnAngle += turnAngle;
            else if (keyDown(KeyCode.E))
                targetTurnAngle -= turnAngle;
        }

        // Smoothly rotate both the camera position and view around the player's vertical axis.
        if (Time.deltaTime > 0f)
        {
            currentTurnAngle = Mathf.SmoothDampAngle(
                currentTurnAngle, targetTurnAngle, ref turnVelocity, turnSmoothTime);
        }
        Quaternion turn = Quaternion.AngleAxis(currentTurnAngle, Vector3.up);
        offset = turn * startingOffset;
        viewRotation = turn * startingRotation;

        FollowPlayer();
    }

    private void FollowPlayer()
    {
        // Keep the camera at its rotated offset from the player.
        Vector3 focus = player.position;
        transform.SetPositionAndRotation(focus + offset, viewRotation);

        // Raycast from player to camera to find walls or other obstructions in between.
        float distance = offset.magnitude;
        float nearPlane = defaultNearPlane;
        closeObstructions.Clear();
        int count;
        while ((count = Physics.RaycastNonAlloc(focus, offset, hits, distance,
                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == hits.Length)
            Array.Resize(ref hits, hits.Length * 2);

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.transform.IsChildOf(player) || hit.collider.GetComponentInParent<WorldPickup>() != null)
                continue;

            // Move the near clipping plane forward to reduce wall clipping artifacts.
            nearPlane = Mathf.Max(nearPlane, distance - hit.distance + ClipMargin);
            // Hide nearby wall sections that could block the view of the player.
            if (hit.distance < playerClearance + ClipMargin && hit.collider.TryGetComponent(out Renderer mesh))
                closeObstructions.Add(mesh);
        }

        // Над дверима перемичка може закривати голову, оминаючи основний промінь.
        Vector3 head = focus + Vector3.up * headHeight;
        if (Physics.Raycast(head, transform.position - head, out var lintel, playerClearance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !lintel.transform.IsChildOf(player) && !lintel.collider.GetComponentInParent<WorldPickup>()
            && lintel.collider.TryGetComponent(out Renderer obstruction))
            closeObstructions.Add(obstruction);

        UpdateHiddenRenderers();
        nearPlane = Mathf.Clamp(nearPlane, defaultNearPlane, Mathf.Max(defaultNearPlane, distance - playerClearance));
        if (!Mathf.Approximately(view.nearClipPlane, nearPlane))
            view.nearClipPlane = nearPlane;
    }

    private void UpdateHiddenRenderers()
    {
        // Restore objects that are no longer close, then hide newly detected obstructions.
        for (int i = hiddenByCamera.Count - 1; i >= 0; i--)
        {
            Renderer mesh = hiddenByCamera[i];
            if (mesh != null && closeObstructions.Contains(mesh)) continue;
            if (mesh != null) mesh.forceRenderingOff = false;
            hiddenByCamera.RemoveAt(i);
        }
        foreach (Renderer mesh in closeObstructions)
        {
            if (mesh.forceRenderingOff) continue;
            mesh.forceRenderingOff = true;
            hiddenByCamera.Add(mesh);
        }
    }

    private void OnDisable()
    {
        // Restore hidden objects and the camera's original near clipping distance.
        closeObstructions.Clear();
        UpdateHiddenRenderers();
        if (view != null) view.nearClipPlane = defaultNearPlane;
    }
}
