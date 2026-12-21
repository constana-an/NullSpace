using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Puzzles
{
    public sealed class OperaChandelierControl : MonoBehaviour, IInteractable
    {
        /// <summary>Progress key: the player has ridden the chandelier up to the dome (the sanctuary's window 13 reads it).</summary>
        public const string RiddenKey = "c7.opera.chandelier.ridden";
        [SerializeField] MovingPlatform lift;
        // A landing calls its own stop. The handle on the footboard sends the rider to the other landing.
        [SerializeField] int landing;
        [SerializeField] Transform cable, pulley, crown;
        PlayerMotor rider;

        public void AttachCable(Transform line, Transform fixedPulley, Transform movingCrown)
        {
            cable = line;
            pulley = fixedPulley;
            crown = movingCrown;
            LateUpdate();
        }

        void LateUpdate()
        {
            if (!cable) return;
            cable.position = (pulley.position + crown.position) * .5f;
            var size = cable.localScale;
            size.y = Vector3.Distance(pulley.position, crown.position);
            cable.localScale = size;
        }

        int Destination => landing >= 0 ? landing : 1 - lift.Motion.Target;
        public string Verb => UiText.Get(Destination == 0 ? "verb.lowerChandelier" : "verb.raiseChandelier");
        public bool CanInteract
        {
            get
            {
                if (lift.IsMoving && !lift.IsBlocked || Destination == lift.Motion.Target) return false;
                if (landing >= 0) return true;
                if (!rider) rider = FindAnyObjectByType<PlayerMotor>();
                return rider && ReferenceEquals(rider.GroundSurface, lift);
            }
        }

        public void Configure(MovingPlatform platform, int stop)
        {
            lift = platform;
            landing = stop;
        }

        public void Interact()
        {
            if (!CanInteract) return;
            if (landing < 0 && Destination == 1) GameProgress.Current.MarkSeen(RiddenKey);
            lift.SetTarget(Destination);
        }
    }
}
