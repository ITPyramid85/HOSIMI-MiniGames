using System.Collections.Generic;
using NUnit.Framework;

namespace RhythmGame.Tests
{
    public sealed class RaceTests
    {
        [Test]
        public void RabbitTurtleIsTheNinthMenuGame()
        {
            Assert.AreEqual("race", MiniGamesMenu.Games[8].Id);
            Assert.AreEqual("RabbitTurtle", MiniGamesMenu.Games[8].Scene);
        }

        [Test]
        public void TheWalkIsOnlySandDAlternatingOnTwoBeats()
        {
            List<BeatCue> cues = RaceChart.Generate();
            Assert.AreEqual(cues.Count, RaceChart.Generate().Count);
            for (int i = 0; i < cues.Count; i++)
            {
                BeatCue cue = cues[i];
                Assert.GreaterOrEqual(cue.Time, RaceChart.FirstCue);
                Assert.Less(cue.Time, RaceChart.WakeAt);
                Assert.AreEqual(CueKind.Normal, cue.Kind);
                Assert.AreEqual(i % 2 == 0 ? RaceChart.LeftPad : RaceChart.RightPad, cue.Pad);
                AssertWindows(cue);
                if (i > 0) Assert.AreEqual(RaceChart.CruiseGap, cue.Time - cues[i - 1].Time, 1e-6);
            }
        }

        [Test]
        public void TheSprintIsTheLastStretchOfZAtDoubleSpeed()
        {
            const double now = 20;
            List<BeatCue> cues = RaceChart.Sprint(now);
            Assert.AreEqual(RaceChart.CruiseGap, RaceChart.SprintGap * 2, 1e-9);
            Assert.AreEqual(RaceChart.SprintSeconds, RaceChart.SprintCues * RaceChart.SprintGap, 1e-6);
            Assert.AreEqual(RaceChart.SprintCues, cues.Count);
            for (int i = 0; i < cues.Count; i++)
            {
                Assert.AreEqual(RaceChart.SprintPad, cues[i].Pad);
                Assert.AreEqual(now + RaceChart.SprintGap * (i + 1), cues[i].Time, 1e-6);
                Assert.GreaterOrEqual(RaceChart.SprintGap, RaceChart.BeatSeconds * 0.5 - 1e-9);
                AssertWindows(cues[i]);
            }
            Assert.AreEqual(now + RaceChart.SprintSeconds, cues[cues.Count - 1].Time, 1e-6);
        }

        [Test]
        public void SandDStopAtTheSprintLineAndOnlyZReachesTheFinish()
        {
            Assert.Less(RaceChart.SprintLine, RaceChart.FinishSteps);
            Assert.Greater(RaceChart.SprintLine, RaceChart.NapSteps, "The turtle is past the sleeping rabbit when the sprint starts.");

            // Every walking step is perfect. The turtle stops at the line, and only on the last walking beats.
            int walked = 0;
            double reached = -1;
            foreach (BeatCue cue in RaceChart.Generate())
            {
                walked = System.Math.Min(RaceChart.SprintLine, walked + RaceChart.Steps(HitGrade.Perfect, false));
                if (walked >= RaceChart.SprintLine) { reached = cue.Time; break; }
            }
            Assert.Greater(reached, RaceChart.WakeAt - RaceChart.CruiseGap * 2,
                "S and D still move the turtle right up to the wake.");
            Assert.Less(reached, RaceChart.WakeAt);

            int left = RaceChart.FinishSteps - RaceChart.SprintLine;
            Assert.AreEqual(left, RaceChart.SprintCues * RaceChart.Steps(HitGrade.Good, true),
                "Hitting every Z reaches the finish on the last one, at 2:30.");
            Assert.AreEqual(RaceChart.RunSeconds, RaceChart.WakeAt + RaceChart.SprintCues * RaceChart.SprintGap, .5);
            Assert.AreEqual(RaceChart.NapSteps,
                RaceChart.FinishSteps * (RaceChart.NapAt - RaceChart.GoAt) / (RaceChart.RabbitPaceArrival - RaceChart.GoAt), 1,
                "The rabbit runs at a pace that would finish at 1:20.");
            Assert.Greater(RaceChart.SprintLine, RaceChart.FinishSteps * 0.9, "By 2:20 a clean walk is nearly at the finish.");
            Assert.Less(RaceChart.WakeAt + RaceChart.ChaseSeconds, RaceChart.RunSeconds,
                "The rabbit can reach the line before two and a half minutes.");
        }

