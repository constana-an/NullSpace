using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// The inset of <see cref="RemoteGlimpse"/> (ch6 review v1 §2-2): a framed picture in the lower right corner with
    /// one caption line under it — "box → LANE" while it travels, "plate down in LANE · POND-UP, UP-01 powered" once
    /// the plate under it goes down (with a soft confirm tone, since the plate's own click is too far away to hear).
    /// Built in code on the HUD root (no UXML), picking disabled, under the menu layers. Added at runtime by
    /// <see cref="GameMenuView"/>; idle in levels without a glimpse.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class RemoteGlimpseView : MonoBehaviour
    {
        static readonly Color Ivory = new Color(0.96f, 0.93f, 0.86f, 1f);
        static readonly Color Navy = new Color(0.047f, 0.051f, 0.086f, 0.85f);

        VisualElement m_Root, m_Frame, m_Picture;
        Label m_Caption;
        RemoteGlimpse m_Glimpse;
        string m_PlateShown;

        /// <summary>The caption as shown (tests).</summary>
        public string Caption => m_Caption?.text ?? "";
        /// <summary>True while the inset is on screen (tests).</summary>
        public bool Visible => m_Root != null && m_Root.style.display == DisplayStyle.Flex;

        void Start()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null)
            {
                enabled = false;
                return;
            }
            m_Root = new VisualElement { name = "remote-glimpse", pickingMode = PickingMode.Ignore };
            m_Root.style.position = Position.Absolute;
            m_Root.style.right = Length.Percent(2.5f);
            m_Root.style.bottom = Length.Percent(14f);
            m_Root.style.width = Length.Percent(24f);
            m_Root.style.display = DisplayStyle.None;

            m_Frame = new VisualElement { name = "remote-glimpse-frame", pickingMode = PickingMode.Ignore };
            m_Frame.style.backgroundColor = Navy;
            m_Frame.style.borderTopWidth = m_Frame.style.borderBottomWidth = 3f;
            m_Frame.style.borderLeftWidth = m_Frame.style.borderRightWidth = 3f;
            m_Frame.style.borderTopColor = m_Frame.style.borderBottomColor = Ivory;
            m_Frame.style.borderLeftColor = m_Frame.style.borderRightColor = Ivory;
            m_Picture = new VisualElement { name = "remote-glimpse-picture", pickingMode = PickingMode.Ignore };
            // Keep the render texture's 16:9 at any width.
            m_Picture.style.width = Length.Percent(100f);
            m_Picture.style.paddingTop = Length.Percent(100f * RemoteGlimpse.Height / RemoteGlimpse.Width);
            m_Frame.Add(m_Picture);
            m_Root.Add(m_Frame);

            m_Caption = new Label { name = "remote-glimpse-caption", pickingMode = PickingMode.Ignore };
            m_Caption.style.marginTop = 4f;
            m_Caption.style.paddingLeft = m_Caption.style.paddingRight = 8f;
            m_Caption.style.paddingTop = m_Caption.style.paddingBottom = 3f;
            m_Caption.style.backgroundColor = Navy;
            m_Caption.style.color = Ivory;
            m_Caption.style.fontSize = 15f;
            m_Caption.style.whiteSpace = WhiteSpace.Normal;
            m_Caption.style.unityTextAlign = TextAnchor.MiddleLeft;
            m_Root.Add(m_Caption);

            VisualElement toast = root.Q("toast-layer");
            int index = toast != null ? root.IndexOf(toast) : -1;
            if (index >= 0) root.Insert(index, m_Root); // under the toasts and the menus
            else root.Insert(0, m_Root);
            UiText.LanguageChanged += Refresh;
        }

        void OnDestroy()
        {
            UiText.LanguageChanged -= Refresh;
            if (m_Glimpse != null) m_Glimpse.Changed -= Refresh;
        }

        void Update()
        {
            if (m_Root == null) return;
            if (m_Glimpse == null)
            {
                m_Glimpse = FindAnyObjectByType<RemoteGlimpse>();
                if (m_Glimpse == null) return;
                m_Glimpse.Changed += Refresh;
            }
            bool on = m_Glimpse.State != RemoteGlimpse.Phase.Hidden && m_Glimpse.Room != null;
            m_Root.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            m_Root.style.opacity = m_Glimpse.Opacity;
            if (m_Glimpse.Texture != null)
                m_Picture.style.backgroundImage = Background.FromRenderTexture(m_Glimpse.Texture);
        }

        void Refresh()
        {
            if (m_Caption == null || m_Glimpse == null) return;
            RoomShell room = m_Glimpse.Room;
            if (room == null)
            {
                m_PlateShown = null;
                return;
            }
            string roomName = ShortRoom(room.RoomId);
            PressurePlate plate = m_Glimpse.Plate;
            if (plate == null)
            {
                m_Caption.text = m_Glimpse.BlockedEntrance == null
                    ? UiText.Get("glimpse.box", roomName)
                    : UiText.Get("toast.exitBlockedBox", RoomGraphManager.ShortName(m_Glimpse.BlockedEntrance));
                return;
            }
            var names = new System.Collections.Generic.List<string>();
            foreach (string socket in plate.Powers) names.Add(RoomGraphManager.ShortName(socket));
            m_Caption.text = names.Count > 0
                ? UiText.Get("glimpse.plate", roomName, string.Join(UiText.Get("glimpse.listSeparator"), names))
                : UiText.Get("glimpse.plateOnly", roomName);
            if (m_PlateShown != plate.Id)
            {
                m_PlateShown = plate.Id;
                UiSounds.Confirm();
            }
        }

        static string ShortRoom(string roomId) =>
            roomId != null && roomId.StartsWith("Room_") ? roomId.Substring("Room_".Length) : roomId;
    }
}
