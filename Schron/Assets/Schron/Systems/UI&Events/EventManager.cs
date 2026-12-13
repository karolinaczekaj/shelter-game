using System.Collections.Generic;
using UnityEngine;
using Schron.Core;
using Schron.Residents;

namespace Schron.UI
{

    public class EventManager : MonoBehaviour
    {
        public static EventManager Instance { get; private set; }

        [Header("Pula wydarzeń i szansa")]
        [SerializeField] private List<GameEventSO> allEvents = new List<GameEventSO>();

        [Range(0f, 1f)]
        [SerializeField] private float dailyEventChance = 0.10f; 

        [Header("Szansa w kryzysie (niskie zasoby)")]
        [SerializeField] private float lowResourceThreshold = 15f;
        [Range(0f, 1f)]
        [SerializeField] private float crisisDailyEventChance = 0.30f; 

        [Header("Sąsiednie schrony (startowa relacja 0-100)")]
        [SerializeField] private List<string> defaultShelterIds = new List<string>
        {
            "Schron \"Skibidi\"",
            "Bunkier 67"
        };
        [SerializeField] private int startingShelterRelation = 50;

        [Header("Debug")]
        [SerializeField] private bool logEvents = true;

        public class ActiveEventContext
        {
            public GameEventSO eventData;
            public string resolvedShelterId;
            public ResourceType resolvedResource;
            public int resolvedAmount;
            public string formattedTitle;
            public string formattedDescription;
        }

        public class DelayedEventResult
        {
            public int triggerDay;
            public string title;
            public string description;
            public List<ResourceAmount> resourceChanges;
            public string shelterId;
            public int relationChange;
        }

        private readonly HashSet<string> completedOneTimeEvents = new HashSet<string>();
        private readonly Dictionary<string, int> lastTriggeredDay = new Dictionary<string, int>();
        private readonly Dictionary<string, int> shelterRelations = new Dictionary<string, int>();
        private readonly List<DelayedEventResult> pendingDelayedResults = new List<DelayedEventResult>();

        private int currentDay = 1;
        private bool isGameEnded = false;

        public ActiveEventContext CurrentEvent { get; private set; }
        public DelayedEventResult CurrentDelayedResult { get; private set; }

        public bool HasPendingDecision => CurrentEvent != null || CurrentDelayedResult != null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            foreach (string id in defaultShelterIds)
            {
                if (!shelterRelations.ContainsKey(id))
                    shelterRelations[id] = startingShelterRelation;
            }
        }

        private void OnEnable()
        {
            ShelterActions.OnDayStarted += HandleDayStarted;
            GameEvents.OnGameOver += HandleGameOver;
        }

        private void OnDisable()
        {
            ShelterActions.OnDayStarted -= HandleDayStarted;
            GameEvents.OnGameOver -= HandleGameOver;
        }

        private void HandleGameOver(bool won)
        {
            isGameEnded = true;
            CurrentEvent = null;
            CurrentDelayedResult = null;
            pendingDelayedResults.Clear();
        }

        public int GetShelterRelation(string shelterId)
        {
            if (string.IsNullOrEmpty(shelterId)) return startingShelterRelation;
            return shelterRelations.TryGetValue(shelterId, out int val) ? val : startingShelterRelation;
        }

        public void ModifyShelterRelation(string shelterId, int delta)
        {
            if (string.IsNullOrEmpty(shelterId) || delta == 0) return;

            int current = GetShelterRelation(shelterId);
            int updated = Mathf.Clamp(current + delta, 0, 100);
            shelterRelations[shelterId] = updated;

            GameEvents.ShelterRelationChanged(shelterId, updated);

            if (logEvents)
                Debug.Log($"[Events] Relacja ze schronem {shelterId}: {current} -> {updated} ({delta:+#;-#;0})");
        }

