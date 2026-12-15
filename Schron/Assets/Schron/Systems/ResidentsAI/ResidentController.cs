using UnityEngine;
using Schron.Core;

namespace Schron.Residents
{
    public class ResidentController : MonoBehaviour
    {
        private static readonly int IsWorkingHash = Animator.StringToHash("IsWorking");

        [Header("Visuals (optional, found automatically in children)")]
        [SerializeField] private Animator animator;

        public ResidentData Data { get; private set; }

        private void Awake()
        {
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()  => ShelterActions.OnResidentStateChanged += HandleStateChanged;
        private void OnDisable() => ShelterActions.OnResidentStateChanged -= HandleStateChanged;

        public void Initialize(ResidentData data)
        {
            Data = data;
            gameObject.name = $"Resident_{data.residentName}";
            ApplyAnimation(data.currentState);
        }

        // Raised by Room.TryAssign() / Room.Remove(). Only our own resident matters.
        private void HandleStateChanged(ResidentData data, ResidentState state)
        {
            if (data == Data)
                ApplyAnimation(state);
        }

        // The animation only READS the state. It never writes currentState.
        private void ApplyAnimation(ResidentState state)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
                return;

            // Working -> Interact; every other state plays Idle for now.
            animator.SetBool(IsWorkingHash, state == ResidentState.Working);
        }

        // For now the resident teleports. Walking comes later: MoveToRoom will walk,
        // while SnapToRoom stays instant (start of a new game).
        public void MoveToRoom(Room room)
        {
            if (room != null)
                transform.position = GetRoomSpot(room);
        }

        public void SnapToRoom(Room room)
        {
            MoveToRoom(room);
        }

        public void MoveTo(Vector3 position)
        {
            transform.position = position;
        }

        // TODO: the 0.5 spacing assumes narrow residents; agree on the room pivot with the grid owner.
        private Vector3 GetRoomSpot(Room room)
        {
            int index = Mathf.Max(0, room.Workers.IndexOf(Data));
            return room.transform.position + new Vector3(index * 0.5f, 0f, 0f);
        }
    }
}