# Test Case TC009: Pinned File Color Highlight

## Preconditions
- TinyFileViewer is launched and displaying the Document Center.
- At least one file is pinned in the active pinned document group.

## Scenario Steps

### 1. Set a Preset Highlight Color via Color Picker Button
1. Locate a pinned file row (`sc_pinned_row`) in `sp_pinned_files`.
2. Click the circular color indicator button (`sc_color_btn`) next to `Open`.
3. **Expected**: A themed highlight color picker popup (`sc_color_picker_popup`) opens below the button showing 7 preset color swatches (`Amber`, `Emerald`, `Blue`, `Rose`, `Violet`, `Cyan`, `Pink`), a custom hex input (`txt_pinned_custom_hex`), `Apply`, and `Clear`.
4. Click the `Amber` swatch (`#F59E0B`).
5. **Expected**:
   - The popup closes.
   - The pinned file row displays an amber tinted background, an amber left accent stripe (`4px`), and an amber border.
   - The color indicator dot updates to solid amber.
   - Status bar displays `Highlighted '<filename>' (Amber)`.

### 2. Set a Custom Hex Color
1. Click the color indicator button (`sc_color_btn`) on the pinned file row.
2. Enter `#14B8A6` in `txt_pinned_custom_hex` and press `Enter` (or click `Apply`).
3. **Expected**:
   - The pinned file row updates to the custom teal tint and border.
   - Status bar displays `Highlighted '<filename>' (#14B8A6)`.

### 3. Verify Persistence & Theme Switching
1. Switch between Dark and Light themes in `cmb_theme_selector`.
2. **Expected**: The pinned file highlight remains legible and visually distinct in both themes.
3. Restart TinyFileViewer.
4. **Expected**: The pinned file retains its `#14B8A6` highlight color.

### 4. Clear Highlight & Right-Click Context Menu
1. Right-click the pinned file row, hover `Highlight Color`, and click `Clear Highlight` (or click `Clear` in the color picker popup).
2. **Expected**:
   - The pinned file row returns to the default `BgElevatedBrush` / `BorderSubtleBrush` styling.
   - Status bar displays `Cleared highlight for '<filename>'`.
