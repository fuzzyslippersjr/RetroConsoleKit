# Retro Console Kit

Make your Unity 6 game look like it came out in 1997. PSX and N64 style rendering, plus CRT and VHS screens. Free and open source.

![Consumer TV, arcade monitor and VHS looks](docs/images/screens.gif)

| PSX | N64 |
|---|---|
| ![PSX look](docs/images/psx.png) | ![N64 look](docs/images/n64.png) |
| **Arcade monitor** | **VHS tape** |
| ![Arcade monitor](docs/images/arcade.png) | ![VHS tape](docs/images/vhs.png) |

## What you get

- **Console looks:** PSX, PSX Horror, N64
- **Screens:** Clean Pixels, Consumer TV, Arcade Monitor, VHS Tape
- Vertex jitter, texture warping, 15-bit color, dithering, N64-style texture filtering and fake chrome
- A setup window, a demo scene and a material converter
- One button that puts your original materials back

## You need

- **Unity 6** (6000.0 or newer)
- **Universal Render Pipeline (URP) 17** or newer

It does not work with the Built-in Render Pipeline, HDRP or URP Compatibility Mode.

## Install

1. Download `RetroConsoleKit-0.1.unitypackage` from the [Releases page](../../releases).
2. In Unity, choose **Assets > Import Package > Custom Package** and pick the file.
3. Open **Tools > Retro Console Kit > Setup Window**.

You can also copy the `Assets/RetroConsoleKit` folder into your own project's `Assets` folder.

## Use it

1. Pick a console look and a screen.
2. Press **Set Up This Scene**.
3. Press **Convert Scene Materials**.

Want to try it first? Press **Create Demo Scene**, then Play. The [kit guide](Assets/RetroConsoleKit/README.md) covers tips, scripting and how to undo everything.

## Known limits in 0.1

- Terrain, particles, sprites and text get the screen effects, but not jitter or warping yet.
- Normal, metallic and smoothness maps are not used on converted materials.
- Only the main light casts shadows on converted materials.
- Back up your project, or commit it, before converting materials in a real scene.

**Flicker warning:** VHS effects and Interlace Flicker can bother or harm photosensitive players. Give players a way to turn them off.

## Help out

Found a bug or want a feature? Open an issue. Please include your Unity version, URP version and a screenshot. Pull requests are welcome.

## About

Made by Clint Magzul of Fuzzy Slippers Studio, with Claude's help. The pictures here were rendered with the kit's own shaders.

Released under the [MIT License](LICENSE). Use it in anything, including games you sell. Just keep the license notice with the code.

Not affiliated with or endorsed by Sony, Nintendo or Unity. Console names only describe the style.
