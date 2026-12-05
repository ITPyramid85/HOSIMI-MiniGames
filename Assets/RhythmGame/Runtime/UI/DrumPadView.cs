using UnityEngine;
using UnityEngine.UI;

namespace RhythmGame
{
    public sealed class DrumPadView : MonoBehaviour
    {
        [SerializeField] private Image body, approach;
        [SerializeField] private Text label, feedback;
        [SerializeField] private GameInputArea input;
        // With a drum-pad skin the art keeps its own colours: full colour when lit, greyed when idle.
        [SerializeField] private bool skinned;
        public static readonly Color IdleTint = new Color(.66f, .65f, .74f);
        private float feedbackUntil;
        private bool wasLit;
        private Coroutine punch;
        public GameInputArea Input { get { return input; } }

        private void Awake()
        {
            Text key = transform.Find("Button/Key").GetComponent<Text>();
            if (DrumKit.IsPedal(input.PadIndex))
            {
                // Pedals are named (hi-hat pedal / kick) rather than numbered; the keyboard key on desktop.
                key.text = Strings.T(DrumKit.NameKey(input.PadIndex)) +
                    (Application.isMobilePlatform ? "" : input.PadIndex == DrumKit.HiHatPedal ? " / V" : " / B");
                return;
            }
            if (!Application.isMobilePlatform) return;
            key.text = (input.PadIndex + 1).ToString();
        }

        public void Render(bool lit, float progress)
        {
            if (lit && !wasLit) Punch(.1f);
            wasLit = lit;
            Color accent = Palette.Sky;
            body.color = skinned ? (lit ? Color.white : IdleTint) : lit ? accent : Palette.Well;
            label.color = lit ? Palette.Ink : Palette.Muted;
            label.text = lit ? Strings.T("game.tap") : "•";
            approach.fillAmount = 1;
            Color outline = accent;
            outline.a = lit ? 1 : progress > 0 ? .2f + .5f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 8)) : 0;
            approach.color = outline;
            if (Time.unscaledTime >= feedbackUntil) feedback.text = "";
        }

        public void ShowFeedback(HitResult hit, Color color)
        {
            feedback.text = hit.Judgement.ToString().ToUpperInvariant();
            feedback.color = color;
            feedbackUntil = Time.unscaledTime + .65f;
            Punch(hit.Judgement == Judgement.Miss ? -.08f : .16f);
        }
        public void ResetFeedback()
        {
            feedback.text = ""; feedbackUntil = 0; wasLit = false;
            if (punch != null) StopCoroutine(punch);
            transform.localScale = Vector3.one;
        }

        private void Punch(float amount)
        {
            if (!isActiveAndEnabled) return;
            if (punch != null) StopCoroutine(punch);
            punch = StartCoroutine(PixelTween.Punch(transform, amount));
        }
    }
}
