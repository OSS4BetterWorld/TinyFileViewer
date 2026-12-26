# TinyFileViewer — Grand Design

A lightweight, high-performance Windows desktop file viewer and focused editor built on **.NET 10 WPF** following **Clean Architecture**. Designed for instant inspection of small and multi-hundred-megabyte files without heavy IDE overhead.

---

## 1. Objectives & Design Goals

| Objective | Summary |
|---|---|
| **Lightweight & Fast** | Open plain text, logs, code, CSV, Markdown, images, Office docs, PDF, HTML, and SQLite files rapidly with low memory footprint. |
| **Large-File Resilience** | Use byte-offset line indexing, LRU page/row/image caching, and UI virtualization instead of loading entire large files into visual trees. |
| **Unified Multi-Format UX** | Single tabbed workspace with Document Center, Dual Section split view, multi-file diffing, and format-aware viewing/editing. |
| **Safe, Non-Destructive Defaults** | Read-only by default; explicit Edit Mode toggle with encoding/BOM/EOL preservation, atomic temp-file writes, and unsaved-changes guards. |
| **Testable & Extensible** | Pure C# `Domain` and `Application` layers decoupled from WPF UI; pluggable viewer controls, image operations, themes, and syntax definitions. |
| **Observable** | Built-in OpenTelemetry-compatible tracing (`System.Diagnostics.ActivitySource`) with an in-memory ring buffer. |

---

## 2. System Architecture

```mermaid
flowchart TB
    P["Presentation (WPF)<br/>MainWindow, Controls, Virtualization, Themes"]
    A["Application<br/>Interfaces, Services, ViewerTelemetry"]
    I["Infrastructure<br/>Files, Parsing, Caching, Persistence, ImageProcessing, Themes"]
    D["Domain<br/>Models, Enums, Value Objects (Pure C#)"]

    P --> A
    P --> D
    P --> I
    I --> A
    I --> D
    A --> D
```

### Layer Responsibilities
- **`Domain/`**: Pure C# entities, records, enums, and value objects (`FileKind`, `AppDataState`, `RawImageBuffer`, `SyntaxLanguage`, `TextAttentionConfig`, `PinnedFileHighlightPalette`, etc.). Zero UI dependencies.
- **`Application/`**: Interfaces (`CoreInterfaces.cs`, `EditingInterfaces.cs`), domain workflows/services (diffing, search, folding, line stats, tabular filtering/export/mutation, dual-section store & auto-compare, text sync, pinned sorting/selection, image edit history), and `ViewerTelemetry`.
- **`Infrastructure/`**: Concrete I/O and platform adapters (`PagedTextFileSource`, `LineOffsetIndexer`, `VirtualizedCsvSource`, `TextDocumentService`, `XlsxWorkbookReader/Writer`, `DocxDocumentReader`, `SqliteDatabaseReader`, `CodeSyntaxHighlighter`, `Rfc4180CsvParser`, `SimpleMarkdownParser`, `SqlQueryAnalyzer`, `ImageOperationRegistry`, `ImageCacheService`, `WpfImageCodecService`, `WpfClipboardService`, `JsonAppDataStore`, `ThemeManager`, `LruCache<TKey,TValue>`).
- **`Presentation/`**: `MainWindow`, 12+ viewer/editor controls implementing `IDocumentViewerControl` / `IEditableDocumentControl`, dialogs, virtualizing panel helpers (`VirtualizingTextLineList`, `VirtualizingCsvRowList`, `VirtualizingSqlFieldList`), and runtime `ResourceDictionary` themes.

