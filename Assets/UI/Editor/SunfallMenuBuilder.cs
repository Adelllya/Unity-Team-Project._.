using System.Collections.Generic;
using System.IO;
using SunfallHaven.Presentation;
using SunfallHaven.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace SunfallHaven.EditorTools
{
    /// <summary>
    /// One-click builder for the complete Sunfall Haven main menu.
    /// Menu: Tools > Sunfall Haven > Build Main Menu (run it inside the menu scene, e.g. UI_Work).
    /// Generates rounded/gradient sprites + a drop-shadow text material, builds the whole
    /// Canvas hierarchy, wires every reference and saves a prefab to Assets/Prefabs/UI.
    /// </summary>
    public static class SunfallMenuBuilder
    {
        private const string RootName = "SunfallMainMenu";
        private const string PrefabPath = "Assets/Prefabs/UI/SunfallMainMenu.prefab";
        private const string ArtFolder = "Assets/UI/Art";
        private const string FontFolder = "Assets/UI/Fonts";
        private const string FirstGameplayScene = "Assets/Scenes/Beach.unity";

        // ── Palette ────────────────────────────────────────────────
        private static readonly Color Coral = Hex("#E0533D");
        private static readonly Color Amber = Hex("#E8992C");
        private static readonly Color Gold = Hex("#FFD166");
        private static readonly Color Twilight = Hex("#22102E");
        private static readonly Color TwilightPanel = Hex("#2A1633", 0.85f);
        private static readonly Color Cream = Hex("#FFF1D6");
        private static readonly Color LagoonDeep = Hex("#17809A");
        private static readonly Color Lagoon = Hex("#2EC4B6");

        private enum ButtonStyle { Primary, Secondary, Lagoon, Ghost }

        private static Sprite rounded, gradient, softCircle, knob, checkmark, dropdownArrow, uiMask, inputField, background;
        private static TMP_FontAsset font;
        private static Material shadowMaterial;

        [MenuItem("Tools/Sunfall Haven/Build Main Menu", priority = 0)]
        public static void Build()
        {
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("TextMeshPro needed",
                    "Import TMP essentials first:\nWindow > TextMeshPro > Import TMP Essential Resources", "OK");
                return;
            }

            GameObject existing = GameObject.Find(RootName);
            if (existing != null)
            {
                if (!EditorUtility.DisplayDialog("Rebuild main menu?",
                        $"'{RootName}' already exists in this scene. Replace it?", "Rebuild", "Cancel")) return;
                Undo.DestroyObjectImmediate(existing);
            }

            LoadResources();
            EnsureEventSystem();

            // ── Canvas ─────────────────────────────────────────────
            var root = new GameObject(RootName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.layer = LayerMask.NameToLayer("UI");
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var controller = root.AddComponent<MainMenuController>();

            // Left-side readability gradient (keeps the right side open for the 3D scene)
            Image vignette = CreateImage("LeftVignette", root.transform, gradient, Hex("#22102E", 0.9f));
            vignette.type = Image.Type.Simple;
            SetAnchors(vignette.rectTransform, new Vector2(0f, 0f), new Vector2(0.62f, 1f));

            // ── Screens ────────────────────────────────────────────
            MainRefs main = BuildMainPanel(root.transform);
            SettingsRefs settings = BuildSettingsPanel(root.transform);
            CreditsRefs credits = BuildCreditsPanel(root.transform);
            ModalRefs modal = BuildModal(root.transform);

            // ── Audio ──────────────────────────────────────────────
            var sound = new GameObject("UISound", typeof(AudioSource), typeof(UISoundPlayer));
            sound.transform.SetParent(root.transform, false);
            sound.GetComponent<AudioSource>().playOnAwake = false;

            // ── Wiring ─────────────────────────────────────────────
            Set(controller, "mainPanel", main.transition);
            Set(controller, "settingsPanel", settings.transition);
            Set(controller, "settingsView", settings.view);
            Set(controller, "creditsPanel", credits.transition);
            Set(controller, "confirmationModal", modal.modal);
            Set(controller, "continueButton", main.continueButton);
            Set(controller, "continueBadge", main.continueBadge);
            Set(controller, "newGameButton", main.newGameButton);
            Set(controller, "playButton", main.playButton);
            Set(controller, "settingsButton", main.settingsButton);
            Set(controller, "creditsButton", main.creditsButton);
            Set(controller, "quitButton", main.quitButton);
            Set(controller, "settingsBackButton", settings.backButton);
            Set(controller, "creditsCloseButton", credits.closeButton);

            Undo.RegisterCreatedObjectUndo(root, "Build Sunfall Main Menu");

            SetupCamera();
            SavePrefab(root);
            EnsureScenesInBuild();

            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            Debug.Log($"[Sunfall] Main menu built and saved to {PrefabPath}. Press Cmd/Ctrl+S to save the scene, then Play.");
        }

        [MenuItem("Tools/Sunfall Haven/Debug/Create Test Save (Jungle, 2 relics)")]
        private static void CreateTestSave()
        {
            Core.SaveSystemManager.SaveProgress(Core.Biome.Jungle, Core.KeyItem.Machete | Core.KeyItem.Flint, "Jungle_Work");
            Debug.Log("[Sunfall] Test save created → menu will show CONTINUE / NEW GAME.");
        }

        [MenuItem("Tools/Sunfall Haven/Debug/Delete Save")]
        private static void DeleteSave()
        {
            Core.SaveSystemManager.DeleteSave();
            Debug.Log("[Sunfall] Save deleted → menu will show PLAY.");
        }

        // ════════════════════════════════════════════════════════════
        #region Screens

        private struct MainRefs
        {
            public UIPanelTransition transition;
            public Button continueButton, newGameButton, playButton, settingsButton, creditsButton, quitButton;
            public TMP_Text continueBadge;
        }

        private static MainRefs BuildMainPanel(Transform parent)
        {
            var refs = new MainRefs();

            RectTransform panel = CreateRect("MainPanel", parent);
            panel.anchorMin = new Vector2(0f, 0f);
            panel.anchorMax = new Vector2(0f, 1f);
            panel.pivot = new Vector2(0f, 0.5f);
            panel.sizeDelta = new Vector2(560f, 0f);
            panel.anchoredPosition = new Vector2(130f, 0f);
            refs.transition = AddTransition(panel, new Vector2(-70f, 0f), 1f, false);

            // Title
            RectTransform titleGroup = CreateRect("TitleGroup", panel);
            titleGroup.anchorMin = titleGroup.anchorMax = new Vector2(0f, 1f);
            titleGroup.pivot = new Vector2(0.5f, 0.5f);
            titleGroup.sizeDelta = new Vector2(560f, 260f);
            titleGroup.anchoredPosition = new Vector2(280f, -235f);
            titleGroup.gameObject.AddComponent<UIFloatingTitle>();

            Image sun = CreateImage("SunGlow", titleGroup, softCircle, Hex("#E8992C", 0.55f));
            sun.type = Image.Type.Simple;
            SetCentered(sun.rectTransform, new Vector2(150f, 40f), new Vector2(300f, 300f));

            TextMeshProUGUI title = CreateText("Title", titleGroup,
                "<color=#FFD166>SUNFALL</color>\n<color=#FFF1D6>HAVEN</color>", 112f, Cream, TextAlignmentOptions.BottomLeft, true, true);
            title.lineSpacing = -28f;
            title.characterSpacing = 6f;
            SetAnchors(title.rectTransform, new Vector2(0f, 0.25f), Vector2.one);

            Image divider = CreateImage("Divider", titleGroup, rounded, Coral, false, 4f);
            divider.rectTransform.anchorMin = divider.rectTransform.anchorMax = new Vector2(0f, 0.2f);
            divider.rectTransform.pivot = new Vector2(0f, 0.5f);
            divider.rectTransform.sizeDelta = new Vector2(140f, 8f);
            divider.rectTransform.anchoredPosition = new Vector2(6f, 0f);

            TextMeshProUGUI tagline = CreateText("Tagline", titleGroup, "A forgotten island awaits...", 28f, Hex("#FFF1D6", 0.8f),
                TextAlignmentOptions.TopLeft, false, true);
            tagline.fontStyle = FontStyles.Italic;
            SetAnchors(tagline.rectTransform, Vector2.zero, new Vector2(1f, 0.15f), 8f, 0f, 0f, 0f);

            // Buttons
            RectTransform stack = CreateRect("ButtonStack", panel);
            stack.anchorMin = stack.anchorMax = new Vector2(0f, 1f);
            stack.pivot = new Vector2(0f, 1f);
            stack.sizeDelta = new Vector2(440f, 580f);
            stack.anchoredPosition = new Vector2(0f, -410f);
            var layout = stack.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            refs.continueButton = CreateButton("ContinueButton", stack, "CONTINUE", ButtonStyle.Primary, 108f, 40f, out TextMeshProUGUI continueLabel);
            SetAnchors(continueLabel.rectTransform, new Vector2(0f, 0.38f), Vector2.one, 0f, 0f, 0f, 2f);
            continueLabel.alignment = TextAlignmentOptions.Bottom;
            refs.continueBadge = CreateText("SaveBadge", refs.continueButton.transform, "Whispering Jungle  ·  2/3 relics", 21f,
                Hex("#FFF1D6", 0.9f), TextAlignmentOptions.Top);
            SetAnchors(refs.continueBadge.rectTransform, Vector2.zero, new Vector2(1f, 0.38f), 12f, 4f, 12f, 0f);

            refs.newGameButton = CreateButton("NewGameButton", stack, "NEW GAME", ButtonStyle.Secondary, 76f, 30f, out _);
            refs.playButton = CreateButton("PlayButton", stack, "PLAY", ButtonStyle.Primary, 100f, 44f, out _);
            refs.settingsButton = CreateButton("SettingsButton", stack, "SETTINGS", ButtonStyle.Lagoon, 76f, 30f, out _);
            refs.creditsButton = CreateButton("CreditsButton", stack, "CREDITS", ButtonStyle.Secondary, 76f, 30f, out _);
            refs.quitButton = CreateButton("QuitButton", stack, "QUIT", ButtonStyle.Ghost, 68f, 28f, out _);

            refs.transition.FirstSelected = refs.playButton.gameObject;

            TextMeshProUGUI footer = CreateText("Footer", panel, "v0.1  ·  Pokedex Lab  ·  Esc to go back", 18f,
                Hex("#FFF1D6", 0.5f), TextAlignmentOptions.BottomLeft);
            footer.rectTransform.anchorMin = footer.rectTransform.anchorMax = new Vector2(0f, 0f);
            footer.rectTransform.pivot = new Vector2(0f, 0f);
            footer.rectTransform.sizeDelta = new Vector2(560f, 30f);
            footer.rectTransform.anchoredPosition = new Vector2(4f, 44f);

            return refs;
        }

        private struct SettingsRefs
        {
            public UIPanelTransition transition;
            public SettingsPanelView view;
            public Button backButton;
        }

        private static SettingsRefs BuildSettingsPanel(Transform parent)
        {
            var refs = new SettingsRefs();

            RectTransform panel = CreatePanelFrame("SettingsPanel", parent, new Vector2(920f, 860f));
            refs.transition = AddTransition(panel, new Vector2(70f, 0f), 1f, false);
            refs.view = panel.gameObject.AddComponent<SettingsPanelView>();

            CreateHeader(panel, "SETTINGS");

            // Tabs
            RectTransform tabBar = CreateRect("TabBar", panel);
            tabBar.anchorMin = new Vector2(0f, 1f);
            tabBar.anchorMax = new Vector2(1f, 1f);
            tabBar.pivot = new Vector2(0.5f, 1f);
            tabBar.offsetMin = new Vector2(56f, -214f);
            tabBar.offsetMax = new Vector2(-56f, -150f);
            var tabLayout = tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabLayout.spacing = 12f;
            tabLayout.childControlWidth = tabLayout.childControlHeight = true;
            tabLayout.childForceExpandWidth = tabLayout.childForceExpandHeight = true;

            string[] tabNames = { "AUDIO", "GRAPHICS", "CONTROLS" };
            var tabButtons = new Button[tabNames.Length];
            for (int i = 0; i < tabNames.Length; i++)
            {
                tabButtons[i] = CreateButton(tabNames[i] + "Tab", tabBar, tabNames[i], ButtonStyle.Secondary, 64f, 26f, out _);
                SetFloat(tabButtons[i].GetComponent<UIButtonJuice>(), "hoverScale", 1.04f);
            }

            // Pages
            RectTransform pages = CreateRect("Pages", panel);
            SetAnchors(pages, Vector2.zero, Vector2.one, 56f, 236f, 56f, 140f);

            // Audio page
            RectTransform audioPage = CreatePage("AudioPage", pages);
            CreateSliderRow(audioPage, "Master Volume", out Slider master, out TMP_Text masterValue);
            CreateSliderRow(audioPage, "Music", out Slider music, out TMP_Text musicValue);
            CreateSliderRow(audioPage, "Sound Effects", out Slider sfx, out TMP_Text sfxValue);

            // Graphics page
            RectTransform graphicsPage = CreatePage("GraphicsPage", pages);
            TMP_Dropdown quality = CreateDropdownRow(graphicsPage, "Quality", out _);
            TMP_Dropdown resolution = CreateDropdownRow(graphicsPage, "Resolution", out RectTransform resolutionRow);
            Toggle fullscreen = CreateToggleRow(graphicsPage, "Fullscreen", out RectTransform fullscreenRow);

            // Controls page
            RectTransform controlsPage = CreatePage("ControlsPage", pages);
            CreateSliderRow(controlsPage, "Camera Sensitivity", out Slider sensitivity, out TMP_Text sensitivityValue);
            CreateKeyGuide(controlsPage);

            // Footer
            Button reset = CreateButton("ResetButton", panel, "RESET DEFAULTS", ButtonStyle.Ghost, 66f, 24f, out _);
            PlaceBottom(reset, new Vector2(0f, 0f), new Vector2(56f, 48f), new Vector2(300f, 66f));
            refs.backButton = CreateButton("BackButton", panel, "BACK", ButtonStyle.Primary, 72f, 32f, out _);
            PlaceBottom(refs.backButton, new Vector2(1f, 0f), new Vector2(-56f, 46f), new Vector2(260f, 72f));
            refs.transition.FirstSelected = refs.backButton.gameObject;

            // Wiring
            var so = new SerializedObject(refs.view);
            SerializedProperty tabs = so.FindProperty("tabs");
            GameObject[] pageObjects = { audioPage.gameObject, graphicsPage.gameObject, controlsPage.gameObject };
            tabs.arraySize = tabButtons.Length;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                SerializedProperty element = tabs.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("button").objectReferenceValue = tabButtons[i];
                element.FindPropertyRelative("page").objectReferenceValue = pageObjects[i];
            }

            SerializedProperty desktopRows = so.FindProperty("desktopOnlyRows");
            desktopRows.arraySize = 2;
            desktopRows.GetArrayElementAtIndex(0).objectReferenceValue = resolutionRow.gameObject;
            desktopRows.GetArrayElementAtIndex(1).objectReferenceValue = fullscreenRow.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();

            Set(refs.view, "masterSlider", master);
            Set(refs.view, "masterValue", masterValue);
            Set(refs.view, "musicSlider", music);
            Set(refs.view, "musicValue", musicValue);
            Set(refs.view, "sfxSlider", sfx);
            Set(refs.view, "sfxValue", sfxValue);
            Set(refs.view, "qualityDropdown", quality);
            Set(refs.view, "resolutionDropdown", resolution);
            Set(refs.view, "fullscreenToggle", fullscreen);
            Set(refs.view, "sensitivitySlider", sensitivity);
            Set(refs.view, "sensitivityValue", sensitivityValue);
            Set(refs.view, "resetButton", reset);

            graphicsPage.gameObject.SetActive(false);
            controlsPage.gameObject.SetActive(false);
            return refs;
        }

        private struct CreditsRefs
        {
            public UIPanelTransition transition;
            public Button closeButton;
        }

        private static CreditsRefs BuildCreditsPanel(Transform parent)
        {
            var refs = new CreditsRefs();
            RectTransform panel = CreatePanelFrame("CreditsPanel", parent, new Vector2(660f, 760f));
            refs.transition = AddTransition(panel, new Vector2(70f, 0f), 1f, false);

            CreateHeader(panel, "CREDITS");

            TextMeshProUGUI by = CreateText("MadeBy", panel, "a game by", 24f, Hex("#FFF1D6", 0.7f), TextAlignmentOptions.TopLeft);
            SetTop(by.rectTransform, 160f, 34f);
            TextMeshProUGUI team = CreateText("TeamName", panel, "POKEDEX LAB", 54f, Lagoon, TextAlignmentOptions.TopLeft, true, true);
            team.characterSpacing = 4f;
            SetTop(team.rectTransform, 192f, 70f);

            RectTransform list = CreateRect("Members", panel);
            SetAnchors(list, Vector2.zero, Vector2.one, 56f, 290f, 56f, 140f);
            var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 14f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            // TODO(team): double-check the role of each member.
            CreateMemberCard(list, "ADELIYA", "Player 1  ·  Programmer", Hex("#FF7A59"));
            CreateMemberCard(list, "ADEMAI", "Player 2  ·  Level Designer", Lagoon);
            CreateMemberCard(list, "NURASYL", "Player 3  ·  UI/UX Designer", Gold);

            refs.closeButton = CreateButton("CloseButton", panel, "CLOSE", ButtonStyle.Primary, 72f, 32f, out _);
            PlaceBottom(refs.closeButton, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(260f, 72f));
            refs.transition.FirstSelected = refs.closeButton.gameObject;
            return refs;
        }

        private struct ModalRefs
        {
            public ConfirmationModal modal;
        }

        private static ModalRefs BuildModal(Transform parent)
        {
            RectTransform root = CreateRect("ConfirmModal", parent);
            SetAnchors(root, Vector2.zero, Vector2.one);

            Image dimmer = CreateImage("Dimmer", root, null, new Color(0.05f, 0.02f, 0.08f, 0.7f), true);
            SetAnchors(dimmer.rectTransform, Vector2.zero, Vector2.one);

            Image dialog = CreateImage("Dialog", root, rounded, Hex("#2A1633", 0.97f), true);
            SetCentered(dialog.rectTransform, Vector2.zero, new Vector2(780f, 420f));
            AddOutline(dialog.gameObject, Hex("#FFF1D6", 0.5f), 3f);

            Image accent = CreateImage("Accent", dialog.transform, rounded, Coral, false, 4f);
            accent.rectTransform.anchorMin = accent.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            accent.rectTransform.sizeDelta = new Vector2(120f, 8f);
            accent.rectTransform.anchoredPosition = new Vector2(0f, -28f);

            TextMeshProUGUI title = CreateText("Title", dialog.transform, "Start a New Adventure?", 42f, Gold, TextAlignmentOptions.Center, true, true);
            SetTop(title.rectTransform, 50f, 64f, 40f);

            TextMeshProUGUI message = CreateText("Message", dialog.transform, "Your current journey will be lost.", 26f,
                Hex("#FFF1D6", 0.9f), TextAlignmentOptions.Top);
            message.textWrappingMode = TextWrappingModes.Normal;
            SetAnchors(message.rectTransform, Vector2.zero, Vector2.one, 56f, 128f, 56f, 120f);

            Button cancel = CreateButton("CancelButton", dialog.transform, "Cancel", ButtonStyle.Secondary, 72f, 28f, out TextMeshProUGUI cancelLabel);
            PlaceBottom(cancel, new Vector2(0.5f, 0f), new Vector2(-150f, 36f), new Vector2(270f, 72f));
            Button confirm = CreateButton("ConfirmButton", dialog.transform, "Start Fresh", ButtonStyle.Primary, 72f, 28f, out TextMeshProUGUI confirmLabel);
            PlaceBottom(confirm, new Vector2(0.5f, 0f), new Vector2(150f, 36f), new Vector2(270f, 72f));

            UIPanelTransition transition = AddTransition(root, new Vector2(0f, -40f), 0.9f, true);
            Set(transition, "motionTarget", dialog.rectTransform);

            var modal = root.gameObject.AddComponent<ConfirmationModal>();
            Set(modal, "titleText", title);
            Set(modal, "messageText", message);
            Set(modal, "confirmButton", confirm);
            Set(modal, "confirmLabel", confirmLabel);
            Set(modal, "cancelButton", cancel);
            Set(modal, "cancelLabel", cancelLabel);

            return new ModalRefs { modal = modal };
        }

        #endregion

        // ════════════════════════════════════════════════════════════
        #region Widgets

        private static Button CreateButton(string name, Transform parent, string label, ButtonStyle style, float height, float fontSize, out TextMeshProUGUI labelText)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.sizeDelta = new Vector2(420f, height);
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = height;

            Color fill, text = Cream;
            switch (style)
            {
                case ButtonStyle.Primary: fill = Coral; break;
                case ButtonStyle.Lagoon: fill = LagoonDeep; break;
                case ButtonStyle.Ghost: fill = Hex("#22102E", 0.55f); text = Hex("#FFF1D6", 0.85f); break;
                default: fill = TwilightPanel; break;
            }

            var bg = rect.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = Image.Type.Sliced;
            bg.color = fill;

            // Chunky drop shadow = tactile, toy-like buttons
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Hex("#22102E", 0.75f);
            shadow.effectDistance = new Vector2(0f, -6f);
            if (style != ButtonStyle.Primary) AddOutline(rect.gameObject, Hex("#FFF1D6", 0.28f), 2f);

            Image glow = CreateImage("Glow", rect, rounded, new Color(Gold.r, Gold.g, Gold.b, 0f));

            SetAnchors(glow.rectTransform, Vector2.zero, Vector2.one);

            labelText = CreateText("Label", rect, label, fontSize, text, TextAlignmentOptions.Center, true, true);
            labelText.characterSpacing = 3f;
            SetAnchors(labelText.rectTransform, Vector2.zero, Vector2.one, 12f, 0f, 12f, 0f);

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.97f, 0.92f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.85f, 0.8f, 0.78f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var juice = rect.gameObject.AddComponent<UIButtonJuice>();
            Set(juice, "glow", glow);
            return button;
        }

        private static RectTransform CreatePanelFrame(string name, Transform parent, Vector2 size)
        {
            Image frame = CreateImage(name, parent, rounded, TwilightPanel, true);
            RectTransform rect = frame.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(130f, 0f);
            AddOutline(frame.gameObject, Hex("#FFF1D6", 0.45f), 3f);
            var shadow = frame.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -12f);
            return rect;
        }

        private static void CreateHeader(RectTransform panel, string text)
        {
            TextMeshProUGUI header = CreateText("Header", panel, text, 58f, Gold, TextAlignmentOptions.BottomLeft, true, true);
            header.characterSpacing = 6f;
            SetTop(header.rectTransform, 40f, 80f);

            Image bar = CreateImage("HeaderAccent", panel, rounded, Coral, false, 4f);
            bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = new Vector2(0f, 1f);
            bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            bar.rectTransform.sizeDelta = new Vector2(120f, 8f);
            bar.rectTransform.anchoredPosition = new Vector2(58f, -132f);
        }

        private static RectTransform CreatePage(string name, Transform parent)
        {
            RectTransform page = CreateRect(name, parent);
            SetAnchors(page, Vector2.zero, Vector2.one);
            var layout = page.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 14f;
            layout.padding = new RectOffset(0, 0, 6, 0);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return page;
        }

        private static RectTransform CreateRow(Transform parent, string label, float height = 78f)
        {
            Image bg = CreateImage(label.Replace(" ", "") + "Row", parent, rounded, Hex("#22102E", 0.6f), false, 1.5f);
            var element = bg.gameObject.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = height;

            TextMeshProUGUI text = CreateText("Label", bg.transform, label, 28f, Cream, TextAlignmentOptions.MidlineLeft);
            SetAnchors(text.rectTransform, Vector2.zero, new Vector2(0.36f, 1f), 26f, 0f, 0f, 0f);
            return bg.rectTransform;
        }

        private static void CreateSliderRow(Transform parent, string label, out Slider slider, out TMP_Text value)
        {
            RectTransform row = CreateRow(parent, label);

            GameObject go = DefaultControls.CreateSlider(UiResources());
            go.name = "Slider";
            go.transform.SetParent(row, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0.37f, 0.5f);
            rect.anchorMax = new Vector2(0.84f, 0.5f);
            rect.sizeDelta = new Vector2(0f, 18f);
            rect.anchoredPosition = Vector2.zero;

            StyleImage(go.transform.Find("Background"), rounded, Twilight, 3f);
            StyleImage(go.transform.Find("Fill Area/Fill"), rounded, Amber, 3f);
            Transform handle = go.transform.Find("Handle Slide Area/Handle");
            StyleImage(handle, knob, Cream, 1f);
            if (handle != null) ((RectTransform)handle).sizeDelta = new Vector2(36f, 18f);

            slider = go.GetComponent<Slider>();
            ColorBlock colors = slider.colors;
            colors.highlightedColor = Gold;
            colors.selectedColor = Gold;
            colors.pressedColor = Amber;
            slider.colors = colors;

            TextMeshProUGUI valueText = CreateText("Value", row, "100%", 26f, Gold, TextAlignmentOptions.MidlineRight, true);
            SetAnchors(valueText.rectTransform, new Vector2(0.85f, 0f), Vector2.one, 0f, 0f, 24f, 0f);
            value = valueText;
        }

        private static TMP_Dropdown CreateDropdownRow(Transform parent, string label, out RectTransform row)
        {
            row = CreateRow(parent, label);

            GameObject go = TMP_DefaultControls.CreateDropdown(TmpResources());
            go.name = "Dropdown";
            go.transform.SetParent(row, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0.37f, 0.5f);
            rect.anchorMax = new Vector2(0.97f, 0.5f);
            rect.sizeDelta = new Vector2(0f, 54f);
            rect.anchoredPosition = Vector2.zero;

            StyleImage(go.transform, rounded, Twilight, 1.5f);
            AddOutline(go, Hex("#FFF1D6", 0.3f), 2f);
            StyleText(go.transform.Find("Label"), 26f, Cream);
            StyleImage(go.transform.Find("Arrow"), dropdownArrow, Gold, 1f);

            Transform template = go.transform.Find("Template");
            StyleImage(template, rounded, Hex("#22102E", 0.98f), 1.5f);
            ((RectTransform)template).sizeDelta = new Vector2(0f, 240f);
            Transform content = go.transform.Find("Template/Viewport/Content");
            if (content != null) ((RectTransform)content).sizeDelta = new Vector2(0f, 52f);

            Transform item = go.transform.Find("Template/Viewport/Content/Item");
            if (item != null)
            {
                ((RectTransform)item).sizeDelta = new Vector2(0f, 48f);
                StyleText(item.Find("Item Label"), 24f, Cream);
                StyleImage(item.Find("Item Checkmark"), checkmark, Gold, 1f);
                Transform itemBg = item.Find("Item Background");
                StyleImage(itemBg, null, Color.white, 1f);

                var toggle = item.GetComponent<Toggle>();
                if (toggle != null)
                {
                    ColorBlock c = toggle.colors;
                    c.normalColor = Hex("#22102E", 0f);
                    c.highlightedColor = Coral;
                    c.selectedColor = Coral;
                    c.pressedColor = Amber;
                    toggle.colors = c;
                }
            }

            StyleImage(go.transform.Find("Template/Scrollbar"), rounded, Hex("#2A1633"), 3f);
            StyleImage(go.transform.Find("Template/Scrollbar/Sliding Area/Handle"), rounded, Hex("#FFF1D6", 0.5f), 3f);

            return go.GetComponent<TMP_Dropdown>();
        }

        private static Toggle CreateToggleRow(Transform parent, string label, out RectTransform row)
        {
            row = CreateRow(parent, label);

            Image box = CreateImage("Toggle", row, rounded, Twilight, true, 2f);
            RectTransform rect = box.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.37f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(54f, 54f);
            AddOutline(box.gameObject, Hex("#FFF1D6", 0.4f), 2f);

            Image check = CreateImage("Checkmark", rect, checkmark, Gold);
            check.type = Image.Type.Simple;
            check.preserveAspect = true;
            SetAnchors(check.rectTransform, Vector2.zero, Vector2.one, 8f, 8f, 8f, 8f);

            var toggle = box.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = check;
            toggle.isOn = true;
            box.gameObject.AddComponent<UIButtonJuice>();
            return toggle;
        }

        private static void CreateKeyGuide(Transform parent)
        {
            Image card = CreateImage("KeyGuide", parent, rounded, Hex("#22102E", 0.6f), false, 1.5f);
            var element = card.gameObject.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = 270f;

            TextMeshProUGUI title = CreateText("Title", card.transform, "CONTROLS", 24f, Hex("#2EC4B6"), TextAlignmentOptions.TopLeft, true);
            title.characterSpacing = 4f;
            SetTop(title.rectTransform, 18f, 34f, 26f);

            RectTransform grid = CreateRect("Grid", card.transform);
            SetAnchors(grid, Vector2.zero, Vector2.one, 26f, 66f, 26f, 18f);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(370f, 80f);
            layout.spacing = new Vector2(16f, 12f);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 2;

            (string key, string action)[] bindings =
            {
                ("WASD", "Move"),
                ("MOUSE", "Camera"),
                ("SPACE", "Jump"),
                ("E", "Interact")
            };

            foreach ((string key, string action) in bindings)
            {
                RectTransform entry = CreateRect(action + "Binding", grid);

                Image cap = CreateImage("KeyCap", entry, rounded, Cream, false, 2.5f);
                cap.rectTransform.anchorMin = cap.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                cap.rectTransform.pivot = new Vector2(0f, 0.5f);
                cap.rectTransform.sizeDelta = new Vector2(136f, 56f);
                var capShadow = cap.gameObject.AddComponent<Shadow>();
                capShadow.effectColor = Hex("#E8992C", 0.9f);
                capShadow.effectDistance = new Vector2(0f, -5f);

                TextMeshProUGUI keyText = CreateText("Key", cap.transform, key, 24f, Twilight, TextAlignmentOptions.Center, true);
                SetAnchors(keyText.rectTransform, Vector2.zero, Vector2.one);

                TextMeshProUGUI actionText = CreateText("Action", entry, action, 26f, Cream, TextAlignmentOptions.MidlineLeft);
                SetAnchors(actionText.rectTransform, Vector2.zero, Vector2.one, 156f, 0f, 0f, 0f);
            }
        }

        private static void CreateMemberCard(Transform parent, string name, string role, Color accent)
        {
            Image card = CreateImage(name + "Card", parent, rounded, Hex("#22102E", 0.6f), false, 1.5f);
            var element = card.gameObject.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = 92f;

            Image dot = CreateImage("Dot", card.transform, knob, accent);
            dot.type = Image.Type.Simple;
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            dot.rectTransform.sizeDelta = new Vector2(26f, 26f);
            dot.rectTransform.anchoredPosition = new Vector2(40f, 0f);

            TextMeshProUGUI nameText = CreateText("Name", card.transform, name, 32f, Cream, TextAlignmentOptions.BottomLeft, true, true);
            nameText.characterSpacing = 3f;
            SetAnchors(nameText.rectTransform, new Vector2(0f, 0.48f), Vector2.one, 74f, 0f, 20f, 0f);

            TextMeshProUGUI roleText = CreateText("Role", card.transform, role, 22f, Hex("#FFF1D6", 0.7f), TextAlignmentOptions.TopLeft);
            SetAnchors(roleText.rectTransform, Vector2.zero, new Vector2(1f, 0.48f), 74f, 2f, 20f, 0f);
        }

        #endregion

        // ════════════════════════════════════════════════════════════
        #region Primitive helpers

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color, bool raycast = false, float pixelsPerUnit = 1f)
        {
            RectTransform rect = CreateRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = pixelsPerUnit;
            }
            return image;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions alignment, bool bold = false, bool dropShadow = false)
        {
            RectTransform rect = CreateRect(name, parent);
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            if (dropShadow && shadowMaterial != null) tmp.fontSharedMaterial = shadowMaterial;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void StyleImage(Transform target, Sprite sprite, Color color, float pixelsPerUnit)
        {
            if (target == null) return;
            var image = target.GetComponent<Image>();
            if (image == null) return;
            if (sprite != null) image.sprite = sprite;
            image.color = color;
            if (image.sprite != null && image.sprite.border != Vector4.zero)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = pixelsPerUnit;
            }
        }

        private static void StyleText(Transform target, float size, Color color)
        {
            if (target == null) return;
            var tmp = target.GetComponent<TMP_Text>();
            if (tmp == null) return;
            tmp.font = font;
            tmp.fontSize = size;
            tmp.color = color;
        }

        private static void AddOutline(GameObject go, Color color, float distance)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(distance, -distance);
        }

        private static UIPanelTransition AddTransition(RectTransform rect, Vector2 slideOffset, float hiddenScale, bool popIn)
        {
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var transition = rect.gameObject.AddComponent<UIPanelTransition>();
            var so = new SerializedObject(transition);
            so.FindProperty("slideOffset").vector2Value = slideOffset;
            so.FindProperty("hiddenScale").floatValue = hiddenScale;
            if (popIn) so.FindProperty("showCurve").animationCurveValue = UITween.EaseOutBack();
            so.ApplyModifiedPropertiesWithoutUndo();
            return transition;
        }

        private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private static void SetCentered(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        /// <summary>Full-width strip anchored to the top of the parent.</summary>
        private static void SetTop(RectTransform rect, float fromTop, float height, float sidePadding = 56f)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(sidePadding, -fromTop - height);
            rect.offsetMax = new Vector2(-sidePadding, -fromTop);
        }

        private static void PlaceBottom(Component target, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)target.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(anchor.x, 0f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static void Set(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(property);
            if (prop == null)
            {
                Debug.LogError($"[Sunfall] {target.GetType().Name}.{property} not found");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string property, float value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(property);
            if (prop == null) return;
            prop.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color color);
            color.a = alpha;
            return color;
        }

        #endregion

        // ════════════════════════════════════════════════════════════
        #region Scene / assets

        private static void EnsureEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() != null) return;
