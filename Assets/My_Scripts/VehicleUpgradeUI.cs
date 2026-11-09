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
    [SerializeField] private float vehicleShiftX = 3f;
    [Min(0.01f)] [SerializeField] private float vehicleShiftSmoothTime = 0.25f;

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
    [SerializeField] private bool useTestCoins = true;
    [SerializeField] private int testCoins = 1000;

    [Header("Text")]
    [SerializeField] private Color pendingColor = new Color(1f, 0.85f, 0.2f);

    private readonly Dictionary<Transform, Vector3> vehicleBases = new Dictionary<Transform, Vector3>();
    private string vehicle;
    private int[] saved;
    private int[] pending;
    private Color[] normalColors;
    private bool garageOpen;
    private float shift;
    private float shiftVelocity;
    private float appliedShift;
    private Coroutine fadeRoutine;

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

        if (useTestCoins) CoinWallet.Set(testCoins);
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

    private void Update()
    {
        float target = garageOpen ? vehicleShiftX : 0f;
        if (Mathf.Approximately(shift, target) && shiftVelocity == 0f) return;

        shift = Mathf.SmoothDamp(shift, target, ref shiftVelocity, vehicleShiftSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
        if (Mathf.Abs(shift - target) < 0.0005f && Mathf.Abs(shiftVelocity) < 0.001f)
        {
            shift = target;
            shiftVelocity = 0f;
        }
        ApplyShift();
    }

    private void ToggleGarage()
    {
        SetGarage(!garageOpen, false);
    }

    private void SetGarage(bool open, bool instant)
    {
        garageOpen = open;
        if (open) CaptureVehicleBases();

        if (garageButtonText != null) garageButtonText.text = open ? closeGarageText : openGarageText;

        // Disable vehicle selection as soon as the garage starts opening.
        if (open && selectButton != null) selectButton.interactable = false;

        if (instant)
        {
            shift = open ? vehicleShiftX : 0f;
            shiftVelocity = 0f;
            ApplyShift();
        }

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

    private void CaptureVehicleBases()
    {
        if (menu == null || menu.VehicleParent == null) return;

        foreach (Transform child in menu.VehicleParent)
            if (!vehicleBases.ContainsKey(child))
                vehicleBases.Add(child, child.localPosition - Vector3.right * appliedShift);
    }

    private void ApplyShift()
    {
        appliedShift = shift;

        if (menu == null || menu.VehicleParent == null) return;

        foreach (Transform child in menu.VehicleParent)
            if (vehicleBases.TryGetValue(child, out Vector3 basePos))
                child.localPosition = basePos + Vector3.right * shift;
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

        for (int i = 0; i < slots.Length; i++)
        {
            VehicleUpgrades.SetLevel(vehicle, slots[i].stat, pending[i]);
            saved[i] = pending[i];
        }
        VehicleUpgrades.Save();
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
        if (totalCostText != null) totalCostText.text = string.Format(totalCostFormat, pendingCost);
    }
}