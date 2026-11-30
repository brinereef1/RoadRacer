using System;
using UnityEngine;
using UnityEngine.EventSystems;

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

    public static void RequestUpshift() { upshift = true; }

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

public class NoUiClick : MonoBehaviour
{
}