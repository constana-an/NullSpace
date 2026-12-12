using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// SYS-26 speed lines: a fullscreen UI Toolkit overlay of radial lines (procedural texture, no art assets) whose
    /// opacity follows the fall speed the <see cref="Rooms.FallFeedback"/> scene object publishes. Purely cosmetic —
    /// FOV, collision and input are untouched, and the comfort setting "reduced motion" pins the intensity to 0.
    /// The displayed value eases toward the target so a door traversal or a pause fades the lines out instead of
    /// cutting them.
    /// </summary>
    public class SpeedLinesView : MonoBehaviour
    {
        const int TextureSize = 1024;
        const int LineCount = 120;
        const float AttackPerSecond = 9f;
        const float ReleasePerSecond = 5f;
        const float DegreesPerSecond = 4f;

        /// <summary>Target intensity 0..1 (written by FallFeedback every frame).</summary>
        public float Intensity { get; set; }

        [SerializeField, Range(0f, 1f)] float masterOpacity = 0.85f;

        VisualElement m_Lines;
        Texture2D m_Texture;
        float m_Displayed;
        float m_Angle;

        void Start()
        {
            var document = GetComponent<UIDocument>();
            if (document == null)
            {
                Debug.LogWarning("[FallFeedback] SpeedLinesView needs the HUD UIDocument on the same object.");
                enabled = false;
                return;
            }
            m_Texture = GenerateRadialLines();
            m_Lines = new VisualElement { name = "speed-lines", pickingMode = PickingMode.Ignore };
            m_Lines.style.position = Position.Absolute;
            m_Lines.style.left = 0f;
            m_Lines.style.top = 0f;
            m_Lines.style.right = 0f;
            m_Lines.style.bottom = 0f;
            m_Lines.style.backgroundImage = new StyleBackground(m_Texture);
            m_Lines.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            m_Lines.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            m_Lines.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            m_Lines.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            m_Lines.style.unityBackgroundImageTintColor = new Color(0.91f, 0.63f, 0.56f); // Peach (GDD 5.2)
            m_Lines.style.opacity = 0f;
            m_Lines.style.display = DisplayStyle.None;
            document.rootVisualElement.Add(m_Lines);
        }

        void OnDestroy()
        {
            if (m_Lines != null && m_Lines.parent != null) m_Lines.parent.Remove(m_Lines);
            if (m_Texture != null) Destroy(m_Texture);
        }

        void Update()
        {
            if (m_Lines == null) return;
            float rate = Intensity > m_Displayed ? AttackPerSecond : ReleasePerSecond;
            m_Displayed = Mathf.MoveTowards(m_Displayed, Mathf.Clamp01(Intensity), rate * NullSpace.Core.GameClock.UnscaledDeltaTime);
            bool visible = m_Displayed > 0.004f;
            m_Lines.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            m_Lines.style.opacity = m_Displayed * masterOpacity;
            m_Angle = (m_Angle + DegreesPerSecond * NullSpace.Core.GameClock.UnscaledDeltaTime) % 360f;
            m_Lines.style.rotate = new StyleRotate(new Rotate(new Angle(m_Angle, AngleUnit.Degree)));
        }

        /// <summary>White radial streaks on transparency: a clear centre disc, lines running out past the edges.</summary>
        static Texture2D GenerateRadialLines()
        {
            const int half = TextureSize / 2;
            var pixels = new Color32[TextureSize * TextureSize];
            var random = new System.Random(20261105);

            for (int i = 0; i < LineCount; i++)
            {
                float angle = (float)(random.NextDouble() * Mathf.PI * 2.0);
                float inner = half * (0.30f + 0.32f * (float)random.NextDouble());
                float outer = half * (0.78f + 0.34f * (float)random.NextDouble());
                float width = 1.1f + 2.4f * (float)random.NextDouble();
                byte alpha = (byte)(120 + 110 * random.NextDouble());
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                int steps = Mathf.CeilToInt(outer - inner);
                for (int s = 0; s <= steps; s++)
                {
                    float radius = inner + (outer - inner) * (s / (float)steps);
                    Stamp(pixels, new Vector2(half + direction.x * radius, half + direction.y * radius), width, alpha);
                }
            }

            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = "SpeedLines", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        static void Stamp(Color32[] pixels, Vector2 center, float radius, byte alpha)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(center.x - radius));
            int maxX = Mathf.Min(TextureSize - 1, Mathf.CeilToInt(center.x + radius));
            int minY = Mathf.Max(0, Mathf.FloorToInt(center.y - radius));
            int maxY = Mathf.Min(TextureSize - 1, Mathf.CeilToInt(center.y + radius));
            float r2 = radius * radius;
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - center.x, dy = y - center.y;
                    if (dx * dx + dy * dy > r2) continue;
                    int index = y * TextureSize + x;
                    if (alpha > pixels[index].a) pixels[index] = new Color32(255, 255, 255, alpha);
                }
            }
        }
    }
}
