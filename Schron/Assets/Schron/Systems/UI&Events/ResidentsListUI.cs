using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using Schron.Core;
using Schron.Residents;

namespace Schron.UI
{
    public class ResidentsListUI : MonoBehaviour
    {
        [Header("Referencje UI")]
        [SerializeField] private GameObject residentsPanel;
        [SerializeField] private Transform listContainer;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private Button openPanelButton;

        [Header("Powiązane panele (opcjonalne)")]
        [SerializeField] private RoomInfoUI roomInfoUI;

        [Header("Wygląd i czcionki")]
        [SerializeField] private float rowHeight = 56f;
        [SerializeField] private float titleFontSize = 21f;
        [SerializeField] private float detailsFontSize = 18f;
        [SerializeField] private float scrollSensitivity = 35f;

        [Header("Kolory")]
        [SerializeField] private Color rowBackgroundColor = new Color(0.18f, 0.2f, 0.24f, 0.85f);
        [SerializeField] private Color normalTextColor = Color.white;
        [SerializeField] private Color warningTextColor = new Color(1f, 0.35f, 0.35f);
        [SerializeField] private Color bestStatColor = new Color(1f, 0.85f, 0.3f);

        private void Awake()
        {
            if (openPanelButton != null)
                openPanelButton.onClick.AddListener(TogglePanel);

            if (scrollRect != null)
                scrollRect.scrollSensitivity = scrollSensitivity;
        }

        private void OnEnable()
        {
            ShelterActions.OnDayStarted += HandleDayStarted;
            ShelterActions.OnResidentAssigned += HandleResidentAssigned;
            ShelterActions.OnResidentStateChanged += HandleResidentStateChanged;
        }

        private void OnDisable()
        {
            ShelterActions.OnDayStarted -= HandleDayStarted;
            ShelterActions.OnResidentAssigned -= HandleResidentAssigned;
            ShelterActions.OnResidentStateChanged -= HandleResidentStateChanged;
        }

        private void Start()
        {
            ClosePanel();
        }

        private void Update()
        {
            if (residentsPanel == null || !residentsPanel.activeSelf)
                return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                ClosePanel();
        }

        public void TogglePanel()
        {
            if (residentsPanel == null) return;

            if (residentsPanel.activeSelf)
                ClosePanel();
            else
                OpenPanel();
        }

        public void OpenPanel()
        {
            if (residentsPanel == null) return;

            if (roomInfoUI != null)
                roomInfoUI.ClosePanel();

            residentsPanel.SetActive(true);

            if (scrollRect != null)
            {
                scrollRect.scrollSensitivity = scrollSensitivity;
                scrollRect.verticalNormalizedPosition = 1f;
            }

            RefreshList();
        }

        public void ClosePanel()
        {
            if (residentsPanel != null)
                residentsPanel.SetActive(false);
        }

        private void HandleDayStarted(int day)
        {
            if (residentsPanel != null && residentsPanel.activeSelf)
                RefreshList();
        }

        private void HandleResidentAssigned(ResidentData resident, Vector2Int pos)
        {
            if (residentsPanel != null && residentsPanel.activeSelf)
                RefreshList();
        }

        private void HandleResidentStateChanged(ResidentData resident, ResidentState state)
        {
            if (residentsPanel != null && residentsPanel.activeSelf)
                RefreshList();
        }

        public void RefreshList()
        {
            if (listContainer == null) return;

            foreach (Transform child in listContainer)
                Destroy(child.gameObject);

            if (ResidentManager.Instance == null)
                return;

            var residents = ResidentManager.Instance.AllResidents;
            if (residents.Count == 0)
            {
                CreateEmptyLabel("Brak mieszkańców w schronie");
                return;
            }

            foreach (var resident in residents)
            {
                if (resident == null) continue;
                CreateResidentCard(resident);
            }
        }

