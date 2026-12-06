using System.Collections.Generic;
using SunfallHaven.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SunfallHaven.UI
{
    /// <summary>
    /// View for the tabbed settings panel. Only binds widgets <-> SettingsManager;
    /// it never stores settings itself. All listeners are registered in code,
    /// so the Inspector only needs object references.
    /// </summary>
    public class SettingsPanelView : MonoBehaviour
    {
        [System.Serializable]
        private class Tab
        {
            public Button button;
            public GameObject page;
        }

        [Header("Tabs")]
        [SerializeField] private Tab[] tabs;
        [SerializeField] private Color tabActiveColor = new Color32(0xE0, 0x53, 0x3D, 0xFF);   // Coral Sunset
        [SerializeField] private Color tabInactiveColor = new Color32(0x22, 0x10, 0x2E, 0xFF); // Deep Twilight
        [SerializeField] private Color tabActiveText = new Color32(0xFF, 0xF1, 0xD6, 0xFF);
        [SerializeField] private Color tabInactiveText = new Color32(0xFF, 0xF1, 0xD6, 0x99);

        [Header("Audio")]
        [SerializeField] private Slider masterSlider;
        [SerializeField] private TMP_Text masterValue;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private TMP_Text musicValue;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private TMP_Text sfxValue;

        [Header("Graphics & Display")]
        [SerializeField] private TMP_Dropdown qualityDropdown;
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private Toggle fullscreenToggle;
        [Tooltip("Hidden on mobile/WebGL where resolution can't be changed.")]
        [SerializeField] private GameObject[] desktopOnlyRows;

        [Header("Controls")]
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private TMP_Text sensitivityValue;

        [Header("Footer")]
        [SerializeField] private Button resetButton;

        private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
        private int activeTab;
        private bool listenersBound;

        private void Awake()
        {
            BindListeners();
        }

        private void OnEnable()
        {
            SettingsManager.Changed += OnSettingsChanged;
        }

        private void OnDisable()
        {
            SettingsManager.Changed -= OnSettingsChanged;
        }

        /// <summary>Call right before showing the panel.</summary>
        public void Refresh()
        {
            BindListeners();
            PopulateResolutions();
            PullFromSettings(SettingsManager.Current);
            SelectTab(activeTab);

            bool desktop = !Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer;
            if (desktopOnlyRows != null)
            {
                foreach (GameObject row in desktopOnlyRows)
                {
                    if (row != null) row.SetActive(desktop);
                }
            }
        }

        public void SelectTab(int index)
        {
            if (tabs == null || tabs.Length == 0) return;
            activeTab = Mathf.Clamp(index, 0, tabs.Length - 1);

            for (int i = 0; i < tabs.Length; i++)
            {
                bool active = i == activeTab;
                Tab tab = tabs[i];
                if (tab.page != null) tab.page.SetActive(active);
                if (tab.button == null) continue;

                if (tab.button.targetGraphic != null) tab.button.targetGraphic.color = active ? tabActiveColor : tabInactiveColor;
                TMP_Text label = tab.button.GetComponentInChildren<TMP_Text>();
                if (label != null) label.color = active ? tabActiveText : tabInactiveText;
            }
        }

        private void BindListeners()
        {
            if (listenersBound) return;
            listenersBound = true;

            if (tabs != null)
            {
                for (int i = 0; i < tabs.Length; i++)
                {
                    int captured = i;
                    if (tabs[i].button != null) tabs[i].button.onClick.AddListener(() => SelectTab(captured));
                }
            }

            ConfigureSlider(masterSlider, 0f, 1f, SettingsManager.SetMasterVolume);
            ConfigureSlider(musicSlider, 0f, 1f, SettingsManager.SetMusicVolume);
            ConfigureSlider(sfxSlider, 0f, 1f, SettingsManager.SetSfxVolume);
            ConfigureSlider(sensitivitySlider, SettingsManager.MinSensitivity, SettingsManager.MaxSensitivity, SettingsManager.SetMouseSensitivity);

            if (qualityDropdown != null)
            {
                qualityDropdown.ClearOptions();
                qualityDropdown.AddOptions(new List<string> { "Low", "Medium", "High" });
                qualityDropdown.onValueChanged.AddListener(i => SettingsManager.SetQuality((QualityPreset)i));
            }

            if (resolutionDropdown != null)
            {
                resolutionDropdown.onValueChanged.AddListener(i =>
                {
                    if (i >= 0 && i < resolutions.Count) SettingsManager.SetResolution(resolutions[i].x, resolutions[i].y);
                });
            }

            if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(SettingsManager.SetFullscreen);
            if (resetButton != null) resetButton.onClick.AddListener(SettingsManager.ResetToDefaults);
        }

        private static void ConfigureSlider(Slider slider, float min, float max, UnityEngine.Events.UnityAction<float> onChanged)
        {
            if (slider == null) return;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = false;
            slider.onValueChanged.AddListener(onChanged);
        }

        private void PopulateResolutions()
        {
            if (resolutionDropdown == null) return;

            resolutions.Clear();
            resolutions.AddRange(SettingsManager.GetAvailableResolutions());

            var options = new List<string>(resolutions.Count);
            foreach (Vector2Int r in resolutions) options.Add($"{r.x} × {r.y}");

            resolutionDropdown.ClearOptions();
            resolutionDropdown.AddOptions(options);
        }

        private void OnSettingsChanged(GameSettings settings)
        {
            // Keeps widgets in sync (e.g. after "Reset to Defaults") without re-triggering callbacks.
            PullFromSettings(settings);
        }

        private void PullFromSettings(GameSettings s)
        {
            if (masterSlider != null) masterSlider.SetValueWithoutNotify(s.masterVolume);
            if (musicSlider != null) musicSlider.SetValueWithoutNotify(s.musicVolume);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(s.sfxVolume);
            if (sensitivitySlider != null) sensitivitySlider.SetValueWithoutNotify(s.mouseSensitivity);

            SetPercent(masterValue, s.masterVolume);
            SetPercent(musicValue, s.musicVolume);
            SetPercent(sfxValue, s.sfxVolume);
            if (sensitivityValue != null) sensitivityValue.text = $"{s.mouseSensitivity:0.0}x";

            if (qualityDropdown != null) qualityDropdown.SetValueWithoutNotify((int)s.quality);
            if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(s.fullscreen);

            if (resolutionDropdown != null && resolutions.Count > 0)
            {
                int w = s.resolutionWidth > 0 ? s.resolutionWidth : Screen.width;
                int h = s.resolutionHeight > 0 ? s.resolutionHeight : Screen.height;
                int index = resolutions.IndexOf(new Vector2Int(w, h));
                if (index < 0) index = resolutions.Count - 1;
                resolutionDropdown.SetValueWithoutNotify(index);
                resolutionDropdown.RefreshShownValue();
            }
        }

        private static void SetPercent(TMP_Text label, float value)
        {
            if (label != null) label.text = $"{Mathf.RoundToInt(value * 100f)}%";
        }
    }
}

