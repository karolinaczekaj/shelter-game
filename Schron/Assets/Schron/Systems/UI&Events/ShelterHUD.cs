using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using Schron.Core;
using Schron.Building;
using Schron.Residents;

namespace Schron.UI
{

    public class ShelterHUD : MonoBehaviour
    {
        [Header("Dzień i Tura")]
        [SerializeField] private TextMeshProUGUI dayText;
        [SerializeField] private Button nextDayButton;
        [SerializeField] private int victoryDay = 66;

        [Header("Zasoby Przetrwania")]
        [SerializeField] private TextMeshProUGUI foodText;
        [SerializeField] private TextMeshProUGUI waterText;
        [SerializeField] private TextMeshProUGUI energyText;
        [SerializeField] private TextMeshProUGUI moraleText;

        [Header("Materiały Budowlane")]
        [SerializeField] private TextMeshProUGUI scrapText;
        [SerializeField] private TextMeshProUGUI oreText;
        [SerializeField] private TextMeshProUGUI componentsText;

        [Header("Populacja i Kwatery")]
        [SerializeField] private TextMeshProUGUI populationText;

        [Header("Parametry zużycia mieszkańców (zgodne z ResidentNeeds)")]
        [SerializeField] private float foodPerResident = 1f;
        [SerializeField] private float waterPerResident = 1f;

        [Header("Przyciski i panele HUD (do ukrycia na koniec gry)")]
        [SerializeField] private GameObject openBuildMenuButton;
        [SerializeField] private GameObject openResidentsPanelButton;
        [SerializeField] private BuildMenuUI buildMenuUI;
        [SerializeField] private RoomInfoUI roomInfoUI;
        [SerializeField] private ResidentsListUI residentsListUI;

        [Header("Ostrzeżenia niskich zasobów")]
        [SerializeField] private float lowResourceThreshold = 20f;
        [SerializeField] private Color normalTextColor = Color.white;
        [SerializeField] private Color warningTextColor = Color.red;

        [Header("Ekran Końca Gry (Game Over / Wygrana)")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private TextMeshProUGUI gameOverTitleText;
        [SerializeField] private TextMeshProUGUI gameOverStatsText;
        [SerializeField] private Button restartButton;

        private int currentDay = 1;
        private int successfulExpeditions = 0;
        private bool isGameEnded = false;

        private readonly Dictionary<ResourceType, float> dailyNetChanges = new Dictionary<ResourceType, float>();

        private void OnEnable()
        {
            ShelterActions.OnDayStarted += UpdateDayUI;
            ShelterActions.OnResourceChanged += HandleResourceChanged;
            ShelterActions.OnRoomBuilt += HandleRoomBuilt;
            ShelterActions.OnRoomUpgraded += HandleRoomUpgraded;
            ShelterActions.OnResidentAssigned += HandleResidentAssigned;
            ShelterActions.OnResidentStateChanged += HandleResidentStateChanged;

            GameEvents.OnGameOver += ShowGameOverScreen;
            GameEvents.OnExpeditionReturned += HandleExpeditionReturned;

            if (nextDayButton != null)
                nextDayButton.onClick.AddListener(OnNextDayClicked);

            if (restartButton != null)
                restartButton.onClick.AddListener(RestartScene);
        }

        private void OnDisable()
        {
            ShelterActions.OnDayStarted -= UpdateDayUI;
            ShelterActions.OnResourceChanged -= HandleResourceChanged;
            ShelterActions.OnRoomBuilt -= HandleRoomBuilt;
            ShelterActions.OnRoomUpgraded -= HandleRoomUpgraded;
            ShelterActions.OnResidentAssigned -= HandleResidentAssigned;
            ShelterActions.OnResidentStateChanged -= HandleResidentStateChanged;

            GameEvents.OnGameOver -= ShowGameOverScreen;
            GameEvents.OnExpeditionReturned -= HandleExpeditionReturned;

            if (nextDayButton != null)
                nextDayButton.onClick.RemoveListener(OnNextDayClicked);

            if (restartButton != null)
                restartButton.onClick.RemoveListener(RestartScene);
        }

        private void Start()
        {
            if (gameOverPanel != null)
                gameOverPanel.SetActive(false);

            UpdateDayUI(currentDay);
            RefreshAllHUD();
        }

        private void Update()
        {
            if (isGameEnded)
                return;

            var kb = Keyboard.current;
            if (kb == null)
                return;

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                if (EventManager.Instance != null && EventManager.Instance.HasPendingDecision)
                    return;

                if (nextDayButton != null && nextDayButton.gameObject.activeInHierarchy && nextDayButton.interactable)
                {
                    OnNextDayClicked();
                }
            }
        }

