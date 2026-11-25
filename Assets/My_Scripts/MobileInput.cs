using System;
using UnityEngine;
using UnityEngine.EventSystems;

// The touch buttons write here, the CarController reads it next to the keyboard. So the touch buttons use exactly the same
// mechanics as the keys (gear rules, braking, nitro...) and keyboard and touch can be used together.
public static class MobileInput
{
    public static bool Throttle;
    public static bool Brake;
    public static bool Left;
    public static bool Right;
    public static bool Nitro;

    private static bool upshift;
    private static bool downshift;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ResetAll();
    }

    /// <summary>One upshift press (consumed by the car).</summary>
    public static void RequestUpshift() { upshift = true; }

    /// <summary>One downshift press (consumed by the car).</summary>
    public static void RequestDownshift() { downshift = true; }

    public static bool ConsumeUpshift()
    {
        bool value = upshift;
        upshift = false;
        return value;
    }

    public static bool ConsumeDownshift()
    {
        bool value = downshift;
        downshift = false;
        return value;
    }

    /// <summary>Lets go of everything, so no button can stay stuck.</summary>
    public static void ResetAll()
    {
        Throttle = false;
        Brake = false;
        Left = false;
        Right = false;
        Nitro = false;
        upshift = false;
        downshift = false;
    }
}

// Tells when a finger is on a button and when it lets go (also when it slides off, or when the button is switched off).
// Works with several fingers at once, so throttle + steering + gear can be pressed together.
public class MobileHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public event Action<bool> HeldChanged;

    private bool held;

    public void OnPointerDown(PointerEventData eventData) { Set(true); }
    public void OnPointerUp(PointerEventData eventData) { Set(false); }
    public void OnPointerExit(PointerEventData eventData) { Set(false); }
    private void OnDisable() { Set(false); }

    private void Set(bool value)
    {
        if (held == value) return;
        held = value;
        HeldChanged?.Invoke(value);
    }
}

// Marker: the AudioManager does not add its UI click sound to buttons with this (hold buttons would click on every release).
public class NoUiClick : MonoBehaviour
{
}