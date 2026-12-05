using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RhythmGame
{
    // Warning: each upcoming note is an arrow in its pad's colour that flies in along that pad's own lane and
    // reaches the pad exactly when it should be struck. Each pad has its own direction (1 upper left, 2 upper
    // right, 3 left, 4 up, 5 right, 6 lower left, 7 down, 8 lower right), so the direction alone tells which pad.
    // The two pedals (9 hi-hat pedal, 10 kick) sit under the bottom row and are reached from the left and the right.
    // 6 and 8 leave at a flat angle so their lanes use the screen's width instead of hitting the bottom edge.
    // Every lane runs out to the visible screen edge (measured at runtime). The next note's arrow is larger
    // with a gold glow. Visual only.
    public sealed class ArrowLanes : MonoBehaviour
    {
        public static readonly Vector2[] Directions =
        {
            new Vector2(-1, 1).normalized, new Vector2(1, 1).normalized, Vector2.left, Vector2.up,
            Vector2.right, new Vector2(-2, -1).normalized, Vector2.down, new Vector2(2, -1).normalized,
            Vector2.left, Vector2.right   // pedals under the bottom row: hi-hat pedal from the left, kick from the right
        };
        public static readonly Color[] PadColors =
        {
            new Color32(246, 206, 106, 255), new Color32(232, 178, 96, 255), new Color32(206, 212, 232, 255), new Color32(236, 128, 128, 255),
            new Color32(122, 164, 232, 255), new Color32(196, 202, 222, 255), new Color32(214, 166, 70, 255), new Color32(164, 124, 222, 255),
            new Color32(150, 196, 176, 255), new Color32(226, 124, 92, 255)   // hi-hat pedal, kick
        };
        public static readonly Color Glow = new Color32(255, 196, 64, 255);
        public const double LateFadeSeconds = .25;

        [SerializeField] private GameController game;
        [SerializeField] private RectTransform[] pads = new RectTransform[BeatmapData.PadCount];   // Pad1..Pad8
        [SerializeField] private Image[] lines = new Image[BeatmapData.PadCount];
        [SerializeField] private RectTransform layer;
        [SerializeField] private Sprite arrow;
        [SerializeField] private float size = 48;
        [SerializeField] private float margin = 28, minDistance = 180, maxDistance = 760;   // lane length limits
        private readonly float[] distances = new float[BeatmapData.PadCount];
        private Vector2 measuredFor = new Vector2(-1, -1);

        public float LaneLength(int pad) { return distances[pad]; }

        // Lane length = from the pad along its direction to the visible screen edge, minus a margin.
        // Re-measured whenever the screen size changes (rotation, split screen).
        private void MeasureLanes()
        {
            var screen = new Vector2(Screen.width, Screen.height);
            if (screen == measuredFor) return;
            measuredFor = screen;
            Canvas canvas = GetComponentInParent<Canvas>();
            var corners = new Vector3[4];
            ((RectTransform)canvas.rootCanvas.transform).GetWorldCorners(corners);
            // The arrow layer sits at the panel's position and scale but is never animated (the panel unfolds at start),
            // so measuring in it gives the resting lane lengths.
            RectTransform space = layer;
            Vector3 min = space.InverseTransformPoint(corners[0]), max = space.InverseTransformPoint(corners[2]);
            for (int pad = 0; pad < pads.Length; pad++)
            {
                Vector2 from = pads[pad].anchoredPosition, dir = Directions[pad];
                float t = float.PositiveInfinity;
                if (dir.x > 1e-4f) t = Mathf.Min(t, (max.x - from.x) / dir.x);
                if (dir.x < -1e-4f) t = Mathf.Min(t, (min.x - from.x) / dir.x);
                if (dir.y > 1e-4f) t = Mathf.Min(t, (max.y - from.y) / dir.y);
                if (dir.y < -1e-4f) t = Mathf.Min(t, (min.y - from.y) / dir.y);
                distances[pad] = Mathf.Clamp(t - margin, minDistance, maxDistance);
                Image line = lines[pad];
                if (line == null) continue;
                line.rectTransform.anchoredPosition = from + dir * distances[pad] / 2;
                line.rectTransform.sizeDelta = new Vector2(distances[pad], line.rectTransform.sizeDelta.y);
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            }
        }

        private sealed class Arrow { public Image body, glow; }
        private readonly List<Arrow> arrows = new List<Arrow>();
        private readonly int[] padBuffer = new int[32];
        private readonly double[] timeBuffer = new double[32];
        private readonly bool[] laneBusy = new bool[BeatmapData.PadCount];

        // For tests: arrows on screen this frame, earliest first.
        public int VisibleCount { get; private set; }
        public int FirstPad { get; private set; }
        public float FirstProgress { get; private set; }   // 0 at the lane start .. 1 on the pad

        private void Update()
        {
            MeasureLanes();
            VisibleCount = 0; FirstPad = -1; FirstProgress = 0;
            System.Array.Clear(laneBusy, 0, laneBusy.Length);
            bool playing = game != null && game.State == GameRunState.Playing && game.Bpm > 0;
            int count = playing ? game.UpcomingNotes(padBuffer, timeBuffer) : 0;
            double window = GameController.ApproachSeconds;
            double now = playing ? game.SongTime : 0;
            for (int i = 0; i < count; i++)
            {
                double lead = timeBuffer[i] - now;
                if (lead > window) break;   // chart order: everything after is further away
                if (lead < -LateFadeSeconds) continue;
                int pad = padBuffer[i];
                float k = Mathf.Clamp01((float)(lead / window));   // 1 at the lane start, 0 on the pad
                Arrow a = Get(VisibleCount);
                bool first = VisibleCount == 0;
                Vector2 dir = Directions[pad];
                RectTransform rect = a.body.rectTransform;
                rect.anchoredPosition = pads[pad].anchoredPosition + dir * distances[pad] * k;
                rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg);
                rect.localScale = Vector3.one * (first ? 1.25f : 1);
                float alpha = lead < 0 ? Mathf.Clamp01(1 + (float)(lead / LateFadeSeconds)) : Mathf.Clamp01((1 - k) / .15f);
                Color c = PadColors[pad]; c.a = alpha * (first ? 1 : .85f);
                a.body.color = c;
                a.glow.enabled = first;
                if (first)
                {
                    Color g = Glow; g.a = alpha * (.55f + .25f * Mathf.Sin(Time.unscaledTime * 12)); a.glow.color = g;
                    FirstPad = pad; FirstProgress = 1 - k;
                }
                a.body.gameObject.SetActive(true);
                laneBusy[pad] = true;
                VisibleCount++;
            }
            for (int i = VisibleCount; i < arrows.Count; i++) arrows[i].body.gameObject.SetActive(false);
            for (int pad = 0; pad < lines.Length; pad++)
                if (lines[pad] != null) { Color c = PadColors[pad]; c.a = laneBusy[pad] ? .85f : .35f; lines[pad].color = c; }
        }

        private Arrow Get(int index)
        {
            while (arrows.Count <= index)
            {
                // Glow first, arrow second: siblings draw in order, so the glow sits behind its arrow.
                Image glow = NewImage("Glow", size * 1.5f);
                Image body = NewImage("Arrow", size);
                arrows.Add(new Arrow { body = body, glow = glow });
            }
            return arrows[index];
        }

        private Image NewImage(string name, float side)
        {
            Image image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(layer, false);
            image.sprite = arrow; image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(side, side);
            return image;
        }

        // The glow follows its arrow (position, angle, scale) and is shown only for the next note.
        private void LateUpdate()
        {
            for (int i = 0; i < arrows.Count; i++)
            {
                Arrow a = arrows[i];
                bool on = a.body.gameObject.activeSelf && a.glow.enabled;
                a.glow.gameObject.SetActive(on);
                if (!on) continue;
                a.glow.rectTransform.anchoredPosition = a.body.rectTransform.anchoredPosition;
                a.glow.rectTransform.localRotation = a.body.rectTransform.localRotation;
                a.glow.rectTransform.localScale = a.body.rectTransform.localScale;
            }
        }
    }
}
