# Settings Reference

This document describes each setting type shown in the module documentation under [`Modules/`](Modules/).

---

## Common Features

- **Reset (`R`)** — Most settings include a reset button on the right side of the row to restore the setting's default value.
- **Hover Tooltips** — Resting your cursor over a setting's label displays its tooltip description (when available).
- **Disabled State** — Some settings are greyed out and cannot be edited until a prerequisite option is enabled.

---

## Input Settings

- **`Bool`** — A simple ON/OFF toggle switch.
- **`Int`** — A whole-number setting with both a slider and a text input field. Supports optional logarithmic scaling and separate slider vs. typed bounds (typing lets you exceed the slider track up to the absolute min/max).
- **`Float`** — A decimal-number setting with both a slider and a text input field. Supports optional logarithmic scaling, configurable decimal precision, and separate slider vs. typed bounds.
- **`String`** — An editable text field. Some string settings support bracket variable autocomplete (e.g. `{player}`), escape sequences like `\n`, and rich text formatting.
- **`List<String>`** — A dynamic list of editable text entries supporting adding, editing, and removing items up to a configured maximum count. May also support bracket autocomplete variables.
- **`Color`** — A color input with a hex text field (`#RRGGBBAA` or `#RRGGBB` when alpha is disabled) and a clickable color swatch that opens a popup HSV color picker with Hue, Alpha (optional), hex readout, and presets.
- **`Bind`** — A hotkey/keybind setting. Click to listen for a key or key combination (chord), and press the desired keys to bind them.
- **`Vector2`** — Two decimal number fields (`X`, `Y`) representing a 2D coordinate or size.
- **`Vector2Int`** — Two whole-number fields (`X`, `Y`) representing an integer 2D coordinate, cell, or size.
- **`Vector3`** — Three decimal number fields (`X`, `Y`, `Z`) representing a 3D coordinate or vector.
- **`Vector3Int`** — Three whole-number fields (`X`, `Y`, `Z`) representing an integer 3D coordinate or vector.

---

## Action Settings

- **`Button`** — A clickable button that triggers a one-time action or opens an extra window (such as a custom tool or spawner GUI). Does not have a reset button.
- **`ButtonGroup`** — A horizontal row of segmented buttons for quickly switching between discrete modes or presets.

---

## Selection Settings

- **`Select<T>`** — A single-choice dropdown menu. Click to expand the list and choose one option.
- **`SingleSelect<T>`** — A single-choice setting that displays the currently selected option directly on its button. Clicking it opens a searchable modal selection window, with an optional **None** choice to clear the selection.
- **`MultiSelect<T>`** — A multi-choice setting that opens a searchable modal selection window where you can pick one or more items (up to the setting's max selection limit). In single-selection mode (`MaxSelection = 1`), clicking an option can close the window immediately.
- **`EntitySelect`** — A specialized multi-select setting for in-game entities (`Plant`, `Zombie`, `Bullet`, `PuPlant`, `PuZombie`, `PuBullet`, or `Custom`) featuring a searchable textured icon grid.

---

## Layout & Styling

- **`Category`** — A collapsible header bar that groups related settings together. Clicking the header expands or collapses the group.
- **`Label`** — Static informational text or live status output. Cannot be edited or reset.
- **`Section`** — A collapsible list of repeatable child setting groups (sections). Depending on the module's configuration, you can add or remove sections dynamically, and each section contains its own copy of the nested child settings.
- **`SectionToggle`** — Same as `Section`, with an **ON/OFF** toggle button directly on each section's header so individual sections can be enabled or disabled independently.
- **`Style`** — A collapsible composite group of visual styling sub-settings (such as text color, font size, alignment, font style, outline, background color, and word wrap), exposing only the options needed by that module.

---

## Screen-Space & World Settings

These settings temporarily hide the menu and let you pick or edit objects and shapes directly on the game canvas/lawn.

- **`GameObject`** — Click **Customize** to enter picking mode. Moving the mouse highlights matching game objects under the cursor; **Left-Click** selects one and **Right-Click / ESC** cancels.
- **`WorldPoint`** — Represents a single 2D world-space point (`Vector2`). Drag the handle in edit mode to reposition it.
- **`WorldLine`** — Represents a 2D world-space line segment defined by a start and end point. Drag either endpoint or the line body in edit mode.
- **`WorldPolyLine`** — Represents an open chain of connected 2D world-space points (similar to `EdgeCollider2D`). Drag vertices or the body, click edges to insert vertices, and use **Remove Vertex** mode in the top bar to delete points.
- **`WorldBox`** — Represents an axis-aligned 2D world-space rectangle (`Center` + `Size`, similar to `BoxCollider2D`). Drag corners, edges, or the box body in edit mode to resize and move it.
- **`WorldPolygon`** — Represents a closed, filled 2D world-space polygon (similar to `PolygonCollider2D`). Drag vertices or the body, click edges to insert vertices, and use **Remove Vertex** mode in the top bar to delete points.

### World Shape Editor Top Bar
When editing any `World*` shape setting, a top bar provides:
- **Color Picker Swatch** — Changes the shape's overlay color.
- **Remove Vertex** — Toggles click-to-remove mode for vertex points (on `WorldPolyLine` and `WorldPolygon`).
- **Display Area** — Controls whether the shape outline/fill remains visible as a click-through preview after exiting edit mode (on by default).
- **Done** — Saves changes and exits edit mode.
