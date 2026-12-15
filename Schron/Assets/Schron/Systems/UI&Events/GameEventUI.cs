using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using Schron.Core;
using Schron.Building;


namespace Schron.UI
{
    public class GameEventUI : MonoBehaviour
    {
        [Header("Główne okno wydarzenia")]
        [SerializeField] private GameObject eventPanel;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private Transform choicesContainer;
        [SerializeField] private Button hideEventButton;

        [Header("Przycisk powrotu do schowanego wydarzenia (zasłania Następny dzień)")]
        [SerializeField] private Button returnToEventButton;
        [SerializeField] private GameObject nextDayButton;

        [Header("Powiązane panele (opcjonalnie)")]
        [SerializeField] private BuildMenuUI buildMenuUI;
        [SerializeField] private RoomInfoUI roomInfoUI;
        [SerializeField] private ResidentsListUI residentsListUI;

        [Header("Wygląd i wymiary przycisków opcji")]
        [SerializeField] private float choiceButtonHeight = 52f;
        [SerializeField] private float minButtonWidth = 420f;
        [SerializeField] private float maxButtonWidth = 760f;
        [SerializeField] private float horizontalTextPadding = 48f;
        [SerializeField] private float choiceFontSize = 20f;

        [Header("Kolory przycisków")]
        [SerializeField] private Color enabledChoiceColor = new Color(0.20f, 0.42f, 0.62f);
        [SerializeField] private Color highlightedChoiceColor = new Color(0.32f, 0.64f, 0.88f);
        [SerializeField] private Color disabledChoiceColor = new Color(0.35f, 0.35f, 0.35f, 0.75f);

        private class ChoiceButtonEntry
        {
            public Button button;
            public Image background;
            public RectTransform rectTransform;
            public LayoutElement layoutElement;
            public TextMeshProUGUI label;
            public bool interactable;
            public UnityEngine.Events.UnityAction action;
        }

        private readonly List<ChoiceButtonEntry> spawnedButtons = new List<ChoiceButtonEntry>();
        private int selectedButtonIndex = -1;
        private bool isGameEnded = false;

        private void Awake()
        {
            if (hideEventButton != null)
                hideEventButton.onClick.AddListener(HideEventWindow);

            if (returnToEventButton != null)
                returnToEventButton.onClick.AddListener(ShowEventWindow);
        }

        private void OnEnable()
        {
            GameEvents.OnGameEventTriggered += HandleEventTriggered;
            GameEvents.OnGameEventResolved += HandleEventResolved;
            GameEvents.OnGameOver += HandleGameOver;
            ShelterActions.OnDayStarted += HandleDayStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnGameEventTriggered -= HandleEventTriggered;
            GameEvents.OnGameEventResolved -= HandleEventResolved;
            GameEvents.OnGameOver -= HandleGameOver;
            ShelterActions.OnDayStarted -= HandleDayStarted;
        }

        private void Start()
        {
            if (eventPanel != null)
                eventPanel.SetActive(false);

            if (returnToEventButton != null)
                returnToEventButton.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (isGameEnded || eventPanel == null || !eventPanel.activeSelf || spawnedButtons.Count == 0)
                return;

            var kb = Keyboard.current;
            if (kb == null)
                return;

            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)
            {
                MoveSelection(1);
            }

