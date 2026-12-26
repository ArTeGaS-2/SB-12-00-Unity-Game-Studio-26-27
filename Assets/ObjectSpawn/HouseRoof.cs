using UnityEngine;
using UnityEngine.Rendering;

public sealed class HouseRoof : MonoBehaviour
{
    private const float DoorwayClearance = 0.2f;

    [SerializeField] private Transform player;
    [SerializeField] private Transform foundation;
    [SerializeField] private Transform doorway;
    [SerializeField] private GameObject roof;
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.7f;

    private Renderer[] parts;
    private Material[] opaque;
    private Material[] transparent;
    private float progress;
    private bool inside;
    private float doorwayZ;
    private Vector2 clearance;

    private void Start()
    {
        if (player == null || foundation == null || doorway == null || roof == null)
        {
            Debug.LogWarning("HouseRoof: assign the player, foundation, doorway and roof.", this);
            enabled = false;
            return;
        }

        doorwayZ = foundation.InverseTransformPoint(doorway.position).z;
        Vector3 scale = foundation.lossyScale;
        clearance = new Vector2(DoorwayClearance / Mathf.Max(0.01f, Mathf.Abs(scale.x)),
            DoorwayClearance / Mathf.Max(0.01f, Mathf.Abs(scale.z)));
        parts = roof.GetComponentsInChildren<Renderer>(true);
        opaque = new Material[parts.Length];
        transparent = new Material[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            opaque[i] = parts[i].sharedMaterial;
            // Fade the trim first in the render queue, then the steel cap.
            if (opaque[i] == null) continue;
            Material material = new Material(opaque[i]);
            material.SetFloat("_Surface", 1f);
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.renderQueue = (int)RenderQueue.Transparent + i;
            transparent[i] = material;
        }

        // The player chooses a starting room in Awake. Apply the final roof state before the first frame.
        inside = PlayerIsInside();
        progress = inside ? 0f : 1f;
        ApplyVisibility();
    }

    private bool PlayerIsInside()
    {
        Vector3 position = foundation.InverseTransformPoint(player.position);
        // Keep the current indoor state until the player clears the edge, avoiding a flicker in the doorway.
        Vector2 tolerance = inside ? clearance : Vector2.zero;
        return Mathf.Abs(position.x) <= 0.5f + tolerance.x
            && position.z >= -0.5f - tolerance.y && position.z <= doorwayZ + tolerance.y
            && player.position.y < roof.transform.position.y;
    }

    private void LateUpdate()
    {
        inside = PlayerIsInside();
        float target = inside ? 0f : 1f;
        if (progress == target) return;

        progress = Mathf.MoveTowards(progress, target, Time.deltaTime / fadeDuration);
        ApplyVisibility();
    }

    private void ApplyVisibility()
    {
        float alpha = Mathf.SmoothStep(0f, 1f, progress);
        bool fading = progress > 0f && progress < 1f;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] == null || transparent[i] == null) continue;
            if (fading)
            {
                Color color = opaque[i].color;
                color.a *= alpha;
                transparent[i].color = color;
            }
            Material current = fading ? transparent[i] : opaque[i];
            if (parts[i].sharedMaterial != current)
                parts[i].sharedMaterial = current;
        }
        if (roof.activeSelf != (progress > 0f))
            roof.SetActive(progress > 0f);
    }

    private void OnDestroy()
    {
        if (transparent == null) return;
        for (int i = 0; i < transparent.Length; i++)
        {
            if (transparent[i] == null) continue;
            if (parts[i] != null) parts[i].sharedMaterial = opaque[i];
            Destroy(transparent[i]);
        }
    }
}
