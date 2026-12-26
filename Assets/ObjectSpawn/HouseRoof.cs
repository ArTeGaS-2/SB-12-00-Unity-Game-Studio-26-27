using UnityEngine;
using UnityEngine.Rendering;

public sealed class HouseRoof : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private Transform foundation;
    [SerializeField] private Transform doorway;
    [SerializeField] private GameObject roof;
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.7f;

    private Renderer[] parts;
    private Material[] opaque;
    private Material[] transparent;
    private float progress;

    private void Awake()
    {
        parts = roof.GetComponentsInChildren<Renderer>(true);
        opaque = new Material[parts.Length];
        transparent = new Material[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            opaque[i] = parts[i].sharedMaterial;
            // Fade the trim first in the render queue, then the steel cap.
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

        progress = roof.activeSelf ? 1f : 0f;
    }

    private void LateUpdate()
    {
        // The foundation is a unit cube scaled to the house footprint.
        Vector3 position = foundation.InverseTransformPoint(player.position);
        float threshold = foundation.InverseTransformPoint(doorway.position).z;
        bool inside = Mathf.Abs(position.x) <= 0.5f
            && position.z >= -0.5f && position.z <= threshold
            && player.position.y < roof.transform.position.y;

        float target = inside ? 0f : 1f;
        if (progress == target) return;

        progress = Mathf.MoveTowards(progress, target, Time.deltaTime / fadeDuration);
        float alpha = Mathf.SmoothStep(0f, 1f, progress);
        bool fading = progress > 0f && progress < 1f;
        for (int i = 0; i < parts.Length; i++)
        {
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
        foreach (Material material in transparent)
            Destroy(material);
    }
}