            else if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)
            {
                MoveSelection(-1);
            }
            else if (kb.spaceKey.wasPressedThisFrame)
            {
                ConfirmSelectedOption();
            }
        }

        private void HandleGameOver(bool won)
        {
            isGameEnded = true;

            if (eventPanel != null)
                eventPanel.SetActive(false);

            if (returnToEventButton != null)
                returnToEventButton.gameObject.SetActive(false);
        }

        private void HandleDayStarted(int day)
        {
            if (isGameEnded) return;

            if (EventManager.Instance != null && EventManager.Instance.CurrentDelayedResult != null)
            {
                ShowDelayedResultWindow(EventManager.Instance.CurrentDelayedResult);
            }
        }

        private void HandleEventTriggered(GameEventSO ev)
        {
            ShowEventWindow();
        }

        private void HandleEventResolved(GameEventSO ev, int choiceIndex)
        {
            CloseAllEventUI();
        }

        public void ShowEventWindow()
        {
            if (isGameEnded || EventManager.Instance == null) return;

            if (EventManager.Instance.CurrentDelayedResult != null)
            {
                ShowDelayedResultWindow(EventManager.Instance.CurrentDelayedResult);
                return;
            }

            var ctx = EventManager.Instance.CurrentEvent;
            if (ctx == null || ctx.eventData == null) return;

            CloseOtherPanels();

            if (titleText != null)
                titleText.text = ctx.formattedTitle;

            if (descriptionText != null)
                descriptionText.text = ctx.formattedDescription;

            if (hideEventButton != null)
                hideEventButton.gameObject.SetActive(true);

            if (returnToEventButton != null)
                returnToEventButton.gameObject.SetActive(false);

            if (nextDayButton != null)
                nextDayButton.SetActive(false);

            BuildChoiceButtons(ctx);

            if (eventPanel != null)
            {
                eventPanel.SetActive(true);
                eventPanel.transform.SetAsLastSibling();
            }

            AdjustChoiceButtonsWidth();
        }

        private void ShowDelayedResultWindow(EventManager.DelayedEventResult result)
        {
            if (isGameEnded) return;

            CloseOtherPanels();

            if (titleText != null)
                titleText.text = result.title;

            if (descriptionText != null)
                descriptionText.text = result.description;

            if (hideEventButton != null)
                hideEventButton.gameObject.SetActive(false);

            if (returnToEventButton != null)
                returnToEventButton.gameObject.SetActive(false);

            if (nextDayButton != null)
                nextDayButton.SetActive(false);

            ClearChoices();
            CreateSingleButton("Kontynuuj", true, () =>
            {
                if (EventManager.Instance != null)
                    EventManager.Instance.AcknowledgeDelayedResult();

                CloseAllEventUI();
            });

            SelectFirstAvailableButton();

            if (eventPanel != null)
            {
                eventPanel.SetActive(true);
                eventPanel.transform.SetAsLastSibling();
            }

            AdjustChoiceButtonsWidth();
        }

        private void CloseOtherPanels()
        {
            if (BuildManager.Instance != null)
                BuildManager.Instance.SelectRoom(null);

            if (buildMenuUI != null)
                buildMenuUI.CloseShop();

            if (roomInfoUI != null)
                roomInfoUI.ClosePanel();

            if (residentsListUI != null)
                residentsListUI.ClosePanel();
        }

        public void HideEventWindow()
        {
            if (eventPanel != null)
                eventPanel.SetActive(false);

            if (nextDayButton != null)
                nextDayButton.SetActive(false);

            if (returnToEventButton != null)
            {
                returnToEventButton.gameObject.SetActive(true);
                returnToEventButton.transform.SetAsLastSibling();
            }
        }

        private void CloseAllEventUI()
        {
            ClearChoices();

            if (eventPanel != null)
                eventPanel.SetActive(false);

            if (returnToEventButton != null)
                returnToEventButton.gameObject.SetActive(false);

            if (nextDayButton != null)
                nextDayButton.SetActive(true);
        }

        private void BuildChoiceButtons(EventManager.ActiveEventContext ctx)
        {
            ClearChoices();
            if (choicesContainer == null || ctx.eventData.choices == null) return;

            for (int i = 0; i < ctx.eventData.choices.Count; i++)
            {
                int index = i;
                GameEventChoice choice = ctx.eventData.choices[i];
                bool canAfford = EventManager.Instance.CanSelectChoice(index);

                string label = EventManager.Instance.FormatChoiceLabel(choice);
                if (!canAfford)
                    label += " <color=#FF7777>(Brak zasobów)</color>";

                CreateSingleButton(label, canAfford, () =>
                {
                    if (EventManager.Instance != null)
                        EventManager.Instance.ResolveChoice(index);
                });
            }

            SelectFirstAvailableButton();
        }

        private void ClearChoices()
        {
            spawnedButtons.Clear();
            selectedButtonIndex = -1;

            if (choicesContainer == null) return;
            foreach (Transform child in choicesContainer)
                Destroy(child.gameObject);
        }

        private void CreateSingleButton(string label, bool interactable, UnityEngine.Events.UnityAction onClick)
        {
            if (choicesContainer == null) return;

            int buttonIndex = spawnedButtons.Count;

            GameObject btnGo = new GameObject("ChoiceButton", typeof(RectTransform));
            btnGo.transform.SetParent(choicesContainer, false);

            var rect = btnGo.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(minButtonWidth, choiceButtonHeight);

            var layout = btnGo.AddComponent<LayoutElement>();
            layout.preferredWidth = minButtonWidth;
            layout.preferredHeight = choiceButtonHeight;

            var img = btnGo.AddComponent<Image>();
            img.color = interactable ? enabledChoiceColor : disabledChoiceColor;

            var btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.interactable = interactable;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);

            var trigger = btnGo.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ =>
            {
                if (interactable)
                    SetSelectedIndex(buttonIndex);
            });
            trigger.triggers.Add(entry);

            GameObject textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(btnGo.transform, false);

            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(16f, 4f);
            textRect.offsetMax = new Vector2(-16f, -4f);

            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = choiceFontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = interactable ? Color.white : new Color(0.75f, 0.75f, 0.75f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;

            spawnedButtons.Add(new ChoiceButtonEntry
            {
                button = btn,
                background = img,
                rectTransform = rect,
                layoutElement = layout,
                label = tmp,
                interactable = interactable,
                action = onClick
            });
        }

        private void AdjustChoiceButtonsWidth()
        {
            if (choicesContainer == null || spawnedButtons.Count == 0)
                return;

            float targetWidth = minButtonWidth;

            foreach (var entry in spawnedButtons)
            {
                entry.label.ForceMeshUpdate();
                float needed = entry.label.preferredWidth + horizontalTextPadding;
                if (needed > targetWidth)
                    targetWidth = needed;
            }

            targetWidth = Mathf.Clamp(targetWidth, minButtonWidth, maxButtonWidth);

            var containerRect = choicesContainer.GetComponent<RectTransform>();
            if (containerRect != null)
            {
                containerRect.sizeDelta = new Vector2(targetWidth, containerRect.sizeDelta.y);
            }

            var vlg = choicesContainer.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.childAlignment = TextAnchor.MiddleCenter;
                vlg.childControlWidth = true;
                vlg.childForceExpandWidth = true;
            }

            foreach (var entry in spawnedButtons)
            {
                entry.layoutElement.preferredWidth = targetWidth;
                entry.rectTransform.sizeDelta = new Vector2(targetWidth, choiceButtonHeight);
            }
        }

        private void SelectFirstAvailableButton()
        {
            for (int i = 0; i < spawnedButtons.Count; i++)
            {
                if (spawnedButtons[i].interactable)
                {
                    SetSelectedIndex(i);
                    return;
                }
            }
            selectedButtonIndex = -1;
            RefreshButtonHighlights();
        }

        private void MoveSelection(int direction)
        {
            if (spawnedButtons.Count == 0) return;

            int count = spawnedButtons.Count;
            int start = selectedButtonIndex < 0 ? 0 : selectedButtonIndex;

            for (int step = 1; step <= count; step++)
            {
                int candidate = (start + direction * step + count) % count;
                if (spawnedButtons[candidate].interactable)
                {
                    SetSelectedIndex(candidate);
                    return;
                }
            }
        }

        private void SetSelectedIndex(int index)
        {
            if (index < 0 || index >= spawnedButtons.Count || !spawnedButtons[index].interactable)
                return;

            selectedButtonIndex = index;
            RefreshButtonHighlights();
        }

        private void RefreshButtonHighlights()
        {
            for (int i = 0; i < spawnedButtons.Count; i++)
            {
                var entry = spawnedButtons[i];
                if (!entry.interactable)
                {
                    entry.background.color = disabledChoiceColor;
                    continue;
                }

                bool isSelected = (i == selectedButtonIndex);
                entry.background.color = isSelected ? highlightedChoiceColor : enabledChoiceColor;

                entry.rectTransform.localScale = isSelected ? new Vector3(1.03f, 1.03f, 1f) : Vector3.one;
            }
        }

        private void ConfirmSelectedOption()
        {
            if (selectedButtonIndex < 0 || selectedButtonIndex >= spawnedButtons.Count)
                return;

            var entry = spawnedButtons[selectedButtonIndex];
            if (entry.interactable && entry.action != null)
            {
                entry.action.Invoke();
            }
        }
    }
}