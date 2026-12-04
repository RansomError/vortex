# F2 Key Fix

A small Windows utility for laptops: detect the key signal produced by pressing **F2 without holding Fn**, then translate that signal into a standard F2 keystroke.

## How to use

1. Download and run **F2KeyFix.exe**.
2. Click **Detect F2 key**.
3. Press the laptop's F2 key without holding Fn.
4. If an input is detected, click **ON**.
5. Press F2 in File Explorer or Roblox Studio to test renaming.
6. Click **OFF** to stop remapping.

The detected key is saved in the current Windows user profile. The app must remain running while the feature is ON; minimizing it is fine.

## Important hardware limitation

The Fn key is normally handled by the laptop keyboard controller or firmware and is not sent to Windows as a separate key. This app does not simulate the physical Fn key. Instead, it remaps the keyboard event Windows receives when F2 is pressed without Fn.

Some laptops handle brightness or other hotkeys entirely in firmware and send no interceptable keyboard event to Windows. On those models, detection may not find anything and this app cannot force the hardware to behave differently. The correct fix then depends on the laptop manufacturer and exact model (Fn Lock / Function Key Behavior / Action Keys Mode).

No registry changes, driver installation, administrator access, or network connection are required.

## Build

The GitHub Actions workflow builds a self-contained Windows x64 executable on every push to the main branch and on manual workflow dispatch. Download it from the workflow run's **Artifacts** section.

The published executable is a compressed self-contained single file.

## Compatibility

- Windows 10/11 x64
- .NET 8 Windows Forms (bundled into the published single-file executable)
- No third-party runtime dependencies
