namespace NullSpace.Core
{
    /// <summary>
    /// Ch5_Mirror_Continuous_Amendment §1: an interactable that is grabbed and turned. Interact grabs it
    /// (<see cref="TryGrab"/>; false = refused, the target shows why); while <see cref="IsGrabbed"/>,
    /// <c>PlayerInputController</c> suspends movement (reason <c>mirror_crank</c>, the view still turns) and every frame
    /// feeds <see cref="Turn"/> with the strafe axis and <see cref="TurnNotches"/> with wheel / D-pad notches;
    /// Interact, Cancel (Esc / right mouse / B) or any other suspension lets go (<see cref="Release"/>).
    /// A target whose <see cref="GrabToTurn"/> is false (a crank of a stepped mirror) keeps its old gesture.
    /// </summary>
    public interface IGrabTurnInteractable : IInteractable
    {
        bool GrabToTurn { get; }
        bool IsGrabbed { get; }
        bool TryGrab();
        /// <summary><paramref name="input"/> −1..1 (A / D, stick), held for <paramref name="deltaTime"/> seconds.</summary>
        void Turn(float input, float deltaTime);
        /// <summary>Discrete steps: +1 = one notch clockwise seen from above.</summary>
        void TurnNotches(int notches);
        void Release();
    }
}
