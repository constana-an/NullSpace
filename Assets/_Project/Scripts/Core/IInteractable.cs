namespace NullSpace.Core
{
    /// <summary>Anything the player's interaction ray can act on (doors, control points, devices).</summary>
    public interface IInteractable
    {
        /// <summary>Short verb shown in the HUD prompt, e.g. "TOGGLE". Keep it ASCII until a CJK font is set up.</summary>
        string Verb { get; }

        bool CanInteract { get; }

        void Interact();
    }
}
