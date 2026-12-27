# Retro Console Kit 0.1

PSX and N64 style rendering, plus CRT and VHS displays, for Unity 6 with URP.

## Quick start

1. Open **Tools > Retro Console Kit > Setup Window**.
2. Pick a console look and a display look, then press **Set Up This Scene**.
3. Press **Convert Scene Materials**.

To see it without touching your own scene, press **Create Demo Scene**, then Play.

## How it works

| Part | What it does | Needs converted materials? |
|---|---|---|
| Console picture | Low resolution, 15-bit colour, dithering, 4:3 | No |
| Television | Curvature, scanlines, phosphor mask, colour bleed, VHS wear | No |
| 3D hardware | Vertex jitter, texture warping, texture filtering, vertex lighting | Yes (Retro Lit shader) |

All settings are on the **Retro Console Volume** object. It is a normal URP volume, so you can use local
volumes to change the look per room (a VHS look in a flashback, for example).

## Look guide

- **PSX**: jittering vertices, warping textures, hard pixels, crosshatch dithering.
- **PSX Horror**: the same, less colour, smaller textures, stronger jitter. Add distance fog.
- **N64**: steady vertices, correct perspective, tiny textures with the three-point smear, soft edges.
  Try **Fake Chrome** on a material with a sphere map picture.

## Tips

- **Floors and walls warp too much?** Add more polygons to them, as the original developers did, or lower
  **Texture Warp** on that material.
- **HD textures**: *Max Texture Size* shrinks them on the fly. It uses mipmaps, so keep
  *Generate Mip Maps* on in the texture's import settings.
- **UI**: Screen Space - Overlay canvases stay sharp. Use Screen Space - Camera to push UI through the effect.
- **Choppy animation**: add **Retro Animation Stepper** next to an Animator.
- **Frame cap**: add **Retro Frame Rate** to any object.

## Changing looks from code

```csharp
using FuzzySlippers.RetroConsole;

public RetroConsoleController retro; // on the Retro Console Volume object

retro.SetConsole(RetroConsoleLook.N64);
retro.SetDisplay(RetroDisplayLook.ArcadeMonitor);
retro.SetEffectEnabled(false);
retro.Settings.scanlines.Override(0.8f);
```

## Undoing everything

**Restore Originals** puts your materials back at any time. **Uninstall Renderer Feature** removes the kit from
your URP renderers. Then delete the volume object, `RetroConsoleKit` and `RetroConsoleKit_Generated`.

## Limits in this version

- Unity 6 (URP 17) or newer. No Built-in Render Pipeline, no HDRP, and no URP Compatibility Mode.
- Terrain, particles, sprites and text get the picture and television effects, but not jitter or warping.
- Additional lights do not cast shadows on Retro Lit surfaces. The main light does.
- Light layers, light cookies, SSAO, decals and Adaptive Probe Volumes do not affect Retro Lit.
- Normal, metallic and smoothness maps are dropped when converting. That hardware had none.

## Player comfort

**Interlace Flicker** alternates lines every frame. No preset uses it. Flicker and VHS effects can be
uncomfortable or unsafe for photosensitive players, so give players a way to turn them off.
