using System;
using System.Collections.Generic;

namespace RhythmGame
{
    // One mole per beat from the bottom three holes. The run lasts 2:30 on stage 1:
    // it never widens the holes or changes stage. After 1:30 the gaps shorten only a little.
    // Gold moles are a bonus.
    public static class WhackAMoleChart
    {
        public const double Bpm = 120, FirstCue = 2, ShowSeconds = 1, RunSeconds = 150;
        public const double QuickenAfter = 90;
        public const int Disguises = 2;   // visual variants 1..2 (hat, glasses)
        // Indexed by stage - 1. A beat longer than the original steps, so moles come up a little later.
        private static readonly double[] StepBeats = { 3, 3, 2.5, 2.5, 2, 2, 2, 2, 1.5, 1.5 };
        private static readonly double[] FlowerChance = { 0, 0, 0, .08, .10, .12, .14, .15, .16, .18 };
        private const double GoldChance = .08, DisguiseChance = .35;
        private const int DisguiseFrom = 6;

        public static double BeatSeconds { get { return 60 / Bpm; } }

        public static int[] Pads(int stage)
        {
            return stage <= 2 ? new[] { 5, 6, 7 } : stage <= 4 ? new[] { 2, 3, 4, 5, 6, 7 } : new[] { 0, 1, 2, 3, 4, 5, 6, 7 };
        }

        public static List<BeatCue> Generate(int seed)
        {
            var random = new Random(seed);
            double beat = BeatSeconds, last = RunSeconds - 1;
            Stage stage = StageTable.Get(1);
            var cues = new List<BeatCue>();
            int lastPad = -1;
            for (double time = FirstCue; time <= last + 1e-9;)
            {
                lastPad = Add(cues, random, stage, time, lastPad);
                time += beat * StepAt(time);
            }
            return cues;
        }

        // Three beats until 1:30, then a short ease toward two and a half beats by the end.
        private static double StepAt(double time)
        {
            const double slow = 3, fast = 2.5;
            if (time < QuickenAfter) return slow;
            double span = RunSeconds - QuickenAfter;
            double u = span <= 0 ? 1 : (time - QuickenAfter) / span;
            if (u < 0) u = 0;
            if (u > 1) u = 1;
            return slow + (fast - slow) * u;
        }

        private static int Add(List<BeatCue> cues, Random random, Stage stage, double time, int lastPad, bool normalOnly = false)
        {
            int[] pads = Pads(stage.Number);
            int pad;
            do pad = pads[random.Next(pads.Length)]; while (pad == lastPad);
            double roll = random.NextDouble();
            CueKind kind = normalOnly ? CueKind.Normal : roll < GoldChance ? CueKind.Bonus :
                roll < GoldChance + FlowerChance[stage.Number - 1] ? CueKind.Forbidden : CueKind.Normal;
            int variant = kind == CueKind.Normal && stage.Number >= DisguiseFrom && random.NextDouble() < DisguiseChance ? 1 + random.Next(Disguises) : 0;
            // The mole stays up for a full second. A hit anywhere in that time counts; only the beat itself is Perfect.
            cues.Add(new BeatCue { Index = cues.Count, Time = time, Pad = pad, Kind = kind, Variant = variant,
                PerfectMs = stage.PerfectMs, GoodMs = ShowSeconds * 500 });
            return pad;
        }
    }
}
