# R0009: Update Highlight - Allow User to Select Multi Color

## User Request
"update highlight: allow user to select multi color"

## Intent
Allow the user to select multiple colors when highlighting (instead of a single fixed highlight color).

## Working Scope
- Investigate existing highlight implementations in TinyFileViewer (CSV row/cell highlights, Markdown line/block highlights, Pinned file highlights).
- Identify which highlight feature(s) currently use a single color and need multi-color selection support.
- Update Domain models, Persistence (backward-compatible), ViewModels/Commands, and UI (color picker/selector) to support selecting multiple highlight colors.
- Add/update unit tests and verify with `dotnet test`.
