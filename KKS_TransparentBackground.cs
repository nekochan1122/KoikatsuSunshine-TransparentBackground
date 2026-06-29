using System.Collections;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Kirurobo;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KKS_TransparentBackground
{
    [BepInPlugin(GUID, PluginName, PluginVersion)]
    [BepInProcess(StudioProcessName)]
    public sealed class KKS_TransparentBackground : BaseUnityPlugin
    {
        internal const string PluginName = "Transparent Background";
        internal const string GUID = "com.jim60105.kks.transparentbackground";
        internal const string PluginVersion = "20.08.05.1";
        internal const string StudioProcessName = "CharaStudio";

        internal static ManualLogSource Log;



        private WindowController window;
        private bool isOriginalFullScreen;
        private bool isTransparent;
        private string sceneName = string.Empty;

        public static ConfigEntry<KeyboardShortcut> Hotkey { get; private set; }
        public static ConfigEntry<bool> ClickThrough { get; private set; }
        public static ConfigEntry<float> AlphaOnUI { get; private set; }
        public static ConfigEntry<Color> BackColor { get; private set; }
        public static ConfigEntry<bool> DisablePostProcessing { get; private set; }

        private void Awake()
        {
            Log = Logger;
            LoggerSafe("=== BitBlt Test Build (DLL Proxy) ===");
            
            LoggerSafe("Awake. productName=" + Application.productName + ", process=" + System.Diagnostics.Process.GetCurrentProcess().ProcessName);
            LoggerSafe("Unity version=" + Application.unityVersion);
            LoggerSafe("Graphics device=" + SystemInfo.graphicsDeviceType + ", version=" + SystemInfo.graphicsDeviceVersion);
            LoggerSafe("DWM composition enabled=" + DwmApi.IsCompositionEnabled());
            LoggerSafe("Color space=" + QualitySettings.activeColorSpace);

            Hotkey = Config.Bind("Config", "Enable", new KeyboardShortcut(KeyCode.None), "Press to toggle transparent background.");
            ClickThrough = Config.Bind("Config", "Click Through", true, "If you don't want to click through to the back, set to false.");
            AlphaOnUI = Config.Bind("Config", "Alpha transparent on UI display", 0.8f, new ConfigDescription("0% = transparent, 100% = opaque", new AcceptableValueRange<float>(0f, 1f), new object[0]));
            BackColor = Config.Bind("Config", "Backup Color", Color.clear, new ConfigDescription("Internal backup of Studio background color.", null, new object[] { new ConfigurationManagerAttributes { Browsable = false } }));
            DisablePostProcessing = Config.Bind("Config", "Disable Post Processing", true, "Disable image effects that may overwrite alpha channel when transparent.");

            TransparentUI.Alpha = AlphaOnUI.Value;
            ClickThrough.SettingChanged += delegate
            {
                if (window != null)
                    window.blockClickThrough = !ClickThrough.Value;
            };
            AlphaOnUI.SettingChanged += delegate
            {
                TransparentUI.Alpha = AlphaOnUI.Value;
            };
        }

        private void Start()
        {
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            LoggerSafe("Start. activeScene=" + SceneManager.GetActiveScene().name);
        }

        private void OnDestroy()
        {
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
        }

        private void Update()
        {
            if (Hotkey != null && Hotkey.Value.IsDown())
                ToggleTransparency("hotkey");
        }

        private void OnGUI()
        {
            const float width = 150f;
            const float height = 40f;
            const float margin = 20f;
            if (GUI.Button(new Rect(Screen.width - width - margin, Screen.height - height - margin, width, height), "Transparent BG"))
                ToggleTransparency("button");
        }

        private void OnSceneUnloaded(Scene scene)
        {
            if (!isTransparent || scene.name != sceneName)
                return;

            sceneName = string.Empty;
            if (window != null)
                StartCoroutine(TransparentCoroutine());
            else if (isOriginalFullScreen)
            {
                SetFullScreen(true);
                isOriginalFullScreen = false;
            }
            LoggerSafe("Scene unload: " + scene.name);
        }

        private void ToggleTransparency(string source)
        {
            if (Camera.main == null)
            {
                LoggerSafe("Toggle ignored by " + source + ": Camera.main is null.");
                return;
            }

            LoggerSafe("Toggle requested by " + source + ". Camera.main=" + Camera.main.name);
            TransparentUI.BuildCanvasGroups();
            StartCoroutine(TransparentCoroutine());
        }

        private IEnumerator TransparentCoroutine()
        {
            Camera targetCamera = Camera.main;
            if (targetCamera == null)
            {
                LoggerSafe("Toggle aborted: no Camera.main.");
                yield break;
            }

            if (window == null)
            {
                window = targetCamera.GetComponent<WindowController>() ?? targetCamera.gameObject.AddComponent<WindowController>();
                window.blockClickThrough = !ClickThrough.Value;
                window.disablePostProcessing = DisablePostProcessing.Value;
                window.OnStateChanged -= OnWindowStateChanged;
                window.OnStateChanged += OnWindowStateChanged;
                sceneName = SceneManager.GetActiveScene().name;
            }

            if (!window.isTransparent)
                window.StoreOriginalCameraSetting();

            BackColor.Value = targetCamera.backgroundColor;
            LoggerSafe("Toggling transparent state. currentlyTransparent=" + window.isTransparent + ", targetCamera=" + targetCamera.name);

            while (Screen.fullScreen)
            {
                isOriginalFullScreen = true;
                Screen.fullScreen = false;
                yield return null;
            }

            window.isTransparent = !window.isTransparent;
            isTransparent = window.isTransparent;
            window.isTopmost = isTransparent;
            if (isOriginalFullScreen)
                SetFullScreen(!isTransparent);
        }

        private void OnWindowStateChanged()
        {
            if (window != null)
                TransparentUI.Enable = window.isTransparent;
        }

        private void SetFullScreen(bool fullScreen)
        {
            if (window != null)
                window.isMaximized = !fullScreen;
            Screen.fullScreen = fullScreen;
        }

        internal static void LoggerSafe(string message)
        {
            if (Log != null)
                Log.LogInfo(message);
        }
    }
}
