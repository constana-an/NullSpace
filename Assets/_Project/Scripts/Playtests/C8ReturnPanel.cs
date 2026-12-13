using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Playtests
{
    public sealed class C8ReturnPanel : MonoBehaviour, IInteractable
    {
        public C8Window window;
        public string Station;

        bool Returning => window.Current != C8Window.Piece.None;
        public bool CanInteract => isActiveAndEnabled && window.CanInteract &&
            window.LastBorrowed != C8Window.Piece.None;
        public string Verb => window.Id + "  " + UiText.Get(Returning ? "c8.return" : "c8.reborrow")
            + "  /  " + UiText.Get(C8Window.NameKey(window.LastBorrowed));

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
