using System;
using NullSpace.Core;
using NullSpace.Puzzles;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    // Lives above gameplay and menu layers. Never hide a write failure with a cinematic or a timed toast.
    internal sealed class SaveFailureBanner
    {
        readonly Button m_Button;
        readonly Action m_AfterSave;
        readonly Func<CheckpointDirector> m_Director;
        string m_Error;
        bool m_Interactive, m_RetryFailed;
        UiLanguage m_Language;

        public SaveFailureBanner(VisualElement root, Action afterSave, Func<CheckpointDirector> director = null)
        {
            m_AfterSave = afterSave;
            m_Director = director;
            m_Button = new Button(Retry) { name = "save-failure" };
            m_Button.AddToClassList("save-failure");
            m_Button.style.display = DisplayStyle.None;
            root.Add(m_Button);
        }

        public bool Refresh(bool interactive)
        {
            string key = GameProgress.Current.WriteFailed ? "save.progressError"
                : CheckpointStore.WriteFailed ? "save.checkpointError" : null;
            if (key == null && m_Error == null) return false;
            if (key != m_Error) m_RetryFailed = false;
            if (key != m_Error || interactive != m_Interactive || UiText.Language != m_Language)
            {
                m_Error = key;
                m_Language = UiText.Language;
                m_Interactive = interactive;
                m_Button.style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
                m_Button.focusable = interactive;
                m_Button.pickingMode = interactive ? PickingMode.Position : PickingMode.Ignore;
                if (key != null) UpdateText();
            }
            return key != null;
        }

        void UpdateText()
        {
            m_Button.text = UiText.Get(m_Error) + (m_Interactive
                ? "   " + UiText.Get(m_RetryFailed ? "save.retryFailed" : "save.retry") : "");
        }

        void Retry()
        {
            if (!m_Interactive) return;
            bool progress = GameProgress.Current.RetrySave();
            var director = m_Director?.Invoke();
            bool checkpoint = !CheckpointStore.WriteFailed ||
                (director != null ? director.RetryCheckpoint() : CheckpointStore.Retry());
            if (Refresh(true))
            {
                m_RetryFailed = true;
                UpdateText();
            }
            if (progress && checkpoint) m_AfterSave();
        }
    }
}
