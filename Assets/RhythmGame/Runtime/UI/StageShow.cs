using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RhythmGame
{
    // Performance-mode show on top of the rhythm game: stage pulse on the beat, a burst on every strike,
    // combo tiers (colour + milestone banner at every 10), a combo-break shake, and confetti + fireworks on a clear.
    // Visual only: it listens to GameController and never touches judging or scoring.
    public sealed class StageShow : MonoBehaviour
    {
        [SerializeField] private GameController game;
        [SerializeField] private RectTransform stage, effects, character;
        [SerializeField] private Text combo;
        [SerializeField] private Sprite ring, spark, solid;
        // Celebration art from the Kenney particle pack (CC0): soft ring, shock ring, flash, sparkle star, glow.
        [SerializeField] private Sprite softRing, shock, flash, sparkle, glow;
        // Hit light (HitLightBuilder): a vertical beam sprite (pivot at its foot) and an additive UI material,
        // so the pillar, flash, rings and sparkles brighten the stage instead of covering it.
        [SerializeField] private Sprite pillar;
        [SerializeField] private Material additive;

        private sealed class Particle
        {
            public Image image; public Vector2 velocity; public float life, maxLife, spin, from, to; public bool gravity;
            public float alpha = 1, fadeFrom = .7f;       // peak alpha, and the share of the life before fading starts
            public bool stretch; public Vector2 stretchFrom, stretchTo;   // per-axis scale (pillars) instead of from/to
        }
        private readonly List<Particle> live = new List<Particle>();
        private readonly Stack<Image> pool = new Stack<Image>();
        private DrumPadView[] pads;
        private Color comboBase;
        private int lastCombo;
        private Text banner;
        private float bannerTime = -1, breakTime = -1;
        private Vector2 comboHome;
        private Coroutine hop;

        public static readonly int[] Tiers = { 10, 20, 30, 50 };
        public static readonly Color[] TierColors =
        {
            new Color32(255, 196, 64, 255),   // 10: gold
            new Color32(255, 140, 90, 255),   // 20: orange
            new Color32(240, 110, 170, 255),  // 30: pink
            Color.white                       // 50: rainbow (cycled in Update)
        };

        public int ParticleCount { get { return live.Count; } }
        public bool BannerOnScreen() { return banner != null && VisibleRect().Contains(banner.rectTransform.anchoredPosition); }
        public string BannerText { get { return banner != null && banner.gameObject.activeSelf ? banner.text : ""; } }

        public static int TierOf(int count)
        {
            int tier = -1;
            for (int i = 0; i < Tiers.Length; i++) if (count >= Tiers[i]) tier = i;
            return tier;
        }

        private void Awake()
        {
            if (game == null) game = GetComponentInParent<GameController>();
            pads = game.GetComponentsInChildren<DrumPadView>(true);
            if (combo != null) { comboBase = combo.color; comboHome = combo.rectTransform.anchoredPosition; }
            banner = new GameObject("ComboBanner", typeof(RectTransform)).AddComponent<Text>();
            banner.transform.SetParent(effects, false);
            banner.font = combo != null ? combo.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            banner.fontSize = 64; banner.alignment = TextAnchor.MiddleCenter; banner.raycastTarget = false;
            banner.horizontalOverflow = HorizontalWrapMode.Overflow; banner.verticalOverflow = VerticalWrapMode.Overflow;
            banner.rectTransform.sizeDelta = new Vector2(900, 120);
            Outline outline = banner.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(61, 44, 78, 255); outline.effectDistance = new Vector2(4, -4);
            banner.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            game.PadStruck += OnStrike; game.NoteJudged += OnJudged;
            game.RunStarted += OnStarted; game.RunFinished += OnFinished;
        }
        private void OnDisable()
        {
            game.PadStruck -= OnStrike; game.NoteJudged -= OnJudged;
            game.RunStarted -= OnStarted; game.RunFinished -= OnFinished;
        }

        private void OnStarted()
        {
            lastCombo = 0;
            for (int i = live.Count - 1; i >= 0; i--) Release(i);
            banner.gameObject.SetActive(false); bannerTime = -1;
            if (combo != null) { combo.color = comboBase; combo.rectTransform.anchoredPosition = comboHome; }
        }

        // ---- events ----
        private void OnStrike(int pad)
        {
            if (pad < 0 || pad >= pads.Length) return;
            Color color = pad < ArrowLanes.PadColors.Length ? ArrowLanes.PadColors[pad] : Palette.Blue;
            HitLight(pad, color, 1);
        }

        private void OnJudged(HitResult hit, int pad)
        {
            Vector2 at = pad >= 0 && pad < pads.Length ? At(pads[pad].transform) : Vector2.zero;
            bool onPad = pad >= 0 && pad < pads.Length;
            if (hit.Judgement == Judgement.Perfect)
            {
                Color gold = new Color(1, .93f, .62f);
                if (onPad) HitLight(pad, Color.white, .5f);   // a hot white core inside the strike's pillar
                Ring(at, gold, 0); Ring(at, gold, .06f);
                if (flash != null) Light(Spawn(flash, gold, at, 130, 130, .22f), .5f, 1.7f);
                Rise(at, 7, gold);
                Hop(14);
            }
            else if (hit.Judgement != Judgement.Miss)
            {
                Ring(at, Palette.Purple, 0);
                Rise(at, 3, Palette.Purple);
                Hop(8);
            }
            int now = game.Session != null ? game.Session.Combo : 0;
            if (now > lastCombo && now >= Tiers[0] && now % 10 == 0) Milestone(now);
            if (now == 0 && lastCombo >= Tiers[0]) Break();
            lastCombo = now;
        }

        private void OnFinished(PlayResult result)
        {
            if (result == null || !result.Cleared) return;
            Confetti(80);   // the result card already says CLEAR / FULL COMBO
            if (isActiveAndEnabled) StartCoroutine(Fireworks(result.FullCombo ? 7 : 4));
        }

        // ---- show pieces ----
        private void Milestone(int count)
        {
            int tier = TierOf(count);
            Color color = tier >= 0 ? TierColors[tier] : TierColors[0];
            if (tier == Tiers.Length - 1) color = Color.HSVToRGB(Time.unscaledTime % 1, .55f, 1);
            ShowBanner(count + " COMBO!", color);
            Vector2 at = banner.rectTransform.anchoredPosition;
            if (glow != null) Burst(at, glow, color, .8f, 3.2f, .7f);
            if (shock != null) Burst(at, shock, color, .4f, 3.6f, .5f);
            Sparks(at, 16, color, 640);
            if (combo != null) Sparks(At(combo.transform), 10, color, 420);
        }

        private void ShowBanner(string text, Color color)
        {
            banner.text = text; banner.color = color;
            banner.rectTransform.anchoredPosition = BelowTrack(56);   // just under the pads, over the audience
            banner.gameObject.SetActive(true); banner.transform.SetAsLastSibling();
            bannerTime = 0;
        }

        private void Break()
        {
            breakTime = 0;
            if (combo == null) return;
            Vector2 at = At(combo.transform);
            for (int i = 0; i < 6; i++)
            {
                Particle p = Spawn(solid, new Color(.46f, .45f, .51f), at + new Vector2(Random.Range(-40f, 40f), 0), 12, 12, .9f);
                p.velocity = new Vector2(Random.Range(-120f, 120f), Random.Range(80f, 220f));
                p.gravity = true; p.spin = Random.Range(-360f, 360f);
            }
        }

        private void Confetti(int count)
        {
            Color[] colors = { Palette.Purple, Palette.Red, Palette.Blue, Palette.Orange, TierColors[0] };
            Rect area = VisibleRect();
            for (int i = 0; i < count; i++)
            {
                Vector2 at = new Vector2(Random.Range(area.xMin, area.xMax), area.yMax - Random.Range(-40f, area.height * .45f));
                Particle p = Spawn(solid, colors[i % colors.Length], at, Random.Range(10f, 18f), Random.Range(6f, 10f), Random.Range(2f, 3f));
                p.velocity = new Vector2(Random.Range(-80f, 80f), Random.Range(-260f, -120f));
                p.spin = Random.Range(-540f, 540f);
            }
        }

        // Fireworks over the result: a flash, a shock ring and falling sparkle stars, one burst after another.
        private IEnumerator Fireworks(int bursts)
        {
            Color[] colors = { TierColors[0], TierColors[2], Palette.Blue, Palette.Purple, TierColors[1] };
            Rect area = VisibleRect();
            for (int b = 0; b < bursts; b++)
            {
                Vector2 at = new Vector2(Random.Range(area.xMin + area.width * .12f, area.xMax - area.width * .12f),
                    Random.Range(area.center.y, area.yMax - area.height * .12f));
                Color color = colors[b % colors.Length];
                if (glow != null) Burst(at, glow, color, .5f, 2.6f, .6f);
                if (shock != null) Burst(at, shock, color, .3f, 2.4f, .45f);
                for (int i = 0; i < 18; i++)
                {
                    float angle = i / 18f * Mathf.PI * 2;
                    Particle p = Spawn(sparkle != null ? sparkle : spark, color, at, 40, 40, 1.1f);
                    p.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(260f, 420f);
                    p.gravity = true; p.from = 1.1f; p.to = .3f;
                }
                yield return new WaitForSecondsRealtime(.35f);
            }
        }

        private void Sparks(Vector2 at, int count, Color color, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Random.value * .5f) / count * Mathf.PI * 2;
                Particle p = Spawn(sparkle != null ? sparkle : spark, color, at, sparkle != null ? 40 : 24, sparkle != null ? 40 : 24, .45f);
                p.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed * Random.Range(.7f, 1f);
                p.from = 1.2f; p.to = .4f;
            }
        }

        // ---- hit light ----
        public const float PillarSeconds = .34f;

        // A light pillar shooting up from the pad and a flash on it. width = share of the pad's width (1 = normal strike).
        private void HitLight(int pad, Color color, float width)
        {
            var rect = (RectTransform)pads[pad].transform;
            float size = rect.rect.width * rect.lossyScale.x / effects.lossyScale.x;   // pad width on screen (the pad area is zoomed)
            Vector2 at = At(rect);
            if (pillar != null)
            {
                Color beam = Color.Lerp(color, Color.white, .35f);
                Particle p = Spawn(pillar, beam, at - new Vector2(0, size * .3f), size * .95f * width, size * 2.8f, PillarSeconds);
                p.image.rectTransform.pivot = new Vector2(.5f, 0);   // grows upwards from its foot
                p.stretch = true; p.stretchFrom = new Vector2(1, .15f); p.stretchTo = new Vector2(.35f, 1);
                p.alpha = .9f; p.fadeFrom = .25f;
                Additive(p);
            }
            if (glow != null && width >= 1) Light(Spawn(glow, color, at, size * 1.1f, size * 1.1f, .2f), .6f, 1.5f);
        }

        // An expanding ring; delay staggers a second one behind the first.
        private void Ring(Vector2 at, Color color, float delay)
        {
            Particle p = Spawn(softRing != null ? softRing : ring, color, at, 130, 130, .3f);
            p.from = .5f; p.to = 1.6f; p.life = -delay;
            Additive(p);
        }

        // Sparkle stars floating up off the pad.
        private void Rise(Vector2 at, int count, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                Particle p = Spawn(sparkle != null ? sparkle : spark, color, at + new Vector2(Random.Range(-46f, 46f), Random.Range(-10f, 20f)),
                    28, 28, Random.Range(.45f, .65f));
                p.velocity = new Vector2(Random.Range(-40f, 40f), Random.Range(220f, 380f));
                p.spin = Random.Range(-200f, 200f); p.from = 1; p.to = .3f; p.fadeFrom = .5f;
                Additive(p);
            }
        }

        private Particle Light(Particle p, float from, float to)
        {
            p.from = from; p.to = to; p.fadeFrom = .2f;
            return Additive(p);
        }

        private Particle Additive(Particle p)
        {
            if (additive != null) p.image.material = additive;
            return p;
        }

        private void Burst(Vector2 at, Sprite sprite, Color color, float from, float to, float life)
        {
            Particle p = Spawn(sprite, color, at, 130, 130, life);
            p.from = from; p.to = to;
        }

        private void Hop(float height)
        {
            if (character == null || !isActiveAndEnabled) return;
            if (hop != null) StopCoroutine(hop);
            hop = StartCoroutine(HopRoutine(height));
        }
        private IEnumerator HopRoutine(float height)
        {
            Vector2 home = character.anchoredPosition;
            for (float t = 0; t < .2f; t += Time.unscaledDeltaTime)
            {
                character.anchoredPosition = home + new Vector2(0, PixelTween.Snap(new Vector2(0, Mathf.Sin(t / .2f * Mathf.PI) * height)).y);
                yield return null;
            }
            character.anchoredPosition = home;
            hop = null;
        }

        // ---- frame ----
        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Particle p = live[i];
                p.life += dt;
                if (p.life < 0) { Color hidden = p.image.color; hidden.a = 0; p.image.color = hidden; continue; }   // delayed start
                float k = p.life / p.maxLife;
                if (k >= 1) { Release(i); continue; }
                if (p.gravity) p.velocity.y -= 900 * dt;
                RectTransform rect = p.image.rectTransform;
                rect.anchoredPosition += p.velocity * dt;
                rect.localRotation = Quaternion.Euler(0, 0, rect.localEulerAngles.z + p.spin * dt);
                if (p.stretch)
                {
                    float rise = 1 - Mathf.Pow(1 - Mathf.Min(1, k / .25f), 3);   // shoots up in the first quarter
                    float thin = 1 - (1 - k) * (1 - k);
                    rect.localScale = new Vector3(Mathf.Lerp(p.stretchFrom.x, p.stretchTo.x, thin), Mathf.Lerp(p.stretchFrom.y, p.stretchTo.y, rise), 1);
                }
                else rect.localScale = Vector3.one * Mathf.Lerp(p.from, p.to, 1 - (1 - k) * (1 - k));
                Color c = p.image.color; c.a = p.alpha * (k < p.fadeFrom ? 1 : 1 - (k - p.fadeFrom) / (1 - p.fadeFrom)); p.image.color = c;
            }

            // Stage breathes on the beat (no lighting: a small scale pulse).
            if (stage != null)
            {
                float pulse = 0;
                if (game.State == GameRunState.Playing && game.Bpm > 0 && game.SongTime >= 0)
                {
                    double beat = game.SongTime * game.Bpm / 60;
                    float phase = (float)(beat - System.Math.Floor(beat));
                    pulse = Mathf.Pow(1 - phase, 3) * (System.Math.Floor(beat) % 4 == 0 ? .018f : .009f);
                }
                stage.localScale = Vector3.one * (1 + pulse);
            }

            if (combo != null)
            {
                int count = game.Session != null && game.State != GameRunState.Ready ? game.Session.Combo : 0;
                int tier = TierOf(count);
                combo.color = tier < 0 ? comboBase : tier == Tiers.Length - 1 ? Color.HSVToRGB(Time.unscaledTime * .5f % 1, .5f, 1) : TierColors[tier];
                if (breakTime >= 0)
                {
                    breakTime += dt;
                    combo.color = Color.Lerp(new Color(.46f, .45f, .51f), comboBase, breakTime / .5f);
                    combo.rectTransform.anchoredPosition = comboHome + new Vector2(Mathf.Sin(breakTime * 80) * 10 * (1 - breakTime / .5f), 0);
                    if (breakTime >= .5f) { breakTime = -1; combo.rectTransform.anchoredPosition = comboHome; }
                }
            }

            if (bannerTime >= 0)
            {
                bannerTime += dt;
                float s = bannerTime < .15f ? Mathf.Lerp(.4f, 1.25f, bannerTime / .15f) : bannerTime < .3f ? Mathf.Lerp(1.25f, 1, (bannerTime - .15f) / .15f) : 1;
                banner.rectTransform.localScale = Vector3.one * s;
                Color c = banner.color; c.a = bannerTime < 1 ? 1 : 1 - (bannerTime - 1) / .4f; banner.color = c;
                if (bannerTime >= 1.4f) { bannerTime = -1; banner.gameObject.SetActive(false); }
            }
        }

        // ---- pool ----
        private Particle Spawn(Sprite sprite, Color color, Vector2 at, float w, float h, float life)
        {
            Image image = pool.Count > 0 ? pool.Pop() : CreateImage();
            image.gameObject.SetActive(true);
            image.sprite = sprite; image.color = color;
            RectTransform rect = image.rectTransform;
            rect.SetAsLastSibling();
            image.material = null;   // default UI material unless the caller makes it additive
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = at; rect.sizeDelta = new Vector2(w, h);
            rect.localRotation = Quaternion.identity; rect.localScale = Vector3.one;
            var p = new Particle { image = image, maxLife = life, from = 1, to = 1 };
            live.Add(p);
            if (banner != null) banner.transform.SetAsLastSibling();
            return p;
        }
        private Image CreateImage()
        {
            Image image = new GameObject("Fx", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(effects, false);
            image.raycastTarget = false;
            return image;
        }
        private void Release(int index)
        {
            Image image = live[index].image;
            image.gameObject.SetActive(false);
            pool.Push(image);
            live.RemoveAt(index);
        }

        // The part of the effects layer that is actually on screen (the canvas rect, in effects space).
        private Rect VisibleRect()
        {
            Canvas canvas = effects.GetComponentInParent<Canvas>();
            var corners = new Vector3[4];
            ((RectTransform)canvas.rootCanvas.transform).GetWorldCorners(corners);
            Vector3 min = effects.InverseTransformPoint(corners[0]), max = effects.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        // A point centred under the pad panel, `gap` canvas units below its bottom edge.
        // Just under the lowest pad, kept on screen (the pad area can be zoomed to fill most of the height).
        private Vector2 BelowTrack(float gap)
        {
            if (pads.Length == 0) return Vector2.zero;
            var corners = new Vector3[4];
            float bottom = float.MaxValue;
            foreach (DrumPadView pad in pads)
            {
                ((RectTransform)pad.transform).GetWorldCorners(corners);
                bottom = Mathf.Min(bottom, effects.InverseTransformPoint(corners[0]).y);
            }
            float x = effects.InverseTransformPoint(pads[0].transform.parent.position).x;
            Rect visible = VisibleRect();
            return new Vector2(x, Mathf.Max(bottom - gap, visible.yMin + 60));
        }

        // Position of a UI element in the effects layer.
        private Vector2 At(Transform target)
        {
            Vector3 local = effects.InverseTransformPoint(target.position);
            return new Vector2(local.x, local.y);
        }
    }
}
