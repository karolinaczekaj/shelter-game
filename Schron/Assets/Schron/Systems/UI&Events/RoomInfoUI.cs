using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;
using Schron.Core;
using Schron.Building;
using Schron.Residents;

namespace Schron.UI
{
    public class RoomInfoUI : MonoBehaviour
    {
        [Header("Referencje UI")]
        [SerializeField] private GameObject infoPanel;
        [SerializeField] private TextMeshProUGUI roomTitleText;
        [SerializeField] private TextMeshProUGUI workersText;
        [SerializeField] private TextMeshProUGUI upgradeCostText;
        [SerializeField] private Button upgradeButton;
        [SerializeField] private Button closeButton;

        [Header("Powiązane panele (opcjonalne)")]
        [SerializeField] private ResidentsListUI residentsListUI;

        [Header("Lista mieszkańców do przypisania")]
        [SerializeField] private Transform residentsListContainer;
        [SerializeField] private ScrollRect residentsScrollRect;

        [Header("Wygląd i czcionki listy mieszkańców")]
        [SerializeField] private float rowHeight = 42f;
        [SerializeField] private float residentFontSize = 22f;
        [SerializeField] private float buttonFontSize = 20f;
        [SerializeField] private float actionButtonWidth = 120f;
        [SerializeField] private float scrollSensitivity = 35f;

        [Header("Kolory")]
        [SerializeField] private Color affordableCostColor = Color.white;
        [SerializeField] private Color unaffordableCostColor = new Color(1f, 0.35f, 0.35f);
        [SerializeField] private Color assignFreeButtonColor = new Color(0.25f, 0.65f, 0.35f);
        [SerializeField] private Color assignBusyButtonColor = new Color(0.85f, 0.65f, 0.15f);
        [SerializeField] private Color removeButtonColor = new Color(0.75f, 0.25f, 0.25f);

        [SerializeField] private Color freeResidentTextColor = Color.white;
        [SerializeField] private Color busyResidentTextColor = new Color(1f, 0.88f, 0.35f);

        private Room selectedRoom;
        private bool isBuildModeActive;

        private void OnEnable()
        {
            ShelterActions.OnRoomUpgraded += HandleRoomUpgraded;
            ShelterActions.OnResourceChanged += HandleResourceChanged;
            ShelterActions.OnResidentAssigned += HandleResidentChanged;
            ShelterActions.OnResidentStateChanged += HandleResidentStateChanged;
        }

        private void OnDisable()
        {
            ShelterActions.OnRoomUpgraded -= HandleRoomUpgraded;
            ShelterActions.OnResourceChanged -= HandleResourceChanged;
            ShelterActions.OnResidentAssigned -= HandleResidentChanged;
            ShelterActions.OnResidentStateChanged -= HandleResidentStateChanged;
        }

        private void Awake()
        {
            if (upgradeButton != null)
                upgradeButton.onClick.AddListener(OnUpgradeClicked);

            if (closeButton != null)
                closeButton.onClick.AddListener(ClosePanel);

            if (residentsScrollRect != null)
                residentsScrollRect.scrollSensitivity = scrollSensitivity;
        }

        private void Start()
        {
            ClosePanel();
        }

        private void Update()
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (mouse == null) return;

            if (keyboard != null)
            {
                for (int i = 0; i < 7; i++)
                    if (keyboard[Key.Digit1 + i].wasPressedThisFrame) isBuildModeActive = true;

                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    isBuildModeActive = false;
                    ClosePanel();
                }
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                isBuildModeActive = false;
                ClosePanel();
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                    return;

                if (isBuildModeActive)
                {
                    isBuildModeActive = false;
                    return;
                }

