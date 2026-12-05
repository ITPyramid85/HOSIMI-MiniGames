using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RhythmGame
{
    // Rhythm-game song list: one row per song, one button per difficulty with the best score.
    // Rows are cloned from a template at runtime from the config (default_config + imported Songs/index),
    // so a newly imported song shows up without rebuilding the scene. Hidden and example charts are skipped.
    public sealed class SongSelect : MonoBehaviour
    {
        public const int MaxRows = 6;
        private const int FullSizeRows = 4;   // up to this many rows keep the scene's size and spacing; more are shrunk to fit
        [SerializeField] private Button backButton;
        [SerializeField] private Text title, balance;
        [SerializeField] private RectTransform list, rowTemplate;
        [SerializeField] private float rowStep = 120;
        private readonly List<string> listed = new List<string>();
        private readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();
        private bool loading;

        public IList<string> ListedChartIds { get { return listed; } }
        public Button ButtonFor(string chartId) { Button b; return buttons.TryGetValue(chartId, out b) ? b : null; }

        // Songs in config order, each with its listed charts.
        public static List<List<ChartConfig>> Songs(GameConfig config)
        {
            var songs = new List<List<ChartConfig>>();
            var bySong = new Dictionary<string, List<ChartConfig>>();
            foreach (ChartConfig chart in config.charts)
            {
                if (chart.hidden || chart.isExample) continue;
                List<ChartConfig> charts;
                if (!bySong.TryGetValue(chart.songId, out charts)) { charts = new List<ChartConfig>(); bySong[chart.songId] = charts; songs.Add(charts); }
                charts.Add(chart);
            }
            foreach (var charts in songs) charts.Sort((a, b) => a.difficultyLevel.CompareTo(b.difficultyLevel));
            return songs;
        }

        private void Awake()
        {
            GameManager.EnsureInstance();
            backButton.onClick.AddListener(() => Load("MainMenu"));
            rowTemplate.gameObject.SetActive(false);
            Build();
            GetComponent<MenuTypography>().Apply();
        }

        private void Build()
        {
            RhythmGameData data = GameManager.Instance.Data;
            title.text = Strings.T("menu.rhythm_game");
            balance.text = Strings.T("menu.balance") + data.Player.coins.ToString("N0");
            backButton.GetComponentInChildren<Text>().text = Strings.T("games.back");
            List<List<ChartConfig>> songs = Songs(data.Config);
            int rows = Mathf.Min(songs.Count, MaxRows);
            // More songs than fit at full size: share the list's height between them and scale each row down.
            float top = rowTemplate.anchoredPosition.y + rowTemplate.sizeDelta.y / 2, bottom = -list.rect.height / 2;
            float step = rows > FullSizeRows ? (top - bottom) / rows : rowStep;
            float scale = rows > FullSizeRows ? Mathf.Min(1, (step - 8) / rowTemplate.sizeDelta.y) : 1;
            for (int row = 0; row < rows; row++)
            {
                List<ChartConfig> charts = songs[row];
                RectTransform item = Instantiate(rowTemplate, list);
                item.name = "Song_" + charts[0].songId;
                item.gameObject.SetActive(true);
                item.anchoredPosition = rows > FullSizeRows
                    ? new Vector2(rowTemplate.anchoredPosition.x, top - step * (row + .5f))
                    : rowTemplate.anchoredPosition - new Vector2(0, row * rowStep);
                item.localScale = new Vector3(scale, scale, 1);
                item.Find("Name").GetComponent<Text>().text = charts[0].songTitle;
                Button template = item.Find("Difficulty").GetComponent<Button>();
                template.gameObject.SetActive(false);
                RectTransform templateRect = (RectTransform)template.transform;
                for (int i = 0; i < charts.Count; i++)
                {
                    ChartConfig chart = charts[i];
                    Button button = Instantiate(template, item);
                    button.name = "Chart_" + chart.id;
                    button.gameObject.SetActive(true);
                    ((RectTransform)button.transform).anchoredPosition = templateRect.anchoredPosition + new Vector2(i * (templateRect.sizeDelta.x + 16), 0);
                    bool unlocked = data.IsChartUnlocked(chart.id);
                    ChartRecord record = data.Player.FindRecord(chart.id);
                    string best = !unlocked ? Strings.T("songs.locked") :
                        record == null ? Strings.T("songs.not_played") : Strings.T("songs.best") + record.bestScore.ToString("N0");
                    button.GetComponentInChildren<Text>().text = chart.difficulty.ToUpperInvariant() + "\n" + best;
                    button.interactable = unlocked;
                    string id = chart.id;
                    button.onClick.AddListener(() => Play(id));
                    listed.Add(chart.id);
                    buttons[chart.id] = button;
                }
            }
        }

        public void Play(string chartId)
        {
            if (loading) return;
            GameController.RequestedChartId = chartId;
            Load("Game");
        }

        private void Load(string scene)
        {
            if (loading) return;
            loading = true;
            SceneManager.LoadSceneAsync(scene);
        }
    }
}
