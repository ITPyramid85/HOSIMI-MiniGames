using System;
using System.Collections.Generic;
using System.Text;

namespace RhythmGame
{
    // One song folder: Resources/RhythmGame/Songs/<id>/song.json next to the backing track and drum MIDI.
    // The editor importer (Rhythm Game > Import Songs) turns each chart entry into a beatmap and lists it in
    // Songs/index.json, which the game merges into its config at start.
    [Serializable]
    public sealed class SongDefinition
    {
        public string id;              // folder name; chart ids become <id>_<difficulty>
        public string title;
        public string audio;           // backing-track file name in the folder (no drums: the real drum makes the sound)
        public double offsetSeconds;   // added to every MIDI note time (when the audio has a lead-in the MIDI lacks)
        public SongChartDefinition[] charts;
    }

    [Serializable]
    public sealed class SongChartDefinition
    {
        public string difficulty = "Easy";
        public int level = 1;                // 1..100
        public string midi;                  // drum MIDI file name in the folder
        public double minGapSeconds = .25;   // notes closer than this to the previous kept note are dropped
        public int maxTogether = 2;          // most pads struck at the same moment (1 = one hand)
        public string requires = "";         // difficulty that must be cleared first, e.g. "Easy"
        public bool pedals;                  // true: kick (35/36) and hi-hat pedal (44) become pedal notes; false drops them
    }

    [Serializable]
    public sealed class SongIndex
    {
        public ChartConfig[] charts;
    }

    // Minimal Standard MIDI File reader: note-ons with their time in seconds, following tempo changes.
    public static class MidiReader
    {
        public struct Note
        {
            public double Time;
            public int Key, Velocity, Channel;
        }

        public static List<Note> Read(byte[] data, out double firstBpm)
        {
            int pos = 0;
            if (data == null || data.Length < 14 || Ascii(data, 0, 4) != "MThd") throw new FormatException("Not a MIDI file.");
            int headerLength = Be32(data, 4);
            int trackCount = Be16(data, 10);
            int division = Be16(data, 12);
            if ((division & 0x8000) != 0 || division <= 0) throw new FormatException("SMPTE time division is not supported.");
            pos = 8 + headerLength;

            var tempos = new List<KeyValuePair<long, int>>();   // tick -> microseconds per quarter
            var raw = new List<KeyValuePair<long, Note>>();
            for (int t = 0; t < trackCount && pos + 8 <= data.Length; t++)
            {
                if (Ascii(data, pos, 4) != "MTrk") throw new FormatException("Missing track chunk " + t);
                int length = Be32(data, pos + 4);
                int end = pos + 8 + length;
                if (end > data.Length) throw new FormatException("Truncated track " + t);
                int p = pos + 8;
                long tick = 0;
                int status = 0;
                while (p < end)
                {
                    tick += VarLen(data, ref p);
                    int b = data[p];
                    if (b == 0xFF)
                    {
                        int type = data[p + 1]; p += 2;
                        int len = VarLen(data, ref p);
                        if (type == 0x51 && len == 3) tempos.Add(new KeyValuePair<long, int>(tick, (data[p] << 16) | (data[p + 1] << 8) | data[p + 2]));
                        p += len;
                        continue;
                    }
                    if (b == 0xF0 || b == 0xF7) { p++; int len = VarLen(data, ref p); p += len; continue; }
                    if ((b & 0x80) != 0) { status = b; p++; }
                    else if (status == 0) throw new FormatException("Running status without a status byte.");
                    int kind = status & 0xF0, channel = status & 0x0F;
                    if (kind == 0xC0 || kind == 0xD0) { p += 1; continue; }
                    int a = data[p], v = data[p + 1];
                    p += 2;
                    if (kind == 0x90 && v > 0) raw.Add(new KeyValuePair<long, Note>(tick, new Note { Key = a, Velocity = v, Channel = channel }));
                }
                pos = end;
            }

            tempos.Sort((x, y) => x.Key.CompareTo(y.Key));
            if (tempos.Count == 0 || tempos[0].Key > 0) tempos.Insert(0, new KeyValuePair<long, int>(0, 500000));
            firstBpm = 60000000.0 / tempos[0].Value;
            raw.Sort((x, y) => x.Key.CompareTo(y.Key));
            var notes = new List<Note>(raw.Count);
            int segment = 0;
            double segmentSeconds = 0;
            foreach (var entry in raw)
            {
                while (segment + 1 < tempos.Count && tempos[segment + 1].Key <= entry.Key)
                {
                    segmentSeconds += (tempos[segment + 1].Key - tempos[segment].Key) * tempos[segment].Value / 1e6 / division;
                    segment++;
                }
                Note note = entry.Value;
                note.Time = segmentSeconds + (entry.Key - tempos[segment].Key) * tempos[segment].Value / 1e6 / division;
                notes.Add(note);
            }
            return notes;
        }