### Design Patterns Applied
| Pattern | Usage |
|---|---|
| **Strategy / Table-Driven Registry** | `FileTypeDetector` extension→`FileKind` map; `CodeSyntaxHighlighter` language table; `ImageOperationRegistry` (20 registered `IImageOperation` strategies). |
| **Virtual Proxy / Lazy Paging + LRU** | `PagedTextFileSource` + `LineOffsetIndexer` + `LruCache<TKey,TValue>`; `VirtualizedCsvSource`; `ImageCacheService`. |
| **Memento** | `ImageEditHistory` bounded snapshot stack for undo/redo and accurate dirty tracking. |
| **Repository / Atomic Persistence** | `JsonAppDataStore` writing to `.tmp` then atomically replacing `%LOCALAPPDATA%\TinyFileViewer\appdata.json`. |
| **Coordinator / Mediator** | `TextSyncCoordinator` (cross-tab cursor sync), `DualSectionAutoCompareService`, `LatestSearchRunner` (cancellation-safe latest-wins search). |
| **Dynamic Theme Factory** | `ThemeManager` hot-swapping `MergedDictionaries[0]` at runtime. |

### Technology Stack & External Dependencies
- **Platform / Runtime**: Windows desktop, `net10.0-windows`, WPF (`UseWPF=true`), Nullable enabled.
- **NuGet Packages**:
  - `Microsoft.Data.Sqlite.Core` `8.0.8` + `SQLitePCLRaw.bundle_green` `2.1.10` (SQLite read-only inspection)
  - `Microsoft.Web.WebView2` `1.0.4314.35` (HTML live preview & embedded PDF viewing)
- **Built-in .NET**: `System.IO.Compression.ZipArchive` + `System.Xml.Linq` (zero-dependency XLSX read/write & DOCX read), `System.Text.Json`, `System.Diagnostics.ActivitySource`.
- **Tests**: `tests/TinyFileViewer.Tests` (xUnit `2.9.3`, `Microsoft.NET.Test.Sdk` `17.14.1`, **35 test files**); manual UI scenarios in `testcases/` (**37 scenario folders**).

---

## 3. Software Requirements

### 3.1 Supported File Formats (`FileKind`)
| Kind | Extensions | Capabilities |
|---|---|---|
| **Text** | `.txt`, `.log` (and unknown fallback) | Virtualized view, syntax-free stats/folding, search + include/exclude, Attention Lines, Text Sync, Edit Mode. |
| **Code** | `.cs`, `.py`, `.js`, `.jsx`, `.ts`, `.tsx`, `.json`, `.xml`, `.xaml`, `.csproj`, `.props`, `.targets`, `.config`, `.css`, `.scss`, `.yaml`, `.yml`, `.ini`, `.cfg`, `.toml`, `.sql`, `.ps1`, `.sh`, `.bash`, `.go`, `.rs`, `.c`, `.cpp`, `.h`, `.hpp`, `.java`, `.kt`, `.rb`, `.php`, `.lua` | Syntax highlighting (**18 language definitions** including Plain Text & HTML), code folding, SQL side panel (`SELECT`/`WHERE`/`INSERT` key-value extraction), Edit Mode. |
| **Markdown** | `.md`, `.markdown`, `.mdown` | Rendered & raw views, block/line color highlights, click-to-copy sections, zoom/pan, Edit Mode with debounced live split preview. |
| **HTML** | `.html`, `.htm`, `.xhtml`, `.shtml`, `.svg` | WebView2 rendered preview, syntax-highlighted source view, Edit Mode with 300 ms debounced live split preview. |
| **CSV / TSV** | `.csv`, `.tsv` | RFC 4180 multi-delimiter (`,`, `;`, `\t`, `|`) virtualized grid, row/column/cell highlights, search + include/exclude, value filter with occurrence counts, column visibility & exclusion, auto-hide empty cols, per-file display range, export selection (clipboard/file), delete column (overwrite/Save As), Edit Mode. |
| **XLSX** | `.xlsx` | Multi-sheet viewer (no Excel/COM required), sheet visibility/exclusion/deletion, row/column/cell highlights, search + include/exclude, cell-value filter with counts, column visibility/exclusion, auto-hide empty cols, per-sheet display range, export selection, overwrite/Save As via `XlsxWorkbookWriter`. |
| **DOCX** | `.docx` | Read-only OpenXML document viewer (paragraphs, hyperlinks via relationships). |
| **PDF** | `.pdf` | Read-only embedded WebView2 Chromium PDF viewer with graceful fallback panel if WebView2 fails. |
| **SQLite** | `.db`, `.sqlite`, `.sqlite3`, `.db3`, `.s3db` | Strictly read-only (`SqliteOpenMode.ReadOnly`, pooling off): schema browser (tables, views, columns, PK, row counts), paged table viewer with text filter, ad-hoc read-only SQL query execution, BLOB/NULL formatting. |
| **Image** | `.png`, `.jpg`, `.jpeg`, `.bmp`, `.gif`, `.webp`, `.tif`, `.tiff`, `.ico` | Unlocked LRU-cached loading (`BitmapCacheOption.OnLoad`), zoom/pan, click-to-copy, **20 editing operations** (Geometry: Crop, Resize, Rotate 90°/180°, Rotate Free, Flip; Background: Remove BG, Fill BG, Add Border; Tone/Color: Brightness, Contrast, Saturation, Hue Shift, Color Temperature, Gamma, Auto Enhance; Effects: Grayscale, Sepia, Invert; Filters: Gaussian Blur, Sharpen), eyedropper, compare original, bounded undo/redo, format-aware Save / Save As. |

