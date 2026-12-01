using System.Collections.Generic;
using NUnit.Framework;

namespace RhythmGame.Tests
{
    public sealed class SmithTests
    {
        [Test]
        public void SmithyIsTheFifthMenuGame()
        {
            Assert.AreEqual("smith", MiniGamesMenu.Games[4].Id);
            Assert.AreEqual("Smithy", MiniGamesMenu.Games[4].Scene);
        }

        [Test]
        public void SevenHeatsASwordAndTheGlowShrinksEveryBlow()
        {
            List<BeatCue> all = SmithChart.Generate(0);
            Assert.Greater(all.Count, SmithChart.HeatCount * 10, "Sword after sword for the whole run.");
            Assert.AreEqual(150, SmithChart.RunSeconds, "The forge runs for two and a half minutes.");
            Assert.IsTrue(all.TrueForAll(c => c.Time < SmithChart.RunSeconds), "Every heat is inside the two and a half minutes.");
            Assert.Greater(all[all.Count - 1].Time, SmithChart.RunSeconds - 5);
            List<BeatCue> cues = all.GetRange(0, SmithChart.HeatCount);
            Assert.AreEqual(SmithChart.FirstCue, cues[0].Time, .001);
            CollectionAssert.AreEqual(new[] { SmithChart.CrashPad, SmithChart.StackPad }, SmithChart.Pads(1));
            Assert.AreEqual(SmithChart.StackPad, cues[0].Pad, "Hammering blows are pad 2.");
            Assert.AreEqual(SmithChart.CrashPad, cues[cues.Count - 1].Pad, "The finishing blow is crash 1.");
            Assert.IsTrue(cues.GetRange(0, cues.Count - 1).TrueForAll(c => c.Pad == SmithChart.StackPad));
            Assert.AreEqual(7, SmithChart.LegendaryAt);
            for (int i = 1; i < cues.Count; i++)
            {
                Assert.Less(cues[i].GoodMs, cues[i - 1].GoodMs, "Each glow is shorter than the last.");
                Assert.Greater(cues[i].Time, cues[i - 1].Time);
                Assert.AreEqual(i, cues[i].Variant);
            }
            Assert.AreEqual(SmithChart.StackPad, all[SmithChart.HeatCount].Pad, "The next sword starts with the hammer.");
            Assert.AreEqual(cues[0].GoodMs, all[SmithChart.HeatCount].GoodMs, "and a fresh, long glow.");
        }

        [Test]
        public void ABlowInsideTheGlowHitsAndAColdBlowDoesNot()
        {
            List<BeatCue> cues = SmithChart.Generate(1);
            var judge = new BeatJudge(cues, 80, 170, 0, true);
            var results = new List<CueResult>();
            judge.Judged += results.Add;
            BeatCue first = cues[0];
            judge.Press(first.Pad, first.Time - first.GoodMs / 1000.0 - .05);
            Assert.AreEqual(CueOutcome.EmptyHit, results[0].Outcome, "Before the iron glows, the blow is cold.");
            results.Clear();
            judge.Press(first.Pad, first.Time);
            Assert.AreEqual(CueOutcome.Hit, results[0].Outcome, "The glowing beat takes the blow.");
            Assert.AreEqual(HitGrade.Perfect, results[0].Grade);
        }

        [Test]
        public void EveryHotBlowForgesTheWholeSword()
        {
            List<BeatCue> cues = SmithChart.Generate(4);
            var judge = new BeatJudge(cues, 80, 170, 0, true);
            var results = new List<CueResult>();
            judge.Judged += results.Add;
            foreach (BeatCue cue in cues) judge.Press(cue.Pad, cue.Time);
            judge.AdvanceTo(cues[cues.Count - 1].Time + 1);
            Assert.AreEqual(cues.Count, results.FindAll(r => r.Outcome == CueOutcome.Hit).Count);
            Assert.AreEqual(0, results.FindAll(r => r.Outcome == CueOutcome.Missed).Count);
            Assert.AreEqual("smith.legendary", SmithChart.StageKey(SmithChart.LegendaryAt));
        }

        [Test]
        public void EachSwordNeedsMoreHotBlowsOverTheRun()
        {
            CollectionAssert.AreEqual(new[] { 3, 6, 10, 20, 35, 55, 85 }, SmithChart.FormAt);
            Assert.AreEqual(0, SmithChart.FormFor(2));
            Assert.AreEqual(1, SmithChart.FormFor(3));
            Assert.AreEqual(2, SmithChart.FormFor(6));
            Assert.AreEqual(3, SmithChart.FormFor(19));
            Assert.AreEqual(4, SmithChart.FormFor(20));
            Assert.AreEqual(6, SmithChart.FormFor(84));
            Assert.AreEqual(SmithChart.LegendaryAt, SmithChart.FormFor(85));
            Assert.AreEqual(SmithChart.LegendaryAt, SmithChart.FormFor(200));
            Assert.LessOrEqual(85, SmithChart.Generate(0).Count, "The legendary sword is reachable in one run.");
        }
    }
}