        private void HandleDayStarted(int day)
        {
            if (isGameEnded)
                return;

            currentDay = day;

            for (int i = 0; i < pendingDelayedResults.Count; i++)
            {
                if (pendingDelayedResults[i].triggerDay <= day)
                {
                    DelayedEventResult result = pendingDelayedResults[i];
                    pendingDelayedResults.RemoveAt(i);
                    TriggerDelayedResult(result);
                    return;
                }
            }

            if (allEvents == null || allEvents.Count == 0)
                return;

            float effectiveChance = IsShelterInCrisis()
                ? Mathf.Max(dailyEventChance, crisisDailyEventChance)
                : dailyEventChance;

            if (Random.value > effectiveChance)
                return;

            TryTriggerRandomEvent();
        }

        private bool IsShelterInCrisis()
        {
            var rm = ResourceManager.Instance;
            if (rm == null) return false;

            return rm.Get(ResourceType.Food) <= lowResourceThreshold
                || rm.Get(ResourceType.Water) <= lowResourceThreshold
                || rm.Get(ResourceType.Energy) <= lowResourceThreshold;
        }

        public bool TryTriggerRandomEvent()
        {
            if (isGameEnded || HasPendingDecision)
                return false;

            List<GameEventSO> eligible = GetEligibleEvents();
            if (eligible.Count == 0)
                return false;

            GameEventSO chosen = PickWeightedEvent(eligible);
            StartEvent(chosen);
            return true;
        }

        private GameEventSO PickWeightedEvent(List<GameEventSO> eligible)
        {
            int totalWeight = 0;
            foreach (var ev in eligible)
                totalWeight += Mathf.Max(1, ev.selectionWeight);

            int roll = Random.Range(0, totalWeight);
            int cumulative = 0;

            foreach (var ev in eligible)
            {
                cumulative += Mathf.Max(1, ev.selectionWeight);
                if (roll < cumulative)
                    return ev;
            }

            return eligible[eligible.Count - 1];
        }

        private List<GameEventSO> GetEligibleEvents()
        {
            List<GameEventSO> valid = new List<GameEventSO>();
            int residentsCount = ResidentManager.Instance != null ? ResidentManager.Instance.AllResidents.Count : 0;

            foreach (var ev in allEvents)
            {
                if (ev == null) continue;

                string key = GetEventKey(ev);

                if (!ev.isRepeatable && completedOneTimeEvents.Contains(key))
                    continue;

                if (ev.isRepeatable && lastTriggeredDay.TryGetValue(key, out int lastDay))
                {
                    if (currentDay - lastDay < ev.cooldownDays)
                        continue;
                }

                if (currentDay < ev.minDay || residentsCount < ev.minResidents)
                    continue;

                if (ev.minRequiredResources != null && ev.minRequiredResources.Count > 0)
                {
                    if (ResourceManager.Instance == null || !ResourceManager.Instance.CanAfford(ev.minRequiredResources))
                        continue;
                }

                if (ev.maxAllowedResources != null && ev.maxAllowedResources.Count > 0)
                {
                    if (ResourceManager.Instance == null)
                        continue;

                    bool exceededMax = false;
                    foreach (var maxReq in ev.maxAllowedResources)
                    {
                        if (ResourceManager.Instance.Get(maxReq.type) > maxReq.amount)
                        {
                            exceededMax = true;
                            break;
                        }
                    }
                    if (exceededMax)
                        continue;
                }

                if (ev.useRandomShelter && GetValidSheltersForEvent(ev).Count == 0)
                    continue;

                if (ev.useRandomResource && !HasAnyValidRandomResource(ev))
                    continue;

                valid.Add(ev);
            }

            return valid;
        }

        private List<string> GetValidSheltersForEvent(GameEventSO ev)
        {
            List<string> pool = (ev.customShelterIds != null && ev.customShelterIds.Count > 0)
                ? ev.customShelterIds
                : defaultShelterIds;

            List<string> validShelters = new List<string>();
            if (pool == null) return validShelters;

            foreach (string id in pool)
            {
                if (GetShelterRelation(id) >= ev.minShelterRelation)
                    validShelters.Add(id);
            }
            return validShelters;
        }

