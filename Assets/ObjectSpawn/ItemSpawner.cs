using System.Collections.Generic;
using UnityEngine;

public class ItemSpawner : MonoBehaviour
{
    public Transform[] spawnPoints;
    [Range(0, 100)] public int spawnChance = 70;
    [Min(0.01f)] public float itemScale = 3f;

    private static bool IsHouseMarker(Transform point)
    {
        if (point == null) return false;

        string marker = point.name;
        return marker.StartsWith("Spawn_Bedroom_")
            || marker.StartsWith("Spawn_Bathroom_")
            || marker.StartsWith("Spawn_Kitchen")
            || marker.StartsWith("Spawn_LivingRoom")
            || marker.StartsWith("Spawn_Living_")
            || marker == "Spawn_Center_Armchair";
    }

    void Start()
    {
        GameObject[] items = Resources.LoadAll<GameObject>("Shelter20");

        if (items.Length == 0)
        {
            Debug.LogError("ItemSpawner: No models in Assets/Resources/Shelter20.", this);
            return;
        }

        var points = new HashSet<Transform>();
        // MainMap keeps house, store and outdoor markers in one group.
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            foreach (Transform point in spawnPoints)
            {
                if (IsHouseMarker(point))
                    points.Add(point);
            }
        }
        else if (transform.parent != null)
        {
            foreach (Transform marker in transform.parent)
            {
                if (IsHouseMarker(marker))
                    points.Add(marker);
            }
        }

        if (points.Count == 0)
        {
            Debug.LogWarning("ItemSpawner: No house markers found. Check Spawn Points or the 08 Spawns group.", this);
            return;
        }

        int spawned = 0;
        foreach (Transform point in points)
        {
            if (Random.Range(0, 100) >= spawnChance)
                continue;

            GameObject item = items[Random.Range(0, items.Length)];
            GameObject instance = Instantiate(item, point.position, point.rotation);
            instance.transform.localScale *= itemScale;
            spawned++;
        }

        Debug.Log($"ItemSpawner: Spawned {spawned} items at {points.Count} markers.", this);
    }
}