        private void CreateEmptyLabel(string message)
        {
            GameObject row = new GameObject("EmptyLabel", typeof(RectTransform));
            row.transform.SetParent(listContainer, false);

            var rect = row.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(0f, rowHeight);

            var layout = row.AddComponent<LayoutElement>();
            layout.preferredHeight = rowHeight;

            var text = row.AddComponent<TextMeshProUGUI>();
            text.text = message;
            text.fontSize = titleFontSize;
            text.color = new Color(0.8f, 0.8f, 0.8f);
            text.alignment = TextAlignmentOptions.Center;
        }

        private void CreateResidentCard(ResidentData resident)
        {
            GameObject card = new GameObject($"Resident_{resident.residentName}", typeof(RectTransform));
            card.transform.SetParent(listContainer, false);

            var cardRect = card.GetComponent<RectTransform>();
            cardRect.sizeDelta = new Vector2(0f, rowHeight);

            var bg = card.AddComponent<Image>();
            bg.color = rowBackgroundColor;

            var cardLayout = card.AddComponent<VerticalLayoutGroup>();
            cardLayout.padding = new RectOffset(10, 10, 4, 4);
            cardLayout.spacing = 2f;
            cardLayout.childControlWidth = true;
            cardLayout.childControlHeight = true;
            cardLayout.childForceExpandWidth = true;
            cardLayout.childForceExpandHeight = true;

            var layoutElement = card.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = rowHeight;

            GameObject topLine = new GameObject("TopLine", typeof(RectTransform));
            topLine.transform.SetParent(card.transform, false);

            var topText = topLine.AddComponent<TextMeshProUGUI>();
            topText.fontSize = titleFontSize;
            topText.fontStyle = FontStyles.Bold;
            topText.alignment = TextAlignmentOptions.MidlineLeft;
            topText.color = normalTextColor;
            topText.text = $"{resident.residentName}  <color=#B8C4D4><size=85%>[{GetLocationLabel(resident)}]</size></color>";

            GameObject bottomLine = new GameObject("BottomLine", typeof(RectTransform));
            bottomLine.transform.SetParent(card.transform, false);

            var bottomText = bottomLine.AddComponent<TextMeshProUGUI>();
            bottomText.fontSize = detailsFontSize;
            bottomText.alignment = TextAlignmentOptions.MidlineLeft;
            bottomText.color = normalTextColor;

            string hpColor = resident.health < 40 ? ColorUtility.ToHtmlStringRGB(warningTextColor) : "FFFFFF";
            string moraleColor = resident.morale < 30 ? ColorUtility.ToHtmlStringRGB(warningTextColor) : "FFFFFF";
            string bestHex = ColorUtility.ToHtmlStringRGB(bestStatColor);

            int maxStat = Mathf.Max(resident.strength, Mathf.Max(resident.intelligence, resident.agility));

            string strText = resident.strength == maxStat
                ? $"<color=#{bestHex}><b>SIŁ:{resident.strength}</b></color>"
                : $"SIŁ:{resident.strength}";

            string intText = resident.intelligence == maxStat
                ? $"<color=#{bestHex}><b>INT:{resident.intelligence}</b></color>"
                : $"INT:{resident.intelligence}";

            string agiText = resident.agility == maxStat
                ? $"<color=#{bestHex}><b>ZRĘ:{resident.agility}</b></color>"
                : $"ZRĘ:{resident.agility}";

            bottomText.text =
                $"<color=#{hpColor}>HP:{resident.health}</color> | " +
                $"<color=#{moraleColor}>Morale:{resident.morale}</color>   |   " +
                $"{strText}  {intText}  {agiText}";
        }

        private string GetLocationLabel(ResidentData resident)
        {
            if (resident.currentState == ResidentState.OnExpedition)
                return "Na wyprawie";

            if (resident.assignedRoomGridPos != new Vector2Int(-1, -1))
            {
                Room assignedRoom = Room.GetRoomAt(resident.assignedRoomGridPos);
                if (assignedRoom != null && assignedRoom.Data != null)
                    return $"{assignedRoom.Data.roomName} ({GetStateLabel(resident.currentState)})";
            }

            return GetStateLabel(resident.currentState);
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