        private bool HasAnyValidRandomResource(GameEventSO ev)
        {
            if (ResourceManager.Instance == null || ev.possibleResources == null || ev.possibleResources.Count == 0)
                return false;

            if (ev.requireAnyRandomResourceBelowThreshold)
            {
                foreach (var resType in ev.possibleResources)
                {
                    if (ResourceManager.Instance.Get(resType) <= ev.randomResourceMaxThreshold)
                        return true;
                }
                return false;
            }

            bool anyChoiceRequiresIt = false;
            foreach (var ch in ev.choices)
            {
                if (ch != null && ch.costsDynamicResource)
                {
                    anyChoiceRequiresIt = true;
                    break;
                }
            }

            if (!anyChoiceRequiresIt)
                return true;

            foreach (var resType in ev.possibleResources)
            {
                if (ResourceManager.Instance.Get(resType) >= ev.minRandomAmount)
                    return true;
            }
            return false;
        }

        public void StartEvent(GameEventSO ev)
        {
            if (isGameEnded || ev == null) return;

            string key = GetEventKey(ev);
            lastTriggeredDay[key] = currentDay;
            if (!ev.isRepeatable)
                completedOneTimeEvents.Add(key);

            string shelterId = "";
            if (ev.useRandomShelter)
            {
                List<string> validShelters = GetValidSheltersForEvent(ev);
                if (validShelters.Count > 0)
                    shelterId = validShelters[Random.Range(0, validShelters.Count)];
            }

            ResourceType chosenRes = ResourceType.Food;
            int chosenAmt = Mathf.Max(1, ev.minRandomAmount);

            if (ev.useRandomResource && ev.possibleResources != null && ev.possibleResources.Count > 0)
            {
                if (ev.requireAnyRandomResourceBelowThreshold)
                {
                    List<ResourceType> lowRes = new List<ResourceType>();
                    if (ResourceManager.Instance != null)
                    {
                        foreach (var r in ev.possibleResources)
                        {
                            if (ResourceManager.Instance.Get(r) <= ev.randomResourceMaxThreshold)
                                lowRes.Add(r);
                        }
                    }

                    List<ResourceType> sourcePool = lowRes.Count > 0 ? lowRes : ev.possibleResources;
                    chosenRes = sourcePool[Random.Range(0, sourcePool.Count)];
                    chosenAmt = Random.Range(ev.minRandomAmount, ev.maxRandomAmount + 1);
                }
                else
                {
                    List<ResourceType> affordableRes = new List<ResourceType>();
                    if (ResourceManager.Instance != null)
                    {
                        foreach (var r in ev.possibleResources)
                        {
                            if (ResourceManager.Instance.Get(r) >= ev.minRandomAmount)
                                affordableRes.Add(r);
                        }
                    }

                    List<ResourceType> sourcePool = affordableRes.Count > 0 ? affordableRes : ev.possibleResources;
                    chosenRes = sourcePool[Random.Range(0, sourcePool.Count)];

                    int maxAllowed = ev.maxRandomAmount;
                    if (ResourceManager.Instance != null && affordableRes.Count > 0)
                    {
                        int stock = Mathf.FloorToInt(ResourceManager.Instance.Get(chosenRes));
                        maxAllowed = Mathf.Clamp(stock, ev.minRandomAmount, ev.maxRandomAmount);
                    }

                    chosenAmt = Random.Range(ev.minRandomAmount, maxAllowed + 1);
                }
            }

            CurrentEvent = new ActiveEventContext
            {
                eventData = ev,
                resolvedShelterId = shelterId,
                resolvedResource = chosenRes,
                resolvedAmount = chosenAmt,
                formattedTitle = FormatPlaceholders(ev.title, shelterId, chosenRes, chosenAmt),
                formattedDescription = FormatPlaceholders(ev.description, shelterId, chosenRes, chosenAmt)
            };

            if (logEvents)
                Debug.Log($"[Events] Dzień {currentDay} — uruchomiono wydarzenie: {CurrentEvent.formattedTitle}");

            GameEvents.GameEventTriggered(ev);
        }

