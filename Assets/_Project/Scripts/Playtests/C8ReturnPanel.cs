using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Playtests
{
    public sealed class C8ReturnPanel : MonoBehaviour, IInteractable
    {
        public C8Window window;
        public string Station;

        /// <summary>The pavilion's return on the ledge (G). Returning it there is the step past the moon gate.</summary>
        public const string LedgeStation = "GatePavilion";
        public bool OnLedge => Station == LedgeStation && window && window.first == C8Window.Piece.Pavilion;

        // Both E stations watch the same loan, including restore and remote return.
        public Renderer loanLights;

        void LateUpdate()
        {
            if (!loanLights) return;
            bool lit = window && Returning;
            if (loanLights.enabled != lit) loanLights.enabled = lit;
        }

        bool Returning => window.Current != C8Window.Piece.None;
        public bool CanInteract => isActiveAndEnabled && window.CanInteract &&
            (window.first != C8Window.Piece.Pavilion || window.input.Motor.FeetPosition.x < transform.position.x + 1.5f) &&
            window.LastBorrowed != C8Window.Piece.None;
        public string Verb => UiText.Get(Returning ? "c8.return" : "c8.reborrow")
            + "  ·  " + UiText.Get("c8.window", window.Id) + "  /  " + UiText.Get(C8Window.NameKey(window.LastBorrowed))
            // Playtest 2026-12-19: players read this return as undoing progress. Say what stays.
            + (OnLedge && Returning ? UiText.Get("c8.ledgeStays") : "");

        public void Interact()
        {
            if (!CanInteract) return;
            bool returning = Returning;
            bool ok = window.TryCommit(returning ? C8Window.Piece.None : window.LastBorrowed);
            var trial = GetComponentInParent<C8Trial>();
            if (trial)
            {
                string action = ok ? (returning ? "return" : "reborrow") : "reject";
                trial.LogEvent($"{action} {window.Id} {Station}");
            }
        }
    }
}
