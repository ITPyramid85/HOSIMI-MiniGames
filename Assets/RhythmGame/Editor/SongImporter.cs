using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RhythmGame.Editor
{
    // Rhythm Game > Import Songs: every folder under Resources/RhythmGame/Songs with a song.json becomes
    // playable. For each chart entry the drum MIDI is turned into chart_<difficulty>.json in the same folder,
    // and all charts are listed in Songs/index.json (merged into the game config at start).
    // Headless: unity run <project> -- -executeMethod RhythmGame.Editor.SongImporter.ImportAll
    public static class SongImporter
    {
        public const string SongsDir = "Assets/RhythmGame/Resources/RhythmGame/Songs";
        public const string IndexPath = SongsDir + "/index.json";

        [MenuItem("Rhythm Game/Import Songs")]
        public static void ImportAll()
        {
            AssetDatabase.Refresh();
            var charts = new List<ChartConfig>();
            var problems = new List<string>();
            if (Directory.Exists(SongsDir))
            {
                foreach (string dir in Directory.GetDirectories(SongsDir))
                {
                    string folder = dir.Replace('\\', '/');
                    if (!File.Exists(folder + "/song.json")) continue;
                    try { charts.AddRange(ImportSong(folder)); }
                    catch (Exception e) { problems.Add(Path.GetFileName(folder) + ": " + e.Message); }
                }
            }
            Directory.CreateDirectory(SongsDir);
            File.WriteAllText(IndexPath, JsonUtility.ToJson(new SongIndex { charts = charts.ToArray() }, true));
            AssetDatabase.ImportAsset(IndexPath, ImportAssetOptions.ForceSynchronousImport);
            foreach (string problem in problems) Debug.LogError("Song import failed - " + problem);
            Debug.Log("SONGS_IMPORTED " + charts.Count + " charts, " + problems.Count + " problems");
        }

        private static List<ChartConfig> ImportSong(string folder)
        {
            string name = Path.GetFileName(folder);
            SongDefinition song = JsonUtility.FromJson<SongDefinition>(File.ReadAllText(folder + "/song.json"));
            if (song == null || string.IsNullOrEmpty(song.title)) throw new InvalidOperationException("song.json needs a title.");
            if (string.IsNullOrEmpty(song.id)) song.id = name;
            if (song.id != name) throw new InvalidOperationException("song.json id must match the folder name (" + name + ").");
            if (song.charts == null || song.charts.Length == 0) throw new InvalidOperationException("song.json lists no charts.");

            string audioPath = folder + "/" + song.audio;
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(audioPath);
            if (clip == null) throw new FileNotFoundException("Backing track not found or not audio: " + song.audio);
            string resourceBase = "RhythmGame/Songs/" + song.id + "/";

            var result = new List<ChartConfig>();
            foreach (SongChartDefinition entry in song.charts)
            {
                string difficulty = entry.difficulty.Trim();
                string key = difficulty.ToLowerInvariant();
                string chartId = song.id + "_" + key;
                byte[] midi = File.ReadAllBytes(folder + "/" + entry.midi);
                double bpm;
                List<MidiReader.Note> notes = MidiReader.Read(midi, out bpm);
                BeatmapData beatmap = SongChartMaker.Make(chartId, notes, bpm, song.offsetSeconds, clip.length,
                    entry.minGapSeconds, entry.maxTogether, entry.pedals);
                var config = new ChartConfig
                {
                    id = chartId, songId = song.id, songTitle = song.title, difficulty = difficulty,
                    difficultyLevel = Mathf.Clamp(entry.level, 1, 100), noteCount = beatmap.notes.Length,
                    audioResource = resourceBase + Path.GetFileNameWithoutExtension(song.audio),
                    chartResource = resourceBase + "chart_" + key, isExample = false,
                    requiredClearChartId = string.IsNullOrEmpty(entry.requires) ? "" : song.id + "_" + entry.requires.Trim().ToLowerInvariant()
                };
                beatmap.Compile(config);   // same checks the game runs; throws with the bad note's index
                string chartPath = folder + "/chart_" + key + ".json";
                File.WriteAllText(chartPath, JsonUtility.ToJson(beatmap, true));
                AssetDatabase.ImportAsset(chartPath, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("Song chart " + chartId + ": " + beatmap.notes.Length + " notes, " + beatmap.bpm + " BPM, " + clip.length.ToString("0.0") + " s");
                result.Add(config);
            }
            return result;
        }
    }
}
