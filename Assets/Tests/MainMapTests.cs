#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class MainMapTests
{
    Keyboard keyboard;
    CharacterController body;
    Transform player;
    Animator animator;
    Camera view;
    Transform[] starts;
    float previousStep;
    InputSettings.EditorInputBehaviorInPlayMode inputMode;
    System.Action<float, float, bool> move;
    System.Action<System.Func<KeyCode, bool>> updateView;

    static T Bind<T>(MonoBehaviour component, string method) where T : System.Delegate
    {
        component.enabled = false;
        return (T)System.Delegate.CreateDelegate(typeof(T), component, method);
    }

    [UnitySetUp]
    public IEnumerator LoadMap()
    {
        previousStep = Time.captureDeltaTime;
        Time.captureDeltaTime = 1f / 50;
        inputMode = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();
        yield return SceneManager.LoadSceneAsync("MainMap");
        yield return null;
        body = Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None).Single();
        player = body.transform;
        animator = player.GetComponentInChildren<Animator>();
        view = player.GetComponentInChildren<Camera>();
        Assert.That(Camera.main, Is.EqualTo(view));
        var spawn = new SerializedObject(player.GetComponent("RandomRoomSpawn")).FindProperty("roomStarts");
        starts = Enumerable.Range(0, spawn.arraySize)
            .Select(i => (Transform)spawn.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
        Assert.AreEqual(6, starts.Length);
        Assert.That(starts.Any(t => Vector3.Distance(t.position + Vector3.up * .5f, player.position) < 0.35f));
        // Під час початкового затемнення гра ще не приймає введення.
        var pause = player.GetComponentsInParent<MonoBehaviour>().Single(c => c.GetType().Name == "GameplayPauseMenuController");
        bool Blocked() => (bool)pause.GetType().GetProperty("BlocksGameplayInput").GetValue(pause);
        for (int frame = 0; frame < 60 && Blocked(); frame++)
            yield return null;
        Assert.IsFalse(Blocked(), "MainMap input after fade");
        move = Bind<System.Action<float, float, bool>>((MonoBehaviour)player.GetComponent("Movement"), "Move");
        updateView = Bind<System.Action<System.Func<KeyCode, bool>>>((MonoBehaviour)view.GetComponent("TopDownCamera"), "UpdateView");
    }

    [TearDown]
    public void Restore()
    {
        InputSystem.settings.editorInputBehaviorInPlayMode = inputMode;
        Time.captureDeltaTime = previousStep;
        Time.timeScale = 1;
        if (keyboard != null) InputSystem.RemoveDevice(keyboard);
    }

    IEnumerator Hold(int frames, params Key[] keys)
    {
        // Гра читає осі Legacy Input. У тесті подаємо їхні значення у ті самі методи.
        float x = (keys.Contains(Key.D) ? 1 : 0) - (keys.Contains(Key.A) ? 1 : 0);
        float z = (keys.Contains(Key.W) ? 1 : 0) - (keys.Contains(Key.S) ? 1 : 0);
        for (int i = 0; i < frames; i++)
        {
            move(x, z, keys.Contains(Key.LeftShift));
            updateView(code => i == 0 && keys.Any(k => k.ToString() == code.ToString()));
            yield return null;
        }
    }

    void Place(Vector3 position, Quaternion rotation)
    {
        body.enabled = false;
        player.SetPositionAndRotation(position, rotation);
        body.enabled = true;
        Physics.SyncTransforms();
    }

    [UnityTest]
    public IEnumerator SixSpawnsAndGravity()
    {
        Assert.Less((player.lossyScale - Vector3.one * 1.5f).magnitude, .001f);
        foreach (Transform start in starts)
        {
            Vector3 position = start.position + Vector3.up * .5f;
            Place(position, start.rotation);
            yield return Hold(25);
            Assert.IsTrue(body.isGrounded, start.name);
            Assert.Less(Vector3.Distance(player.position, position), 0.4f, start.name);
            Vector3 ground = player.position;
            Place(ground + Vector3.up * 0.45f, start.rotation);
            yield return Hold(28);
            Assert.IsTrue(body.isGrounded, start.name);
            Assert.Less(Vector3.Distance(player.position, ground), 0.07f, start.name);
        }
    }

    [UnityTest]
    public IEnumerator ThroughDoor()
    {
        var door = GameObject.Find("Wall_Doorway_300").transform.position;
        Place(door + new Vector3(0, 1.66f, -1.68f), Quaternion.identity);
        yield return Hold(20);
        Vector3 from = player.position;
        yield return Hold(25, Key.W);
        Capture("Door");
        Assert.Greater(player.position.z, door.z + body.radius * player.lossyScale.x);
        yield return Hold(8);
        Assert.IsTrue(body.isGrounded);
        yield return Hold(25, Key.S);
        Assert.Less(Vector3.Distance(player.position, from), 0.22f);
        yield return Hold(52, Key.W);
        yield return Hold(36);
        Assert.IsTrue(body.isGrounded);
        Assert.Less(player.position.y, from.y - 0.6f, "Step down from foundation");
        yield return Hold(52, Key.S);
        yield return Hold(10);
        Assert.IsTrue(body.isGrounded);
        Assert.Less(Vector3.Distance(player.position, from), 0.22f, "Return from the path up the stairs");
    }

    [UnityTest]
    public IEnumerator CameraMovementSprintAndPause()
    {
        Place(starts.Single(t => t.name == "Living Room").position + Vector3.up * .5f, Quaternion.identity);
        yield return Hold(20);
        Capture("Idle");
        Quaternion original = view.transform.rotation;
        yield return Hold(55, Key.Q);
        Assert.That(Quaternion.Angle(view.transform.rotation, original), Is.EqualTo(90).Within(1));
        Vector3 forward = Vector3.ProjectOnPlane(view.transform.up, Vector3.up).normalized;
        var movement = player.GetComponent("Movement");
        var stamina = movement.GetType().GetField("stamina");
        float speed = (float)movement.GetType().GetField("walkSpeed").GetValue(movement);
        Vector3 from = player.position;
        yield return Hold(18, Key.W);
        Capture("Walk");
        float walk = Vector3.Dot(player.position - from, forward);
        Assert.That(walk, Is.EqualTo(speed * 0.36f).Within(0.16f));
        Assert.Greater(Vector3.Dot(player.forward, forward), 0.99f);
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("walk"));
        from = player.position;
        yield return Hold(18, Key.W, Key.LeftShift);
        Capture("Run");
        Assert.Greater(Vector3.Dot(player.position - from, forward), walk * 1.6f);
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("run"));
        Assert.Less((float)stamina.GetValue(movement), 100);
        stamina.SetValue(movement, 0.1f);
        yield return Hold(3, Key.W, Key.LeftShift);
        yield return Hold(10, Key.S, Key.LeftShift);
        Assert.IsFalse(animator.GetBool("runKey"), "Sprint cooldown");
        Assert.Greater((float)stamina.GetValue(movement), 0);
        yield return Hold(55, Key.E);
        Assert.Less(Quaternion.Angle(view.transform.rotation, original), 1);
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("idle"));
        var inventory = (MonoBehaviour)new SerializedObject(movement).FindProperty("inventory").objectReferenceValue;
        inventory.SendMessage("ToggleInventory");
        from = player.position;
        yield return Hold(12, Key.W);
        Assert.Less(Vector3.Distance(player.position, from), 0.01f, "Inventory");
        inventory.SendMessage("CloseInventory");
        Time.timeScale = 0;
        yield return Hold(8, Key.W);
        Assert.Less(Vector3.Distance(player.position, from), 0.01f, "Pause");
        Time.timeScale = 1;
        yield return Hold(20);
        Assert.Less(Quaternion.Angle(view.transform.rotation, original), 1);
    }

    [UnityTest]
    public IEnumerator FCollectsWithoutTurning()
    {
        // Підносимо один із реальних предметів мапи до гравця.
        Place(starts.Single(t => t.name == "Living Room").position + Vector3.up * .5f, Quaternion.identity);
        yield return Hold(20);
        var pickup = player.GetComponent("PlayerPickup");
        var inventory = new SerializedObject(pickup).FindProperty("inventory").objectReferenceValue;
        var item = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .First(c => c && c.GetType().Name == "WorldPickup");
        var bounds = item.GetComponentInChildren<Collider>().bounds;
        item.transform.position += player.position + player.forward * 1.5f - bounds.center;
        Physics.SyncTransforms();
        Quaternion rotation = view.transform.rotation;
        int before = ItemCount(inventory);
        PressPickupKey(pickup, Key.E);
        yield return Hold(65, Key.E);
        Assert.AreEqual(before, ItemCount(inventory), "E must not collect");
        Assert.That(Quaternion.Angle(view.transform.rotation, rotation), Is.EqualTo(90).Within(0.1f));
        rotation = view.transform.rotation;
        PressPickupKey(pickup, Key.F);
        yield return Hold(12, Key.F);
        Assert.IsTrue(item == null);
        Assert.AreEqual(before + 1, ItemCount(inventory));
        Assert.Less(Quaternion.Angle(view.transform.rotation, rotation), 0.1f);
    }

    [UnityTest]
    public IEnumerator PlayerSizeAndVariants()
    {
        yield return Hold(30);
        Assert.That(body.height * player.lossyScale.y, Is.EqualTo(3f).Within(0.02f));
        Assert.That(body.center.y - body.height * 0.5f, Is.EqualTo(-.89f).Within(.02f));
        Assert.IsTrue(Physics.Raycast(player.position, Vector3.down, out var floor, 1.9f));
        var renderers = animator.GetComponentsInChildren<Renderer>();
        var feet = renderers.Min(r => r.bounds.min.y);
        var head = renderers.Max(r => r.bounds.max.y);
        Assert.That(feet, Is.EqualTo(floor.point.y).Within(0.12f));
        Assert.That(head - feet, Is.EqualTo(3.17f).Within(0.2f));
        foreach (var name in new[] {"Player", "Player FAT", "Player girl1", "Player girl2"})
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Player/prefabs/" + name + ".prefab");
            Assert.IsNotNull(prefab, name);
            var rig = prefab.GetComponentsInChildren<Animator>().Single();
            Assert.AreEqual(animator.runtimeAnimatorController, rig.runtimeAnimatorController, name);
            Assert.IsNotNull(rig.transform.Find("Armature/Bone"), name);
            Assert.AreEqual(animator.transform.localScale, rig.transform.localScale, name);
            Assert.That(prefab.transform.localScale, Is.EqualTo(Vector3.one * (name == "Player" ? 1f : 1.5f)), name);
            Assert.AreEqual(body.height, prefab.GetComponent<CharacterController>().height, name);
            Assert.IsTrue(prefab.GetComponentsInChildren<Camera>().Single().CompareTag("MainCamera"), name);
        }
    }

    // За бажанням зберігаємо кадри з ігрової камери для візуальної перевірки.
    void Capture(string name)
    {
        if (System.Environment.GetEnvironmentVariable("SB12_CAPTURE") != "1") return;
        var target = RenderTexture.GetTemporary(960, 540, 24);
        var image = new Texture2D(960, 540, TextureFormat.RGB24, false);
        var active = RenderTexture.active;
        var previous = view.targetTexture;
        try
        {
            view.targetTexture = target;
            view.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            System.IO.File.WriteAllBytes("Logs/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            view.targetTexture = previous;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
        }
    }

    void PressPickupKey(Component pickup, Key key)
    {
        var settings = InputSystem.settings;
        var updateMode = settings.updateMode;
        var background = settings.backgroundBehavior;
        try
        {
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            InputSystem.EnableDevice(keyboard);
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            InputSystem.Update();
            Assert.IsTrue(keyboard[key].wasPressedThisFrame,
                $"Virtual {key}, enabled={keyboard.enabled}, pressed={keyboard[key].isPressed}, updated={keyboard.wasUpdatedThisFrame}");
            pickup.SendMessage("LateUpdate");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
        }
        finally
        {
            settings.updateMode = updateMode;
            settings.backgroundBehavior = background;
        }
    }

    static int ItemCount(Object inventory)
    {
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        return new[] { "inventoryItems", "hotbarItems" }.Sum(name =>
            ((object[])inventory.GetType().GetField(name, flags).GetValue(inventory)).Count(i => i != null));
    }
}
#endif
