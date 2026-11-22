namespace NullSpace.Core
{
    /// <summary>
    /// Ch5 §3.1.6 / §5: an interactable with two gestures on the Interact key. A tap (released before
    /// <see cref="PreviewHoldSeconds"/>) calls <see cref="IInteractable.Interact"/> on release; holding longer shows a
    /// preview (<see cref="BeginPreview"/>) until release or until the hold is cancelled (<see cref="EndPreview"/>),
    /// and does not interact. <c>PlayerInputController</c> owns the gesture and cancels it whenever input is suspended.
    /// </summary>
    public interface IHoldPreviewInteractable : IInteractable
    {
        float PreviewHoldSeconds { get; }
        void BeginPreview();
        void EndPreview();
    }
}
