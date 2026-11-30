using UnityEngine;

public static class CoinWallet
{
    private const string Key = "Coins";

    public static event System.Action<int> Changed;

    public static int Coins => PlayerPrefs.GetInt(Key, 0);

    public static void Set(int amount)
    {
        PlayerPrefs.SetInt(Key, Mathf.Max(0, amount));
        PlayerPrefs.Save();
        Changed?.Invoke(Coins);
    }

    public static void Add(int amount)
    {
        Set(Coins + amount);
    }

    public static bool TrySpend(int amount)
    {
        if (amount < 0 || amount > Coins) return false;
        Set(Coins - amount);
        return true;
    }
}