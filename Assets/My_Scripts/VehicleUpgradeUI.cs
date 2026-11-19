using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class VehicleUpgradeUI : MonoBehaviour
{
    [System.Serializable]
    public class StatSlot
    {
        public UpgradeStat stat;
        public Image fillImage;
        public TMP_Text valueText;
        public Button upgradeButton;
        public string format = "{0:0.#}/{1:0.#}";
    }

    [Header("References (auto-found if empty)")]
    [SerializeField] private MainMenuUIManager menu;
    [SerializeField] private VehicleUpgradeConfig config;

    [Header("Stats")]
    [SerializeField] private StatSlot[] slots =
    {
        new StatSlot { stat = UpgradeStat.TopSpeed, format = "{0:0}/{1:0} km/h" },
        new StatSlot { stat = UpgradeStat.Handling, format = "{0:0.0}/{1:0.0}" },
        new StatSlot { stat = UpgradeStat.Braking, format = "{0:0}/{1:0}" },
        new StatSlot { stat = UpgradeStat.Nitrous, format = "{0:0.0}/{1:0.0} s" }
    };

    [Header("Buttons")]
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button resetButton;
    [SerializeField] private Button selectButton;

    [Header("Garage")]
    [SerializeField] private Button garageButton;
    [SerializeField] private TMP_Text garageButtonText;
    [SerializeField] private CanvasGroup garagePanel;
    [SerializeField] private string openGarageText = "Open Garage";
    [SerializeField] private string closeGarageText = "Close Garage";
    [Min(0f)] [SerializeField] private float garageFadeTime = 0.25f;

    [Header("Rules")]
    [Min(1)] [SerializeField] private int maxLevel = 5;
    [Min(0)] [SerializeField] private int baseCost = 100;
    [Min(0)] [SerializeField] private int costStep = 50;
    [SerializeField] private bool refundOnReset = false;

    [Header("Coins")]
    [SerializeField] private TMP_Text coinsText;
    [SerializeField] private string coinsFormat = "Coins: {0}";
    [SerializeField] private TMP_Text totalCostText;
    [SerializeField] private string totalCostFormat = "Cost: {0}";

    [Header("Effects")]
    [Tooltip("Celebration effects when the upgrade is confirmed. Created automatically with default settings if empty.")]
    [SerializeField] private UpgradeEffects effects;
    [Tooltip("Seconds the Cost text takes to count down to 0 after confirming.")]
    [Min(0f)] [SerializeField] private float costCountDownTime = 0.6f;

    [Header("Text")]
    [SerializeField] private Color pendingColor = new Color(1f, 0.85f, 0.2f);

    private string vehicle;
    private int[] saved;
    private int[] pending;
    private Color[] normalColors;
    private bool garageOpen;
    private Coroutine fadeRoutine;
    private Coroutine costRoutine;

    private void Awake()
    {
        saved = new int[slots.Length];
        pending = new int[slots.Length];
        normalColors = new Color[slots.Length];

        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;
            StatSlot slot = slots[i];
            if (slot.upgradeButton != null) slot.upgradeButton.onClick.AddListener(() => Upgrade(index));
            if (slot.valueText != null) normalColors[i] = slot.valueText.color;
            if (slot.fillImage != null) slot.fillImage.type = Image.Type.Filled;
        }

        if (confirmButton != null) confirmButton.onClick.AddListener(Confirm);
        if (resetButton != null) resetButton.onClick.AddListener(ResetAll);
        if (garageButton != null) garageButton.onClick.AddListener(ToggleGarage);

        if (effects == null) effects = FindAnyObjectByType<UpgradeEffects>();
        if (effects == null) effects = new GameObject("UpgradeEffects").AddComponent<UpgradeEffects>();
    }

    private void OnEnable()
    {
        if (menu == null) menu = FindAnyObjectByType<MainMenuUIManager>(FindObjectsInactive.Include);

        CoinWallet.Changed += OnCoinsChanged;
        SetGarage(false, true);

        if (menu != null)
        {
            menu.VehicleChanged += Refresh;
            Refresh(menu.CurrentVehicleName);
        }
    }

    private void OnDisable()
    {
        costRoutine = null;
        CoinWallet.Changed -= OnCoinsChanged;
        if (menu != null) menu.VehicleChanged -= Refresh;
        SetGarage(false, true);
    }

    private void OnDestroy()
    {
        if (confirmButton != null) confirmButton.onClick.RemoveListener(Confirm);
        if (resetButton != null) resetButton.onClick.RemoveListener(ResetAll);
        if (garageButton != null) garageButton.onClick.RemoveListener(ToggleGarage);
        for (int i = 0; i < slots.Length; i++)
            if (slots[i].upgradeButton != null) slots[i].upgradeButton.onClick.RemoveAllListeners();
    }

    private void ToggleGarage()
    {
        SetGarage(!garageOpen, false);
    }

    private void SetGarage(bool open, bool instant)
    {
        garageOpen = open;
        if (menu != null) menu.SetGarageView(open, instant);

        if (garageButtonText != null) garageButtonText.text = open ? closeGarageText : openGarageText;

        // Disable vehicle selection as soon as the garage starts opening.
        if (open && selectButton != null) selectButton.interactable = false;

        if (garagePanel == null)
        {
            if (selectButton != null && !open) selectButton.interactable = true;
            return;
        }

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);

        if (!open && garagePanel.alpha <= 0f && selectButton != null)
            selectButton.interactable = true;

        if (instant || garageFadeTime <= 0f || !isActiveAndEnabled)
        {
            garagePanel.alpha = open ? 1f : 0f;
            garagePanel.interactable = open;
            garagePanel.blocksRaycasts = open;
            if (selectButton != null) selectButton.interactable = !open;
            return;
        }

        fadeRoutine = StartCoroutine(FadeGarage(open));
    }

    private IEnumerator FadeGarage(bool open)
    {
        garagePanel.interactable = open;
        if (open) garagePanel.blocksRaycasts = true;

        float start = garagePanel.alpha;
        float target = open ? 1f : 0f;
        float t = 0f;

        while (t < garageFadeTime)
        {
            t += Time.unscaledDeltaTime;
            garagePanel.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / garageFadeTime));
            yield return null;
        }

        garagePanel.alpha = target;
        garagePanel.blocksRaycasts = open;
        if (selectButton != null) selectButton.interactable = garagePanel.alpha <= 0f;
        fadeRoutine = null;
    }

    private void OnCoinsChanged(int coins)
    {
        UpdateUI();
    }

    private void Refresh(string vehicleName)
    {
        vehicle = vehicleName;
        for (int i = 0; i < slots.Length; i++)
        {
            saved[i] = Mathf.Min(maxLevel, VehicleUpgrades.GetLevel(vehicle, slots[i].stat));
            pending[i] = saved[i];
        }
        UpdateUI();
    }

    private int CostOfLevel(int level)
    {
        return baseCost + level * costStep;
    }

    private int PendingCost()
    {
        int total = 0;
        for (int i = 0; i < slots.Length; i++)
            for (int l = saved[i]; l < pending[i]; l++)
                total += CostOfLevel(l);
        return total;
    }

    private bool CanUpgrade(int i)
    {
        if (string.IsNullOrEmpty(vehicle) || pending[i] >= maxLevel) return false;
        return PendingCost() + CostOfLevel(pending[i]) <= CoinWallet.Coins;
    }

    private void Upgrade(int i)
    {
        if (!CanUpgrade(i)) return;
        pending[i]++;
        UpdateUI();
    }

    private void Confirm()
    {
        int cost = PendingCost();
        if (cost <= 0 || !CoinWallet.TrySpend(cost)) return;

        bool[] upgraded = new bool[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            upgraded[i] = pending[i] > saved[i];
            VehicleUpgrades.SetLevel(vehicle, slots[i].stat, pending[i]);
            saved[i] = pending[i];
        }
        VehicleUpgrades.Save();
        UpdateUI();

        PlayConfirmEffects(upgraded, cost);
    }

    // The celebration: sparks, ring, glow and a size punch on the vehicle, a camera punch, and the upgraded stats
    // light up one after another while the cost counts down.
    private void PlayConfirmEffects(bool[] upgraded, int cost)
    {
        if (effects == null) return;

        Transform vehicleTransform = menu != null ? menu.CurrentVehicleTransform : null;
        Camera showroomCamera = menu != null ? menu.VehicleCamera : null;

        effects.PlayVehicle(vehicleTransform, showroomCamera);
        effects.PlayScreenFlash();
        effects.PlayBanner();

        if (confirmButton != null) effects.PunchUI(confirmButton.transform, 0f, 0.12f);

        float delay = 0.1f;
        for (int i = 0; i < slots.Length; i++)
        {
            if (!upgraded[i]) continue;

            StatSlot slot = slots[i];

            if (slot.fillImage != null)
            {
                effects.FlashGraphic(slot.fillImage, effects.HighlightColor, 0.7f, delay);
                effects.PunchUI(slot.fillImage.transform, delay, 0.08f);
            }

            if (slot.valueText != null)
            {
                effects.FlashGraphic(slot.valueText, effects.AccentColor, 0.9f, delay);
                effects.PunchUI(slot.valueText.transform, delay, 0.35f);
            }

            delay += 0.12f;
        }

        if (coinsText != null)
        {
            effects.FlashGraphic(coinsText, effects.AccentColor, 0.8f, 0.05f);
            effects.PunchUI(coinsText.transform, 0.05f, 0.2f);
        }

        if (totalCostText != null && costCountDownTime > 0f && isActiveAndEnabled)
        {
            if (costRoutine != null) StopCoroutine(costRoutine);
            costRoutine = StartCoroutine(CostCountDown(cost));
        }
    }

    private IEnumerator CostCountDown(int from)
    {
        float t = 0f;
        while (t < costCountDownTime)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / costCountDownTime));
            totalCostText.text = string.Format(totalCostFormat, Mathf.RoundToInt(Mathf.Lerp(from, 0f, k)));
            yield return null;
        }

        costRoutine = null;
        UpdateUI();
    }

    private void ResetAll()
    {
        if (string.IsNullOrEmpty(vehicle)) return;

        if (refundOnReset)
        {
            int refund = 0;
            for (int i = 0; i < slots.Length; i++)
                for (int l = 0; l < saved[i]; l++)
                    refund += CostOfLevel(l);
            CoinWallet.Add(refund);
        }

        VehicleUpgrades.ResetVehicle(vehicle);
        for (int i = 0; i < slots.Length; i++)
        {
            saved[i] = 0;
            pending[i] = 0;
        }
        UpdateUI();
    }

    private void UpdateUI()
    {
        if (saved == null) return;

        int pendingCost = PendingCost();
        bool anyLevel = false;

        for (int i = 0; i < slots.Length; i++)
        {
            StatSlot slot = slots[i];
            if (pending[i] > 0 || saved[i] > 0) anyLevel = true;

            if (slot.fillImage != null) slot.fillImage.fillAmount = (float)pending[i] / maxLevel;

            if (slot.valueText != null)
            {
                slot.valueText.text = config != null
                    ? string.Format(slot.format, config.ValueAt(slot.stat, pending[i]), config.ValueAt(slot.stat, maxLevel))
                    : string.Format("{0}/{1}", pending[i], maxLevel);
                slot.valueText.color = pending[i] > saved[i] ? pendingColor : normalColors[i];
            }

            if (slot.upgradeButton != null) slot.upgradeButton.interactable = CanUpgrade(i);
        }

        if (confirmButton != null) confirmButton.interactable = pendingCost > 0;
        if (resetButton != null) resetButton.interactable = anyLevel;
        if (coinsText != null) coinsText.text = string.Format(coinsFormat, CoinWallet.Coins - pendingCost);
        if (totalCostText != null && costRoutine == null) totalCostText.text = string.Format(totalCostFormat, pendingCost);
    }
}