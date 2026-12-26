using System;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PlayerPickup : MonoBehaviour
{
    [SerializeField] private InventoryUI inventory;
    [SerializeField, Min(0f)] private float pickupDistance = 4.5f;
    [SerializeField, Range(1f, 180f)] private float pickupAngle = 70f;

    private Collider[] nearby = new Collider[16];
    private RaycastHit[] visibilityHits = new RaycastHit[8];

    private Movement movement;

    public int CollectedSupplies { get; private set; }

    private void Awake()
    {
        movement = GetComponent<Movement>();
    }

    private void LateUpdate()
    {
        if (inventory == null) return;
        bool pickupBlocked = inventory.GameplayInputBlocked || (movement != null && movement.IsGrabbing);
        WorldPickup target = pickupBlocked ? null : FindPickup();
        if (target != null && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame &&
            target.TryCollect(inventory))
        {
            CollectedSupplies++;
            if (movement != null) movement.PlayGrabAnimation();
            target = null;
        }

        inventory.ShowAimedPickup(target);
    }

    private WorldPickup FindPickup()
    {
        Vector3 origin = transform.position;
        int count;
        while ((count = Physics.OverlapSphereNonAlloc(origin, pickupDistance, nearby,
                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)) == nearby.Length)
            Array.Resize(ref nearby, nearby.Length * 2);

        WorldPickup nearest = null;
        float nearestDistance = float.PositiveInfinity;
        float reachSquared = pickupDistance * pickupDistance;
        float minCosine = Mathf.Cos(pickupAngle * 0.5f * Mathf.Deg2Rad);
        Vector3 eye = origin + Vector3.up * 0.75f;
        for (int i = 0; i < count; i++)
        {
            WorldPickup item = nearby[i].GetComponentInParent<WorldPickup>();
            if (item == null || !item.isActiveAndEnabled || item.Icon == null)
                continue;

            Vector3 center = nearby[i].bounds.center;
            Vector3 direction = center - origin;
            float squaredDistance = direction.sqrMagnitude;
            if (squaredDistance > reachSquared || squaredDistance >= nearestDistance)
                continue;

            direction.y = 0f;
            if (Vector3.Dot(transform.forward, direction) + 0.00001f < minCosine * direction.magnitude)
                continue;
            if (!CanSeePickup(eye, center, item))
                continue;

            nearest = item;
            nearestDistance = squaredDistance;
        }
        return nearest;
    }

    private bool CanSeePickup(Vector3 eye, Vector3 center, WorldPickup item)
    {
        if (!Physics.Linecast(eye, center, out RaycastHit first,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return true;

        if (first.collider != item.PickupSupport)
            return first.collider.GetComponentInParent<WorldPickup>() == item;

        // The shelf's movement collider encloses the product. Other obstacles still block pickup.
        Vector3 direction = center - eye;
        int count;
        while ((count = Physics.RaycastNonAlloc(eye, direction, visibilityHits, direction.magnitude,
                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == visibilityHits.Length)
            Array.Resize(ref visibilityHits, visibilityHits.Length * 2);

        Collider nearest = null;
        float distance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = visibilityHits[i];
            if (hit.collider == item.PickupSupport || hit.distance >= distance) continue;
            nearest = hit.collider;
            distance = hit.distance;
        }
        return nearest == null || nearest.GetComponentInParent<WorldPickup>() == item;
    }
}
