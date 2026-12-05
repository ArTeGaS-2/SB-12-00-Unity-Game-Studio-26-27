using System;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class GameplayPauseMenuController
{
    const int OperationDurationSeconds = 67;
    const int CriticalTimeSeconds = 10;

    // Segment order: top, upper right, lower right, bottom, lower left, upper left, middle.
    static readonly byte[] DigitMasks =
    {
        0b0111111, 0b0000110, 0b1011011, 0b1001111, 0b1100110,
        0b1101101, 0b1111101, 0b0000111, 0b1111111, 0b1101111,
    };
    static readonly Color DisplayGlass = new Color(0.036f, 0.015f, 0.010f, 0.98f);
    static readonly Color InactiveSegment = new Color(0.16f, 0.064f, 0.022f, 1f);
    static readonly Color ActiveSegment = new Color(1f, 0.52f, 0.09f, 1f);
    static readonly Color AlarmSegment = new Color(1f, 0.27f, 0.12f, 1f);

    Movement operationPlayer;
    Image[] secondsTens;
    Image[] secondsOnes;
    Text secondsUnit;
    Image staminaFill;
    Text staminaPercent;
    AudioSource countdownAudio;
    AudioClip countdownTick;
    double operationDeadline;
    double? operationPausedAt;
    int displayedSeconds = -1;
    int displayedStaminaPercent = -1;

    void InitializeOperationTimer()
    {
        if (operationPlayer == null) return;
        countdownTick = CreateCountdownTick();
        countdownAudio = gameObject.AddComponent<AudioSource>();
        countdownAudio.clip = countdownTick;
        countdownAudio.playOnAwake = false;
        countdownAudio.spatialBlend = 0f;
        countdownAudio.volume = 0.24f;
        ShowOperationSeconds(OperationDurationSeconds);
        UpdateStaminaGauge();
    }

    void LateUpdate()
    {
        if (operationPlayer == null || leaving) return;
        if (!entering && !operationPausedAt.HasValue && displayedSeconds > 0)
        {
            double secondsLeft = operationDeadline - Time.realtimeSinceStartupAsDouble;
            int remaining = Mathf.Clamp((int)Math.Ceiling(secondsLeft), 0, OperationDurationSeconds);
            if (remaining != displayedSeconds)
            {
                ShowOperationSeconds(remaining);
                countdownAudio.pitch = remaining == 0 ? 0.68f : remaining <= CriticalTimeSeconds ? 1.3f : 1f;
                countdownAudio.Play();
            }
        }
        UpdateStaminaGauge();
    }

    void SetOperationClockPaused(bool value)
    {
        if (countdownAudio == null) return;
        double now = Time.realtimeSinceStartupAsDouble;
        if (value)
        {
            operationPausedAt = now;
            countdownAudio.Stop();
        }
        else if (operationPausedAt.HasValue)
        {
            operationDeadline += now - operationPausedAt.Value;
            operationPausedAt = null;
        }
    }

    static AudioClip CreateCountdownTick()
    {
        const int sampleRate = 24000;
        const float duration = 0.08f;
        var samples = new float[Mathf.RoundToInt(sampleRate * duration)];
        for (int index = 0; index < samples.Length; ++index)
        {
            float time = index / (float)sampleRate;
            float attack = Mathf.Min(1f, time * 200f);
            float release = 1f - time / duration;
            float phase = 2f * Mathf.PI * (710f * time + 500f * time * time);
            samples[index] = attack * release * release * (0.68f * Mathf.Sin(phase) + 0.14f * Mathf.Sin(2f * phase));
        }

        var clip = AudioClip.Create("Operation Countdown Tick", samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    void BuildOperationHud(Transform canvas)
    {
        operationPlayer = GetComponentInChildren<Movement>();
        if (operationPlayer == null) return;

        Vector2 topCenter = new Vector2(0.5f, 1f);
        var display = CreateHudPanel("Operation Countdown", canvas, topCenter, new Vector2(292f, 132f), new Vector2(0f, -26f));
        var alarm = CreateText("Alarm Label", display, L("ЯДЕРНАЯ ТРЕВОГА", "ЯДЕРНА ТРИВОГА", "NUCLEAR ALERT"), 19, HotAmber);
        Place(alarm.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(248f, 27f), new Vector2(0f, 42f));
        alarm.fontStyle = FontStyle.Bold;

        var screen = CreateHudImage("Display Glass", display, DisplayGlass);
        Place(screen.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(248f, 79f), new Vector2(0f, -13f));
        var divider = CreateHudImage("Bezel Line", screen.transform, Rust);
        Place(divider.rectTransform, new Vector2(0.5f, 1f), new Vector2(248f, 2f), Vector2.zero, new Vector2(0.5f, 1f));
        secondsTens = BuildDisplayDigit("Seconds Tens", screen.transform, -46f);
        secondsOnes = BuildDisplayDigit("Seconds Ones", screen.transform, 2f);
        secondsUnit = CreateText("Seconds Unit", screen.transform, L("СЕК", "СЕК", "SEC"), 21, ActiveSegment);
        Place(secondsUnit.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(68f, 44f), new Vector2(65f, -5f));
        secondsUnit.fontStyle = FontStyle.Bold;

        var stamina = CreateHudPanel("Stamina Gauge", canvas, Vector2.zero, new Vector2(290f, 84f), new Vector2(30f, 30f));
        var label = CreateText("Stamina Label", stamina, "STAMINA", 20, HotAmber);
        Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(180f, 28f), new Vector2(14f, 17f), new Vector2(0f, 0.5f));
        label.alignment = TextAnchor.MiddleLeft;
        label.fontStyle = FontStyle.Bold;
        staminaPercent = CreateText("Stamina Percent", stamina, string.Empty, 19, Amber);
        Place(staminaPercent.rectTransform, new Vector2(1f, 0.5f), new Vector2(72f, 28f), new Vector2(-14f, 17f), new Vector2(1f, 0.5f));
        staminaPercent.alignment = TextAnchor.MiddleRight;

        var track = CreateHudImage("Stamina Track", stamina, InactiveSegment);
        Place(track.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(254f, 16f), new Vector2(0f, -13f));
        staminaFill = CreateHudImage("Stamina Fill", track.transform, ActiveSegment);
        Stretch(staminaFill.rectTransform);
    }

    RectTransform CreateHudPanel(string name, Transform canvas, Vector2 anchor, Vector2 size, Vector2 position)
    {
        var frame = CreateHudImage(name, canvas, Rust);
        Place(frame.rectTransform, anchor, size, position, anchor);
        var face = CreateHudImage("Panel Face", frame.transform, Dark);
        Place(face.rectTransform, new Vector2(0.5f, 0.5f), size - new Vector2(6f, 6f), Vector2.zero);
        return face.rectTransform;
    }

    Image CreateHudImage(string name, Transform parent, Color color)
    {
        var image = CreateImage(name, parent, color);
        image.raycastTarget = false;
        return image;
    }

    Image[] BuildDisplayDigit(string name, Transform screen, float horizontalOffset)
    {
        var digit = CreateRect(name, screen);
        Vector2 center = new Vector2(0.5f, 0.5f);
        Place(digit, center, new Vector2(42f, 66f), new Vector2(horizontalOffset, 0f));
        var positions = new[]
        {
            new Vector2(0f, 27f), new Vector2(16f, 13.5f), new Vector2(16f, -13.5f),
            new Vector2(0f, -27f), new Vector2(-16f, -13.5f), new Vector2(-16f, 13.5f), Vector2.zero,
        };
        var segments = new Image[positions.Length];
        for (int index = 0; index < segments.Length; ++index)
        {
            Vector2 size = positions[index].x == 0f ? new Vector2(25f, 6f) : new Vector2(6f, 20f);
            segments[index] = CreateHudImage("Segment " + index, digit, InactiveSegment);
            Place(segments[index].rectTransform, center, size, positions[index]);
        }
        return segments;
    }

    void ShowOperationSeconds(int remaining)
    {
        displayedSeconds = remaining;
        Color color = remaining <= CriticalTimeSeconds ? AlarmSegment : ActiveSegment;
        DrawDisplayDigit(secondsTens, remaining / 10, color);
        DrawDisplayDigit(secondsOnes, remaining % 10, color);
        secondsUnit.color = color;
    }

    static void DrawDisplayDigit(Image[] segments, int digit, Color color)
    {
        int mask = DigitMasks[digit];
        for (int index = 0; index < segments.Length; ++index)
            segments[index].color = (mask & (1 << index)) == 0 ? InactiveSegment : color;
    }

    void UpdateStaminaGauge()
    {
        float fraction = operationPlayer.maxStamina > 0f
            ? Mathf.Clamp01(operationPlayer.stamina / operationPlayer.maxStamina) : 0f;
        Vector2 fillAnchor = staminaFill.rectTransform.anchorMax;
        if (!Mathf.Approximately(fillAnchor.x, fraction))
        {
            staminaFill.rectTransform.anchorMax = new Vector2(fraction, 1f);
            staminaFill.color = fraction <= 0.2f ? AlarmSegment : ActiveSegment;
        }
        int percent = Mathf.RoundToInt(fraction * 100f);
        if (percent == displayedStaminaPercent) return;
        displayedStaminaPercent = percent;
        staminaPercent.text = percent + "%";
    }
}