        private void OnNextDayClicked()
        {
            if (isGameEnded) return;

            ShelterActions.DayEnded(currentDay);
            currentDay++;

            if (currentDay > victoryDay)
            {
                GameEvents.GameOver(true);
                return;
            }

            ShelterActions.DayStarted(currentDay);
            RefreshAllHUD();
        }

        private void UpdateDayUI(int day)
        {
            currentDay = day;
            if (dayText != null)
                dayText.text = $"Dzień {currentDay}";

            RefreshAllHUD();
        }

        private void HandleResourceChanged(ResourceType type, float newValue) => RefreshAllHUD();
        private void HandleRoomBuilt(RoomDataSO data, Vector2Int pos) => RefreshAllHUD();
        private void HandleRoomUpgraded(Vector2Int pos, int level) => RefreshAllHUD();
        private void HandleResidentAssigned(ResidentData resident, Vector2Int pos) => RefreshAllHUD();
        private void HandleResidentStateChanged(ResidentData resident, ResidentState state) => RefreshAllHUD();

        public void RefreshAllHUD()
        {
            RecalculateDailyBalance();
            UpdatePopulationUI();

            if (ResourceManager.Instance == null)
                return;

            UpdateResourceUI(ResourceType.Food, ResourceManager.Instance.Get(ResourceType.Food));
            UpdateResourceUI(ResourceType.Water, ResourceManager.Instance.Get(ResourceType.Water));
            UpdateResourceUI(ResourceType.Energy, ResourceManager.Instance.Get(ResourceType.Energy));
            UpdateResourceUI(ResourceType.Morale, ResourceManager.Instance.Get(ResourceType.Morale));
            UpdateResourceUI(ResourceType.Scrap, ResourceManager.Instance.Get(ResourceType.Scrap));
            UpdateResourceUI(ResourceType.Ore, ResourceManager.Instance.Get(ResourceType.Ore));
            UpdateResourceUI(ResourceType.Components, ResourceManager.Instance.Get(ResourceType.Components));
        }
        private void RecalculateDailyBalance()
        {
            dailyNetChanges.Clear();
            foreach (ResourceType t in System.Enum.GetValues(typeof(ResourceType)))
                dailyNetChanges[t] = 0f;

            var rm = ResourceManager.Instance;
            if (rm == null)
                return;
            foreach (var room in Room.AllRooms)
            {
                if (room == null || room.Data == null) continue;
                if (room.Data.roomType == RoomType.Generator && room.Data.producesResources && room.Workers.Count > 0)
                {
                    dailyNetChanges[room.Data.producedResource] += CalculateRoomProduction(room);
                }
            }

            float simulatedEnergy = rm.Get(ResourceType.Energy) + dailyNetChanges[ResourceType.Energy];

            Dictionary<ResourceType, float> simulatedStock = new Dictionary<ResourceType, float>();
            foreach (ResourceType t in System.Enum.GetValues(typeof(ResourceType)))
                simulatedStock[t] = rm.Get(t) + dailyNetChanges[t];

            foreach (var room in Room.AllRooms)
            {
                if (room == null || room.Data == null) continue;
                if (room.Data.roomType == RoomType.Generator) continue;

                float energyCost = room.Data.energyUpkeepPerDay;
                if (simulatedEnergy < energyCost)
                {
                    continue;
                }

                simulatedEnergy -= energyCost;
                dailyNetChanges[ResourceType.Energy] -= energyCost;

                if (room.Data.inputPerDay != null && room.Data.inputPerDay.Count > 0 && room.Workers.Count > 0)
                {
                    bool hasInputs = true;
                    foreach (var input in room.Data.inputPerDay)
                    {
                        if (simulatedStock[input.type] < input.amount)
                        {
                            hasInputs = false;
                            break;
                        }
                    }

                    if (!hasInputs)
                        continue;

                    foreach (var input in room.Data.inputPerDay)
                    {
                        simulatedStock[input.type] -= input.amount;
                        dailyNetChanges[input.type] -= input.amount;
                    }
                }

                if (room.Data.producesResources && room.Workers.Count > 0)
                {
                    float prod = CalculateRoomProduction(room);
                    dailyNetChanges[room.Data.producedResource] += prod;
                    simulatedStock[room.Data.producedResource] += prod;
                }
            }

            int residentsCount = ResidentManager.Instance != null ? ResidentManager.Instance.AllResidents.Count : 0;
            dailyNetChanges[ResourceType.Food] -= residentsCount * foodPerResident;
            dailyNetChanges[ResourceType.Water] -= residentsCount * waterPerResident;
        }

        private float CalculateRoomProduction(Room room)
        {
            float total = 0f;
            foreach (var worker in room.Workers)
            {
                if (worker == null) continue;
                int stat = worker.GetStat(room.Data.requiredStat);
                total += room.Data.baseProductionPerWorker * (0.5f + stat / 10f);
            }
            return total * (1f + 0.5f * (room.Level - 1));
        }