                if (ShelterGrid.Instance != null && Camera.main != null)
                {
                    Vector3 world = Camera.main.ScreenToWorldPoint(mouse.position.ReadValue());
                    Vector2Int cell = ShelterGrid.Instance.WorldToCell(world);
                    Room clickedRoom = FindRoomCoveringCell(cell);

                    if (clickedRoom != null)
                        OpenForRoom(clickedRoom);
                    else
                        ClosePanel();
                }
            }
        }

        private Room FindRoomCoveringCell(Vector2Int cell)
        {
            foreach (var room in Room.AllRooms)
            {
                if (room == null || room.Data == null) continue;

                bool inX = cell.x >= room.GridPosition.x && cell.x < room.GridPosition.x + room.Data.size.x;
                bool inY = cell.y >= room.GridPosition.y && cell.y < room.GridPosition.y + room.Data.size.y;

                if (inX && inY)
                    return room;
            }
            return null;
        }

        public void OpenForRoom(Room room)
        {
            if (residentsListUI != null)
                residentsListUI.ClosePanel();

            selectedRoom = room;
            if (infoPanel != null)
                infoPanel.SetActive(true);

            if (residentsScrollRect != null)
            {
                residentsScrollRect.scrollSensitivity = scrollSensitivity;
                residentsScrollRect.verticalNormalizedPosition = 1f;
            }

            RefreshUI();
        }

        public void ClosePanel()
        {
            selectedRoom = null;
            if (infoPanel != null)
                infoPanel.SetActive(false);
        }

        private void OnUpgradeClicked()
        {
            if (selectedRoom == null) return;

            if (EventManager.Instance != null && EventManager.Instance.HasPendingDecision)
            {
                GameEvents.Notify("Najpierw podejmij decyzję w bieżącym wydarzeniu!");
                return;
            }

            if (selectedRoom.TryUpgrade())
                RefreshUI();
        }

        private void HandleRoomUpgraded(Vector2Int pos, int newLevel)
        {
            if (selectedRoom != null && selectedRoom.GridPosition == pos)
                RefreshUI();
        }

        private void HandleResourceChanged(ResourceType type, float newValue)
        {
            if (infoPanel != null && infoPanel.activeSelf && selectedRoom != null)
                RefreshUI();
        }

        private void HandleResidentChanged(ResidentData resident, Vector2Int pos)
        {
            if (infoPanel != null && infoPanel.activeSelf && selectedRoom != null)
                RefreshUI();
        }

        private void HandleResidentStateChanged(ResidentData resident, ResidentState state)
        {
            if (infoPanel != null && infoPanel.activeSelf && selectedRoom != null)
                RefreshUI();
        }

        private void RefreshUI()
        {
            if (selectedRoom == null || selectedRoom.Data == null) return;

            var data = selectedRoom.Data;

            if (roomTitleText != null)
                roomTitleText.text = $"{data.roomName} (Poz. {selectedRoom.Level}/{data.maxLevel})";

            if (workersText != null)
            {
                string roleLabel = (data.roomType == RoomType.Quarters || data.roomType == RoomType.Infirmary)
                    ? "Mieszkańcy"
                    : "Pracownicy";

                string roomHint = GetRoomRoleHint(selectedRoom);
                workersText.text = $"{roleLabel}: {selectedRoom.Workers.Count}/{selectedRoom.Capacity}{roomHint}";
            }

            bool isMax = selectedRoom.Level >= data.maxLevel;
            bool canAfford = !isMax && ResourceManager.Instance != null && ResourceManager.Instance.CanAfford(data.upgradeCost);

            if (upgradeCostText != null)
            {
                upgradeCostText.text = isMax ? "Maksymalny poziom" : $"Koszt ulepszenia: {FormatCost(data.upgradeCost)}";
                upgradeCostText.color = (isMax || canAfford) ? affordableCostColor : unaffordableCostColor;
            }

            if (upgradeButton != null)
                upgradeButton.interactable = canAfford;

            RefreshResidentsList();
        }

        private string GetRoomRoleHint(Room room)
        {
            var data = room.Data;
            if (data.roomType == RoomType.Quarters)
                return $"\nZwiększa limit miejsc w schronie (+{room.Capacity} łóżek)";

            if (data.roomType == RoomType.Infirmary)
            {
                int healPerDay = Mathf.RoundToInt(20f * (1f + 0.5f * (room.Level - 1)));
                return $"\nLeczy +{healPerDay} HP/dzień (wymaga prądu)";
            }

            string hint = data.producesResources
                ? $" | Statystyka: {GetStatLabel(data.requiredStat)}"
                : "";

            if (data.inputPerDay != null && data.inputPerDay.Count > 0)
                hint += $"\nZużywa: {FormatCost(data.inputPerDay)}/dzień";

            return hint;
        }

        private void RefreshResidentsList()
        {
            if (residentsListContainer == null) return;

            foreach (Transform child in residentsListContainer)
                Destroy(child.gameObject);

            if (ResidentManager.Instance == null || selectedRoom == null) return;

            var residents = ResidentManager.Instance.AllResidents;
            if (residents.Count == 0)
            {
                CreateInfoLabel("Brak mieszkańców w schronie");
                return;
            }

            foreach (var resident in residents)
            {
                if (resident == null) continue;
                CreateResidentRow(resident);
            }
        }

        private void CreateInfoLabel(string message)
        {
            GameObject row = new GameObject("EmptyInfo", typeof(RectTransform));
            row.transform.SetParent(residentsListContainer, false);

            var rect = row.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(0f, rowHeight);

            var layout = row.AddComponent<LayoutElement>();
            layout.preferredHeight = rowHeight;

            var text = row.AddComponent<TextMeshProUGUI>();
            text.text = message;
            text.fontSize = residentFontSize;
            text.color = new Color(0.8f, 0.8f, 0.8f);
            text.alignment = TextAlignmentOptions.Center;
        }

        private void CreateResidentRow(ResidentData resident)
        {
            bool isInThisRoom = selectedRoom.Workers.Contains(resident);
            bool isAssignedElsewhere = !isInThisRoom && resident.assignedRoomGridPos != new Vector2Int(-1, -1);

            GameObject row = new GameObject($"Row_{resident.residentName}", typeof(RectTransform));
            row.transform.SetParent(residentsListContainer, false);

            var rowRect = row.GetComponent<RectTransform>();
            rowRect.sizeDelta = new Vector2(0f, rowHeight);

            var rowLayout = row.AddComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 8f;
            rowLayout.padding = new RectOffset(6, 6, 2, 2);
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;

            var layoutElement = row.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = rowHeight;

            GameObject labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(row.transform, false);

            var labelLayout = labelGo.AddComponent<LayoutElement>();
            labelLayout.flexibleWidth = 1f;

            var labelText = labelGo.AddComponent<TextMeshProUGUI>();
            labelText.fontSize = residentFontSize;
            labelText.alignment = TextAlignmentOptions.MidlineLeft;
            labelText.overflowMode = TextOverflowModes.Ellipsis;
            labelText.textWrappingMode = TextWrappingModes.NoWrap;
            labelText.color = isAssignedElsewhere ? busyResidentTextColor : freeResidentTextColor;

            string statInfo = selectedRoom.Data.producesResources
                ? $" | {GetStatShortLabel(selectedRoom.Data.requiredStat)}:{resident.GetStat(selectedRoom.Data.requiredStat)}"
                : "";

            string stateInfo = isInThisRoom ? " [Tu]" : $" [{GetStateLabel(resident.currentState)}]";
            labelText.text = $"{resident.residentName} (HP:{resident.health}{statInfo}){stateInfo}";

            GameObject btnGo = new GameObject("ActionButton", typeof(RectTransform));
            btnGo.transform.SetParent(row.transform, false);

            var btnLayout = btnGo.AddComponent<LayoutElement>();
            btnLayout.preferredWidth = actionButtonWidth;

            var btnImage = btnGo.AddComponent<Image>();
            if (isInThisRoom)
                btnImage.color = removeButtonColor;
            else if (isAssignedElsewhere)
                btnImage.color = assignBusyButtonColor;
            else
                btnImage.color = assignFreeButtonColor;

            var button = btnGo.AddComponent<Button>();
            button.targetGraphic = btnImage;
            button.interactable = isInThisRoom || !selectedRoom.IsFull;

            GameObject btnTextGo = new GameObject("Text", typeof(RectTransform));
            btnTextGo.transform.SetParent(btnGo.transform, false);

            var btnTextRect = btnTextGo.GetComponent<RectTransform>();
            btnTextRect.anchorMin = Vector2.zero;
            btnTextRect.anchorMax = Vector2.one;
            btnTextRect.offsetMin = Vector2.zero;
            btnTextRect.offsetMax = Vector2.zero;

            var btnText = btnTextGo.AddComponent<TextMeshProUGUI>();
            btnText.text = isInThisRoom ? "Wypisz" : "Przypisz";
            btnText.fontSize = buttonFontSize;
            btnText.fontStyle = FontStyles.Bold;
            btnText.color = Color.white;
            btnText.alignment = TextAlignmentOptions.Center;

            ResidentData target = resident;
            button.onClick.AddListener(() =>
            {
                if (selectedRoom == null) return;

                if (isInThisRoom)
                    selectedRoom.Remove(target);
                else
                    selectedRoom.TryAssign(target);

                RefreshUI();
            });
        }

        private string FormatCost(List<ResourceAmount> cost)
        {
            if (cost == null || cost.Count == 0)
                return "Darmowe";

            List<string> parts = new List<string>();
            foreach (var c in cost)
                parts.Add($"{GetResourceLabel(c.type)}: {c.amount}");

            return string.Join(", ", parts);
        }

        private string GetResourceLabel(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Food:       return "Jedzenie";
                case ResourceType.Water:      return "Woda";
                case ResourceType.Energy:     return "Energia";
                case ResourceType.Scrap:      return "Złom";
                case ResourceType.Ore:        return "Ruda";
                case ResourceType.Components: return "Komponenty";
                default:                      return type.ToString();
            }
        }

        private string GetStatLabel(StatType stat)
        {
            switch (stat)
            {
                case StatType.Strength:     return "Siła";
                case StatType.Intelligence: return "Inteligencja";
                case StatType.Agility:      return "Zręczność";
                default:                    return stat.ToString();
            }
        }

        private string GetStatShortLabel(StatType stat)
        {
            switch (stat)
            {
                case StatType.Strength:     return "SIŁ";
                case StatType.Intelligence: return "INT";
                case StatType.Agility:      return "ZRĘ";
                default:                    return "";
            }
        }

        private string GetStateLabel(ResidentState state)
        {
            switch (state)
            {
                case ResidentState.Idle:         return "Wolny";
                case ResidentState.Working:      return "Pracuje";
                case ResidentState.Rest:         return "Odpoczywa";
                case ResidentState.Recovery:     return "Leczy się";
                case ResidentState.OnExpedition: return "Wyprawa";
                default:                         return state.ToString();
            }
        }
    }
}