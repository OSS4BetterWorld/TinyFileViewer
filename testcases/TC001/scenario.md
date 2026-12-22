# TC001 — View Large Text File (Virtualized List & LRU Cache)

- **Requirement**: Use best techniques & practices for viewing long content files (virtual list, cache, line-offset indexing).
- **Preconditions**: A large `.txt` or `.log` file (e.g., 10,000+ lines).
- **Steps**:
  1. Launch `TinyFileViewer` and open the large file via `Open File...` or drag-and-drop.
  2. Scroll to line 5,000 or use `Go to Line` (`txt_goto_line`).
  3. Observe the status bar (`lbl_status_message`) cache hit/miss metrics.
- **Expected Result**: File opens without loading all lines into UI elements; only visible lines are materialized via `VirtualizingTextLineList`; repeated scrolling hits `LruCache`.
- **Automated Coverage**: `PagedTextFileSourceTests.LargeFile_RandomAccessAndCacheHits_WorkWithoutFullLoad`, `LruCacheTests`.