        private string FormatDailyDelta(ResourceType type)
        {
            if (!dailyNetChanges.TryGetValue(type, out float delta))
                return "";

            float rounded = Mathf.Round(delta * 10f) / 10f;

            if (rounded > 0.01f)
                return $"\n<size=85%><color=#55EE66>(+{rounded:0.#}/dzień)</color></size>";

            if (rounded < -0.01f)
                return $"\n<size=85%><color=#FF5555>({rounded:0.#}/dzień)</color></size>";

            return "\n<size=85%><color=#AAAAAA>(0/dzień)</color></size>";
        }

        public void UpdatePopulationUI()
        {
            if (populationText == null) return;

            int residentsCount = ResidentManager.Instance != null ? ResidentManager.Instance.AllResidents.Count : 0;
            int totalBeds = ShelterCapacity.GetTotalBeds();

            populationText.text = $"Mieszkańcy: {residentsCount}/{totalBeds}";
            populationText.color = residentsCount > totalBeds ? warningTextColor : normalTextColor;
        }

        private void UpdateResourceUI(ResourceType type, float newValue)
        {
            int val = Mathf.RoundToInt(newValue);
            Color survivalColor = newValue < lowResourceThreshold ? warningTextColor : normalTextColor;
            string deltaStr = FormatDailyDelta(type);

            switch (type)
            {
                case ResourceType.Food:
                    if (foodText != null) { foodText.text = $"Jedzenie: {val}{deltaStr}"; foodText.color = survivalColor; }
                    break;
                case ResourceType.Water:
                    if (waterText != null) { waterText.text = $"Woda: {val}{deltaStr}"; waterText.color = survivalColor; }
                    break;
                case ResourceType.Energy:
                    if (energyText != null) { energyText.text = $"Energia: {val}{deltaStr}"; energyText.color = survivalColor; }
                    break;
                case ResourceType.Morale:
                    if (moraleText != null) { moraleText.text = $"Morale: {val}%"; moraleText.color = survivalColor; }
                    break;
                case ResourceType.Scrap:
                    if (scrapText != null) { scrapText.text = $"Złom: {val}{deltaStr}"; scrapText.color = normalTextColor; }
                    break;
                case ResourceType.Ore:
                    if (oreText != null) { oreText.text = $"Ruda: {val}{deltaStr}"; oreText.color = normalTextColor; }
                    break;
                case ResourceType.Components:
                    if (componentsText != null) { componentsText.text = $"Komponenty: {val}{deltaStr}"; componentsText.color = normalTextColor; }
                    break;
            }
        }

        private void HandleExpeditionReturned(ResidentData resident, bool success)
        {
            if (success)
                successfulExpeditions++;
        }

        private void ShowGameOverScreen(bool won)
        {
            isGameEnded = true;

            if (BuildManager.Instance != null)
                BuildManager.Instance.SelectRoom(null);

            if (buildMenuUI != null)
                buildMenuUI.CloseShop();

            if (roomInfoUI != null)
                roomInfoUI.ClosePanel();

            if (residentsListUI != null)
                residentsListUI.ClosePanel();

            if (nextDayButton != null)
                nextDayButton.gameObject.SetActive(false);

            if (openBuildMenuButton != null)
                openBuildMenuButton.SetActive(false);

            if (openResidentsPanelButton != null)
                openResidentsPanelButton.SetActive(false);

            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(true);
                gameOverPanel.transform.SetAsLastSibling();
            }

            if (gameOverTitleText != null)
            {
                gameOverTitleText.text = won ? "PRZETRWAŁEŚ KATASTROFĘ!" : "SCHRON UPADŁ";
                gameOverTitleText.color = won ? Color.green : Color.red;
            }

            if (gameOverStatsText != null)
            {
                int survivedDays = won ? victoryDay : currentDay;
                gameOverStatsText.text =
                    $"Przetrwane dni: {survivedDays}\n" +
                    $"Udane ekspedycje: {successfulExpeditions}";
            }
        }

        private void RestartScene()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        [ContextMenu("Test: Niskie zasoby (< 20)")]
        private void TestLowResources()
        {
            ShelterActions.ResourceChanged(ResourceType.Food, 15);
            ShelterActions.ResourceChanged(ResourceType.Water, 8);
            ShelterActions.ResourceChanged(ResourceType.Energy, 45);
            ShelterActions.ResourceChanged(ResourceType.Morale, 19);
        }

        [ContextMenu("Test: Symuluj Przegraną")]
        private void TestDefeat()
        {
            GameEvents.GameOver(false);
        }
    }
}