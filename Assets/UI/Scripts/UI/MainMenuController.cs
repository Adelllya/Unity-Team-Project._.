using SunfallHaven.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SunfallHaven.UI
{
    /// <summary>
    /// Orchestrates the main menu screens. Reads save data to decide between
    /// PLAY and CONTINUE / NEW GAME, opens Settings / Credits, and starts scene loads.
    /// Button listeners are registered in code: only drag references in the Inspector.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("Screens")]
        [SerializeField] private UIPanelTransition mainPanel;
        [SerializeField] private UIPanelTransition settingsPanel;
        [SerializeField] private SettingsPanelView settingsView;
        [SerializeField] private UIPanelTransition creditsPanel;
        [SerializeField] private ConfirmationModal confirmationModal;

        [Header("Main Buttons")]
        [SerializeField] private Button continueButton;
        [SerializeField] private TMP_Text continueBadge;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button playButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button quitButton;

        [Header("Back Buttons")]
        [SerializeField] private Button settingsBackButton;
        [SerializeField] private Button creditsCloseButton;

        [Header("Flow")]
        [Tooltip("First gameplay scene for PLAY / NEW GAME. Must be in the Build Profile scene list.")]
        [SerializeField] private string newGameScene = "Beach";
        [SerializeField] private bool showCreditsButton = true;
        [SerializeField] private bool confirmBeforeQuit;

        [Header("Audio (optional)")]
        [Tooltip("Expose MasterVolume / MusicVolume / SFXVolume params on the mixer to use it.")]
        [SerializeField] private AudioMixer audioMixer;

        private void Awake()
        {
            AddListener(continueButton, OnContinue);
            AddListener(newGameButton, OnNewGame);
            AddListener(playButton, OnPlay);
            AddListener(settingsButton, OpenSettings);
            AddListener(creditsButton, OpenCredits);
            AddListener(quitButton, OnQuit);
            AddListener(settingsBackButton, CloseSettings);
            AddListener(creditsCloseButton, CloseCredits);
        }

        private void Start()
        {
            Time.timeScale = 1f;
            if (audioMixer != null) SettingsManager.BindMixer(audioMixer);
            if (creditsButton != null) creditsButton.gameObject.SetActive(showCreditsButton);

            RefreshPlayFlow();

            if (settingsPanel != null) settingsPanel.SetVisibleImmediate(false);
            if (creditsPanel != null) creditsPanel.SetVisibleImmediate(false);
            if (mainPanel != null)
            {
                mainPanel.SetVisibleImmediate(false);
                mainPanel.Show();
            }
        }

        private void OnEnable() => SaveSystemManager.SaveChanged += RefreshPlayFlow;
        private void OnDisable() => SaveSystemManager.SaveChanged -= RefreshPlayFlow;

        private void Update()
        {
            if (SceneLoader.IsLoading || !UIInput.CancelPressedThisFrame()) return;

            if (confirmationModal != null && confirmationModal.IsOpen) confirmationModal.Cancel();
            else if (settingsPanel != null && settingsPanel.IsVisible) CloseSettings();
            else if (creditsPanel != null && creditsPanel.IsVisible) CloseCredits();
        }

        /// <summary>Shows CONTINUE + NEW GAME when a save exists, otherwise PLAY.</summary>
        public void RefreshPlayFlow()
        {
            SaveData save = SaveSystemManager.Load();
            bool hasSave = save != null;

            SetActive(continueButton, hasSave);
            SetActive(newGameButton, hasSave);
            SetActive(playButton, !hasSave);

            if (continueBadge != null) continueBadge.text = hasSave ? SaveSystemManager.GetSummary(save) : string.Empty;

            Button primary = hasSave ? continueButton : playButton;
            if (mainPanel != null && primary != null) mainPanel.FirstSelected = primary.gameObject;
        }

        #region Button handlers

        private void OnPlay()
        {
            StartGame(newGameScene);
        }

        private void OnContinue()
        {
            SaveData save = SaveSystemManager.Load();
            string scene = save != null && !string.IsNullOrEmpty(save.sceneName) ? save.sceneName : newGameScene;
            StartGame(scene);
        }

        private void OnNewGame()
        {
            if (confirmationModal == null)
            {
                SaveSystemManager.DeleteSave();
                StartGame(newGameScene);
                return;
            }

            SaveData save = SaveSystemManager.Load();
            string progress = save != null
                ? $"\n<size=80%><color=#FFD166>{SaveSystemManager.GetBiomeDisplayName(save.biome)}  ·  {SaveSystemManager.GetItemsDisplay(save.items)}</color></size>"
                : string.Empty;

            confirmationModal.Open(
                "Start a New Adventure?",
                "Your current journey will be washed away by the tide and can't be recovered." + progress,
                "Start Fresh",
                () =>
                {
                    SaveSystemManager.DeleteSave();
                    StartGame(newGameScene);
                });
        }

        private void OpenSettings()
        {
            if (settingsView != null) settingsView.Refresh();
            SwapPanels(mainPanel, settingsPanel);
        }

        private void CloseSettings()
        {
            SettingsManager.Flush();
            SwapPanels(settingsPanel, mainPanel);
        }

        private void OpenCredits() => SwapPanels(mainPanel, creditsPanel);
        private void CloseCredits() => SwapPanels(creditsPanel, mainPanel);

        private void OnQuit()
        {
            if (confirmBeforeQuit && confirmationModal != null)
            {
                confirmationModal.Open("Leave the Island?", "The lighthouse will wait for your return.", "Quit", QuitApplication, null, "Stay");
                return;
            }
            QuitApplication();
        }

        #endregion

        private void StartGame(string sceneName)
        {
            if (SceneLoader.IsLoading) return;
            SettingsManager.Flush();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            SceneLoader.Load(sceneName);
        }

        private static void QuitApplication()
        {
            SettingsManager.Flush();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void SwapPanels(UIPanelTransition from, UIPanelTransition to)
        {
            if (from != null) from.Hide();
            if (to != null) to.Show();
        }

        private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null) button.onClick.AddListener(action);
        }

        private static void SetActive(Component component, bool active)
        {
            if (component != null) component.gameObject.SetActive(active);
        }
    }
}

