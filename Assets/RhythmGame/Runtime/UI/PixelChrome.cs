using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RhythmGame
{
    // Raised frame, a 1-art-pixel drop shadow, and a sunken press for every screen that already
    // carries MenuTypography: login, home, the mini-game list, and each game.
    public static class PixelChrome
    {
        // One art pixel is PixelTween.Pixel canvas units. The shadow is one of those, straight down.
        public static readonly Vector2 Drop = new Vector2(0f, -PixelTween.Pixel);
        private static readonly Color ShadowColor = new Color(34f / 255f, 34f / 255f, 34f / 255f, 64f / 255f);
        private static Sprite bevel;

        public static void Apply(Transform root)
        {
            if (root == null) return;
            Sprite frame = Bevel();
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (image == null) continue;
                if (IsFrame(image))
                {
                    image.sprite = frame;
                    image.type = Image.Type.Sliced;
                    EnsureShadow(image.gameObject);
                }
                else if (IsCharacter(image))
                    EnsureShadow(image.gameObject);
                Button button = image.GetComponent<Button>();
                if (button != null && button.GetComponent<PixelPress>() == null)
                    button.gameObject.AddComponent<PixelPress>();
            }
        }

        private static bool IsFrame(Image image)
        {
            return image.sprite != null && image.sprite.name.StartsWith("px_frame");
        }

        private static bool IsCharacter(Image image)
        {
            if (image.GetComponent<Button>() != null || !image.preserveAspect) return false;
            string name = image.name;
            return name == "Guide" || name == "Portrait" || name.StartsWith("Guide");
        }

        private static void EnsureShadow(GameObject target)
        {
            Shadow shadow = target.GetComponent<Shadow>();
            if (shadow == null) shadow = target.AddComponent<Shadow>();
            shadow.effectColor = ShadowColor;
            shadow.effectDistance = Drop;
            shadow.useGraphicAlpha = true;
        }

        // 12x12, 1px slice. Light from the top left: one bright pixel on the top and left edges, one shaded
        // pixel on the bottom and right. Every corner is filled, so the edges meet cleanly.
        public static Sprite Bevel()
        {
            if (bevel != null) return bevel;
            const int n = 12;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float tone = Tone(x, y, n);
                    tex.SetPixel(x, y, new Color(tone, tone, tone, 1f));
                }
            tex.Apply();
            bevel = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(1f, 1f, 1f, 1f));
            bevel.name = "px_frame";
            return bevel;
        }

        // y is a Unity texture row: 0 is the bottom of the sprite. Tones multiply the image colour.
        public static float Tone(int x, int y, int n)
        {
            if (y == 0) return .62f;
            if (x == n - 1) return .72f;
            if (y == n - 1 || x == 0) return 1f;
            return .9f;
        }
    }

    // A press covers its own shadow, so the button reads as pushed into the panel.
    public sealed class PixelPress : MonoBehaviour, IPointerDownHandler
    {
        private RectTransform rect;
        private Shadow shadow;
        private Vector2 home;
        private bool sunk;

        private void Awake()
        {
            rect = (RectTransform)transform;
            shadow = GetComponent<Shadow>();
        }

        private void OnDisable() { Rise(); }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            Button button = GetComponent<Button>();
            if (button != null && !button.interactable) return;
            if (sunk || rect == null) return;
            home = rect.anchoredPosition;
            rect.anchoredPosition = home + PixelChrome.Drop;
            if (shadow != null) shadow.effectDistance = Vector2.zero;
            sunk = true;
        }

        private void Update()
        {
            if (!sunk) return;
            if (Pointer.current != null && Pointer.current.press.isPressed) return;
            Rise();
        }

        private void Rise()
        {
            if (!sunk || rect == null) return;
            rect.anchoredPosition = home;
            if (shadow != null) shadow.effectDistance = PixelChrome.Drop;
            sunk = false;
        }
    }
}
