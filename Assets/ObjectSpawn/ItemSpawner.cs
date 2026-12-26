using System.Collections.Generic;
using UnityEngine;

public class ItemSpawner : MonoBehaviour
{
    [System.Serializable]
    private struct ShelfSupply
    {
        public GameObject model;
        public Collider support;
    }

    public Transform[] spawnPoints;
    [Range(0, 100)] public int spawnChance = 70;
    [Min(0.01f)] public float itemScale = 3f;
    [SerializeField] private ShelfSupply[] storeSupplies;

    private ShelterSupplyCatalog supplies;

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
        supplies = new ShelterSupplyCatalog();
        if (!supplies.IsAvailable)
        {
            Debug.LogError("ItemSpawner: Supply icon atlas is missing or has the wrong dimensions.", this);
            return;
        }
        BindStoreSupplies();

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
            instance.transform.SetParent(transform, true);
            if (!supplies.TryMakeCollectible(instance, item.name))
            {
                Debug.LogWarning($"ItemSpawner: No pickup setup for {item.name}.", this);
                Destroy(instance);
                continue;
            }
            spawned++;
        }

        Debug.Log($"ItemSpawner: Spawned {spawned} items at {points.Count} markers.", this);
    }

    private void BindStoreSupplies()
    {
        if (storeSupplies == null) return;
        foreach (ShelfSupply slot in storeSupplies)
        {
            if (slot.model == null || slot.support == null ||
                !supplies.TryMakeCollectible(slot.model, slot.model.name, slot.support))
                Debug.LogWarning("ItemSpawner: A store supply is missing its model, pickup or shelf.", this);
        }
    }

    private void OnDestroy()
    {
        supplies?.ReleaseIcons();
    }
}
