using System;
using UnityEngine;

internal sealed class ShelterSupplyCatalog
{
    private const int IconSize = 128;
    private const int Columns = 4;
    private const string LanguagePreference = "MenuLanguageV2";

    // The icon atlas uses the model names in ordinal order, starting at the bottom left.
    private static readonly (string Model, string Russian, string Ukrainian, string English)[] Supplies =
    {
        ("Bandage_Roll", "Бинт", "Бинт", "Bandage"),
        ("Battery_Pair_AA", "Батарейки", "Батарейки", "Batteries"),
        ("Canned_Beans", "Консервированная фасоль", "Консервована квасоля", "Canned beans"),
        ("Claw_Hammer", "Молоток", "Молоток", "Hammer"),
        ("Combination_Wrench", "Гаечный ключ", "Гайковий ключ", "Wrench"),
        ("Cracker_Pack", "Крекеры", "Крекери", "Crackers"),
        ("Electrical_Tape", "Изолента", "Ізоляційна стрічка", "Electrical tape"),
        ("Field_Guide", "Полевой справочник", "Польовий довідник", "Field guide"),
        ("First_Aid_Kit", "Аптечка", "Аптечка", "First aid kit"),
        ("Fuse_Box", "Предохранители", "Запобіжники", "Fuses"),
        ("Gas_Mask", "Противогаз", "Протигаз", "Gas mask"),
        ("Hand_Flashlight", "Фонарик", "Ліхтарик", "Flashlight"),
        ("Playing_Cards", "Игральные карты", "Гральні карти", "Playing cards"),
        ("Portable_Power_Station", "Портативная электростанция", "Портативна електростанція", "Portable power station"),
        ("Portable_Radio", "Радиоприёмник", "Радіоприймач", "Portable radio"),
        ("Soup_Can_Closed", "Консервы с супом", "Консервований суп", "Canned soup"),
        ("Spare_Light_Bulb", "Лампочка", "Лампочка", "Light bulb"),
        ("Teddy_Bear", "Плюшевый медведь", "Плюшевий ведмідь", "Teddy bear"),
        ("Water_Bottle_Full", "Бутылка воды", "Пляшка води", "Water bottle"),
        ("Wire_Spool", "Катушка провода", "Котушка дроту", "Wire spool"),
    };

    private readonly Sprite[] icons = new Sprite[Supplies.Length];
    private readonly Texture2D atlas = Resources.Load<Texture2D>("ShelterSupplyIcons");
    private readonly int language = PlayerPrefs.GetInt(LanguagePreference, 0);

    public bool IsAvailable => atlas != null &&
        atlas.width == Columns * IconSize &&
        atlas.height == Mathf.CeilToInt((float)Supplies.Length / Columns) * IconSize;

    public bool TryMakeCollectible(GameObject model, string assetName, Collider support = null)
    {
        int index = Array.FindIndex(Supplies, supply => supply.Model == assetName);
        if (index < 0 || !IsAvailable) return false;
        if (model.TryGetComponent<WorldPickup>(out _)) return true;

        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return false;

        // Use renderer bounds in the model's local space so rotated shelf items keep a tight trigger.
        Matrix4x4 localFromWorld = model.transform.worldToLocalMatrix;
        Bounds bounds = default;
        bool firstCorner = true;
        foreach (var renderer in renderers)
        {
            Matrix4x4 localFromRenderer = localFromWorld * renderer.localToWorldMatrix;
            Bounds mesh = renderer.localBounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = mesh.center + Vector3.Scale(mesh.extents, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                Vector3 localPoint = localFromRenderer.MultiplyPoint3x4(point);
                if (firstCorner)
                {
                    bounds = new Bounds(localPoint, Vector3.zero);
                    firstCorner = false;
                }
                else bounds.Encapsulate(localPoint);
            }
        }

        var target = model.AddComponent<BoxCollider>();
        target.isTrigger = true;
        target.center = bounds.center;
        target.size = Vector3.Max(bounds.size, Vector3.one * 0.05f);

        if (icons[index] == null)
        {
            var tile = new Rect(index % Columns * IconSize, index / Columns * IconSize, IconSize, IconSize);
            icons[index] = Sprite.Create(atlas, tile, Vector2.one * 0.5f, IconSize, 0, SpriteMeshType.FullRect);
            icons[index].name = assetName;
        }

        var supply = Supplies[index];
        string name = language == 1 ? supply.Ukrainian : language == 2 ? supply.English : supply.Russian;
        model.AddComponent<WorldPickup>().InitializeSupply(name, icons[index], support);
        return true;
    }

    public void ReleaseIcons()
    {
        foreach (var icon in icons)
            if (icon != null) UnityEngine.Object.Destroy(icon);
    }
}
