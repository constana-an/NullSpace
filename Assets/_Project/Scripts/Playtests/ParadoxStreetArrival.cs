using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Playtests
{
    public sealed class ParadoxStreetArrival : MonoBehaviour
    {
        float remaining;

        void Awake() => remaining = LevelFlow.TakePendingFadeIn() ? LevelFlow.FadeInSeconds : 0f;
        void Update() => remaining = Mathf.Max(0f, remaining - Time.unscaledDeltaTime);

        void OnGUI()
        {
            if (remaining <= 0f || Event.current.type != EventType.Repaint) return;
            int depth = GUI.depth;
            Color tint = GUI.color;
            GUI.depth = -1000;
            GUI.color = new Color(0f, 0f, 0f, remaining / LevelFlow.FadeInSeconds);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = tint;
            GUI.depth = depth;
        }
    }
}
