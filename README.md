# Koikatsu Sunshine Transparent Background Plugin

A BepInEx plugin that makes the background of the Koikatsu Sunshine Studio (CharaStudio) transparent, allowing characters to float on your desktop.

## Installation

1. Make sure you have **BepInEx** installed for Koikatsu Sunshine.
2. Download the latest `KKS_TransparentBackground.dll` from the [Releases](../../releases) page.
3. Place `KKS_TransparentBackground.dll` into your `BepInEx\plugins\` folder.
4. **CRITICAL STEP**: You must force the game to use the DX11 BitBlt model instead of the Flip model (otherwise the background will be black). 
   - Open your game directory.
   - Go to `CharaStudio_Data`
   - Open `boot.config` with a text editor.
   - Add the following line to the end of the file:
     `force-d3d11-bitblt-model=1`

## Usage

1. Launch CharaStudio.
2. In the bottom-right corner of the screen, you will see a `Transparent BG` button.
3. Click it to toggle the background transparency.
4. Your character will now render directly over your Windows desktop!

## Known Issues

- **Mouse Click-Through is not fully supported**: Because of limitations with the DX11 BitBlt SwapChain and Unity 2019, making the window natively click-through while keeping characters clickable causes severe rendering artifacts. 
- **White/Grey Fringing on Semi-Transparent Edges**: You may notice a white or grey outline around hair, eyelashes, or semi-transparent clothing. This is caused by a conflict between Unity 2019's Linear Color Space rendering and Windows DWM (Desktop Window Manager) expecting Pre-multiplied Alpha. KKS shaders output straight alpha intended for opaque backgrounds, which causes artifacts when composed directly against a transparent desktop. This is a known limitation of porting older transparent background techniques to newer Unity engines.

## Source Code
The source code provided in this repository is built against Koikatsu Sunshine assemblies and standard BepInEx libraries.
