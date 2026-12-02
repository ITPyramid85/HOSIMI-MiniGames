using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RhythmGame
{
    // Game 9. Alternate S and D for two and a half minutes. Perfect is two steps. The rabbit leads until
    // 1:00 and sleeps. At 2:20 it wakes and chases, and only then does Z, the sixth drum, move the turtle.
    public sealed class RaceController : MiniGameController
    {
        [SerializeField] private RaceView view;
        [SerializeField] private AudioSource snore;
        [SerializeField] private AudioClip foot, tom, snare, wake, whistle, trumpet, nyah;
        private int steps, course, raceStage = 1;
        private double clockOrigin, sprintAt = double.PositiveInfinity;
        private bool closeLoss, ended, asleep, sprinted, rabbitWon;
        // The flags rise over the lead-in and swing down past the beat. While they move, the drum they call is
        // that beat, so a press then is never an empty strike. Keyed by pad: the cue, its heard beat, and
        // whether it has been taken off the judge.
        private const double FlagLate = .28;
        private readonly Dictionary<int, BeatCue> called = new Dictionary<int, BeatCue>();
        private readonly Dictionary<int, double> calledBeat = new Dictionary<int, double>();
        private readonly HashSet<int> taken = new HashSet<int>();

        public override string GameId { get { return "race"; } }
        protected override string TitleKey { get { return "race.title"; } }
        protected override string[] PromptKeys { get { return new[] { "race.prompt_what", "race.prompt_when", "race.prompt_twist" }; } }
        protected override string GameOverKey { get { return closeLoss ? "race.close" : "race.lose"; } }
        protected override double Bpm { get { return RaceChart.Bpm; } }
        protected override bool PlaysJudgementAudio { get { return false; } }
        protected override bool DeferGameOver { get { return true; } }
        protected override double LeadSeconds { get { return RaceChart.CruiseGap * 0.5; } }
        // Z beats are one beat apart. Half a gap, so one Z's flags never start before the previous Z's settle.
        protected override double LeadFor(BeatCue cue)
        {
            return cue != null && cue.Pad == RaceChart.SprintPad ? RaceChart.SprintGap * 0.5 : LeadSeconds;
        }
        protected override int[] PadsFor(int stage) { return RaceChart.Pads; }
        protected override int RecordedStage { get { return raceStage; } }
        protected override int DisplayStage { get { return raceStage; } }
        protected override int RewardStage { get { return raceStage; } }
        // Two and a half minutes, then the result. The shared clock would print STAGE 2 at 45s; this game never does.
        protected override double ClearAtSeconds { get { return RaceChart.RunSeconds; } }
        // The walk's chart runs out just after 2:19. A judged cue must not pull the clock forward and
        // finish the race there. Only the real song clock, at 2:30, may.
        protected override bool EndsWhenChartClears { get { return SongTime >= RaceChart.RunSeconds - 0.001; } }
        protected override double StageProgress { get { return System.Math.Min(1, PlayedSeconds / ClearAtSeconds); } }
        // The rabbit reaching the line is a loss even when that happens as the clock runs out.
        protected override bool ClearedRun { get { return !rabbitWon && Score != null && !Score.IsOver && PlayedSeconds >= ClearAtSeconds; } }
        // S and D walk; in the sprint only Z counts, and before it Z does nothing.
        protected override bool AcceptsPad(int pad)
        {
            if (sprinted) return pad == RaceChart.SprintPad;
            return pad == RaceChart.LeftPad || pad == RaceChart.RightPad;
        }

        protected override RectTransform FlashTarget(int pad) { return view != null ? view.Drum(pad) : null; }

        protected override List<BeatCue> Generate(int seed)
        {
            steps = 0;
            raceStage = 1;
            clockOrigin = 0;
            sprintAt = double.PositiveInfinity;
            closeLoss = false;
            ended = false;
            asleep = false;
            sprinted = false;
            rabbitWon = false;
            ForgetCalls();
            course = 0;
            if (view != null)
            {
                view.ShowOpening();
                view.CourseName(Strings.T(CourseKey(course)));
                view.ResetTrack();
            }
            if (snore != null) snore.Stop();
            return RaceChart.Generate();
        }

        protected override void Awake()
        {
            base.Awake();
            if (view != null) view.Bind(this);
        }

        protected override void Update()
        {
            // Before the shared clock can end the run, so a rabbit that arrives on the last beat still wins.
            if (!IsPaused && State == MiniGameState.Playing)
            {
                NoteRabbit(RaceTime());
                TakeCalls(SongTime);
            }
            base.Update();
            // After this frame's keys, so a press on the frame the flags settle still counts.
            if (!IsPaused && State == MiniGameState.Playing) ExpireCalls(SongTime);
            if (IsPaused || (State != MiniGameState.Playing && !ended)) return;
            Tick();
        }

        protected override void PresentCue(BeatCue cue, float secondsToBeat)
        {
            if (cue == null) return;
            ExpireCall(cue.Pad, double.MaxValue);
            called[cue.Pad] = cue;
            calledBeat[cue.Pad] = SongTime + secondsToBeat;
            taken.Remove(cue.Pad);
            if (view != null) view.Preview(cue.Pad, secondsToBeat);
        }

        // On its beat the called cue leaves the judge, whose window would close before the flags settle.
        private void TakeCalls(double now)
        {
            foreach (int pad in new List<int>(called.Keys))
            {
                BeatCue cue = called[pad];
                if (taken.Contains(pad)) continue;
                if (Judge.IsResolved(cue)) { Forget(pad); continue; }
                if (now < calledBeat[pad]) continue;
                taken.Add(pad);
                Judge.Abandon(c => c == cue);
            }
        }

        private void ExpireCalls(double now)
        {
            foreach (int pad in new List<int>(called.Keys)) ExpireCall(pad, now);
        }

        // The flags have settled with no press: that beat is missed.
        private void ExpireCall(int pad, double now)
        {
            BeatCue cue;
            if (!called.TryGetValue(pad, out cue)) return;
            if (!taken.Contains(pad) && Judge.IsResolved(cue)) { Forget(pad); return; }
            if (now <= calledBeat[pad] + FlagLate) return;
            if (!taken.Contains(pad)) Judge.Abandon(c => c == cue);
            Forget(pad);
            Report(new CueResult { Cue = cue, Pad = pad, Outcome = CueOutcome.Missed, Grade = HitGrade.Miss, OffsetMs = double.NaN });
        }

        // A press on the drum the flags are calling is that beat, early or late, never an empty strike.
        protected override CueResult Reinterpret(CueResult result)
        {
            if (result.Outcome != CueOutcome.EmptyHit) return result;
            BeatCue cue;
            if (!called.TryGetValue(result.Pad, out cue)) return result;
            double offsetMs = (SongTime - calledBeat[result.Pad]) * 1000;
            Judge.Abandon(c => c == cue);
            Forget(result.Pad);
            double perfect = cue.PerfectMs > 0 ? cue.PerfectMs : 80;
            return new CueResult
            {
                Cue = cue, Pad = result.Pad, Outcome = CueOutcome.Hit,
                Grade = System.Math.Abs(offsetMs) <= perfect ? HitGrade.Perfect : HitGrade.Good,
                OffsetMs = offsetMs
            };
        }

        private void Forget(int pad)
        {
            called.Remove(pad);
            calledBeat.Remove(pad);
            taken.Remove(pad);
        }

        // A new chart replaces the judge, so cues of the old one cannot be looked up there.
        private void ForgetCalls()
        {
            called.Clear();
            calledBeat.Clear();
            taken.Clear();
        }

        protected override void OnAcceptedPad(int pad)
        {
            Play(pad == RaceChart.SprintPad ? snare : tom);
            if (view != null) view.Strike(pad);
        }

        protected override void ShowOutcome(CueResult result)
        {
            if (ended || result == null) return;
            // A judged cue is settled; its flags no longer hold it open.
            if (result.Cue != null && called.ContainsKey(result.Cue.Pad) && called[result.Cue.Pad] == result.Cue) Forget(result.Cue.Pad);
            if (result.Outcome == CueOutcome.Hit)
            {
                bool sprint = sprinted && result.Cue != null && result.Cue.Pad == RaceChart.SprintPad;
                steps += RaceChart.Steps(result.Grade, sprint);
                int cap = sprinted ? RaceChart.FinishSteps : RaceChart.SprintLine;
                if (steps > cap) steps = cap;
                Play(foot);
                if (view != null)
                {
                    view.Step();
                    view.ShowSteps(steps);
                    if (result.Cue != null) view.Hit(result.Cue.Pad);
                }
            }
            else if (result.Outcome == CueOutcome.Missed && view != null)
                view.Stumble();
            Tick();
        }

        protected override void ClearField()
        {
            if (snore != null) snore.Stop();
            if (view != null) view.ResetTrack();
        }

        protected override void OnRoundFinished(bool cleared)
        {
            AppendResult(Strings.T("race.steps") + steps + " / " + RaceChart.FinishSteps
                + "   " + Strings.T(CourseKey(course)));
        }

        private void Tick()
        {
            double time = RaceTime();
            float rabbit = (float)RaceChart.RabbitSteps(time, sprintAt);
            if (view != null) view.Place(steps, rabbit);
            if (ended || State != MiniGameState.Playing) return;
            if (!asleep && !sprinted && time >= RaceChart.NapAt)
            {
                asleep = true;
                if (view != null) view.Sleep(true);
                if (snore != null && !snore.isPlaying) snore.Play();
            }
            // Z stays shut until ten seconds remain, however far the turtle has walked.
            if (!sprinted && time >= RaceChart.WakeAt)
            {
                BeginSprint(time);
                return;
            }
            if (steps >= RaceChart.FinishSteps)
            {
                // Odd legs are a race's first course, even legs its purple second course.
                if (raceStage % 2 == 1) { EnterStageTwo(); return; }
                NextRace();
                return;
            }
            // Hearts running out used to end the race here. That fired about a second after the
            // rabbit woke, with both runners still short of the line. The race now ends only when
            // the rabbit actually arrives, or when the two and a half minutes are up.
            if (rabbitWon) Lose();
        }

        // The rabbit is at the line. It cannot get there before its chase has run, so a bad
        // clock on the wake frame cannot end the race at 2:21.
        private void NoteRabbit(double time)
        {
            if (!rabbitWon && RabbitAtLine(time)) rabbitWon = true;
            if (rabbitWon && !ended && State == MiniGameState.Playing) Lose();
        }

        private bool RabbitAtLine(double time)
        {
            if (double.IsPositiveInfinity(sprintAt)) return false;
            if (time < sprintAt + RaceChart.ChaseSeconds - 0.05) return false;
            return RaceChart.RabbitSteps(time, sprintAt) >= RaceChart.FinishSteps - 0.001;
        }

        // Ten seconds left. The rabbit wakes and only Z moves the turtle.
        private void BeginSprint(double time)
        {
            sprinted = true;
            asleep = false;
            sprintAt = time;
            if (snore != null) snore.Stop();
            if (view != null)
            {
                view.Wake(Strings.T("race.wake"));
                view.ShowSprint();
            }
            Play(wake);
            Play(whistle);
            ForgetCalls();
            ReplaceChart(RaceChart.Sprint(SongTime));
        }

        // The turtle has crossed the line. Stage 1 is over; both runners go back for the purple course.
        private void EnterStageTwo()
        {
            raceStage++;
            steps = 0;
            asleep = false;
            sprinted = false;
            sprintAt = double.PositiveInfinity;
            clockOrigin = SongTime - RaceChart.GoAt + RaceChart.BeatSeconds;
            if (snore != null) snore.Stop();
            if (view != null)
            {
                view.Sleep(false);
                view.BeginStageTwo();
                view.ShowSteps(0);
                view.Place(0f, 0f);
            }
            Play(whistle);
            ForgetCalls();
            ReplaceChart(RaceChart.FromNow(SongTime));
        }

        private double RaceTime()
        {
            return SongTime - clockOrigin;
        }

        // A won race is not the end of the run: the win is kept, and the next race starts on the course it unlocks.
        private void NextRace()
        {
            int wins = GameManager.EnsureInstance().Data.RememberRaceWin();
            course = RaceChart.Course(wins);
            raceStage++;
            steps = 0;
            asleep = false;
            sprinted = false;
            sprintAt = double.PositiveInfinity;
            clockOrigin = SongTime - RaceChart.GoAt + RaceChart.BeatSeconds;
            if (snore != null) snore.Stop();
            Play(trumpet);
            Play(whistle);
            if (view != null)
            {
                view.ResetTrack();
                view.SetCourse(course, RaceChart.Shell(wins));
                view.CourseName(Strings.T(CourseKey(course)));
                view.Cheer();
            }
            ForgetCalls();
            ReplaceChart(RaceChart.FromNow(SongTime));
        }

        private void Lose()
        {
            if (ended) return;
            ended = true;
//            won = false;
            closeLoss = RaceChart.CloseLoss(steps);
            if (snore != null) snore.Stop();
            if (closeLoss)
            {
                if (view != null) view.Tease(Strings.T("race.tease"));
                Play(nyah);
            }
            // The rabbit at the line ends the run now, before the two and a half minutes are up.
            if (rabbitWon)
            {
                FinishRound();
                return;
            }
            StartCoroutine(EndSoon());
        }

        // Shorter than the sprint gap, so the next cue does not expire under the sting.
        private IEnumerator EndSoon()
        {
            yield return new WaitForSeconds(0.5f);
            if (State == MiniGameState.Playing) FinishRound();
        }

        private static string CourseKey(int which)
        {
            if (which <= 0) return "race.course0";
            if (which == 1) return "race.course1";
            if (which == 2) return "race.course2";
            return "race.course3";
        }
    }
}