### 3.2 Core Functional Requirements
- **Document Center, Workspaces & Pinned Groups**
  - Recent documents history (max 25, persisted) inheriting highlight color from pinned groups.
  - Multiple **Workspaces** (each with pinned groups, shared group references, and optional custom color palette).
  - **Pinned Document Groups**: create, rename, delete, sort (`Default`, `TypeAsc`, `TypeDesc`), share to target workspace or public-to-all (`IsPublic`), move documents across groups.
  - File Explorer–style selectable cards (multi-select, open selected, unpin, batch set highlight color from 12 built-in presets or custom hex, `Shift` + Open/double-click stays in Document Center).
  - File Rename (`F2`) automatically migrates paths across Recent, Pinned/Shared Groups, CSV/XLSX/Markdown highlights, and Attention Line source references.
- **Tab Management & Dual Section View**
  - Multi-tab strip with Pin All, Close All, and tab context menu (Compare With…, Compare All, Compare All same type, Move to Section 1/2). Pinned color shown as bottom border line; full border highlight reserved for active tab; Unpin button hidden on pinned tabs.
  - **Dual Section View**: resizable split panes (Horizontal `Left | Right` or Vertical `Top / Bottom`), independent tab lists per section, drag-and-drop onto window or specific section.
  - **Auto-Compare Banner**: automatically detects when active tabs across both sections share the same filename; offers inline diff toggle or Open Diff Tab.
- **File Comparison**
  - Pairwise diff (`FileCompareControl`) using Myers `O(ND)` algorithm with modified-line pairing and SHA-256 binary metadata comparison.
  - Multi-file N-way diff (`MultiFileCompareControl`) aligned against a selectable baseline.
  - Configurable compare options including per-line **start/end character offsets**.
  - Line wrap toggle (`Alt+Z`), diff navigation (`F7` / `Shift+F7`), and bottom **Line Compare Viewer** panel displaying the selected aligned row.
- **Text Intelligence & Editing**
  - Search (`F3`), navigate matches (`F5` / `Shift+F5`), multi-term delimiters (`,`, `;`, `|`), and **Include Only / Exclude Only** line filtering.
  - **Attention Lines**: per-filename highlighted line list with cross-file comparison statuses (`Match`, `Different`, `MissingInSource`, `MissingInTarget`), `Shift+V` (overwrite paste from source), and `Shift+I` (insert from source).
  - **Text Sync Editing**: synchronizes selected line (View Mode) or caret position (Edit Mode) across open text tabs.
  - **Line Wrap Mode** (`Alt+Z`) in text viewer, editor, pairwise compare, and multi-compare.
  - **SQL Side Panel**: collapsible right-side panel extracting field/value pairs from the selected SQL line (`SELECT`, `WHERE`, `INSERT`) using a virtualized list.
  - **Longest Line Indicator**: clickable status bar metric jumping straight to the longest line.
  - **Edit Mode** (`Ctrl+E` / `F2`): preserves original encoding, BOM, and line endings (`CRLF`/`LF`/`CR`); atomic save (`Ctrl+S` / `Ctrl+Shift+S`); toast notification and automatic return to Read-Only mode on save; unsaved-changes prompts on close/mode switch.
