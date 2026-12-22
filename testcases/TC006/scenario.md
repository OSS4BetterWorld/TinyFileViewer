# TC006 — Theme Switching (Dark, Light, Custom)

- **Requirement**: Support Dark & Light default themes and allow adding custom themes.
- **Steps**:
  1. Launch `TinyFileViewer` (defaults to `Dark`).
  2. Switch `cmb_theme_selector` to `Light` and verify UI colors update immediately.
  3. Click `+ Theme` (`btn_add_custom_theme`) and select a custom `.xaml` ResourceDictionary.
- **Expected Result**: Theme switches dynamically without restarting.
- **Automated Coverage**: `ImageAndThemeTests.ThemeManager_SupportsDarkLightAndCustomThemes`.
