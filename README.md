# 🌸 Koikatsu Sunshine: Transparent Background 🌸

![Version](https://img.shields.io/badge/Plugin%20Version-20.08.05.1-blue.svg)
![Game](https://img.shields.io/badge/Game-Koikatsu%20Sunshine-pink.svg)
![Status](https://img.shields.io/badge/Status-Stable-brightgreen.svg)

This is a **Koikatsu Sunshine (KKS)** port of the original KK Transparent Background plugin. It allows you to make the Studio background completely transparent, letting you see your Windows desktop behind your characters.

This is extremely useful for VTubing, streaming, or tracing poses without needing a green screen!

---

## ✨ Features

* **Real Transparent Window**: Uses Windows DWM to create a genuinely transparent window, not a color key.
* **Alpha Premultiplication Fix**: Solves the severe "white glowing edge" and "snowflake" artifacts caused by Unity 2019's Linear Color Space rendering, ensuring hair and lace materials blend perfectly with your desktop.
* **Click-Through Mode**: Allows your mouse clicks to pass through the transparent parts of the window to interact with applications behind it.
* **UI Opacity Control**: Adjust how transparent the Studio UI panels are.

---

## 🛠️ Installation & Setup

**⚠️ IMPORTANT: You MUST follow step 2, or the transparency will not work!**

1. **Install the Plugin**: 
   Download the latest `KKS_TransparentBackground.dll` and place it in your `BepInEx\plugins` folder.
2. **Modify Boot Config (CRITICAL)**:
   Navigate to your game directory: `CharaStudio_Data\boot.config`.
   Open `boot.config` with a text editor (like Notepad) and add the following line to the very bottom:
   ```text
   force-d3d11-bitblt-model=1
   ```
   *(Why? Unity 2019 defaults to a modern DXGI Flip Model swapchain which prevents standard DWM window transparency. This forces Unity to use the legacy BitBlt model, making transparency possible again.)*

---

## 🎮 How to Use

1. Launch **CharaStudio**.
2. Look at the bottom-right corner of the screen for a button labeled **`Transparent BG`**.
3. Click it to toggle the transparent background!
4. *(Optional)* Press `F1` to open the BepInEx ConfigurationManager. Under `Transparent Background`, you can bind a **Hotkey** to toggle transparency without using the button.

---

## ⚠️ Known Issues & Limitations (Please Read)

Due to how Unity's Post-Processing V2 interacts with the transparent frame buffer, there are a few limitations:

* ❌ **Outline Thickness MUST NOT be 0**: In the `Scene Effect` -> `Line` (Outline) settings, do not set the thickness to exactly `0`. Doing so will cause severe Z-Fighting (flickering snowflakes) on character edges. Always keep it at a small value (e.g., `0.001` or `1`).
* ❌ **Depth of Field (DoF) is Incompatible**: Do not use the Depth of Field post-processing effect while the background is transparent. It will blur the background alpha channel and ruin the transparency.
* ⚠️ **Post-Processing Conflicts**: By default, the plugin disables most post-processing effects when transparency is active to prevent the screen from turning black/white. You can uncheck `Disable Post Processing` in the F1 settings to force them on, but be aware that many effects (like heavy Bloom) will corrupt the transparent background.

---

## 👨‍💻 Build Instructions

To compile the plugin yourself:

1. Restore NuGet packages: `nuget install packages.config -OutputDirectory packages`
2. Run the build script: `.\bitblt_test\Build-BitBlt.ps1`
3. The output DLL will be in `bitblt_test\bin\`.

---

### Credits
* Originally created for Koikatsu (KK) by Kirurobo.
* Ported, heavily modified, and fixed for Koikatsu Sunshine (KKS) by the current maintainers.
