using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.Audio
{
    /// <summary>
    /// S8C menu sounds (Ui bus, contract §2/§3): a hover tick when a button is pointed at or focused, a confirm on
    /// activation, and a throttled tick while settings sliders move (audible even in pause — AudioSource playback
    /// ignores timeScale). Clips come from the bank (select_001 / confirmation_001 / click3); without the bank a
    /// short synthesised click plays instead. Button hooks are named static handlers: <see cref="Attach"/> is
    /// idempotent and <see cref="Detach"/> removes exactly what it added.
    /// </summary>
    public static class UiSounds
    {
        const float HoverThrottleSeconds = 0.06f;
        const float TickThrottleSeconds = 0.08f; // contract: slider tick throttled to >= 80 ms
        static float s_LastHover = -1f;
        static float s_LastTick = -1f;
        static AudioClip s_HoverSynth, s_ConfirmSynth, s_TickSynth; // fallbacks, built on first need

        public static void Hover()
        {
            float now = NullSpace.Core.GameClock.UnscaledTime;
            if (now - s_LastHover < HoverThrottleSeconds) return;
            s_LastHover = now;
            SoundPlayer.Play2D(SoundId.UiHover, 0.45f, Random.Range(0.96f, 1.04f), AudioBusId.Ui, HoverSynth);
        }

        /// <summary>Button activation (pointer click or keyboard submit — Button.clicked covers both).</summary>
        public static void Confirm() =>
            SoundPlayer.Play2D(SoundId.UiConfirm, 0.55f, 1f, AudioBusId.Ui, ConfirmSynth);

        public static void Tick()
        {
            float now = NullSpace.Core.GameClock.UnscaledTime;
            if (now - s_LastTick < TickThrottleSeconds) return;
            s_LastTick = now;
            SoundPlayer.Play2D(SoundId.UiTick, 0.5f, Random.Range(0.97f, 1.03f), AudioBusId.Ui, TickSynth);
        }

        static AudioClip HoverSynth() => s_HoverSynth != null ? s_HoverSynth
            : s_HoverSynth = SynthTones.Knock("UiHover_Synth", 0.05f, 1760f, 0.012f, 4000f, 0.004f, 0.3f, 5501);

        static AudioClip ConfirmSynth() => s_ConfirmSynth != null ? s_ConfirmSynth
            : s_ConfirmSynth = SynthTones.Knock("UiConfirm_Synth", 0.12f, 988f, 0.035f, 3000f, 0.006f, 0.25f, 5502);

        static AudioClip TickSynth() => s_TickSynth != null ? s_TickSynth
            : s_TickSynth = SynthTones.Knock("UiTick_Synth", 0.03f, 2400f, 0.006f, 6000f, 0.003f, 0.4f, 5503);

        /// <summary>Attach hover + confirm to a menu button (idempotent: attaching twice installs one set).</summary>
        public static void Attach(Button button)
        {
            if (button == null) return;
            Detach(button);
            button.RegisterCallback<MouseEnterEvent>(OnMouseEnter);
            button.RegisterCallback<FocusInEvent>(OnFocusIn);
            button.clicked += Confirm;
        }

        /// <summary>Remove what <see cref="Attach"/> installed (the owning view is going away).</summary>
        public static void Detach(Button button)
        {
            if (button == null) return;
            button.UnregisterCallback<MouseEnterEvent>(OnMouseEnter);
            button.UnregisterCallback<FocusInEvent>(OnFocusIn);
            button.clicked -= Confirm;
        }

        static void OnMouseEnter(MouseEnterEvent _) => Hover();
        static void OnFocusIn(FocusInEvent _) => Hover();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_LastHover = s_LastTick = -1f;
            s_HoverSynth = s_ConfirmSynth = s_TickSynth = null;
        }
    }
}