- **Observability & Data Persistence**
  - `ViewerTelemetry` (`ActivitySource("TinyFileViewer", "1.0.0")`) records key operations (file load, page load, diff, SQLite, image ops, save) into an in-memory ring buffer.
  - `JsonAppDataStore` persists state (recent docs, workspaces, groups, shared groups, CSV/XLSX/Markdown highlights, tabular view configs, attention configs) atomically to `%LOCALAPPDATA%\TinyFileViewer\appdata.json`.

---

## 4. Constraints, Limits & Thresholds

### 4.1 Hard System Limits (from Implementation)
| Component | Constant / Parameter | Value |
|---|---|---|
| **Window Size** | `Width × Height` (Default / Min) | `1220 × 780` / min `960 × 520` |
| **Text Paging** | `LineOffsetIndexer.BufferSize` | `65,536` bytes (64 KB) |
| **Text Paging** | `PagedTextFileSource` `pageSize` / `cacheCapacity` | `200` lines/page / `64` pages (12,800 lines cached) |
| **Text Editing** | `TextDocumentService.WarningSizeBytes` | `10 MB` (warning prompt) |
| **Text Editing** | `TextDocumentService.MaxEditableSizeBytes` | `50 MB` (hard edit cap) |
| **Text Search** | `TextSearchService.DefaultMaxMatches` | `50,000` matches |
| **Code Folding** | `CodeFoldingService.DefaultMaxScanLines` | `50,000` lines |
| **Line Stats** | `TextLineStatsService.DefaultMaxScanLines` | `250,000` lines |
| **Text Precompute** | `TextFileViewerControl` `maxPrecomputeLines` | `50,000` lines |
| **Markdown Preview** | `LargeMarkdownThresholdBytes` | `2 MB` |
| **HTML Live Preview** | `MaxLivePreviewChars` / debounce | `1,500,000` chars / `300 ms` |
| **SQL Preview / Analyzer** | `MaxSqlPreviewChars` (viewer) | `256,000` chars |
| **SQL Analyzer** | `MaxInputChars` / `MaxTokens` / `MaxPairsPerClause` / `MaxFormattedValueLength` | `512,000` chars / `50,000` tokens / `500` pairs / `500` chars |
| **File Compare** | `FileCompareService.MaxMyersEditDistance` | `4,000` |
| **Multi-Compare** | `MinColumnWidth` | `280 px` |
| **CSV Row Cache** | `VirtualizedCsvSource.rowCacheCapacity` | `2,000` rows |
| **SQLite Reader** | `ReadTableRowsAsync` default / clamped limit | `500` / `[1, 5,000]` rows |
| **SQLite Reader** | `ExecuteReadOnlyQueryAsync` default / clamped limit | `1,000` / `[1, 10,000]` rows |
| **Image Cache** | `ImageCacheService` LRU capacity | `16` decoded bitmaps |
| **Image Edit History** | `ImageEditHistory` `maxEntries` (default / min) | `25` snapshots / min `2` |
| **Image Zoom** | `ImageViewerControl.SetZoom` | `0.1× – 8.0×` (`10% – 800%`) |
| **Image Operations** | Blur `Radius` / Tolerance / Feather / Hue / Brightness-Contrast-Sat-Temp / Gamma / Sharpen | `1–20` / `0–150` / `0–10` / `-180..180` / `-100..100` / `0.2–3.0` / `0–200` |
| **Recent Documents** | `JsonAppDataStore.MaxRecentDocuments` | `25` entries |
| **Telemetry Buffer** | `ViewerTelemetry` recent spans ring buffer | `200` entries |