        private static string Ascii(byte[] d, int at, int n) { return at + n <= d.Length ? Encoding.ASCII.GetString(d, at, n) : ""; }
        private static int Be16(byte[] d, int at) { return (d[at] << 8) | d[at + 1]; }
        private static int Be32(byte[] d, int at) { return (d[at] << 24) | (d[at + 1] << 16) | (d[at + 2] << 8) | d[at + 3]; }
        private static int VarLen(byte[] d, ref int p)
        {
            int value = 0;
            for (int i = 0; i < 4; i++)
            {
                int b = d[p++];
                value = (value << 7) | (b & 0x7F);
                if ((b & 0x80) == 0) return value;
            }
            throw new FormatException("Bad variable-length number.");
        }
    }

    // Drum MIDI (General MIDI percussion) -> a beatmap for the 8 pads.
    public static class SongChartMaker
    {
        // Which pad keeps its note when several land together and only some can stay (snare and toms first).
        // Pedals (8, 9) are played by the feet, so they never count towards maxTogether.
        public static readonly int[] Priority = { 5, 7, 3, 4, 0, 2, 1, 6 };
        public const double Together = .02;   // notes this close count as struck together

        // GM drum note -> pad index (0-7), or -1 for notes the pads don't play (kick and hi-hat pedal are
        // pedals, which the games ignore; anything unknown is dropped).
        public static int PadFor(int key, bool pedals)
        {
            if (pedals && (key == 35 || key == 36)) return DrumKit.KickPedal;
            if (pedals && key == 44) return DrumKit.HiHatPedal;
            return PadFor(key);
        }

        public static int PadFor(int key)
        {
            switch (key)
            {
                case 49: case 57: case 55: case 52: return 0;   // crash (+ splash, china)
                case 51: case 59: case 53: return 1;            // ride, ride bell
                case 42: case 46: return 2;                     // hi-hat closed / open
                case 50: case 48: case 47: return 3;            // high / mid toms -> tom 1
                case 45: return 4;                              // low tom -> tom 2
                case 43: case 41: return 7;                     // floor toms -> tom 3
                case 38: case 40: case 39: return 5;            // snare, electric snare, clap
                case 37: return 6;                              // side stick -> rimshot pad
                default: return -1;                             // 35/36 kick, 44 pedal hi-hat, percussion
            }
        }

        public static BeatmapData Make(string chartId, IList<MidiReader.Note> notes, double bpm, double offsetSeconds,
            double duration, double minGapSeconds, int maxTogether, bool pedals = false)
        {
            if (maxTogether < 1 || maxTogether > PadInputJudge.MaxLitPads) throw new ArgumentOutOfRangeException("maxTogether");
            bool anyDrumChannel = false;
            foreach (var n in notes) if (n.Channel == 9 && PadFor(n.Key, pedals) >= 0) anyDrumChannel = true;

            var mapped = new List<KeyValuePair<double, int>>();
            foreach (var n in notes)
            {
                if (anyDrumChannel && n.Channel != 9) continue;
                int pad = PadFor(n.Key, pedals);
                double time = n.Time + offsetSeconds;
                if (pad < 0 || time < 0 || time + .5 > duration) continue;
                mapped.Add(new KeyValuePair<double, int>(time, pad));
            }
            mapped.Sort((a, b) => a.Key.CompareTo(b.Key));

            var kept = new List<BeatmapNote>();
            var lastOnPad = new double[BeatmapData.PadCount];
            for (int i = 0; i < lastOnPad.Length; i++) lastOnPad[i] = double.NegativeInfinity;
            double lastGroup = double.NegativeInfinity;
            for (int i = 0; i < mapped.Count;)
            {
                double groupTime = mapped[i].Key;
                var pads = new List<int>();
                int j = i;
                for (; j < mapped.Count && mapped[j].Key - groupTime <= Together; j++)
                    if (!pads.Contains(mapped[j].Value)) pads.Add(mapped[j].Value);
                i = j;
                if (groupTime - lastGroup < minGapSeconds - 1e-6) continue;
                pads.Sort((a, b) => Array.IndexOf(Priority, a).CompareTo(Array.IndexOf(Priority, b)));
                int added = 0, hands = 0;
                double time = Math.Round(groupTime, 3);
                foreach (int pad in pads)
                {
                    bool foot = DrumKit.IsPedal(pad);
                    if (!foot && hands >= maxTogether) continue;   // the hands are full; a pedal can still join
                    if (time - lastOnPad[pad] < .25) continue;   // beatmap rule: same pad at least 0.25 s apart
                    kept.Add(new BeatmapNote { kind = RhythmNoteKind.Tap, time = time, pad = pad });
                    lastOnPad[pad] = time;
                    added++;
                    if (!foot) hands++;
                }
                if (added > 0) lastGroup = groupTime;
            }
            if (kept.Count == 0) throw new InvalidOperationException("No playable drum notes in the MIDI for " + chartId);
            return new BeatmapData { chartId = chartId, bpm = Math.Round(bpm, 3), duration = Math.Round(duration, 3), travelSeconds = 2.5, notes = kept.ToArray() };
        }
    }
}
