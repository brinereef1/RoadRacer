using UnityEngine;

// Everything needed to continue an unfinished run later.
[System.Serializable]
public class RunSnapshot
{
    public string sceneName;
    public string vehicleName;

    public float carX;
    public float carZ;
    public float speedKmph;
    public int gear;
    public float nitrous;

    public int[] points;
    public float distance;
}

// Saves / loads the unfinished run (PlayerPrefs) and carries the "resume" request from the main menu to the game scene.
public static class RunSession
{
    private const string Key = "RunSession.Snapshot";

    public static bool ResumeRequested { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ResumeRequested = false;
    }

    public static bool HasSavedRun => TryLoad(out _);

    public static void Save(RunSnapshot snapshot)
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(snapshot));
        PlayerPrefs.Save();
    }

    public static bool TryLoad(out RunSnapshot snapshot)
    {
        snapshot = null;

        string json = PlayerPrefs.GetString(Key, string.Empty);
        if (string.IsNullOrEmpty(json)) return false;

        try { snapshot = JsonUtility.FromJson<RunSnapshot>(json); }
        catch { return false; }

        return snapshot != null &&
               !string.IsNullOrEmpty(snapshot.sceneName) &&
               !string.IsNullOrEmpty(snapshot.vehicleName);
    }

    public static void Clear()
    {
        if (!PlayerPrefs.HasKey(Key)) return;
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
    }
}