using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RhythmGame.Editor
{
    // Generates the rhythm-game song list scene (same look as the mini-game list). The rows themselves are
    // cloned at runtime from one template, so new songs need only Import Songs, not a rebuild.
    // Headless: unity run <project> -- -executeMethod RhythmGame.Editor.SongSelectBuilder.Build
    public static class SongSelectBuilder
    {
        public const string ScenePath = "Assets/Scenes/SongSelect.unity";

        [MenuItem("Rhythm Game/Build Song Select")]
        public static void Build()
        {
            Sprite frame = PixelMenuBuilder.CreateArt();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Palette.Background;
            camera.transform.position = new Vector3(0, 0, -10);
            var canvasObject = new GameObject("SongSelectCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(MenuTypography));
            canvasObject.layer = 5;
            PixelMenuBuilder.Assign(canvasObject.GetComponent<MenuTypography>(), "fontOverride",
                AssetDatabase.LoadAssetAtPath<Font>("Assets/TTF/MonoBit_CN_16px.ttf"));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Transform root = canvasObject.transform;
            PixelMenuBuilder.Stretch(PixelMenuBuilder.Box("Background", root, Palette.Background, null).rectTransform).GetComponent<Image>().raycastTarget = false;
            PixelMenuBuilder.Raw("Grid", root, AssetDatabase.LoadAssetAtPath<Texture2D>(PixelMenuBuilder.GridPath), new Rect(0, 0, 1280 / 64f, 720 / 64f));

            Button back = PixelMenuBuilder.PixelButton("BackButton", root, frame, "返回", new Vector2(-520, 296), new Vector2(176, 64), Palette.Well, Palette.Ink, 24);
            Text title = PixelMenuBuilder.Label("Title", root, "", new Vector2(-176, 296), new Vector2(448, 56), 40, Palette.Ink, TextAnchor.MiddleLeft);
            Image pill = PixelMenuBuilder.Box("Balance", root, Palette.Lift(Palette.Orange), frame);
            PixelMenuBuilder.Place(pill.rectTransform, new Vector2(436, 296), new Vector2(328, 56));
            pill.raycastTarget = false;
            Text balance = PixelMenuBuilder.Label("BalanceText", pill.transform, "", Vector2.zero, new Vector2(304, 48), 24, Palette.Ink, TextAnchor.MiddleCenter);

            RectTransform list = PixelMenuBuilder.Rect("List", root, Vector2.zero, new Vector2(1104, 520));
            // Row template: a framed panel with the song name on the left and one difficulty button.
            Image row = PixelMenuBuilder.Box("RowTemplate", list, Palette.Panel, frame);
            PixelMenuBuilder.Place(row.rectTransform, new Vector2(0, 168), new Vector2(1104, 104));
            row.raycastTarget = false;
            PixelMenuBuilder.Label("Name", row.transform, "", new Vector2(-304, 0), new Vector2(464, 64), 32, Palette.Ink, TextAnchor.MiddleLeft);
            Button difficulty = PixelMenuBuilder.PixelButton("Difficulty", row.transform, frame, "", new Vector2(64, 0), new Vector2(176, 80),
                Palette.Sky, Palette.Ink, 16);

            SongSelect select = canvasObject.AddComponent<SongSelect>();
            PixelMenuBuilder.Assign(select, "backButton", back, "title", title, "balance", balance, "list", list, "rowTemplate", row.rectTransform);
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath)) scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("SONG_SELECT_READY");
        }
    }
}
