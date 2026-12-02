using System;
using System.Collections.Generic;

namespace RhythmGame
{
    // Game 10. Thin walls are one S, medium walls one D, thick walls two or three C beats, a chest is Q.
    // The run is two and a half minutes. At 1:00 and again at 2:00 the next wall arrives a little sooner.
    // The water creeps one cell forward every four beats on its own, slower than a clean wall, so accurate
    // play stays ahead for the whole run. Each broken wall wins a cell back, a miss gives one away,
    // and a chest broken with the crash buys extra room. A miss also costs half a heart.
    public static class WallChart
    {
        public const double Bpm = 100;
        public const double BeatSeconds = 60.0 / Bpm;
        public const double CruiseGap = BeatSeconds * 2;
        public const double FirstCue = 2;
        // One continuous run. Each full minute the next wall comes a little sooner:
        // two beats in the first minute, one and three quarters in the second, one and a half after 2:00.
        public const double RunSeconds = 150;
        public const double HasteAt = 60, FasterAt = 120;
        public const double QuickGap = BeatSeconds * 1.75;
        public const double FastGap = BeatSeconds * 1.5;
        // Broken walls in a full run. The wave climbs this far, so it fills across the two and a half minutes.
        public const int ClimbMeters = 110;
        // Slow enough that a three-beat thick wall still breaks even, so only misses lose ground.
        public const double CreepSeconds = BeatSeconds * 4;
        public const int StartGap = 5;
        public const int TreasureAir = 3;
        public const int ThinPad = 3, MidPad = 4, ThickPad = 7, ChestPad = 0;
        // The on-screen DrumQ is hidden, but the crash pad (Q) still breaks chests.
        public static readonly int[] Pads = { ThinPad, MidPad, ThickPad, ChestPad };

        // Water creeps that have happened by this song time.
        public static int CreepsBy(double songTime)
        {
            if (songTime < FirstCue + CreepSeconds) return 0;
            return (int)Math.Floor((songTime - FirstCue) / CreepSeconds + 1e-9);
        }

        // How many of the other games need a recorded time before Wall Breaker opens.
        public static int TimesToOpen
        {
            get
            {
                int count = 0;
                MiniGamesMenu.Entry[] games = MiniGamesMenu.Games;
                for (int i = 0; i < games.Length; i++) if (games[i].Id != "wall") count++;
                return count;
            }
        }

        // Games that already have a longest time. A stage with no time does not count, and Wall Breaker does not count itself.
        public static int RecordedTimes(PlayerData player)
        {
            if (player == null || player.miniGames == null) return 0;
            int count = 0;
            MiniGamesMenu.Entry[] games = MiniGamesMenu.Games;
            for (int i = 0; i < games.Length; i++)
            {
                if (games[i].Id == "wall") continue;
                MiniGameRecord record = player.FindMiniGame(games[i].Id);
                if (record != null && record.bestSeconds > 0) count++;
            }
            return count;
        }

        public static bool Unlocked(PlayerData player) { return RecordedTimes(player) >= TimesToOpen; }

        // `at` is the time the previous wall's last hit landed.
        public static double WallGap(double at)
        {
            if (at >= FasterAt) return FastGap;
            return at >= HasteAt ? QuickGap : CruiseGap;
        }

        public static List<BeatCue> Generate(int seed)
        {
            var random = new Random(seed);
            var cues = new List<BeatCue>();
            double time = FirstCue;
            int serial = 0;
            while (time < RunSeconds - BeatSeconds)
            {
                int roll = random.Next(10);
                int pad = MidPad, need = 1;
                CueKind kind = CueKind.Normal;
                if (roll == 0 && serial >= 2) { pad = ChestPad; kind = CueKind.Bonus; }
                else if (roll < 4) pad = ThinPad;
                else if (roll < 8) pad = MidPad;
                else { pad = ThickPad; need = 2 + random.Next(2); }
                if (time + (need - 1) * BeatSeconds >= RunSeconds) break;
                serial++;
                int variant = serial * 10 + need;
                double last = time;
                for (int hit = 0; hit < need; hit++)
                {
                    last = time + hit * BeatSeconds;
                    Stage stage = StageTable.At(last);
                    cues.Add(new BeatCue
                    {
                        Index = cues.Count, Time = last, Pad = pad, Kind = kind, Variant = variant,
                        PerfectMs = stage.PerfectMs, GoodMs = stage.GoodMs
                    });
                }
                time = last + WallGap(last);
            }
            return cues;
        }

        // Meters advance only when a wall breaks. Gap is how many cells the water is behind the runner.
        public sealed class Flood
        {
            public int Meters { get; private set; }
            public int Gap { get; private set; }
            public Flood() { Gap = StartGap; }
            public bool Submerged { get { return Gap <= 0; } }

            public void Creep()
            {
                if (!Submerged) Gap--;
            }

            public void Resolve(bool broke, bool treasure)
            {
                if (Submerged) return;
                if (!broke) { Gap--; return; }
                Meters++;
                int room = treasure ? StartGap + TreasureAir : StartGap;
                if (Gap < room) Gap = Math.Min(room, Gap + (treasure ? 2 : 1));
            }
        }
    }
}
