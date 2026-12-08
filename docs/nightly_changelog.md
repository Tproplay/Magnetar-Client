**Supported Game version:** `4.2`

## Changelogs

- changed "Titanium" to "Prismatic" in `Gods Evolved Hack`
- New Modules: `Custom Plant Data`, `Custom Zombie Data`, `Custom Recipes`, `Cooldown Display`, `Scratch-Off Hack`, `Auto Scratch`, `Chest Preset`, `No Chest Storage Limit`
- Added `StyleSetting` to generalize customizable typography, colors, outlines, and alignment for IMGUI and TextMeshPro
- Added `GameObjectSetting<T>` (`EntitySelectSetting<T>`) and `GameObjectPickerManager` to allow selecting and highlighting any GameObject or component on the lawn interactively with the cursor
- Vanilla Mode now hides the Modules that are not allowed to turn on
- Updated to game version 4.2
- Added `SingleSelectSetting` (`SingleSelectSetting<T>` / `StringSingleSelectSetting`) to display the selected option directly on the button and open the searchable selection modal with an optional `None` choice
- Added `CustomWindow` and `CustomWindowManager` (`Module.AddCustomWindow`) to allow modules and addons to open additional draggable, scrollable custom windows alongside the settings window
- Made modules also affect the new Parallel Universe mode
- Magnetar Client now auto updates when closed the game and also includes the addons

## Bugfixes

- Escape key didn't worked while `Custom Keybind` module was active
- Pressing Escape while a Bind Setting was focused triggered the settings window Escape instead of just unfocusing the Bind Setting
- Menu's show/hide key worked while focused on a text field
- Color tag inside Text fields lead to weird functionality
- Fixed literal `\n` in format strings not creating line breaks in TextMeshPro
- Restored colored curly bracket syntax highlighting in text fields without swallowing rich text tags or misaligning cursor navigation
- Fixed a bug where the Toggle Slow Mode of `Custom Keybind` won't trigger in normal levels
- Fixed clicks on buttons and controls inside the module settings window bleeding through to background
- Fixed a crash on android

## Others

- Nightly build now include BepInEx and Android(Not auto-updated) as well