### 4.2 Technical & Operational Constraints
- **OS Lock-in**: Windows-only due to WPF (`net10.0-windows`) and WebView2 runtime dependency.
- **WebView2 Dependency**: PDF viewing and HTML rendered preview require the Microsoft Edge WebView2 runtime; PDF control degrades to a fallback panel if unavailable.
- **Full-Buffer Limits**: Text editing, Myers diffing (`File.ReadAllLinesAsync`), and multi-file compare operate in memory (edit capped at 50 MB; Myers edit distance capped at 4,000).
- **Read-Only Formats**: `.pdf`, `.docx`, and `.sqlite`/`.db` are strictly read-only.
- **Tabular Mutation Guards**: Cannot delete the last remaining column (CSV/XLSX) or last remaining sheet (XLSX).
- **Single-User Local Storage**: All settings/highlights/workspaces live locally in `%LOCALAPPDATA%\TinyFileViewer\appdata.json` with no cloud sync or authentication.
- **No Unbounded Background Locks**: Image loading uses `BitmapCacheOption.OnLoad` and SQLite uses `Pooling = false` so source files stay unlocked for rename/delete.
- **Workspace/Group Invariant**: At least 1 workspace and 1 pinned group per workspace must always exist (`DeleteWorkspace` / `DeletePinnedGroup` guard).
- **Code/Data Exclusion**: Build/runtime ignores `.next`, `node_modules`, `dist`, `bin`; `.csproj` excludes `tests/**`, `testcases/**`, `.agent_works/**`, `.designs/**`.

---

## 5. UI/UX Design Specification

### 5.1 Spatial Layout & Information Hierarchy
1. **Top Header Toolbar** (`tb_main_header`, `sc_toolbar`):
   - Left: `Document Center`, `Open File...`, `Compare...`, `Dual View` toggle, `Horizontal/Vertical` toggle (contextual), `WorkspacePickerControl`, active `FileKind` badge.
   - Right: `Edit Mode` toggle, `Text Sync` toggle, `Click to Copy` toggle, Theme dropdown (`cmb_theme_selector`), `+ Theme` importer.
2. **Document Tabs Strip** (`border_tab_strip`, hidden on Home): scrollable tab list with `Pin All` and `Close All` actions.
3. **Viewer Host** (`grid_viewer_host`): hosts `DocumentCenterControl`, single active tab (`grid_tab_content`), or `grid_dual_container` (auto-compare banner + resizable `GridSplitter` + two independent tab strips/panes + optional inline diff overlay).
4. **Non-Blocking Toast Popup** (`toast_notification`, `sc_toast`, `ZIndex=100`): bottom-right confirmation for saves and actions.
5. **Bottom Status Bar** (`sb_main_status`, `sc_status_bar`): file path/context (left), clickable longest-line jump link (center-right), status/row-count metrics (right).

### 5.2 Theming & Visual Tokens
- **Built-in Themes**: **Dark** (default, `DarkTheme.xaml`) and **Light** (`LightTheme.xaml`), plus runtime custom `.xaml` theme import (`ThemeManager.RegisterCustomTheme`).
- **Core Semantic Brushes** (identical keys across all themes):
  - Surfaces & Borders: `BgPrimaryBrush`, `BgSecondaryBrush`, `BgElevatedBrush`, `BgHoverBrush`, `BgSelectedBrush`, `BorderSubtleBrush`, `CodeBgBrush`, `DataGridHeaderBgBrush`.
  - Text & Accent: `TextPrimaryBrush`, `TextSecondaryBrush`, `TextMutedBrush`, `AccentBrush`, `AccentHoverBrush`.
  - Semantic Overlays: `SelectionOverlayBrush`, `HighlightBgBrush`, `HighlightBorderBrush`, `AttentionLine*Brush` (default/match/diff), `SearchMatchBgBrush`, `SearchCurrentMatchBgBrush/FgBrush`, `DiffAdded*Brush`, `DiffRemoved*Brush`, `DiffModified*Brush`, `DiffPlaceholderBgBrush`.
  - Syntax Tokens: `SyntaxKeywordBrush`, `SyntaxTypeBrush`, `SyntaxStringBrush`, `SyntaxCommentBrush` (and remaining token brushes).
