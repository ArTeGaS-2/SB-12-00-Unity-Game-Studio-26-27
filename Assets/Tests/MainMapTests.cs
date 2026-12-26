#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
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
    System.Action updateGrabLock;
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
        Assert.AreEqual(1, Camera.allCamerasCount, "MainMap renders from one camera");
        Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)
            .Count(listener => listener.isActiveAndEnabled), "MainMap has one active audio listener");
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
        var movement = (MonoBehaviour)player.GetComponent("Movement");
        move = Bind<System.Action<float, float, bool>>(movement, "Move");
        updateGrabLock = Bind<System.Action>(movement, "UpdateGrabAnimationLock");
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
            updateGrabLock();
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
        yield return Hold(12, Key.W, Key.Q);
        Assert.Less(Vector3.Distance(player.position, from), 0.01f, "Inventory");
        Assert.Less(Quaternion.Angle(view.transform.rotation, original), 1f, "Inventory blocks Q");
        inventory.SendMessage("CloseInventory");
        Time.timeScale = 0;
        yield return Hold(8, Key.W, Key.Q);
        Assert.Less(Vector3.Distance(player.position, from), 0.01f, "Pause");
        Time.timeScale = 1;
        yield return Hold(20);
        Assert.Less(Quaternion.Angle(view.transform.rotation, original), 1f, "Paused Q is not queued");
    }

    [UnityTest]
    public IEnumerator OperationSoundsFollowMovementAndBackpack()
    {
        var clips = Resources.LoadAll<AudioClip>("OperationAudio");
        foreach (string name in new[] { "Wood1", "Wood2", "Wood3", "Tile1", "Tile2", "Tile3",
            "Street1", "Street2", "Street3", "Fabric", "Air", "Siren", "Stow", "PackOpen", "PackClose", "Hatch", "Impact" })
        {
            var clip = clips.Single(c => c.name == name);
            Assert.AreEqual(AudioDataLoadState.Loaded, clip.loadState, name);
        }
        var sources = player.GetComponents<AudioSource>();
        var air = sources.Single(s => s.clip != null && s.clip.name == "Air");
        Assert.IsTrue(air.loop && air.isPlaying);
        Assert.IsTrue(sources.Any(s => s.clip != null && s.clip.name == "Siren" && s.isPlaying));
        foreach (var room in starts)
        {
            Place(room.position + Vector3.up * .5f, Quaternion.identity);
            yield return Hold(20);
            Assert.That(air.volume, Is.InRange(.001f, .05f), room.name + " should sound indoors");
        }
        Place(starts.Single(t => t.name == "Living Room").position + Vector3.up * .5f, Quaternion.identity);
        yield return Hold(20);
        float indoors = air.volume;
        Assert.IsFalse(sources.Any(s => s.clip == null && s.isPlaying), "No footsteps at rest");
        bool heardStep = false;
        for (int frame = 0; frame < 18; frame++)
        {
            yield return Hold(1, Key.W);
            heardStep |= sources.Any(s => s.clip == null && s.isPlaying);
        }
        Assert.IsTrue(heardStep, "Footfalls during walk");
        var inventory = (Component)new SerializedObject(player.GetComponent("Movement"))
            .FindProperty("inventory").objectReferenceValue;
        inventory.SendMessage("ToggleInventory");
        Assert.IsTrue(sources.Any(s => s.clip != null && s.clip.name == "PackOpen" && s.isPlaying));
        yield return Hold(30, Key.W);
        yield return new WaitForSecondsRealtime(.4f);
        Assert.IsFalse(sources.Any(s => s.clip == null && s.isPlaying), "No continued walking in backpack");
        inventory.SendMessage("CloseInventory");
        Assert.IsTrue(sources.Any(s => s.clip != null && s.clip.name == "PackClose" && s.isPlaying));

        Place(new Vector3(-10f, 1.1f, 42f), Quaternion.identity);
        yield return Hold(20);
        yield return Hold(45, Key.W);
        Assert.Greater(air.volume, indoors + .025f, "Outdoor wind rises after leaving the house");
        var aisle = GameObject.Find("Empty_Store_01").transform.position + Vector3.right * 1.15f;
        aisle.y = 1.1f;
        Place(aisle, Quaternion.identity);
        yield return Hold(20);
        yield return Hold(45, Key.W);
        Assert.Less(air.volume, indoors + .03f, "Store walls muffle wind");
    }

    [UnityTest]
    public IEnumerator SprintAgainstWallStopsDrainingStamina()
    {
        Place(starts.Single(t => t.name == "Living Room").position + Vector3.up * .5f, Quaternion.identity);
        yield return Hold(20);
        var wall = new GameObject("Sprint test wall", typeof(BoxCollider));
        try
        {
            Vector3 forward = Vector3.ProjectOnPlane(view.transform.up, Vector3.up).normalized;
            wall.transform.SetPositionAndRotation(player.position + forward * (body.radius * player.lossyScale.x + .5f),
                Quaternion.LookRotation(forward));
            wall.GetComponent<BoxCollider>().size = new Vector3(5, 5, .5f);
            Physics.SyncTransforms();
            yield return Hold(8, Key.W, Key.LeftShift);
            var movement = player.GetComponent("Movement");
            var stamina = movement.GetType().GetField("stamina");
            float before = (float)stamina.GetValue(movement);
            Vector3 stopped = player.position;
            yield return Hold(15, Key.W, Key.LeftShift);
            Assert.Less(Vector3.Distance(stopped, player.position), .02f);
            Assert.GreaterOrEqual((float)stamina.GetValue(movement), before, "No sprint cost while blocked");
            Assert.IsFalse((bool)movement.GetType().GetProperty("IsRunning").GetValue(movement));
        }
        finally
        {
            Object.Destroy(wall);
        }
    }

    [UnityTest]
    public IEnumerator BackpackBlocksWalkingButAllowsLanding()
    {
        yield return Hold(25);
        Vector3 floor = player.position;
        var inventory = (Component)new SerializedObject(player.GetComponent("Movement")).FindProperty("inventory").objectReferenceValue;
        Place(floor + Vector3.up * .45f, player.rotation);
        inventory.SendMessage("ToggleInventory");
        yield return Hold(28, Key.W, Key.LeftShift);
        Assert.IsTrue(body.isGrounded, "Opening the backpack cannot suspend a fall");
        Assert.Less(Vector3.Distance(player.position, floor), .07f);
    }

    [UnityTest]
    public IEnumerator PauseCancelsHotbarDragWithoutLosingItem()
    {
        var inventory = (Component)new SerializedObject(player.GetComponent("Movement"))
            .FindProperty("inventory").objectReferenceValue;
        var control = player.GetComponentsInParent<MonoBehaviour>()
            .Single(c => c.GetType().Name == "GameplayPauseMenuController");
        var slot = inventory.transform.Find("InventoryBar/Slot1");
        var icon = slot.Find("ItemIcon").gameObject;
        var pointer = new PointerEventData(EventSystem.current) { pointerDrag = icon };
        int before = ItemCount(inventory);
        ExecuteEvents.Execute(icon, pointer, ExecuteEvents.beginDragHandler);
        Assert.IsFalse(icon.GetComponent<CanvasGroup>().blocksRaycasts);
        var add = inventory.GetType().GetMethod("TryAddItem", new[] { typeof(Sprite) });
        Assert.IsTrue((bool)add.Invoke(inventory, new object[] { icon.GetComponent<UnityEngine.UI.Image>().sprite }));
        control.SendMessage("SetPaused", true);
        yield return null;
        Assert.AreSame(slot, icon.transform.parent, "Pausing returns the dragged icon to its slot");
        Assert.AreEqual(1, slot.Cast<Transform>().Count(t => t.name == "ItemIcon"), "No duplicated icon on pickup");
        Assert.IsTrue(icon.GetComponent<CanvasGroup>().blocksRaycasts);
        control.SendMessage("SetPaused", false);
        pointer.position = new Vector2(12, 12);
        ExecuteEvents.Execute(icon, pointer, ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(icon, pointer, ExecuteEvents.endDragHandler);
        Assert.Less(icon.transform.localPosition.magnitude, .01f, "Stale pointer events cannot move a cancelled item");
        Assert.AreEqual(before + 1, ItemCount(inventory));
    }

    [UnityTest]
    public IEnumerator RoofStartsHiddenAndDoesNotFlickerAtTheDoor()
    {
        var roofController = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .Single(component => component.GetType().Name == "HouseRoof");
        var roof = (GameObject)new SerializedObject(roofController).FindProperty("roof").objectReferenceValue;
        var door = GameObject.Find("Wall_Doorway_300").transform.position;
        Assert.IsFalse(roof.activeSelf, "The roof is hidden from the starting room");

        Place(door + new Vector3(0f, 1.65f, -0.5f), Quaternion.identity);
        yield return Hold(5);
        Place(door + new Vector3(0f, 1.65f, 0.1f), Quaternion.identity);
        yield return Hold(42);
        Assert.IsFalse(roof.activeSelf, "Small moves at the doorway do not raise the roof");

        Place(door + new Vector3(0f, 1.65f, 3f), Quaternion.identity);
        yield return Hold(44);
        Assert.IsTrue(roof.activeSelf, "The roof reappears outside");

        Place(door + new Vector3(0f, 1.65f, -1.5f), Quaternion.identity);
        yield return Hold(44);
        Assert.IsFalse(roof.activeSelf, "The roof disappears on re-entry");
    }

    [UnityTest]
    public IEnumerator FCollectsWithoutTurning()
    {
        Place(starts.Single(t => t.name == "Living Room").position + Vector3.up * .5f, Quaternion.identity);
        yield return Hold(20);
        var pickup = player.GetComponent("PlayerPickup");
        var inventory = new SerializedObject(pickup).FindProperty("inventory").objectReferenceValue;
        var item = PlacePickupInFront();
        Quaternion rotation = view.transform.rotation;
        int before = ItemCount(inventory);
        PressPickupKey(pickup, Key.E);
        yield return Hold(65, Key.E);
        Assert.AreEqual(before, ItemCount(inventory), "E must not collect");
        Assert.That(Quaternion.Angle(view.transform.rotation, rotation), Is.EqualTo(90).Within(0.1f));
        rotation = view.transform.rotation;
        PressPickupKey(pickup, Key.F);
        yield return Hold(12, Key.W);
        Assert.IsTrue(item == null);
        Assert.AreEqual(before + 1, ItemCount(inventory));
        Assert.Less(Quaternion.Angle(view.transform.rotation, rotation), 0.1f);
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.grab") ||
            (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName("Base Layer.grab")),
            "F plays the grab animation");
    }

    [UnityTest]
    public IEnumerator StoreShelfAllowsPickupWithoutIgnoringOtherObstacles()
    {
        var spawner = GameObject.Find("ItemSpawner").GetComponent("ItemSpawner");
        var slots = new SerializedObject(spawner).FindProperty("storeSupplies");
        Assert.AreEqual(6, slots.arraySize);
        for (int index = 0; index < slots.arraySize; index++)
        {
            var slot = slots.GetArrayElementAtIndex(index);
            var stock = (GameObject)slot.FindPropertyRelative("model").objectReferenceValue;
            Assert.IsNotNull(slot.FindPropertyRelative("support").objectReferenceValue);
            Assert.IsNotNull(stock.GetComponent("WorldPickup"), stock.name);
            Assert.IsTrue(stock.GetComponent<BoxCollider>().isTrigger, stock.name);
        }

        var marker = GameObject.Find("Empty_Store_01").transform;
        var item = marker.GetChild(0).GetComponent("WorldPickup");
        var pickup = player.GetComponent("PlayerPickup");
        var inventory = new SerializedObject(pickup).FindProperty("inventory").objectReferenceValue;
        int priorItemCount = ItemCount(inventory);
        Vector3 center = item.GetComponent<BoxCollider>().bounds.center;
        Vector3 foot = marker.position + Vector3.right * 1.15f;
        foot.y = -0.56f;
        float pivotHeight = (body.height * .5f - body.center.y) * player.lossyScale.y;
        Place(foot + Vector3.up * pivotHeight,
            Quaternion.LookRotation(Vector3.ProjectOnPlane(center - foot, Vector3.up)));
        yield return Hold(12);
        Assert.IsTrue(body.isGrounded, "The aisle beside the shelf is walkable");

        var obstacle = new GameObject("Pickup visibility test obstacle", typeof(BoxCollider));
        try
        {
            obstacle.transform.position = Vector3.Lerp(player.position + Vector3.up * .75f, center, .9f);
            obstacle.GetComponent<BoxCollider>().size = new Vector3(.12f, .6f, .6f);
            Physics.SyncTransforms();
            PressPickupKey(pickup, Key.F);
            Assert.AreEqual(priorItemCount, ItemCount(inventory), "A separate obstacle still blocks F");
        }
        finally
        {
            Object.Destroy(obstacle);
        }
        yield return null;
        Physics.SyncTransforms();

        PressPickupKey(pickup, Key.F);
        yield return null;
        Assert.IsTrue(item == null, "The player collects the product from its original shelf");
        Assert.AreEqual(priorItemCount + 1, ItemCount(inventory));
    }

    [UnityTest]
    public IEnumerator PickupUnlocksMovementWhenGrabAnimationStalls()
    {
        Place(starts.Single(t => t.name == "Living Room").position + Vector3.up * .5f, Quaternion.identity);
        yield return Hold(20);
        var pickup = player.GetComponent("PlayerPickup");
        var movement = player.GetComponent("Movement");
        var moveAmount = movement.GetType().GetProperty("MoveAmount");
        var item = PlacePickupInFront();
        animator.speed = 0f;
        try
        {
            PressPickupKey(pickup, Key.F);
            yield return Hold(1, Key.W);
            Assert.IsTrue(item == null, "F collects even when the animator is stalled");
            Assert.AreEqual(0f, (float)moveAmount.GetValue(movement), "Movement pauses for the grab");

            yield return Hold(75, Key.W);
            Assert.Greater((float)moveAmount.GetValue(movement), 0f, "The grab lock expires");
        }
        finally
        {
            animator.speed = 1f;
        }
    }

    [UnityTest]
    public IEnumerator TimeoutEndsOperationAndRetryStartsFresh()
    {
        const System.Reflection.BindingFlags fields =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var control = player.GetComponentsInParent<MonoBehaviour>()
            .Single(component => component.GetType().Name == "GameplayPauseMenuController");
        var controlType = control.GetType();
        var result = control.transform.Find("Pause Menu Canvas/Pause Overlay/Pause Frame/Pause Card/Operation Result Page");
        var deadline = controlType.GetField("operationDeadline", fields);
        var displayedSeconds = controlType.GetField("displayedSeconds", fields);
        var inventory = (MonoBehaviour)new SerializedObject(player.GetComponent("Movement"))
            .FindProperty("inventory").objectReferenceValue;

        deadline.SetValue(control, Time.realtimeSinceStartupAsDouble + 0.2d);
        control.SendMessage("SetPaused", true);
        yield return new WaitForSecondsRealtime(0.3f);
        Assert.IsFalse(result.gameObject.activeInHierarchy, "The operation clock stops during pause");
        control.SendMessage("SetPaused", false);
        inventory.SendMessage("ToggleInventory");

        deadline.SetValue(control, Time.realtimeSinceStartupAsDouble - 1d);
        yield return null;
        Assert.AreEqual(0, displayedSeconds.GetValue(control));
        Assert.IsTrue(result.gameObject.activeInHierarchy, "Timeout opens the operation result");
        Assert.IsTrue(player.GetComponents<AudioSource>().Any(s => s.clip != null &&
            s.clip.name == "Impact" && s.ignoreListenerPause && s.isPlaying));
        Assert.AreEqual(0f, Time.timeScale);
        Assert.IsFalse((bool)inventory.GetType().GetProperty("IsOpen").GetValue(inventory));
        Assert.IsTrue((bool)controlType.GetProperty("BlocksGameplayInput").GetValue(control));

        control.SendMessage("RetryOperation");
        for (int frame = 0; frame < 90 && control != null; frame++)
            yield return null;
        Assert.IsTrue(control == null, "Retry reloads the map");
        yield return null;

        var nextPlayer = Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None).Single();
        var nextControl = nextPlayer.GetComponentsInParent<MonoBehaviour>()
            .Single(component => component.GetType() == controlType);
        Assert.AreEqual("MainMap", SceneManager.GetActiveScene().name);
        Assert.AreEqual(67, displayedSeconds.GetValue(nextControl));
        Assert.AreEqual(1f, Time.timeScale);
        Assert.IsFalse(AudioListener.pause, "The new operation restores gameplay audio");
    }

    [UnityTest]
    public IEnumerator ShelterAcceptsInteractionOnlyFromTheEntranceAndReportsSupplies()
    {
        var control = player.GetComponentsInParent<MonoBehaviour>()
            .Single(component => component.GetType().Name == "GameplayPauseMenuController");
        var shelter = (Transform)new SerializedObject(control).FindProperty("shelterEntrance").objectReferenceValue;
        Assert.IsNotNull(shelter, "MainMap has an assigned shelter entrance");
        var card = control.transform.Find("Pause Menu Canvas/Pause Overlay/Pause Frame/Pause Card");
        var result = card.Find("Operation Result Page");
        var inventory = (MonoBehaviour)new SerializedObject(player.GetComponent("Movement"))
            .FindProperty("inventory").objectReferenceValue;
        var pickup = player.GetComponent("PlayerPickup");

        Place(starts.Single(t => t.name == "Living Room").position + Vector3.up * .5f, Quaternion.identity);
        yield return Hold(20);
        var item = PlacePickupInFront();
        PressPickupKey(pickup, Key.F);
        Assert.IsTrue(player.GetComponents<AudioSource>().Any(s => s.clip != null &&
            s.clip.name == "Stow" && s.isPlaying));
        yield return Hold(38);
        Assert.IsTrue(item == null, "A world pickup was collected before evacuation");

        PressPickupKey(control, Key.F, "UpdateShelterObjective");
        Assert.IsFalse(result.gameObject.activeInHierarchy, "F cannot finish the operation from the house");

        Vector3 approach = shelter.position + Vector3.right * 1.8f;
        Place(approach + Vector3.up * 4f, Quaternion.identity);
        PressPickupKey(control, Key.F, "UpdateShelterObjective");
        Assert.IsFalse(result.gameObject.activeInHierarchy, "F cannot enter the shelter from another height");

        Place(approach + Vector3.up * 1.45f, Quaternion.identity);
        yield return Hold(15);
        Assert.IsTrue(body.isGrounded, "The area beside the hatch is walkable");
        inventory.SendMessage("ToggleInventory");
        PressPickupKey(control, Key.F, "UpdateShelterObjective");
        Assert.IsFalse(result.gameObject.activeInHierarchy, "Inventory blocks shelter interaction");
        inventory.SendMessage("CloseInventory");

        PressPickupKey(control, Key.F, "UpdateShelterObjective");
        Assert.IsTrue(result.gameObject.activeInHierarchy, "F at the hatch completes the operation");
        Assert.IsTrue(player.GetComponents<AudioSource>().Any(s => s.clip != null &&
            s.clip.name == "Hatch" && s.ignoreListenerPause && s.isPlaying));
        Assert.AreEqual(0f, Time.timeScale);
        var subtitle = card.Find("Pause Subtitle").GetComponent("Text");
        StringAssert.Contains("1   ·", (string)subtitle.GetType().GetProperty("text").GetValue(subtitle));
    }

    MonoBehaviour PlacePickupInFront()
    {
        var item = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .First(component => component && component.GetType().Name == "WorldPickup" &&
                AssetDatabase.Contains(new SerializedObject(component).FindProperty("icon").objectReferenceValue));
        var bounds = item.GetComponentInChildren<Collider>().bounds;
        item.transform.position += player.position + player.forward * 1.5f - bounds.center;
        Physics.SyncTransforms();
        return item;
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

    void PressPickupKey(Component target, Key key, string updateMethod = "LateUpdate")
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
            target.SendMessage(updateMethod);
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
