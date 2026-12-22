# Test Case TC012 — Switch to Edit Mode (Image Editing with 20 Operations)

## Objective
Verify that users can toggle Edit Mode on an open image and perform all 20 image editing operations with live preview, selection sync, eyedropper background removal, checkerboard transparency, Compare-with-Original, Undo/Redo, and format-aware Save / Save As.

## Preconditions
- TinyFileViewer is built and launched.
- Sample `.png` and `.jpg` images are available.

## Steps
1. Open a `.png` image and click `btn_edit_mode` (`Ctrl+E`).
   - **Expected**: Collapsible right editor sidebar (`ctrl_image_editor`) opens showing 5 category tabs (`Geometry`, `Background`, `Tone`, `Effects`, `Filters`) and transparency checkerboard behind the image.
2. **Geometry (Ops 1–5)**:
   - Drag a selection rectangle on the image; confirm Crop `X, Y, W, H` inputs auto-populate; click `Apply Crop`.
   - Test `Resize` (with aspect lock & `50%`), `Rotate 90° CW/CCW/180°`, `Rotate Angle` slider live preview + Apply, and `Flip Horizontal` / `Flip Vertical`.
3. **Background (Ops 6–8)**:
   - Activate `Eyedropper`, click a background pixel, adjust `Tolerance` and `Edge Feather`, inspect live preview with checkerboard transparency, and click `Apply Remove`.
   - Test `Fill Background` onto a swatch color and `Add Border` with custom thickness.
4. **Tone & Color (Ops 9–15)**:
   - Adjust `Brightness`, `Contrast`, `Saturation`, `Hue Shift`, `Color Temperature`, and `Gamma` sliders -> confirm live preview updates and `Apply` commits to history; test one-click `Auto Enhance`.
5. **Color Effects (Ops 16–18)**:
   - Test `Grayscale`, `Sepia` (with intensity slider), and `Invert Colors`.
6. **Filters (Ops 19–20)**:
   - Drag a selection rectangle, enable `Apply to Selected Region Only`, and apply `Gaussian Blur` and `Sharpen`.
   - **Expected**: Only pixels inside the selection are blurred/sharpened.
7. **History & Compare**:
   - Hold `Hold to Compare Original` -> original image displays while held, edited image restores on release.
   - Press `Ctrl+Z` (Undo) and `Ctrl+Y` (Redo) -> dimensions, pixels, and edit counter update accurately.
8. **Format-Aware Save**:
   - Open a `.jpg`, run `Remove Background`, press `Ctrl+S`.
   - **Expected**: Transparency Format Warning offers Save As PNG (Yes), Flatten onto White (No), or Cancel.
9. Switch between **Dark** and **Light** themes while in Image Edit Mode.
   - **Expected**: Sidebar, sliders, inputs, and buttons adapt cleanly to both themes.
