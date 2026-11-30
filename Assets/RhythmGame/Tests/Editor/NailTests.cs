using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RhythmGame.Tests
{
    public sealed class NailTests
    {
        [Test]
        public void NailDrivingIsTheThirdMenuGame()
        {
            Assert.AreEqual("nails", MiniGamesMenu.Games[2].Id);
            Assert.AreEqual("DrivingNail", MiniGamesMenu.Games[2].Scene);
        }

        [Test]
        public void NailsKeepComingForTwoMinutes()
        {
            List<BeatCue> cues = NailChart.Generate(0);
            Assert.AreEqual(NailChart.FirstCue, cues[0].Time, .001);
            int nails = cues.Select(c => c.Variant).Distinct().Count();
            Assert.Greater(nails, NailChart.NailCount, "Nails keep coming past the first five.");
            Assert.IsTrue(cues.All(c => c.Pad == NailChart.Pad));
            Assert.IsTrue(cues.All(c => c.Time < NailChart.RunSeconds), "Every nail is inside the two and a half minutes.");
            Assert.Greater(cues[cues.Count - 1].Time, NailChart.RunSeconds - 2, "A nail still comes out in the last two seconds.");
            double early = cues[1].Time - cues[0].Time;
            double late = cues[cues.Count - 1].Time - cues[cues.Count - 2].Time;
            Assert.AreEqual(NailChart.BeatSeconds * 3, early, 1e-6, "The first minute and a half stays at the slow step.");
            Assert.Less(late, early, "After 1:30 the nails come a little sooner.");
            Assert.Greater(late, NailChart.BeatSeconds * 2.4, "The late step is only a little faster.");
            Stage stage1 = StageTable.Get(1);
            Assert.IsTrue(cues.All(c => c.PerfectMs == stage1.PerfectMs && c.GoodMs == stage1.GoodMs), "The nail run never enters stage 2.");
            for (int nail = 0; nail < nails; nail++)
                Assert.AreEqual(NailChart.Hits, cues.Count(c => c.Variant == nail), "Nail " + nail);
            Assert.AreEqual(10, NailChart.ChairAt);
            Assert.AreEqual(30, NailChart.DeskAt);
            Assert.AreEqual(90, NailChart.HouseAt);
        }

        [Test]
        public void ASecondBendStillBringsTheThirdNail()
        {
            List<BeatCue> cues = NailChart.Generate(1);
            BeatCue first = cues[0];
            NailChart.PullForward(cues, first, NailChart.BeatSeconds);
            BeatCue second = NailChart.NextNail(cues, first.Variant);
            Assert.AreEqual(first.Time + NailChart.RecoverBeats * NailChart.BeatSeconds, second.Time, .02);
            NailChart.PullForward(cues, second, NailChart.BeatSeconds);
            BeatCue third = NailChart.NextNail(cues, second.Variant);
            Assert.AreEqual(second.Time + NailChart.RecoverBeats * NailChart.BeatSeconds, third.Time, .02, "Leftover hits of a bent nail must not block the one after it.");
            Assert.AreEqual(NailChart.Hits, cues.Count(c => c.Variant == third.Variant));
        }

        [Test]
        public void OneMissDropsTheRestOfThatNailWithoutJudgingThem()
        {
            List<BeatCue> cues = NailChart.Generate(1);
            var judge = new BeatJudge(cues, 80, 170, 0, true);
            var results = new List<CueResult>();
            judge.Judged += results.Add;
            BeatCue first = cues[0];
            judge.AdvanceTo(first.Time + first.GoodMs / 1000 + .02);
            Assert.AreEqual(CueOutcome.Missed, results.Single().Outcome);
            judge.Abandon(cue => cue.Variant == first.Variant);
            double end = cues.Where(c => c.Variant == first.Variant).Max(c => c.Time) + 1;
            judge.AdvanceTo(end);
            Assert.AreEqual(1, results.Count(r => r.Outcome == CueOutcome.Missed), "A bent nail costs one life, not one per remaining hit.");
        }

        [Test]
        public void EveryStrikeOnTheBeatSeatsEveryNail()
        {
            List<BeatCue> cues = NailChart.Generate(4);
            var judge = new BeatJudge(cues, 80, 170, 0, true);
            var results = new List<CueResult>();
            judge.Judged += results.Add;
            foreach (BeatCue cue in cues) judge.Press(cue.Pad, cue.Time);
            judge.AdvanceTo(NailChart.RunSeconds + 1);
            Assert.AreEqual(0, results.Count(r => r.Outcome == CueOutcome.Missed));
            Assert.AreEqual(cues.Count, results.Count(r => r.Outcome == CueOutcome.Hit));
            Assert.IsTrue(judge.AllResolved);
        }
    }
}
