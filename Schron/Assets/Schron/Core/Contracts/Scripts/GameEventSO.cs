using System.Collections.Generic;
using UnityEngine;

namespace Schron.Core
{
    [System.Serializable]
    public struct DelayedOutcomeData
    {
        [Tooltip("Minimalna liczba dni do poznania skutku (0 = brak opóźnionego skutku)")]
        public int minDelayDays;

        [Tooltip("Maksymalna liczba dni do poznania skutku (jeśli <= minDelayDays, użyje minDelayDays)")]
        public int maxDelayDays;

        [Header("Szansa na wystąpienie eventu zwrotnego")]
        [Range(0f, 1f)]
        [Tooltip("Bazowa szansa na powrót przy relacji 50/100 (1 = zawsze wraca)")]
        public float baseChance;

        [Tooltip("Czy szansa ma zależeć od relacji z danym schronem?")]
        public bool scaleChanceWithRelation;

        [Range(0f, 1f)]
        [Tooltip("Jak mocno relacja modyfikuje bazową szansę (np. 0.5 oznacza +/- 50% przy relacji 100 lub 0)")]
        public float relationInfluence;

        [Header("Treść i nagroda/kara")]
        public string resultTitle;

        [TextArea(3, 6)]
        [Tooltip("Opis rezultatu (obsługuje {SHELTER}, {RESOURCE}, {AMOUNT})")]
        public string resultDescription;

        [Tooltip("Zasoby dodawane (+) lub zabierane (-) po upływie czasu")]
        public List<ResourceAmount> resourceChanges;

        [Tooltip("Zmiana relacji z wylosowanym lub wskazanym schronem")]
        public int shelterRelationChange;
    }

    [System.Serializable]
    public class GameEventChoice
    {
        [Tooltip("Tekst na przycisku wyboru (obsługuje {SHELTER}, {RESOURCE}, {AMOUNT})")]
        public string choiceText;

        [Tooltip("Czy ta opcja wymaga oddania wylosowanego w tym wydarzeniu surowca ({AMOUNT} x {RESOURCE})")]
        public bool costsDynamicResource;

        [Tooltip("Czy ta opcja DAJE graczowi wylosowany w tym wydarzeniu surowiec (+{AMOUNT} x {RESOURCE})")]
        public bool grantsDynamicResource;

        [Tooltip("Stałe koszty wymagane do kliknięcia opcji (np. 10 Jedzenia)")]
        public List<ResourceAmount> requiredCosts = new List<ResourceAmount>();

        [Header("Natychmiastowy skutek")]
        [TextArea(2, 4)]
        [Tooltip("Krótki komunikat / podsumowanie po wybraniu opcji (opcjonalne)")]
        public string immediateFeedback;

        [Tooltip("Natychmiastowe zmiany zasobów (+ nagroda, - kara)")]
        public List<ResourceAmount> immediateResourceChanges = new List<ResourceAmount>();

        [Tooltip("Zmiana relacji z sąsiednim schronem (np. +15 lub -10)")]
        public int shelterRelationChange;

        [Header("Opóźniony skutek (opcjonalnie)")]
        public DelayedOutcomeData delayedOutcome;

        
    }

    [CreateAssetMenu(fileName = "NewGameEvent", menuName = "Schron/Game Event")]
    public class GameEventSO : ScriptableObject
    {
        [Header("Podstawowe informacje")]
        public string eventId;
        public string title;

        [TextArea(4, 8)]
        [Tooltip("Opis wydarzenia. Dostępne znaczniki: {SHELTER}, {RESOURCE}, {AMOUNT}")]
        public string description;

        [Header("Powtarzalność")]
        [Tooltip("Odznacz dla unikalnych wydarzeń fabularnych (pojawią się maksymalnie raz na grę)")]
        public bool isRepeatable = false;

        [Tooltip("Minimalna liczba dni przerwy przed ponownym wylosowaniem (dla powtarzalnych)")]
        public int cooldownDays = 5;

        [Header("Warunki pojawienia się")]
        public int minDay = 1;
        public int minResidents = 0;

        [Tooltip("Minimalne ilości zasobów wymagane w magazynie, aby event mógł się wylosować")]
        public List<ResourceAmount> minRequiredResources = new List<ResourceAmount>();

        [Tooltip("Maksymalne ilości zasobów (np. Jedzenie <= 15 dla wydarzeń ratunkowych w kryzysie)")]
        public List<ResourceAmount> maxAllowedResources = new List<ResourceAmount>();

        [Min(1)]
        [Tooltip("Waga przy losowaniu z puli (1 = normalna szansa, np. 4 = 4x większa szansa po spełnieniu warunków)")]
        public int selectionWeight = 1;

        [Header("Losowe zmienne (opcjonalne)")]
        [Tooltip("Czy losować jeden z sąsiednich schronów pod znacznik {SHELTER}")]
        public bool useRandomShelter = false;

        [Range(0, 100)]
        [Tooltip("Minimalna relacja wymagana, aby dany schron mógł wystąpić w tym evencie (0 = dowolny)")]
        public int minShelterRelation = 0;

        [Tooltip("Jeśli puste, użyje domyślnych schronów z EventManagera")]
        public List<string> customShelterIds = new List<string>();

        [Tooltip("Czy losować zasób i ilość pod znaczniki {RESOURCE} oraz {AMOUNT}")]
        public bool useRandomResource = false;

        [Tooltip("Event odpali się TYLKO gdy przynajmniej jeden z poniższych surowców spadnie do lub poniżej progu (i wylosuje właśnie ten brakujący!)")]
        public bool requireAnyRandomResourceBelowThreshold = false;

        [Tooltip("Próg kryzysowy dla powyższej opcji (np. 10)")]
        public float randomResourceMaxThreshold = 10f;

        public List<ResourceType> possibleResources = new List<ResourceType>
        {
            ResourceType.Food,
            ResourceType.Water,
            ResourceType.Scrap,
            ResourceType.Ore
        };

        public int minRandomAmount = 5;
        public int maxRandomAmount = 15;

        [Header("Opcje wyboru (2-4)")]
        public List<GameEventChoice> choices = new List<GameEventChoice>();
    }
}