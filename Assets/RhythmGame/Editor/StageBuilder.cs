using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace RhythmGame.Editor
{
    // Performance mode for the rhythm game: a stage picture behind everything, outlined text so the
    // left/right columns stay readable on it, an effects layer and the StageShow component.
    // Safe to run repeatedly. Headless: unity run <project> -- -executeMethod RhythmGame.Editor.StageBuilder.Apply
    // To swap in the AI stage art, replace Art/Stage/stage_default.png (16:9) and run this again.
    public static class StageBuilder
    {
        public const string StagePath = "Assets/RhythmGame/Art/Stage/stage_default.png";
        public const string RingPath = "Assets/RhythmGame/Art/Stage/fx_ring.png";
        public const string SparkPath = "Assets/RhythmGame/Art/Stage/fx_spark.png";
        public const string PadDir = "Assets/RhythmGame/Art/Stage/pads/";
        public const string FxDir = "Assets/RhythmGame/Art/Stage/fx/";   // Kenney particle pack (CC0), downscaled copies
        private const float Px = PixelTween.Pixel;

        [MenuItem("Rhythm Game/Apply Stage Show")]
        public static void Apply()
        {
            foreach (string path in new[] { StagePath, RingPath, SparkPath }) ImportSprite(path, true);
            foreach (string name in Fx) ImportSprite(FxDir + name + ".png", false);
            var scene = EditorSceneManager.OpenScene(GameSceneBuilder.ScenePath);
            GameController controller = Object.FindFirstObjectByType<GameController>();
            Transform root = controller.transform;
            Transform layout = root.Find("Layout");
            foreach (string name in new[] { "Stage", "StageDim", "StageEffects" })
            {
                Transform old = root.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            foreach (string name in new[] { "LeftPanel", "RightPanel" })
            {
                Transform old = layout.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            // Drum-pad skins (cymbals 1-3, drums 4-8). Run after PixelGameBuilder.Restyle, which frames the pads.
            for (int pad = 1; pad <= DrumKit.PadCount; pad++) ImportSprite(PadDir + "pad" + pad + ".png", true);
            ImportSprite(PadDir + "approach.png", true);
            ImportSprite(PadDir + "arrow.png", true);
            foreach (DrumPadView view in root.GetComponentsInChildren<DrumPadView>(true))
            {
                int number = int.Parse(view.name.Substring(3));
                if (number > DrumKit.PadCount) continue;   // pedals keep their own art (GameLayoutBuilder)
                Image body = view.transform.Find("Button").GetComponent<Image>();
                body.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PadDir + "pad" + number + ".png");
                body.type = Image.Type.Simple;
                body.rectTransform.sizeDelta = new Vector2(Px * 22, Px * 22);   // fits the 92-unit pad slot with a gap to its neighbours
                view.transform.Find("Border").gameObject.SetActive(false);
                foreach (Text text in view.GetComponentsInChildren<Text>(true)) text.color = Palette.Ink;
                // The shrinking ring was replaced by arrow lanes; remove it from older scenes.
                Transform oldRing = view.transform.Find("ApproachRing");
                if (oldRing != null) Object.DestroyImmediate(oldRing.gameObject);
                var serialized = new SerializedObject(view);
                serialized.FindProperty("skinned").boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            // A wider pad panel with the pads spread out, so arrows have room to travel inside it.
            WidenTrack(layout.Find("Track"));
            // Arrows that fly in along each pad's own direction.
            BuildArrowLanes(controller, layout.Find("Track"));
            RemoveNextStrip(layout.Find("Track"));

            // Stage picture right above the solid background; the grid is hidden while a stage is shown.
            Image stage = PixelMenuBuilder.Box("Stage", root, Color.white, AssetDatabase.LoadAssetAtPath<Sprite>(StagePath));
            PixelMenuBuilder.Stretch(stage.rectTransform);
            stage.raycastTarget = false;
            stage.transform.SetSiblingIndex(root.Find("Background").GetSiblingIndex() + 1);
            AspectRatioFitter fitter = stage.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 16f / 9f;
            Transform grid = root.Find("Grid");
            if (grid != null) grid.gameObject.SetActive(false);
            // A dark veil over the stage: the picture stays as atmosphere but no longer competes with the arrows.
            Image dim = PixelMenuBuilder.Box("StageDim", root, StageDim, AssetDatabase.LoadAssetAtPath<Sprite>(PixelMenuBuilder.SolidPath));
            dim.type = Image.Type.Simple; dim.raycastTarget = false;
            PixelMenuBuilder.Stretch(dim.rectTransform);
            dim.transform.SetSiblingIndex(stage.transform.GetSiblingIndex() + 1);

            // Text that sits straight on the stage (song, hints, score, combo, misses) gets a light outline
            // so it reads on both the dark curtains and the pale backdrop.
            foreach (Transform child in layout)
            {
                Text text = child.GetComponent<Text>();
                if (text == null) continue;
                Outline outline = child.GetComponent<Outline>();
                if (outline == null) outline = child.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(1, 1, 1, .9f);
                outline.effectDistance = new Vector2(Px * .5f, -Px * .5f);
            }

            // Effects layer above everything except the screen wipe, so the clear confetti falls over the result card.
            RectTransform effects = PixelMenuBuilder.Stretch(PixelMenuBuilder.Rect("StageEffects", root, Vector2.zero, Vector2.zero));
            Transform wipe = root.Find("Wipe");
            if (wipe != null) effects.SetSiblingIndex(wipe.GetSiblingIndex()); else effects.SetAsLastSibling();

            StageShow show = controller.GetComponent<StageShow>();
            if (show == null) show = controller.gameObject.AddComponent<StageShow>();
            Transform portrait = layout.Find("CharacterCard/Portrait");
            PixelMenuBuilder.Assign(show, "game", controller, "stage", stage.rectTransform, "effects", effects,
                "character", portrait, "combo", layout.Find("Combo").GetComponent<Text>(),
                "ring", AssetDatabase.LoadAssetAtPath<Sprite>(RingPath), "spark", AssetDatabase.LoadAssetAtPath<Sprite>(SparkPath),
                "solid", AssetDatabase.LoadAssetAtPath<Sprite>(PixelMenuBuilder.SolidPath),
                "softRing", Fx_("circle_02"), "shock", Fx_("circle_03"), "flash", Fx_("star_08"),
                "sparkle", Fx_("star_06"), "glow", Fx_("light_03"));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("STAGE_SHOW_READY");
        }

        private static readonly string[] Fx = { "circle_02", "circle_03", "star_06", "star_07", "star_08", "light_03", "magic_05", "symbol_02" };
        private static Sprite Fx_(string name) { return AssetDatabase.LoadAssetAtPath<Sprite>(FxDir + name + ".png"); }

        public const float TrackWidth = 560;
        public static readonly Color StageDim = new Color(.13f, .09f, .2f, .62f);
        // Pad centres in the widened panel (track units): rows of 2 / 3 / 3 like the real drum.
        public static readonly Vector2[] PadPositions =
        {
            new Vector2(-196, 148), new Vector2(196, 148),
            new Vector2(-124, 16), new Vector2(0, 16), new Vector2(124, 16),
            new Vector2(-196, -116), new Vector2(0, -116), new Vector2(196, -116)
        };

        private static void WidenTrack(Transform track)
        {
            RectTransform rect = (RectTransform)track;
            rect.sizeDelta = new Vector2(TrackWidth, rect.sizeDelta.y);
            // The panel used to clip its children, which hid the arrows until they were almost on the pad.
            // Arrows fly in from the screen edge, so nothing in the panel may be clipped.
            RectMask2D mask = track.GetComponent<RectMask2D>();
            if (mask != null) Object.DestroyImmediate(mask);
            for (int pad = 0; pad < PadPositions.Length; pad++)
                ((RectTransform)track.Find("Pad" + (pad + 1))).anchoredPosition = PadPositions[pad];
            foreach (string name in new[] { "InputHint", "Judgement", "Countdown" })
            {
                RectTransform text = (RectTransform)track.Find(name);
                if (text != null) text.sizeDelta = new Vector2(TrackWidth - Px * 8, text.sizeDelta.y);
            }
        }

        // Left and right column items, drawn after the arrows so arrows pass behind them.
        private static readonly string[] SideColumns = { "Brand", "Song", "CharacterCard", "CharacterAccent", "Character", "SkillStatus", "Hint",
            "PauseButton", "ScoreCaption", "Score", "Combo", "HealthCaption", "Health", "HealthBack", "HealthFill" };

        private static void BuildArrowLanes(GameController controller, Transform track)
        {
            Transform layout = track.parent;
            foreach (Transform parent in new[] { track, layout })
                foreach (string name in new[] { "LaneLines", "Arrows" })
                {
                    Transform old = parent.Find(name);
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                }
            const float distance = 300;   // initial lane length in the scene; ArrowLanes stretches each lane to the screen edge
            // Both layers sit in the layout at the panel's position, so they share the pads' coordinates.
            // Lines: at the very back, under the panel and the side columns, so they never cover anything.
            Vector2 at = ((RectTransform)track).anchoredPosition;
            RectTransform linesLayer = PixelMenuBuilder.Rect("LaneLines", layout, at, Vector2.zero);
            linesLayer.SetAsFirstSibling();
            // Arrows: over the panel (they must reach the pads) but under the side columns (character, score).
            RectTransform arrows = PixelMenuBuilder.Rect("Arrows", layout, at, Vector2.zero);
            arrows.SetSiblingIndex(track.GetSiblingIndex() + 1);
            foreach (string name in SideColumns)
            {
                Transform item = layout.Find(name);
                if (item != null) item.SetAsLastSibling();
            }
            Sprite solid = AssetDatabase.LoadAssetAtPath<Sprite>(PixelMenuBuilder.SolidPath);
            // Pads 1-8, plus the pedals when GameLayoutBuilder has added them.
            int count = track.Find("Pad" + BeatmapData.PadCount) != null ? BeatmapData.PadCount : DrumKit.PadCount;
            var pads = new RectTransform[count];
            var lines = new Image[count];
            for (int pad = 0; pad < pads.Length; pad++)
            {
                pads[pad] = (RectTransform)track.Find("Pad" + (pad + 1));
                Vector2 dir = ArrowLanes.Directions[pad];
                Image line = PixelMenuBuilder.Box("Lane" + (pad + 1), linesLayer, ArrowLanes.PadColors[pad], solid);
                line.type = Image.Type.Simple; line.raycastTarget = false;
                // A Px-thick bar from the pad centre out to the lane start.
                Place(line.rectTransform, pads[pad].anchoredPosition + dir * distance / 2, new Vector2(distance, Px * 2));
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                lines[pad] = line;
            }
            ArrowLanes lanes = arrows.gameObject.AddComponent<ArrowLanes>();
            var serialized = new SerializedObject(lanes);
            serialized.FindProperty("game").objectReferenceValue = controller;
            serialized.FindProperty("layer").objectReferenceValue = arrows;
            serialized.FindProperty("arrow").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(PadDir + "arrow.png");
            serialized.FindProperty("size").floatValue = Px * 12;
            SerializedProperty padArray = serialized.FindProperty("pads"), lineArray = serialized.FindProperty("lines");
            padArray.arraySize = lineArray.arraySize = count;
            for (int pad = 0; pad < pads.Length; pad++)
            {
                padArray.GetArrayElementAtIndex(pad).objectReferenceValue = pads[pad];
                lineArray.GetArrayElementAtIndex(pad).objectReferenceValue = lines[pad];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // The NEXT preview strip was dropped (the arrows are enough); clear it from older scenes and put
        // the hint line back just under the bottom pad row.
        private static void RemoveNextStrip(Transform track)
        {
            Transform old = track.Find("NextStrip");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            RectTransform bottomPad = (RectTransform)track.Find("Pad7");
            RectTransform hint = (RectTransform)track.Find("InputHint");
            if (hint != null) hint.anchoredPosition = new Vector2(hint.anchoredPosition.x, bottomPad.anchoredPosition.y - bottomPad.sizeDelta.y / 2 - 40);
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size;
        }

        private static Text Label(string name, Transform parent, string value, Vector2 position, Vector2 size, int fontSize, Color color, Font font)
        {
            Text text = PixelMenuBuilder.Rect(name, parent, Vector2.zero, Vector2.zero).gameObject.AddComponent<Text>();
            Place(text.rectTransform, position, size);
            text.text = value; text.font = font; text.fontSize = fontSize; text.color = color;
            text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow; text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void ImportSprite(string path, bool pixel)
        {
            if (!File.Exists(path)) throw new FileNotFoundException(path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = pixel ? FilterMode.Point : FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }
    }
}
