using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Playtests
{
    public sealed class C8ReturnPanel : MonoBehaviour, IInteractable
    {
        public C8Window window;

        bool Returning => window.Current != C8Window.Piece.None;
        public bool CanInteract => isActiveAndEnabled && window.CanInteract &&
            window.LastBorrowed != C8Window.Piece.None;
        public string Verb => window.Id + "  " + UiText.Get(Returning ? "c8.return" : "c8.reborrow")
            + "  /  " + UiText.Get(window.LastBorrowed == C8Window.Piece.Stairs ? "c8.stairs" : "c8.bridge");

        public void Interact()
        {
            if (CanInteract) window.TryCommit(Returning ? C8Window.Piece.None : window.LastBorrowed);
        }
    }
}