        [Test]
        public void StageTwoRepeatsTheWalkAfterTheTurtleReachesTheLine()
        {
            const double now = 15;
            List<BeatCue> stage = RaceChart.FromNow(now);
            List<BeatCue> first = RaceChart.Generate();
            Assert.AreEqual(first.Count, stage.Count);
            double origin = now - RaceChart.GoAt + RaceChart.BeatSeconds;
            for (int i = 0; i < stage.Count; i++)
            {
                Assert.Greater(stage[i].Time, now);
                Assert.AreEqual(first[i].Pad, stage[i].Pad);
                Assert.AreEqual(first[i].Time + origin, stage[i].Time, 1e-6);
                AssertWindows(stage[i]);
            }
        }

        [Test]
        public void TheRabbitLeadsSleepsAndChasesOnlyOnceTheSprintStarts()
        {
            double never = double.PositiveInfinity;
            Assert.AreEqual(0, RaceChart.RabbitSteps(0, never), 1e-9);
            Assert.AreEqual(0, RaceChart.RabbitSteps(RaceChart.GoAt, never), 1e-9);
            double halfway = (RaceChart.GoAt + RaceChart.NapAt) / 2;
            Assert.AreEqual(RaceChart.NapSteps / 2.0, RaceChart.RabbitSteps(halfway, never), 1e-6);
            Assert.AreEqual(RaceChart.NapSteps, RaceChart.RabbitSteps(RaceChart.NapAt, never), 1e-6);
            Assert.AreEqual(RaceChart.NapSteps, RaceChart.RabbitSteps(100, never), 1e-6);

            const double sprint = 140;
            Assert.AreEqual(RaceChart.NapSteps, RaceChart.RabbitSteps(sprint, sprint), 1e-6);
            Assert.Greater(RaceChart.RabbitSteps(sprint + 1, sprint), RaceChart.NapSteps);
            Assert.Less(RaceChart.RabbitSteps(sprint + RaceChart.ChaseSeconds * .5, sprint), RaceChart.FinishSteps);
            Assert.AreEqual(RaceChart.FinishSteps, RaceChart.RabbitSteps(sprint + RaceChart.ChaseSeconds, sprint), 1e-6);
        }

        [Test]
        public void TheTurtleKeepsOnePaceAndWinsUnlockTheShellAndTheCourse()
        {
            Assert.AreEqual(2, RaceChart.Steps(HitGrade.Perfect, false));
            Assert.AreEqual(2, RaceChart.Steps(HitGrade.Good, false));
            Assert.AreEqual(1, RaceChart.Steps(HitGrade.Perfect, true));
            Assert.AreEqual(1, RaceChart.Steps(HitGrade.Good, true));
            Assert.AreEqual(RaceChart.Steps(HitGrade.Good, false) / RaceChart.CruiseGap,
                RaceChart.Steps(HitGrade.Good, true) / RaceChart.SprintGap, 1e-9);
            Assert.AreEqual(0, RaceChart.Steps(HitGrade.Miss, true));
            Assert.AreEqual(0, RaceChart.Course(0));
            Assert.AreEqual(1, RaceChart.Course(1));
            Assert.AreEqual(2, RaceChart.Course(2));
            Assert.AreEqual(3, RaceChart.Course(3));
            Assert.AreEqual(3, RaceChart.Course(8));
            Assert.AreEqual(RaceChart.Course(2), RaceChart.Shell(2));
            Assert.IsFalse(RaceChart.CloseLoss(RaceChart.CloseSteps - 1));
            Assert.IsTrue(RaceChart.CloseLoss(RaceChart.CloseSteps));
            Assert.IsTrue(RaceChart.CloseLoss(RaceChart.FinishSteps - 1));
            Assert.IsFalse(RaceChart.CloseLoss(RaceChart.FinishSteps));
        }

        private static void AssertWindows(BeatCue cue)
        {
            Stage stage = StageTable.Get(1);
            Assert.AreEqual(stage.GoodMs, cue.GoodMs);
            Assert.AreEqual(stage.PerfectMs, cue.PerfectMs);
        }
    }
}
