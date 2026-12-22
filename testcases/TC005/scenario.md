# TC005 — View Image & Copy Full Image or Selected Region

- **Requirement**: Support viewing images and copying full image or just a region of image.
- **Steps**:
  1. Open a `.png` / `.jpg` image.
  2. Click `Copy Full Image` (`btn_img_copy_full`) and verify clipboard has the full image.
  3. Drag on `grid_image_canvas` to draw a selection rectangle (`rect_image_selection`) and observe pixel dimensions in `lbl_img_selection`.
  4. Click `Copy Selected Region` (`btn_img_copy_region`) or press `Ctrl+C`.
- **Expected Result**: Clipboard receives a `CroppedBitmap` matching the exact clamped pixel region.
- **Automated Coverage**: `ImageAndThemeTests.ImageRegionCalculator_ScalesAndClampsCoordinates`.
