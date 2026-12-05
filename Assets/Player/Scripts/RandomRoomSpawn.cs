using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed class RandomRoomSpawn : MonoBehaviour
{
    [SerializeField] private Transform[] roomStarts;

    private void Awake()
    {
        if (roomStarts == null || roomStarts.Length == 0)
            return;

        Transform start = roomStarts[Random.Range(0, roomStarts.Length)];
        if (start == null) return;
        var controller = GetComponent<CharacterController>();
        controller.enabled = false;
        // Точки мапи задані для Player зі scale 1. Зберігаємо висоту підошви.
        float extraHeight = (controller.height * 0.5f - controller.center.y) * (transform.lossyScale.y - 1f);
        transform.SetPositionAndRotation(start.position + Vector3.up * extraHeight, start.rotation);
        controller.enabled = true;
    }
}