        public bool CanSelectChoice(int choiceIndex)
        {
            if (isGameEnded || CurrentEvent == null || CurrentEvent.eventData == null) return false;
            var choices = CurrentEvent.eventData.choices;
            if (choiceIndex < 0 || choiceIndex >= choices.Count) return false;

            GameEventChoice choice = choices[choiceIndex];
            var rm = ResourceManager.Instance;
            if (rm == null) return false;

            if (choice.costsDynamicResource)
            {
                if (rm.Get(CurrentEvent.resolvedResource) < CurrentEvent.resolvedAmount)
                    return false;
            }

            if (choice.requiredCosts != null && choice.requiredCosts.Count > 0)
            {
                if (!rm.CanAfford(choice.requiredCosts))
                    return false;
            }

            return true;
        }

        public bool ResolveChoice(int choiceIndex)
        {
            if (isGameEnded || !CanSelectChoice(choiceIndex))
                return false;

            ActiveEventContext ctx = CurrentEvent;
            GameEventChoice choice = ctx.eventData.choices[choiceIndex];
            var rm = ResourceManager.Instance;

            if (choice.costsDynamicResource)
                rm.TrySpend(ctx.resolvedResource, ctx.resolvedAmount);

            if (choice.requiredCosts != null && choice.requiredCosts.Count > 0)
                rm.TrySpend(choice.requiredCosts);

            if (choice.grantsDynamicResource)
                rm.Add(ctx.resolvedResource, ctx.resolvedAmount);

            if (choice.immediateResourceChanges != null)
            {
                foreach (var change in choice.immediateResourceChanges)
                    ApplySafeResourceDelta(change.type, change.amount);
            }

            if (choice.shelterRelationChange != 0 && !string.IsNullOrEmpty(ctx.resolvedShelterId))
                ModifyShelterRelation(ctx.resolvedShelterId, choice.shelterRelationChange);

            if (!string.IsNullOrWhiteSpace(choice.immediateFeedback))
            {
                string msg = FormatPlaceholders(choice.immediateFeedback, ctx.resolvedShelterId, ctx.resolvedResource, ctx.resolvedAmount);
                GameEvents.Notify(msg);
            }

            if (choice.delayedOutcome.minDelayDays > 0)
            {
                float chance = Mathf.Clamp01(choice.delayedOutcome.baseChance);

                if (choice.delayedOutcome.scaleChanceWithRelation && !string.IsNullOrEmpty(ctx.resolvedShelterId))
                {
                    int relation = GetShelterRelation(ctx.resolvedShelterId);
                    float normalizedRelation = (relation - 50f) / 50f;
                    chance = Mathf.Clamp01(chance + normalizedRelation * choice.delayedOutcome.relationInfluence);
                }

                if (Random.value <= chance)
                {
                    int minDays = choice.delayedOutcome.minDelayDays;
                    int maxDays = Mathf.Max(minDays, choice.delayedOutcome.maxDelayDays);
                    int rolledDelay = Random.Range(minDays, maxDays + 1);

                    string resTitle = string.IsNullOrWhiteSpace(choice.delayedOutcome.resultTitle)
                        ? ctx.formattedTitle
                        : FormatPlaceholders(choice.delayedOutcome.resultTitle, ctx.resolvedShelterId, ctx.resolvedResource, ctx.resolvedAmount);

                    string resDesc = FormatPlaceholders(choice.delayedOutcome.resultDescription, ctx.resolvedShelterId, ctx.resolvedResource, ctx.resolvedAmount);

                    pendingDelayedResults.Add(new DelayedEventResult
                    {
                        triggerDay = currentDay + rolledDelay,
                        title = resTitle,
                        description = resDesc,
                        resourceChanges = choice.delayedOutcome.resourceChanges != null
                            ? new List<ResourceAmount>(choice.delayedOutcome.resourceChanges)
                            : new List<ResourceAmount>(),
                        shelterId = ctx.resolvedShelterId,
                        relationChange = choice.delayedOutcome.shelterRelationChange
                    });

                    if (logEvents)
                        Debug.Log($"[Events] Zaplanowano event zwrotny za {rolledDelay} dni (szansa wynosiła {chance:P0}).");
                }
                else if (logEvents)
                {
                    Debug.Log($"[Events] Brak eventu zwrotnego tym razem (szansa wynosiła {chance:P0}).");
                }
            }

            GameEventSO resolvedSo = ctx.eventData;
            CurrentEvent = null;
            GameEvents.GameEventResolved(resolvedSo, choiceIndex);
            return true;
        }

