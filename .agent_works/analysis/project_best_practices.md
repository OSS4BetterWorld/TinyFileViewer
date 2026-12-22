# Project Best Practices & Architecture Report

## 1. Architecture Comparison Report
| Option | Pros | Cons | Verdict |
|---|---|---|---|
| **Code-Behind Monolith** | Fast initial prototype | Untestable, tight coupling to WPF UI, hard to extend new file types | Rejected |
| **Simple MVVM** | Separates UI from logic | Infrastructure (file I/O, caching) often leaks into ViewModels | Rejected |
| **Clean Architecture + MVVM + Strategy/Factory** | Domain/Application completely independent of WPF; easy to unit test; new file viewers plug in via `IFileViewerStrategy` without modifying existing code | Slightly more initial files | **Selected** |

## 2. Design Patterns Applied
- **Strategy Pattern**: `IFileTypeDetector` and viewer selection for Markdown, CSV, Image, and Text.
- **Virtual Proxy / Lazy Loading + LRU Cache**: `PagedFileContentProvider` uses a `LineOffsetIndexer` (builds `long[]` byte offsets per line on background thread) + `LruCache<int, string[]>` so 100MB+ files open in milliseconds with bounded memory.
- **Observer / MVVM (`INotifyPropertyChanged` + `RelayCommand`)**: Clean data binding between ViewModels and WPF Views.
- **Factory / Theme Registry**: `ThemeManager` loads `ResourceDictionary` themes (`Dark`, `Light`, plus user-added `.xaml`/`.json` themes) dynamically at runtime.

## 3. Debug & Trace Method Comparison Report
| Option | Pros | Cons | Verdict |
|---|---|---|---|
| **Console / Debug.WriteLine** | Zero setup | Unstructured, hard to filter in production | Rejected |
| **OpenTelemetry (`System.Diagnostics.ActivitySource`)** | Standard .NET built-in distributed/local tracing (`ActivitySource` + `ActivityListener`), zero heavy dependencies, structured spans for File Open, Index Build, Cache Hit/Miss, Render, Copy | Needs a lightweight sink/log viewer | **Selected** |

## 4. UI & Theme Rules Compliance
- Every major UI control has a unique `x:Name` (`id`) and a `Style` / `Tag` with `sc_*` style class identifier.
- Default `DarkTheme.xaml` and `LightTheme.xaml` plus ability to load/import custom themes.
