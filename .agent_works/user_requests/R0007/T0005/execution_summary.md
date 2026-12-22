# T0005 Execution Summary — Tests, Verification & Documentation

## Completed Changes
- Added 30 new xUnit tests across 4 test classes:
  - `tests/TinyFileViewer.Tests/TextDocumentServiceTests.cs` (5 tests: UTF-8 no-BOM LF, UTF-8 BOM CRLF, UTF-16 LE, max file size rejection, case-sensitive/insensitive `ReplaceAll`).
  - `tests/TinyFileViewer.Tests/ImageOperationsTests.cs` (21 tests: registry count/category validation + dedicated assertions for every one of the 20 image operations).
  - `tests/TinyFileViewer.Tests/ImageEditHistoryTests.cs` (2 tests: push/undo/redo/branch truncation/dirty state + bounded capacity eviction).
  - `tests/TinyFileViewer.Tests/ImageCodecAndCacheTests.cs` (2 tests: PNG alpha round-trip + cache invalidation reload, extension alpha support check).
- Caught and fixed a real WPF `BitmapImage` URI-caching bug in `ImageCacheService.cs` by adding `BitmapCreateOptions.IgnoreImageCache` so invalidated images always reload fresh pixels from disk.
- Added manual test scenarios `testcases/TC011/scenario.md` and `testcases/TC012/scenario.md`.
- Verified `dotnet test` (92/92 passed, 0 failed) and Release build.
