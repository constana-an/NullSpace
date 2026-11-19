using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Props
{
    /// <summary>
    /// The chalk box or the eraser on the 501 lectern (<see cref="SchoolChalkboard"/>). Interact takes the tool (a stick
    /// of chalk, or the eraser itself, appears at the lower right of the view) or, when it is the tool in hand, puts it
    /// back. The chalk box stays on the lectern (one stick comes out of it); the eraser leaves the lectern while held.
    /// </summary>
    public sealed class SchoolChalkPickup : SchoolProp
    {
        [SerializeField] ChalkTool tool = ChalkTool.Chalk;
        [SerializeField] SchoolChalkboard board;
        /// <summary>What goes to the hand. Rests on the lectern when <see cref="restsVisible"/>, else hidden at rest.</summary>
        [SerializeField] Transform handVisual;
        [SerializeField] bool restsVisible;
        [SerializeField] Vector3 handPosition = new Vector3(0.2f, -0.19f, 0.42f);
        [SerializeField] Vector3 handEuler = new Vector3(-12f, -28f, 8f);

        Transform m_RestParent;
        Vector3 m_RestPosition;
        Quaternion m_RestRotation;
        Vector3 m_RestScale;
        Collider m_Collider;

        public ChalkTool Tool => tool;
        public SchoolChalkboard Board => board;
        public bool IsHeld { get; private set; }
        public Transform HandVisual => handVisual;

        public void Configure(ChalkTool kind, SchoolChalkboard b, Transform visual, bool rests)
        {
            tool = kind; board = b; handVisual = visual; restsVisible = rests;
        }

        public override string Verb => UiText.Get(tool == ChalkTool.Chalk
            ? (IsHeld ? "prop.chalk.return" : "prop.chalk.take")
            : (IsHeld ? "prop.eraser.return" : "prop.eraser.take"));

        void Awake()
        {
            m_Collider = GetComponent<Collider>();
            if (handVisual == null) return;
            m_RestParent = handVisual.parent;
            m_RestPosition = handVisual.localPosition;
            m_RestRotation = handVisual.localRotation;
            m_RestScale = handVisual.localScale;
            if (!restsVisible) handVisual.gameObject.SetActive(false);
        }

        public override void Interact()
        {
            if (board == null) return;
            if (board.Held == tool) board.Return();
            else board.Take(tool);
        }

        /// <summary>Called by the board: moves the visual into the view (anchor = player camera) or back to the lectern.</summary>
        public void SetHeld(bool held, Transform anchor)
        {
            IsHeld = held;
            if (handVisual == null) return;
            if (held && anchor != null)
            {
                handVisual.SetParent(anchor, false);
                handVisual.localPosition = handPosition;
                handVisual.localRotation = Quaternion.Euler(handEuler);
                handVisual.gameObject.SetActive(true);
                foreach (Renderer r in handVisual.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
            }
            else
            {
                handVisual.SetParent(m_RestParent, false);
                handVisual.localPosition = m_RestPosition;
                handVisual.localRotation = m_RestRotation;
                handVisual.localScale = m_RestScale;
                handVisual.gameObject.SetActive(restsVisible);
            }
            // the eraser leaves the lectern: nothing to aim at there while it is in hand
            if (m_Collider != null && restsVisible) m_Collider.enabled = !held;
        }

        public override void ResetProp()
        {
            if (board != null && board.Held == tool) board.Return();
        }
    }
}
