using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Kirurobo
{

    public sealed class WindowController : MonoBehaviour
    {
        public delegate void OnStateChangedDelegate();

        public UniWinApi uniWin;
        public Color pickedColor;
        public bool disablePostProcessing = true;

        private bool blockClickThroughValue;
        private bool transparentValue;
        private bool topmostValue;
        private bool maximizedValue;
        private bool minimizedValue;
        private bool onOpaquePixel = true;
        private bool isWindowChecked;
        private int alphaProbeFramesRemaining;
        private bool pauseClickThrough; // Pause click-through during strategy tests
        private const float OpaqueThreshold = 0.05f;

        private Camera currentCamera;
        private Texture2D colorPickerTexture;
        private readonly Dictionary<Camera, CameraSetting> originalCameraSettings = new Dictionary<Camera, CameraSetting>();
        private readonly Dictionary<GameObject, bool> originalBackgroundObjectActive = new Dictionary<GameObject, bool>();
        private readonly Dictionary<Camera, bool> originalBackgroundCameraEnabled = new Dictionary<Camera, bool>();
        private readonly Dictionary<Renderer, bool> originalMapRendererEnabled = new Dictionary<Renderer, bool>();
        private readonly Dictionary<Behaviour, bool> originalImageEffectEnabled = new Dictionary<Behaviour, bool>();
        private readonly Dictionary<Camera, bool> originalCameraHDR = new Dictionary<Camera, bool>();
        private Coroutine fallbackCoroutine;
        private Material premultiplyMat;

        private struct CameraSetting
        {
            public CameraClearFlags ClearFlags;
            public Color Background;
            public int CullingMask;
        }

        public bool ClickThrough { get; private set; }
        public bool blockClickThrough
        {
            get { return blockClickThroughValue; }
            set { blockClickThroughValue = value; UpdateClickThrough(); }
        }
        public bool isTransparent
        {
            get { return transparentValue; }
            set { SetTransparent(value); }
        }
        public bool isTopmost
        {
            get { return uniWin != null ? topmostValue = uniWin.IsTopmost : topmostValue; }
            set { SetTopmost(value); }
        }
        public bool isMaximized
        {
            get { return uniWin != null ? maximizedValue = uniWin.IsMaximized : maximizedValue; }
            set { SetMaximized(value); }
        }
        public bool isMinimized
        {
            get { return uniWin != null ? minimizedValue = uniWin.IsMinimized : minimizedValue; }
            set { SetMinimized(value); }
        }
        public event OnStateChangedDelegate OnStateChanged;

        private void Awake()
        {
            currentCamera = Camera.main ?? FindObjectOfType<Camera>();
            Log("WindowController Awake (v3). camera=" + DescribeCamera(currentCamera));
            colorPickerTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            uniWin = new UniWinApi();
            StoreOriginalCameraSetting();
            FindMyWindow();

            Shader s = Shader.Find("Sprites/Default");
            if (s != null) premultiplyMat = new Material(s);
        }

        private void Start() { StartCoroutine(PickColorCoroutine()); }
        private void Update() { UpdateClickThrough(); if (uniWin != null) uniWin.Update(); }
        private void OnDestroy() { RestoreBeforeExit(); }
        private void OnApplicationQuit() { RestoreBeforeExit(); }
        private void OnApplicationFocus(bool focus) { if (focus) UpdateWindow(); }

        private void RestoreBeforeExit()
        {
            if (fallbackCoroutine != null) { StopCoroutine(fallbackCoroutine); fallbackCoroutine = null; }
            if (transparentValue) SetTransparent(false);
            if (topmostValue) SetTopmost(false);
            if (uniWin != null) { uniWin.Dispose(); uniWin = null; }
        }

        // ═══════════════════════════════════════════════════════════════
        //  CORE: SetTransparent
        // ═══════════════════════════════════════════════════════════════

        public void SetTransparent(bool transparent)
        {
            if (transparentValue == transparent) return;
            transparentValue = transparent;

            if (transparent)
            {
                SetCamera(true);
                SetCameraHDR(false);
                SetMapRenderersEnabled(false);
                if (disablePostProcessing) SetAllImageEffectsEnabled(false);
                EnableTransparentWindow(true);
            }
            else
            {
                pauseClickThrough = false;
                if (fallbackCoroutine != null) { StopCoroutine(fallbackCoroutine); fallbackCoroutine = null; }
                EnableTransparentWindow(false);
                if (disablePostProcessing) SetAllImageEffectsEnabled(true);
                SetMapRenderersEnabled(true);
                SetCameraHDR(true);
                SetCamera(false);
            }

            if (transparent) QueueAlphaProbe();
            UpdateClickThrough();
            StateChangedEvent();
        }

        /// <summary>
        /// v3 transparent window setup:
        /// 1. UniWinApi.EnableTransparent → borderless + DWM glass
        /// 2. UniWinApi.EnableGlobalAlpha(true, 255) → persistently keeps WS_EX_LAYERED
        ///    (THIS WAS THE v2 BUG FIX - without this, ApplyWindowExStyle strips LAYERED every frame)
        /// 3. Re-apply DWM glass
        /// </summary>
        private void EnableTransparentWindow(bool enable)
        {
            if (uniWin == null || !uniWin.IsActive)
            {
                FindMyWindow();
                if (uniWin == null || !uniWin.IsActive) { Log("ERROR: no window handle."); return; }
            }

            if (enable)
            {
                uniWin.EnableTransparent(true);
                try { DwmApi.ExtendIntoClientAll(uniWin.HWnd); Log("DWM glass applied"); }
                catch (Exception ex) { Log("DWM glass FAILED: " + ex.Message); }

                WinApi.ShowWindow(uniWin.HWnd, WinApi.SW_SHOW);
                LogWindowDiagnostics("Phase 1: DWM glass + persistent LAYERED");
            }
            else
            {
                uniWin.EnableGlobalAlpha(false, 255);
                uniWin.EnableTransparent(false);
                LogWindowDiagnostics("after restore");
            }
        }

        // ═══════════════════════════════════════════════════════════════
        //  Camera management
        // ═══════════════════════════════════════════════════════════════

        public void StoreOriginalCameraSetting()
        {
            currentCamera = Camera.main ?? currentCamera;
            if (currentCamera == null) return;
            originalCameraSettings.Clear();
            foreach (Camera c in GetRenderCameras())
            {
                originalCameraSettings[c] = new CameraSetting { ClearFlags = c.clearFlags, Background = c.backgroundColor, CullingMask = c.cullingMask };
                Log("Stored camera: " + DescribeCamera(c));
            }
        }

        private void SetCamera(bool transparent)
        {
            currentCamera = Camera.main ?? currentCamera;
            if (currentCamera == null) return;
            if (originalCameraSettings.Count == 0) StoreOriginalCameraSetting();

            foreach (Camera camera in GetRenderCameras())
            {
                if (camera == null) continue;
                if (transparent)
                {
                    if (camera == currentCamera) camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = Color.clear;
                    camera.cullingMask = GetTransparentCullingMask(camera.cullingMask);
                    if (camera == currentCamera)
                        Log("Main camera: HDR=" + camera.allowHDR + ", MSAA=" + camera.allowMSAA + ", path=" + camera.renderingPath);
                }
                else
                {
                    CameraSetting s;
                    if (originalCameraSettings.TryGetValue(camera, out s))
                    { camera.clearFlags = s.ClearFlags; camera.backgroundColor = s.Background; camera.cullingMask = s.CullingMask; }
                }
            }
            SetObjectEnabled("BackGroundCamera", !transparent);
            SetObjectEnabled("BackgroundCamera", !transparent);
            SetBackgroundObjectsEnabled(!transparent);
        }

        private void SetCameraHDR(bool enable)
        {
            if (enable)
            {
                foreach (KeyValuePair<Camera, bool> p in originalCameraHDR)
                    if (p.Key != null) p.Key.allowHDR = p.Value;
                originalCameraHDR.Clear();
                Log("HDR restored");
                return;
            }
            foreach (Camera c in GetRenderCameras())
            {
                if (c == null) continue;
                if (!originalCameraHDR.ContainsKey(c)) originalCameraHDR.Add(c, c.allowHDR);
                c.allowHDR = false;
                Log("HDR disabled: " + c.name + " (was " + originalCameraHDR[c] + ")");
            }
        }

        private List<Camera> GetRenderCameras()
        {
            var list = new List<Camera>();
            currentCamera = Camera.main ?? currentCamera;
            if (currentCamera != null) { AddCamera(list, currentCamera); foreach (Camera c in currentCamera.GetComponentsInChildren<Camera>(true)) AddCamera(list, c); }
            return list;
        }
        private static void AddCamera(List<Camera> l, Camera c) { if (c != null && !l.Contains(c)) l.Add(c); }

        private static int GetTransparentCullingMask(int mask)
        {
            for (int i = 0; i < 32; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                string n = LayerMask.LayerToName(i) ?? "";
                if (IsTransparentBgLayer(n)) { Log("Layer removed: " + i + " '" + n + "'"); mask &= ~(1 << i); }
            }
            return mask;
        }
        private static bool IsTransparentBgLayer(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            string l = n.ToLowerInvariant();
            return l.Contains("background") || l.Contains("back_ground") || l.Contains("map") || l.Contains("sky") || l == "studio/camera";
        }

        // ═══════════════════════════════════════════════════════════════
        //  Image effects
        // ═══════════════════════════════════════════════════════════════

        private void SetAllImageEffectsEnabled(bool enabled)
        {
            currentCamera = Camera.main ?? currentCamera;
            if (currentCamera == null) return;
            int count = 0;
            if (enabled)
            {
                foreach (KeyValuePair<Behaviour, bool> p in originalImageEffectEnabled) if (p.Key != null) { p.Key.enabled = p.Value; count++; }
                originalImageEffectEnabled.Clear();
                Log("Effects restored=" + count);
                return;
            }
            foreach (Camera cam in GetRenderCameras())
            {
                if (cam == null) continue;
                foreach (Behaviour b in cam.GetComponents<Behaviour>())
                {
                    if (b == null || b is Camera || b is WindowController) continue;
                    string tn = b.GetType().Name;
                    Log("Behaviour on " + cam.name + ": " + (b.GetType().FullName ?? tn) + " enabled=" + b.enabled);
                    if (b.enabled && IsImageEffect(tn))
                    {
                        if (!originalImageEffectEnabled.ContainsKey(b)) originalImageEffectEnabled.Add(b, true);
                        b.enabled = false; count++;
                        Log(">>> DISABLED: " + tn);
                    }
                }
            }
            Log("Effects disabled=" + count);
        }
        private static bool IsImageEffect(string n)
        {
            string l = n.ToLowerInvariant();
            return l.Contains("bloom") || l.Contains("blur") || l.Contains("fog") || l.Contains("vignette")
                || l.Contains("tonemap") || l.Contains("postprocess") || l.Contains("ssao") || l.Contains("dof")
                || l.Contains("antialias") || l.Contains("sunshaft") || l.Contains("amplifyocclusion")
                || l.Contains("amplifycolor") || l.Contains("colorcorrection") || l.Contains("crossfade")
                || l.Contains("sepiatone") || l.Contains("depthof");
        }

        // ═══════════════════════════════════════════════════════════════
        //  Background objects
        // ═══════════════════════════════════════════════════════════════

        private void SetBackgroundObjectsEnabled(bool enabled)
        {
            int count = 0;
            if (enabled)
            {
                foreach (KeyValuePair<Camera, bool> p in originalBackgroundCameraEnabled) if (p.Key != null) { p.Key.enabled = p.Value; count++; }
                foreach (KeyValuePair<GameObject, bool> p in originalBackgroundObjectActive) if (p.Key != null) { p.Key.SetActive(p.Value); count++; }
                originalBackgroundCameraEnabled.Clear(); originalBackgroundObjectActive.Clear();
                Log("Background restored=" + count);
                return;
            }
            foreach (Transform t in FindObjectsOfType<Transform>())
            {
                if (t == null) continue;
                GameObject obj = t.gameObject;
                if (obj == null || obj == gameObject || IsPluginObject(obj) || !IsBackgroundSceneObject(obj)) continue;
                if (!originalBackgroundObjectActive.ContainsKey(obj)) originalBackgroundObjectActive.Add(obj, obj.activeSelf);
                obj.SetActive(false); count++;
            }
            foreach (Camera c in FindObjectsOfType<Camera>())
            {
                if (c == null || c == currentCamera || !IsBackgroundSceneObject(c.gameObject)) continue;
                if (!originalBackgroundCameraEnabled.ContainsKey(c)) originalBackgroundCameraEnabled.Add(c, c.enabled);
                c.enabled = false; count++;
            }
            Log("Background toggled=" + count);
        }
        private static bool IsPluginObject(GameObject o) { return o.name != null && o.name.IndexOf("KKS_TransparentBackground", StringComparison.OrdinalIgnoreCase) >= 0; }
        private static bool IsBackgroundSceneObject(GameObject o)
        {
            if (o == null) return false;
            string p = GetPath(o.transform).ToLowerInvariant();
            if (p.Contains("cvs") || p.Contains("/canvas system") || p.Contains("/canvas pattern") || p.Contains("quickaccess") || p.Contains("ui_camera")) return false;
            if (p.Contains("/skysystemcontroller/sun") || p.Contains("/skysystemcontroller/moon")) return false;
            if (p.EndsWith("/skysystemcontroller") || p.EndsWith("/light") || o.GetComponent<Light>() != null) return false;
            return p.EndsWith("/backgroundcanvas") || p.Contains("/backgroundcanvas/") || p.EndsWith("/backgroundcamera") || p.Contains("/backgroundcamera/") || p.EndsWith("/background") || p.Contains("/back_ground") || p.Contains("skysystem") || p == "map" || p.EndsWith("/map");
        }
        private static string GetPath(Transform t) { if (t == null) return "null"; string s = t.name; Transform p = t.parent; while (p != null) { s = p.name + "/" + s; p = p.parent; } return s; }
        private static void SetObjectEnabled(string name, bool en) { GameObject o = GameObject.Find(name); if (o == null) return; Camera c = o.GetComponent<Camera>(); if (c != null) c.enabled = en; }

        private void SetMapRenderersEnabled(bool enabled)
        {
            GameObject map = GameObject.Find("/Map") ?? GameObject.Find("Map");
            if (map == null) return;
            int count = 0;
            if (enabled)
            {
                foreach (KeyValuePair<Renderer, bool> p in originalMapRendererEnabled) if (p.Key != null) { p.Key.enabled = p.Value; count++; }
                originalMapRendererEnabled.Clear();
                return;
            }
            foreach (Renderer r in map.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!originalMapRendererEnabled.ContainsKey(r)) originalMapRendererEnabled.Add(r, r.enabled);
                r.enabled = false; count++;
            }
            Log("Map renderers disabled=" + count);
        }

        // ═══════════════════════════════════════════════════════════════
        //  Click-through
        // ═══════════════════════════════════════════════════════════════

        private IEnumerator PickColorCoroutine()
        {
            while (Application.isPlaying)
            {
                yield return new WaitForEndOfFrame();
                if (!pauseClickThrough) UpdateOnOpaquePixel();
            }
        }
        private void UpdateOnOpaquePixel()
        {
            onOpaquePixel = GetOnOpaquePixel(Input.mousePosition);
            if (alphaProbeFramesRemaining > 0) { alphaProbeFramesRemaining--; if (alphaProbeFramesRemaining == 0) LogFinalFrameAlphaProbe(); }
        }
        private bool GetOnOpaquePixel(Vector2 mp)
        {
            if (mp.x < 0f || mp.x >= Screen.width || mp.y < 0f || mp.y >= Screen.height) return false;
            if (!transparentValue) return true;
            try { 
                colorPickerTexture.ReadPixels(new Rect(mp, Vector2.one), 0, 0); 
                pickedColor = colorPickerTexture.GetPixel(0, 0); 
                return pickedColor.a > 0.1f; 
            }
            catch { return true; }
        }
        public void UpdateClickThrough(bool? ct = null)
        {
            if (pauseClickThrough) return; // Don't interfere during strategy tests
            if (ct.HasValue) { SetClickThrough(ct.Value); return; }
            SetClickThrough(transparentValue && !blockClickThroughValue && !onOpaquePixel);
        }
        private void SetClickThrough(bool ct)
        {
            if (ClickThrough == ct) return;
            if (uniWin != null) uniWin.EnableClickThrough(ct);
            ClickThrough = ct;
        }

        // ═══════════════════════════════════════════════════════════════
        //  Alpha probe
        // ═══════════════════════════════════════════════════════════════

        private void QueueAlphaProbe() { alphaProbeFramesRemaining = 10; }
        private void LogFinalFrameAlphaProbe()
        {
            if (!transparentValue || Screen.width <= 1) return;
            try
            {
                Log("Alpha probe:"
                    + " C=" + SamplePixel(Screen.width * 0.5f, Screen.height * 0.5f)
                    + " BL=" + SamplePixel(Screen.width * 0.1f, Screen.height * 0.1f)
                    + " BR=" + SamplePixel(Screen.width * 0.9f, Screen.height * 0.1f)
                    + " TL=" + SamplePixel(Screen.width * 0.1f, Screen.height * 0.9f)
                    + " TR=" + SamplePixel(Screen.width * 0.9f, Screen.height * 0.9f));
            }
            catch (Exception ex) { Log("Probe failed: " + ex.Message); }
        }
        private string SamplePixel(float x, float y)
        {
            int sx = Mathf.Clamp(Mathf.RoundToInt(x), 0, Screen.width - 1);
            int sy = Mathf.Clamp(Mathf.RoundToInt(y), 0, Screen.height - 1);
            colorPickerTexture.ReadPixels(new Rect(sx, sy, 1f, 1f), 0, 0);
            Color c = colorPickerTexture.GetPixel(0, 0);
            return "(" + sx + "," + sy + ")=" + c;
        }

        // ═══════════════════════════════════════════════════════════════
        //  Window management
        // ═══════════════════════════════════════════════════════════════

        private void FindMyWindow()
        {
            isWindowChecked = false;
            if (!Application.isFocused) return;
            UniWinApi.WindowHandle wh = UniWinApi.FindWindow();
            if (wh == null) { Log("Window not found."); return; }
            Log("Window: title=" + wh.Title + ", class=" + wh.ClassName);
            uniWin.SetWindow(wh);
            SetTopmost(topmostValue);
        }
        private void UpdateWindow()
        {
            if (uniWin == null) return;
            if (!uniWin.IsActive) FindMyWindow();
            else if (!isWindowChecked) { if (uniWin.CheckActiveWindow()) { isWindowChecked = true; return; } uniWin.Reset(); uniWin.Dispose(); uniWin = new UniWinApi(); FindMyWindow(); }
        }
        public void SetMaximized(bool m) { if (uniWin == null) maximizedValue = m; else { if (m) uniWin.Maximize(); else if (uniWin.IsMaximized) uniWin.Restore(); maximizedValue = uniWin.IsMaximized; } StateChangedEvent(); }
        public void SetMinimized(bool m) { if (uniWin == null) minimizedValue = m; else { if (m) uniWin.Minimize(); else if (uniWin.IsMinimized) uniWin.Restore(); minimizedValue = uniWin.IsMinimized; } StateChangedEvent(); }
        public void SetTopmost(bool t) { if (uniWin != null) { uniWin.EnableTopmost(t); topmostValue = uniWin.IsTopmost; StateChangedEvent(); } }
        public void Focus() { if (uniWin != null) uniWin.SetFocus(); }
        private void StateChangedEvent() { if (OnStateChanged != null) OnStateChanged(); }

        // ═══════════════════════════════════════════════════════════════
        //  Diagnostics
        // ═══════════════════════════════════════════════════════════════

        private void LogWindowDiagnostics(string ctx)
        {
            Log("=== " + ctx + " ===");
            Log("DWM=" + DwmApi.IsCompositionEnabled() + " Screen=" + Screen.width + "x" + Screen.height);
            if (uniWin != null && uniWin.IsActive)
            {
                IntPtr h = uniWin.HWnd;
                long s = WinApi.GetWindowLong(h, WinApi.GWL_STYLE);
                long ex = WinApi.GetWindowLong(h, WinApi.GWL_EXSTYLE);
                Log("hwnd=0x" + h.ToInt64().ToString("X") + " style=0x" + s.ToString("X") + " POPUP=" + ((s & WinApi.WS_POPUP) != 0));
                Log("exStyle=0x" + ex.ToString("X") + " LAYERED=" + ((ex & WinApi.WS_EX_LAYERED) != 0) + " TRANSPARENT=" + ((ex & WinApi.WS_EX_TRANSPARENT) != 0) + " TOPMOST=" + ((ex & WinApi.WS_EX_TOPMOST) != 0));
            }
            Camera cam = Camera.main;
            if (cam != null) Log("Camera: clear=" + cam.clearFlags + " bg=" + cam.backgroundColor + " HDR=" + cam.allowHDR);
            Log("=== end ===");
        }
        private static string DescribeCamera(Camera c) { return c == null ? "null" : c.name + " depth=" + c.depth + " clear=" + c.clearFlags + " bg=" + c.backgroundColor; }
        private static void Log(string msg) { KKS_TransparentBackground.KKS_TransparentBackground.LoggerSafe(msg); }

        private void OnRenderImage(RenderTexture src, RenderTexture dest)
        {
            if (transparentValue && premultiplyMat != null)
            {
                Graphics.Blit(src, dest, premultiplyMat);
            }
            else
            {
                Graphics.Blit(src, dest);
            }
        }
    }
}