- **Pinned File Highlight Palette**: 12 curated presets (`Amber`, `Emerald`, `Blue`, `Rose`, `Violet`, `Cyan`, `Pink`, `Orange`, `Lime`, `Teal`, `Indigo`, `Slate`) overridable per workspace or per pinned group; accepts `#RGB`/`#RRGGBB` normalized to uppercase `#RRGGBB`.

### 5.3 Component Identification & Style Classes
Every major control defines a unique `x:Name` (`id`) and a `Style`/`Tag` using the `sc_*` convention (`Presentation/Themes/ComponentStyles.xaml`):
- Actions & Inputs: `sc_btn`, `sc_btn_primary`, `sc_btn_danger`, `sc_toggle_btn`, `sc_color_btn`, `sc_color_swatch`, `sc_input`, `sc_combo`, `sc_slider`.
- Surfaces & Containers: `sc_toolbar`, `sc_status_bar`, `sc_card`, `sc_badge`, `sc_editor_panel`, `sc_section_header`.
- Data & Editors: `sc_text_editor`, `sc_list_virtual`, `sc_datagrid_virtual`, `sc_datagrid_column_header`, `sc_datagrid_row_header`.
- Layout Tags: `sc_dual_section`, `sc_section_tab_strip`, `sc_section_splitter`, `sc_auto_compare_bar`, `sc_toast`.

### 5.4 Interaction & Accessibility Shortcuts
| Shortcut | Context | Action |
|---|---|---|
| `Ctrl+Tab` / `Ctrl+Shift+Tab` | Global | Cycle Workspaces forward / backward |
| `Ctrl+PageDown` / `Ctrl+PageUp` | Global | Switch open tabs forward / backward |
| `Ctrl+D` | Global | Open File Compare dialog |
| `Ctrl+Shift+W` | Global | Close all open tabs |
| `F2` | Document Center / Viewer | Rename selected file / Enter Edit Mode |
| `Ctrl+E` | Editable viewers | Toggle Edit Mode |
| `Ctrl+S` / `Ctrl+Shift+S` | Edit Mode | Save / Save As |
| `F3` / `F5` / `Shift+F5` | Text Viewer | Activate Search / Next / Previous match |
| `Alt+Z` | Text / Compare / Multi-Compare | Toggle Line Wrap |
| `F7` / `Shift+F7` | Compare / Multi-Compare | Next / Previous diff hunk |
| `Shift+V` / `Shift+I` | Text Viewer (Read-Only) | Paste (overwrite) / Insert Attention Lines from source |
| `Shift` + Open / Double-Click | Document Center | Open document in background tab without leaving Document Center |
| Drag & Drop | Window / Section 1 / Section 2 | Open dropped files into active or targeted pane |
| Click-to-Copy toggle | Header | Immediate copy of CSV cell/row, Image, or Markdown section on click |

---

## 6. Known Risks & Future Evolution

| Area | Current Constraint | Recommended Evolution |
|---|---|---|
| **Very Large File Diff/Edit** | `FileCompareService` and `TextDocumentService` buffer full files in RAM (50 MB edit cap, 4,000 Myers distance cap). | Streaming chunked diff / memory-mapped editor buffer if >50 MB editing or huge log diffs are required. |
| **Diagnostics UI** | `ViewerTelemetry` stores 200 spans in memory with no built-in viewer dialog or OTLP exporter. | Optional diagnostics drawer & OTLP exporter toggle. |
| **Portable / Cross-Platform** | Coupled to WPF + WebView2 on Windows. | Keep `Domain`/`Application` pure C# so alternative UI heads remain possible. |
| **Custom Theme Validation** | `XamlReader.Load` trusts user-selected `.xaml` files. | Add safe brush-key validation & missing-key fallback warnings. |
