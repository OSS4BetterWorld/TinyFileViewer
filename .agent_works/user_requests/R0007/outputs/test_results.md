# Test Results — R0007

## Command
`dotnet test tests/TinyFileViewer.Tests/TinyFileViewer.Tests.csproj --no-restore`

## Result
- **Total**: 92
- **Passed**: 92
- **Failed**: 0
- **Skipped**: 0
- **Duration**: ~200 ms

## Notable Catch During Testing
- Initial run of `ImageCodecAndCacheTests.Codec_RoundTripsPngWithAlphaAndCacheInvalidateReloadsUpdatedFile` failed because WPF `BitmapImage` internally cached decoded URIs unless `BitmapCreateOptions.IgnoreImageCache` is set.
- Fixed in `Infrastructure/Services/ImageCacheService.cs` by setting `BitmapCreateOptions.IgnoreColorProfile | BitmapCreateOptions.IgnoreImageCache`. Subsequent run passed 92/92.