#if ENABLE_INPUT_SYSTEM
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
#else
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
#endif
            Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
        }

        private static void SetupCamera()
        {
            Camera cam = Camera.main;
            if (cam == null || cam.GetComponent<MainMenuCameraController>() != null) return;
            Undo.AddComponent<MainMenuCameraController>(cam.gameObject);
        }

        private static void SavePrefab(GameObject root)
        {
            EnsureFolder("Assets/Prefabs");
            EnsureFolder("Assets/Prefabs/UI");
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.UserAction);
        }

        private static void EnsureScenesInBuild()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool changed = false;

            string menuScene = EditorSceneManager.GetActiveScene().path;
            if (!string.IsNullOrEmpty(menuScene) && !scenes.Exists(s => s.path == menuScene))
            {
                scenes.Insert(0, new EditorBuildSettingsScene(menuScene, true));
                changed = true;
            }

            if (File.Exists(FirstGameplayScene) && !scenes.Exists(s => s.path == FirstGameplayScene))
            {
                scenes.Add(new EditorBuildSettingsScene(FirstGameplayScene, true));
                changed = true;
            }

            if (!changed) return;
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[Sunfall] Added menu scene + Beach to the Build Profile scene list.");
        }

        private static void LoadResources()
        {
            background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd");
            dropdownArrow = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd");
            uiMask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd");
            inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd");

            EnsureFolder(ArtFolder);
            rounded = GetOrCreateSprite("RoundedRect", 64, 64, new Vector4(26, 26, 26, 26), RoundedRectPixel);
            gradient = GetOrCreateSprite("LeftGradient", 256, 4, Vector4.zero, GradientPixel);
            softCircle = GetOrCreateSprite("SoftCircle", 128, 128, Vector4.zero, SoftCirclePixel);

            font = FindProjectFont() ?? TMP_Settings.defaultFontAsset;
            shadowMaterial = GetOrCreateShadowMaterial(font);
        }

        private static DefaultControls.Resources UiResources()
        {
            return new DefaultControls.Resources
            {
                standard = rounded,
                background = background,
                knob = knob,
                checkmark = checkmark,
                dropdown = dropdownArrow,
                mask = uiMask,
                inputField = inputField
            };
        }

        private static TMP_DefaultControls.Resources TmpResources()
        {
            return new TMP_DefaultControls.Resources
            {
                standard = rounded,
                background = background,
                knob = knob,
                checkmark = checkmark,
                dropdown = dropdownArrow,
                mask = uiMask,
                inputField = inputField
            };
        }

        /// <summary>Uses the first TMP font asset in Assets/UI/Fonts (e.g. a rounded font like Fredoka / Baloo 2).</summary>
        private static TMP_FontAsset FindProjectFont()
        {
            if (!AssetDatabase.IsValidFolder(FontFolder)) return null;
            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { FontFolder });
            return guids.Length == 0 ? null : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        private static Material GetOrCreateShadowMaterial(TMP_FontAsset fontAsset)
        {
            if (fontAsset == null || fontAsset.material == null) return null;

            EnsureFolder(FontFolder);
            string path = $"{FontFolder}/{fontAsset.name} - Sunfall Shadow.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var mat = new Material(fontAsset.material) { name = Path.GetFileNameWithoutExtension(path) };
            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor("_UnderlayColor", Hex("#22102E", 0.85f));
            mat.SetFloat("_UnderlayOffsetX", 0.45f);
            mat.SetFloat("_UnderlayOffsetY", -0.55f);
            mat.SetFloat("_UnderlayDilate", 0.15f);
            mat.SetFloat("_UnderlaySoftness", 0.1f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Sprite GetOrCreateSprite(string fileName, int width, int height, Vector4 border, System.Func<int, int, int, int, Color> pixel)
        {
            string path = $"{ArtFolder}/{fileName}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = pixel(x, y, width, height);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spriteBorder = border;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Color RoundedRectPixel(int x, int y, int w, int h)
        {
            const float radius = 24f;
            float px = Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - radius);
            float py = Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - radius);
            float outside = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(px, py), 0f);
            float distance = outside + inside - radius;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - distance));
        }

        private static Color GradientPixel(int x, int y, int w, int h)
        {
            float t = x / (float)(w - 1);
            float alpha = t < 0.3f ? 1f : Mathf.Pow(1f - (t - 0.3f) / 0.7f, 1.8f);
            return new Color(1f, 1f, 1f, alpha);
        }

        private static Color SoftCirclePixel(int x, int y, int w, int h)
        {
            float dx = (x + 0.5f) / w * 2f - 1f;
            float dy = (y + 0.5f) / h * 2f - 1f;
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
            a = a * a * (3f - 2f * a);
            return new Color(1f, 1f, 1f, a * a);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        #endregion
    }
}