        private void TriggerDelayedResult(DelayedEventResult result)
        {
            CurrentDelayedResult = result;

            if (logEvents)
                Debug.Log($"[Events] Dzień {currentDay} — opóźniony rezultat gotowy do odbioru: {result.title}");
        }

        public void AcknowledgeDelayedResult()
        {
            if (isGameEnded || CurrentDelayedResult == null)
            {
                CurrentDelayedResult = null;
                return;
            }

            var result = CurrentDelayedResult;
            CurrentDelayedResult = null;

            if (result.resourceChanges != null)
            {
                foreach (var change in result.resourceChanges)
                    ApplySafeResourceDelta(change.type, change.amount);
            }

            if (result.relationChange != 0 && !string.IsNullOrEmpty(result.shelterId))
                ModifyShelterRelation(result.shelterId, result.relationChange);
        }

        private void ApplySafeResourceDelta(ResourceType type, float delta)
        {
            var rm = ResourceManager.Instance;
            if (rm == null || Mathf.Approximately(delta, 0f)) return;

            if (delta > 0f)
            {
                rm.Add(type, delta);
            }
            else
            {
                float current = rm.Get(type);
                float toSpend = Mathf.Min(current, Mathf.Abs(delta));
                if (toSpend > 0f)
                    rm.TrySpend(type, toSpend);
            }
        }

        public string FormatChoiceLabel(GameEventChoice choice)
        {
            if (CurrentEvent == null || choice == null) return "";
            return FormatPlaceholders(
                choice.choiceText,
                CurrentEvent.resolvedShelterId,
                CurrentEvent.resolvedResource,
                CurrentEvent.resolvedAmount
            );
        }

        private string FormatPlaceholders(string raw, string shelterId, ResourceType res, int amount)
        {
            if (string.IsNullOrEmpty(raw)) return "";

            return raw
                .Replace("{SHELTER}", string.IsNullOrEmpty(shelterId) ? "sąsiedni schron" : shelterId)
                .Replace("{RESOURCE}", GetResourceGenitiveLabel(res))
                .Replace("{AMOUNT}", amount.ToString());
        }

        private string GetResourceGenitiveLabel(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Food:       return "jedzenia";
                case ResourceType.Water:      return "wody";
                case ResourceType.Energy:     return "energii";
                case ResourceType.Scrap:      return "złomu";
                case ResourceType.Ore:        return "rudy";
                case ResourceType.Components: return "komponentów";
                case ResourceType.Morale:     return "morale";
                default:                      return type.ToString();
            }
        }

        private string GetEventKey(GameEventSO ev)
        {
            return string.IsNullOrWhiteSpace(ev.eventId) ? ev.name : ev.eventId;
        }

        [ContextMenu("Test: Wymuś losowe wydarzenie teraz")]
        private void TestForceRandomEvent()
        {
            if (allEvents == null || allEvents.Count == 0)
            {
                Debug.LogWarning("[Events] Brak przypisanych wydarzeń w liście All Events!");
                return;
            }
            StartEvent(allEvents[Random.Range(0, allEvents.Count)]);
        }
    }
}