using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RhythmGame
{
    // Game 5. Hammering blows are pad 2. The last blow is crash 1.
    // The bellows in the music keep time. The iron turning red is the only cue.
    public sealed class SmithyController : MiniGameController
    {
        [SerializeField] private SmithyView view;
        [SerializeField] private AudioClip crashSound;
        // Hot blows over the whole run. The sword on the anvil follows SmithChart.FormAt.
        private int heatId = -1, hotBlows, armedPad = SmithChart.StackPad;
        private bool closing, scored, hitThisFrame;
        private BeatCue armed;
        private float finishAt = -1f;

        public override string GameId { get { return "smith"; } }
        protected override string TitleKey { get { return "smith.title"; } }
        protected override string[] PromptKeys { get { return new[] { "smith.prompt_what", "smith.prompt_when", "smith.prompt_twist" }; } }
        protected override string GameOverKey { get { return "smith.lose"; } }
        protected override double Bpm { get { return SmithChart.Bpm; } }
        protected override double LeadSeconds { get { return BeatSeconds * 2; } }
        protected override int DefaultPad { get { return armedPad; } }
        // The last heart, or a shattered bar, ends the run once the blow has played out. Two and a half minutes clears it.
        protected override bool DeferGameOver { get { return true; } }
        protected override double ClearAtSeconds { get { return SmithChart.RunSeconds; } }
        protected override double StageProgress { get { return System.Math.Min(1, PlayedSeconds / ClearAtSeconds); } }
        protected override int DisplayStage { get { return 1; } }
        protected override int RecordedStage { get { return 1; } }
        protected override int RewardStage { get { return 1; } }
        protected override bool AcceptsPad(int pad)
        {
            if (closing) return false;
            // Pad 2 is the hammer on every heat. Pad 1 is only the finishing blow.
            return pad == SmithChart.StackPad || pad == SmithChart.CrashPad;
        }

        protected override RectTransform FlashTarget(int pad) { return view != null ? view.Hammer : null; }
        protected override int[] PadsFor(int stage) { return SmithChart.Pads(stage); }
        protected override List<BeatCue> Generate(int seed) { return SmithChart.Generate(seed); }
        protected override bool PlaysJudgementAudio { get { return false; } }

        protected override void Awake()
        {
            view.Pressed += OnFieldTapped;
            view.HeatEnded += OnHeatEnded;
            base.Awake();
            BindHammerPad();
            // Combo sits at y 268. This line is centered and just under it.
            PlaceJudgement(new Vector2(0f, 184f));
        }

        // Q is pad 1 and E is pad 2. Either one is that heat's blow when the head lands on glowing iron.
        // The finish winds up before it slams, so a Q pressed just before the glow still lands on hot iron.
        protected override void OnAcceptedPad(int pad)
        {
            if (view == null || closing) return;
            if (pad == SmithChart.CrashPad) view.FinishBlow();
            else if (pad == SmithChart.StackPad) view.Tap();
            if (pad != SmithChart.CrashPad && pad != SmithChart.StackPad) return;
            if (armed == null || scored) return;
            float land = view.LandDelay(pad == SmithChart.CrashPad);
            bool hotNow = view.Heated;
            if (!view.HotWhenLanding(land)) return;
            scored = true;
            hitThisFrame = true;
            double offsetMs = (view.BeatOffsetSeconds + (hotNow ? 0 : land)) * 1000;
            Report(new CueResult
            {
                Cue = armed, Pad = pad, Outcome = CueOutcome.Hit,
                Grade = System.Math.Abs(offsetMs) <= armed.PerfectMs ? HitGrade.Perfect : HitGrade.Good,
                OffsetMs = offsetMs
            });
        }

        private void OnFieldTapped() { NoteScreenTouch(); if (!closing) Press(armedPad); }

        protected override void Update()
        {
            hitThisFrame = false;
            if (IsPaused) return;
            if (State == MiniGameState.Playing && !closing)
            {
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null)
                {
                    double time = SongTime;
                    // The diagram's "2" is also the number key. E is the same pad.
                    if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame)
                    {
                        NotePadInput();
                        PressAt(SmithChart.StackPad, time);
                    }
                    if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
                    {
                        NotePadInput();
                        PressAt(SmithChart.CrashPad, time);
                    }
                }
            }
            base.Update();
            if (State != MiniGameState.Playing) return;
            if (!closing && Score != null && Score.IsOver)
            {
                closing = true;
                finishAt = Time.unscaledTime + .85f;
            }
            if (closing && Time.unscaledTime >= finishAt)
            {
                closing = false;
                FinishRound();
            }
        }

        protected override void PresentCue(BeatCue cue, float secondsToBeat)
        {
            if (closing) return;
            if (armed != null && !scored) Miss(armed);
            heatId = cue.Variant;
            armed = cue;
            armedPad = cue.Pad;
            scored = false;
            // The glow on the anvil is the window. The shared judge's shorter clock was calling that blow a miss.
            if (Judge != null) Judge.Abandon(c => c == cue);
            if (view == null) return;
            view.Arm();
            view.ShowCall(cue.Pad == SmithChart.CrashPad);
            view.Heat(secondsToBeat, (float)(cue.GoodMs / 1000.0), cue.Time < SmithChart.QuickenAfter);
        }

        protected override void ShowOutcome(CueResult result)
        {
            if (view == null) return;
            switch (result.Outcome)
            {
                case CueOutcome.Hit:
                    hotBlows++;
                    bool finishing = result.Cue != null && result.Cue.Pad == SmithChart.CrashPad;
                    view.Forge(SmithChart.FormFor(hotBlows), finishing);
                    Play(finishing || result.Pad == SmithChart.CrashPad ? crashSound : StrikeClip);
                    break;
                case CueOutcome.EmptyHit:
                    if (result.Pad != SmithChart.StackPad && result.Pad != SmithChart.CrashPad) return;
                    Play(result.Pad == SmithChart.CrashPad ? crashSound : StrikeClip);
                    if (result.Pad != armedPad) return;
                    if (hitThisFrame || view.Heated || view.ForgePending) return;
                    // A finished sword stays whole. Only the raw bar shatters once the glow is gone.
                    if (view.IsSword) return;
                    if (view.Cooling)
                    {
                        view.Shatter();
                        EndBecauseTheIronIsGone();
                        return;
                    }
                    view.Crack(Strings.T("smith.sigh"));
                    BeatCue open = ArmedHeat();
                    if (open == null) return;
                    Judge.Abandon(cue => cue.Variant == open.Variant);
                    break;
            }
        }

        protected override void ClearField()
        {
            heatId = -1;
            hotBlows = 0;
            armedPad = SmithChart.StackPad;
            armed = null;
            scored = hitThisFrame = false;
            closing = false;
            finishAt = -1f;
            if (view != null) view.Clear();
        }

        // Only the heat on the anvil can be cracked. A late tap must not skip the next glow.
        private BeatCue ArmedHeat()
        {
            foreach (BeatCue cue in Judge.Cues)
                if (cue.Variant == heatId && !Judge.IsResolved(cue)) return cue;
            return null;
        }

        // The cooling blow threw the iron apart. Nothing is left on the anvil, so the run is lost.
        private void EndBecauseTheIronIsGone()
        {
            Score.Defeat();
            closing = true;
            if (finishAt < 0f) finishAt = Time.unscaledTime + .75f;
        }

        // The shared judge no longer owns this heat. Its empty strike must not replace the hit with MISS.
        protected override CueResult Reinterpret(CueResult result)
        {
            if (result.Outcome == CueOutcome.EmptyHit && hitThisFrame)
                return new CueResult { Cue = result.Cue, Pad = result.Pad, Outcome = CueOutcome.ForbiddenAvoided, Grade = HitGrade.Perfect, OffsetMs = double.NaN };
            return result;
        }

        // The heated look has gone and this blow was never struck.
        private void OnHeatEnded()
        {
            if (armed == null || scored || closing) return;
            BeatCue cue = armed;
            armed = null;
            Miss(cue);
        }

        private void Miss(BeatCue cue)
        {
            scored = true;
            Report(new CueResult { Cue = cue, Pad = cue.Pad, Outcome = CueOutcome.Missed, Grade = HitGrade.Miss, OffsetMs = double.NaN });
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (view != null)
            {
                view.Pressed -= OnFieldTapped;
                view.HeatEnded -= OnHeatEnded;
            }
        }

        // On-screen pads sit up and to the right of the brown status line. Blue "1 / Q" finishes, orange "2 / E" hammers.
        private void BindHammerPad()
        {
            if (view == null) return;
            Transform field = view.transform.parent;
            if (field == null) return;
            Transform key = field.Find("Key");
            if (key == null) return;
            RectTransform labelRect = key as RectTransform;
            Text hammerLabel = key.GetComponent<Text>();
            float y = (labelRect != null ? labelRect.anchoredPosition.y : -312f) + 48f;
            const float x = 40f;
            PlacePad(field, "FinishPad", null, new Vector2(-140f + x, y), Strings.T("smith.finish") + "\n1 / Q", Palette.Sky, SmithChart.CrashPad, hammerLabel);
            PlacePad(field, "HammerPad", hammerLabel, new Vector2(140f + x, y), Strings.T("smith.tap") + "\n2 / E", Palette.Sun, SmithChart.StackPad, hammerLabel);
        }

        private void PlacePad(Transform field, string name, Text label, Vector2 at, string caption, Color color, int pad, Text sample)
        {
            Transform hit = field.Find(name);
            RectTransform padRect;
            if (hit == null)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(field, false);
                padRect = go.GetComponent<RectTransform>();
                padRect.anchorMin = padRect.anchorMax = new Vector2(.5f, .5f);
                padRect.pivot = new Vector2(.5f, .5f);
            }
            else padRect = hit as RectTransform;
            padRect.anchoredPosition = at;
            padRect.sizeDelta = new Vector2(240f, 88f);
            Image image = padRect.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            HammerPad button = padRect.GetComponent<HammerPad>();
            if (button == null) button = padRect.gameObject.AddComponent<HammerPad>();
            button.Bind(this, pad);

            if (label == null)
            {
                Transform existing = field.Find(name + "Label");
                if (existing == null)
                {
                    var textGo = new GameObject(name + "Label", typeof(RectTransform), typeof(Text));
                    textGo.transform.SetParent(field, false);
                    label = textGo.GetComponent<Text>();
                    if (sample != null)
                    {
                        label.font = sample.font;
                        label.fontSize = sample.fontSize;
                        label.color = sample.color;
                    }
                    label.alignment = TextAnchor.MiddleCenter;
                    label.horizontalOverflow = HorizontalWrapMode.Overflow;
                    label.verticalOverflow = VerticalWrapMode.Overflow;
                }
                else label = existing.GetComponent<Text>();
            }
            label.text = caption;
            label.raycastTarget = false;
            RectTransform textRect = label.rectTransform;
            textRect.anchorMin = textRect.anchorMax = new Vector2(.5f, .5f);
            textRect.pivot = new Vector2(.5f, .5f);
            textRect.anchoredPosition = at;
            textRect.sizeDelta = new Vector2(240f, 88f);
            label.transform.SetAsLastSibling();
        }

        private sealed class HammerPad : MonoBehaviour, IPointerDownHandler
        {
            private SmithyController owner;
            private int pad;

            public void Bind(SmithyController owner, int pad)
            {
                this.owner = owner;
                this.pad = pad;
            }

            public void OnPointerDown(PointerEventData eventData)
            {
                if (eventData.button != PointerEventData.InputButton.Left || owner == null) return;
                owner.NoteScreenTouch();
                owner.Press(pad);
            }
        }
    }
}
