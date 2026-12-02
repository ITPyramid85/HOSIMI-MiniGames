using System.Collections.Generic;

namespace RhythmGame
{
    // Game 9. S and D alternate on the beat for two and a half minutes. Z, the sixth drum, counts only
    // in the last ten seconds, while the rabbit wakes and chases.
    public static class RaceChart
    {
        public const double Bpm = 100;
        public const double FirstCue = 2;
        public const double RunSeconds = 150;
        // The rabbit arrives here and sleeps. It wakes ten seconds before the end, and that is when Z counts.
        public const double NapAt = 60;
        // The rabbit's running pace would bring it home at 1:20 if it never slept.
        public const double RabbitPaceArrival = 80;
        public const double WakeAt = 140;
        // Sixteen beats, the last stretch before the clock. One beat each, twice as often as the walk.
        public const double SprintSeconds = 9.6;
        // Inside the last stretch, so the rabbit reaches the line before the clock unless Z is quick.
        public const double ChaseSeconds = 9.9;
        // A clean walk ends 16 steps short, so by 2:20 the turtle is nearly home and all sixteen Z hits finish it.
        public const int FinishSteps = 246;
        // A clean S/D walk (115 beats, two steps each) reaches this on the last walking beat, just before
        // the rabbit wakes, so S and D move the turtle the whole way to 2:20.
        public const int SprintLine = 230;
        // Where that pace has carried it by NapAt: 246 * (60 - 1.8) / (80 - 1.8).
        public const int NapSteps = 183;
        public const int CloseSteps = 216;
        public const int LeftPad = 3;     // S, display pad 4
        public const int RightPad = 4;    // D, display pad 5
        public const int SprintPad = 5;   // Z, display pad 6

        public static double BeatSeconds { get { return 60.0 / Bpm; } }
        // The shared countdown shows GO on beat 3. The rabbit stays on the line until then.
        public static double GoAt { get { return BeatSeconds * 3; } }
        // Two beats while walking. The sprint uses one beat, so the drum is twice as fast.
        public static double CruiseGap { get { return BeatSeconds * 2; } }
        public static double SprintGap { get { return BeatSeconds; } }
        public static int SprintCues { get { return (int)System.Math.Round(SprintSeconds / SprintGap); } }

        public static int[] Pads { get { return new[] { LeftPad, RightPad, SprintPad }; } }

        // S D S D ... on race time, until Z opens ten seconds before the end.
        public static List<BeatCue> Generate()
        {
            var cues = new List<BeatCue>();
            double time = FirstCue;
            bool left = true;
            while (time < WakeAt - 0.0001)
            {
                cues.Add(Make(cues.Count, time, left ? LeftPad : RightPad));
                time += CruiseGap;
                left = !left;
            }
            return cues;
        }

        // The same walk, moved so its GO falls a beat after songNow. Stage 2 starts when the turtle finishes.
        public static List<BeatCue> FromNow(double songNow)
        {
            double origin = songNow - GoAt + BeatSeconds;
            List<BeatCue> cues = Generate();
            for (int i = 0; i < cues.Count; i++) cues[i] = Make(i, cues[i].Time + origin, cues[i].Pad);
            return cues;
        }

        // Z only, one beat apart, for the last stretch after songNow.
        public static List<BeatCue> Sprint(double songNow)
        {
            var cues = new List<BeatCue>();
            for (int k = 1; k <= SprintCues; k++) cues.Add(Make(k - 1, songNow + SprintGap * k, SprintPad));
            return cues;
        }

        // A miss stays put; Perfect and Good move the same. Z beats come twice as often, so a Z hit is one
        // step: a turtle that hits every beat keeps one pace and crosses the line on the last Z, at 2:30.
        public static int Steps(HitGrade grade, bool sprint)
        {
            if (grade != HitGrade.Perfect && grade != HitGrade.Good) return 0;
            return sprint ? 1 : 2;
        }

        // Ahead until 1:00, asleep there until 2:20, then chasing from the moment Z opens.
        // sprintAt is race time; pass double.PositiveInfinity while nobody has started it.
        public static double RabbitSteps(double time, double sprintAt)
        {
            if (time <= GoAt) return 0;
            if (time < NapAt) return NapSteps * ((time - GoAt) / (NapAt - GoAt));
            if (time < sprintAt) return NapSteps;
            double along = (time - sprintAt) / ChaseSeconds;
            if (along > 1) along = 1;
            return NapSteps + (FinishSteps - NapSteps) * along;
        }

        // 0 meadow, 1 mountain, 2 sea, 3 or more space. The shell uses the same count.
        public static int Course(int wins)
        {
            if (wins <= 0) return 0;
            if (wins >= 3) return 3;
            return wins;
        }

        public static int Shell(int wins) { return Course(wins); }

        // Close enough that the rabbit bothers to tease. A win is not a tease.
        public static bool CloseLoss(int turtleSteps)
        {
            return turtleSteps >= CloseSteps && turtleSteps < FinishSteps;
        }

        // The whole race keeps stage 1's windows. The shared ladder would narrow them at 45s, 85s and 125s.
        private static BeatCue Make(int index, double time, int pad)
        {
            Stage stage = StageTable.Get(1);
            return new BeatCue
            {
                Index = index,
                Time = time,
                Pad = pad,
                PerfectMs = stage.PerfectMs,
                GoodMs = stage.GoodMs
            };
        }
    }
}
