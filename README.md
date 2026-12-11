# Studio Wheel Zoom

Mouse-wheel dolly zoom for **Honey Select 2 — Studio NEO V2**, with guards for
the studio UI, gizmos and the Extra Move Axis wheel zone.

**Status:** stable — v0.1.1 tested in game on 2026-12-11.

## What it does

Studio NEO V2 already contains a wheel-zoom implementation in
`Studio.CameraControl.InputMouseWheelZoomProc`, but never enables it:
`CameraControl.Awake` initialises `zoomCondition` to `false`. This plugin
installs a condition that enables it only when the cursor is over the 3D
viewport, and makes the step proportional to the current camera-to-pivot
distance.

The dolly itself is still executed by the game's own code. With **Camera
Control** installed, an active camera object follows the studio camera, so it
follows this zoom too.

- Wheel up = zoom in, wheel down = zoom out.
- Progressive step: 12% of the distance per notch by default.
- Shift = fine step, Ctrl = fast step (both configurable).
- No zoom while the cursor is over a studio window, menu, button, scrollbar or
  slider — wheel scrolling inside the UI keeps working.
- No zoom while a move/rotate/scale gizmo is being dragged.
- No zoom in the bottom-right zone used by **Extra Move Axis**, where the wheel
  cycles FK bones.

## Requirements

- Honey Select 2 with Studio NEO V2 (`StudioNEOV2.exe`)
- BepInEx 5.4.x

## Installation

1. Download `StudioWheelZoom.dll` from the latest release.
2. Copy it to `BepInEx\plugins\`.
3. Launch `StudioNEOV2.exe`.

The configuration file is created on first launch:
`BepInEx\config\com.totaldecay78.studiowheelzoom.cfg`.

## Configuration

Open the BepInEx Configuration Manager in game (F1 by default), then
**Plugin / mod settings → Studio Wheel Zoom**.

| Key | Default | Effect |
|---|---|---|
| `General / Enabled` | `true` | Enable wheel zoom |
| `Zoom / Step per notch (%)` | `12` | Percentage of the camera distance per notch (1–50) |
| `Zoom / Fine multiplier (Shift)` | `0.25` | Multiplier while Shift is held |
| `Zoom / Fast multiplier (Ctrl)` | `3` | Multiplier while Ctrl is held |
| `Zoom / Invert direction` | `false` | Reverse wheel direction |
| `Compatibility / Block when pointer is over UI` | `true` | UGUI guard |
| `Compatibility / Block while moving a gizmo` | `true` | Gizmo-drag guard |
| `Compatibility / Block near Extra Move Axis gizmo` | `true` | Bottom-right FK bone-scroll guard |

## Compatibility

- **Camera Control** (`darkseraph.cameracontrol`): compatible. It keeps the
  active camera object unlocked and synchronised with the studio camera.
- **Camera Nav** (`com.albatrosslabs.hs2.cameranav`): compatible with
  `Navigation scheme = Vanilla`. In Unity/Blender schemes Camera Nav handles the
  wheel itself and this plugin does not interfere.
- **Extra Move Axis** (`HS2_StudioExtraMoveAxis`): its bottom-right wheel zone
  is excluded so bone cycling and camera zoom never fire on the same notch.

## Build

The project references assemblies from the game installation, which are not
redistributed here.

```bash
dotnet build -c Release -p:GameDir="C:\Path\To\Honey Select 2"
```

The DLL is written to `bin/Release/StudioWheelZoom.dll`. The .NET 8 SDK is
enough: `Microsoft.NETFramework.ReferenceAssemblies` supplies the net472
reference assemblies.

## Limitations

- The UI guard uses Unity's UGUI event system. IMGUI overlays from other plugins
  (Material Editor, RuntimeUnityEditor, ConfigurationManager) are not detected
  in v0.1; the wheel can still zoom the camera behind them.
- An active camera object can only be zoomed while the studio camera is
  unlocked (Camera Control enabled, Alt lock off). In the game's locked-camera
  mode all camera controls are disabled, and this plugin does not force them.
- Wheel zoom changes the view, not scene keyframes; it does not create an undo
  entry for the camera object.

## License

MIT — see [LICENSE](LICENSE).
