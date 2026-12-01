using System.Collections.Generic;
using UnityEngine;
using Schron.Core;

namespace Schron.Residents
{
    // Daily needs of the residents: food and water. A resident who goes without loses health
    // and dies at 0 health. Runs at the end of the day, after the production of the rooms.
    //
    // Order matters: ProductionManager (default execution order 0) subscribes to OnDayEnded first,
    // so farms and water plants produce before the residents eat and drink.
    [DefaultExecutionOrder(100)]
    public class ResidentNeeds : MonoBehaviour
    {
        [Header("Daily need per resident")]
        [SerializeField] private float foodPerResident = 1f;
        [SerializeField] private float waterPerResident = 1f;

        [Header("Health lost per day when a need is not met")]
        [SerializeField] private int healthLossNoFood = 10;
        [SerializeField] private int healthLossNoWater = 10;

        [Header("Debug")]
        [SerializeField] private bool logSummary = true;

        private void OnEnable()  => ShelterActions.OnDayEnded += HandleDayEnded;
        private void OnDisable() => ShelterActions.OnDayEnded -= HandleDayEnded;

        private void HandleDayEnded(int day)
        {
            ResidentManager manager = ResidentManager.Instance;
            ResourceManager resources = ResourceManager.Instance;
            if (manager == null || resources == null)
                return;

            // Work on a copy: residents are removed from the manager when they die.
            List<ResidentData> residents = new List<ResidentData>(manager.AllResidents);
            int total = residents.Count;

            int withoutFood  = Supply(residents, day, ResourceType.Food,  foodPerResident,  healthLossNoFood);
            int withoutWater = Supply(residents, day, ResourceType.Water, waterPerResident, healthLossNoWater);

            if (withoutFood > 0)
                GameEvents.Notify("Brak jedzenia, glodni mieszkancy: " + withoutFood);
            if (withoutWater > 0)
                GameEvents.Notify("Brak wody, spragnieni mieszkancy: " + withoutWater);

            int deaths = 0;
            foreach (ResidentData resident in residents)
            {
                if (resident.health > 0)
                    continue;

                manager.RemoveResident(resident);
                GameEvents.Notify(resident.residentName + " zmarl");
                deaths++;
            }

            manager.RefreshShelterMorale();

            if (logSummary)
                Debug.Log($"[Needs] Day {day}: residents {total}, without food {withoutFood}, " +
                          $"without water {withoutWater}, deaths {deaths}");

            CheckLoseConditions(manager, resources, deaths);
        }

        // Gives each resident the daily share of a resource. Those left without lose health.
        // Returns how many residents went without.
        private int Supply(List<ResidentData> residents, int day, ResourceType type,
                           float perResident, int healthLoss)
        {
            int count = residents.Count;
            if (count == 0 || perResident <= 0f)
                return 0;

            float available = ResourceManager.Instance.Get(type);
            int fed = Mathf.Min(count, Mathf.FloorToInt(available / perResident));
            while (fed > 0 && fed * perResident > available) // guard against float rounding
                fed--;

            if (fed > 0)
                ResourceManager.Instance.TrySpend(type, fed * perResident);

            // Who goes without rotates with the day, so it is not always the same residents.
            int start = day % count;
            for (int i = fed; i < count; i++)
            {
                ResidentData resident = residents[(start + i) % count];
                resident.health = Mathf.Max(0, resident.health - healthLoss);
            }

            return count - fed;
        }

        private void CheckLoseConditions(ResidentManager manager, ResourceManager resources, int deaths)
        {
            // Everyone is dead (only if someone died now, so an empty test scene is not a loss).
            if (deaths > 0 && manager.AllResidents.Count == 0)
            {
                EndGame(false);
                return;
            }

            // Revolt: the shelter morale dropped to zero.
            if (manager.AllResidents.Count > 0 && resources.Get(ResourceType.Morale) <= 0f)
                EndGame(false);
        }

        // DayManager guards against ending the game twice.
        private static void EndGame(bool won)
        {
            if (DayManager.Instance != null)
                DayManager.Instance.EndGame(won);
            else
                GameEvents.GameOver(won);
        }
    }
}