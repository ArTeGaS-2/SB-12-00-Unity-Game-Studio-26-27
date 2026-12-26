using UnityEngine;

// Owned by the current operation. All channels live on the player and unload with the map.
internal sealed class OperationAudio
{
    private const string Folder = "OperationAudio/";
    private static readonly int Walk = Animator.StringToHash("walk");
    private static readonly int Run = Animator.StringToHash("run");

    private readonly Movement player;
    private readonly CharacterController body;
    private readonly Animator animator;
    private readonly AudioSource air, warning, feet, gear;
    private readonly AudioClip[] wood = Steps("Wood"), tile = Steps("Tile"), street = Steps("Street");
    private readonly AudioClip open = Load("PackOpen"), close = Load("PackClose"), stow = Load("Stow");
    private readonly AudioClip hatch = Load("Hatch"), impact = Load("Impact"), fabric = Load("Fabric");
    private readonly System.Random variation = new System.Random();
    private AudioClip[] surface;
    private Collider ground;
    private Vector3 lastSamplePosition;
    private bool onRug;
    private int lastStep = -1;
    private int lastContact = -1;
    private int lastState;
    private float nextContact;

    public OperationAudio(Movement player)
    {
        this.player = player;
        body = player.GetComponent<CharacterController>();
        animator = player.GetComponentInChildren<Animator>();
        surface = wood;
        air = Channel();
        air.clip = Load("Air");
        air.loop = true;
        air.volume = 0f;
        warning = Channel();
        warning.clip = Load("Siren");
        warning.volume = .135f;
        feet = Channel();
        gear = Channel();
    }

    private static AudioClip Load(string name)
    {
        var clip = Resources.Load<AudioClip>(Folder + name);
        if (clip == null) Debug.LogWarning("Missing operation sound: " + name);
        else if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        return clip;
    }

    private static AudioClip[] Steps(string surface) =>
        new[] { Load(surface + "1"), Load(surface + "2"), Load(surface + "3") };

    private AudioSource Channel()
    {
        var source = player.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        return source;
    }

    public void StartAlert()
    {
        if (air.clip != null) air.Play();
        if (warning.clip != null) warning.Play();
    }

    public void Backpack(bool opened)
    {
        gear.clip = opened ? open : close;
        gear.volume = .28f;
        if (gear.clip != null) gear.Play();
    }

    public void Collect()
    {
        gear.clip = stow;
        gear.volume = .32f;
        if (gear.clip != null) gear.Play();
    }

    public void Finish(bool sheltered)
    {
        air.Stop();
        feet.Stop();
        gear.Stop();
        warning.Stop();
        // The result screen pauses the world. Only the outcome should continue playing.
        warning.ignoreListenerPause = true;
        warning.clip = sheltered ? hatch : impact;
        warning.volume = .44f;
        if (warning.clip != null) warning.Play();
    }

    public void Tick()
    {
        if (body.isGrounded && (ground == null ||
            (player.MoveAmount < .01f && (player.transform.position - lastSamplePosition).sqrMagnitude > .01f)))
            CheckSurface();
        float level = surface == street ? .115f : .028f;
        air.volume = Mathf.MoveTowards(air.volume, level, Time.deltaTime * .14f);

        if (animator == null || player.GameplayInputBlocked || player.IsGrabbing ||
            !body.isGrounded || player.MoveAmount < .01f)
        {
            lastContact = -1;
            return;
        }

        // Both locomotion clips plant alternating feet half a cycle apart.
        var state = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        int id = state.shortNameHash;
        if (id != Walk && id != Run) return;
        int contact = Mathf.FloorToInt(state.normalizedTime * 2f);
        if (lastState == id && lastContact == contact) return;
        lastContact = contact;
        lastState = id;
        if (Time.time < nextContact) return;
        nextContact = Time.time + .135f;

        CheckSurface();
        lastStep = (lastStep + 1 + variation.Next(2)) % surface.Length;
        bool running = id == Run;
        feet.pitch = (running ? 1.04f : .96f) + (float)variation.NextDouble() * .08f;
        var clip = surface[lastStep];
        float volume = surface == tile ? .27f : surface == wood ? .18f : .14f;
        if (onRug) volume *= .52f;
        if (clip != null) feet.PlayOneShot(clip, running ? volume * 1.25f : volume);
        if (running && (contact & 1) == 0 && fabric != null)
            feet.PlayOneShot(fabric, .052f);
    }

    private void CheckSurface()
    {
        lastSamplePosition = player.transform.position;
        Bounds bounds = body.bounds;
        if (!Physics.Raycast(bounds.center, Vector3.down, out var hit, bounds.extents.y + .25f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || ground == hit.collider)
            return;
        ground = hit.collider;
        var material = ground.TryGetComponent<Renderer>(out var mesh) ? mesh.sharedMaterial : null;
        // Use the shared floor material, never instantiate a material for a step.
        string name = material != null ? material.name : "";
        // Rugs have their own collider above the parquet and share fabric materials with furniture.
        Transform parent = ground.transform.parent;
        onRug = parent != null && parent.name.StartsWith("Rug_", System.StringComparison.Ordinal);
        surface = onRug || name == "LP_Walnut" ? wood : name == "LP_Ceramic" ? tile : street;
    }
}
