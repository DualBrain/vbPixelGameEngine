# Roadmap: parity with olcPixelGameEngine 2.30

The rule for everything here: 1.24 code keeps compiling and behaving the same, and the engine's own additions (backends, audio engines, extensions) are not broken. Each item is done, tested and committed on its own.

Done so far: the 1.24 API, decals and layers (software and GPU), the console, window and display sizes, window placement, the backend registry, the extension hooks, and every extension in olc's `extensions` folder.

## 1. Compatibility first

- [x] **Public surface audit.** Compared every public member of the 1.24 header (`PixelGameEngine`, `Sprite`, `ResourcePack`, `Pixel`, `Key`) and of 2.30's `PixelGameEngine` with ours. 1.24 is complete: only `Draw(pos)` and `Draw(pos, color)` were not public, and are now. From 2.30 the text helpers `GetTextSize`, `GetTextSizeProp`, `DrawStringProp` and `GetElapsedTime` were not public (now are). The remaining `Friend` members are our own extras (the `Vf2d` overloads for TransformedView and Wireframe), and `OnUser*` are Protected on purpose. A test (`PublicSurfaceTests`) calls them from another assembly.
- [x] **API diff against 2.30** (names only, by script). Missing from 2.30's engine: `ClearBuffer`, `GetDroppedFiles`, `GetDroppedFilesPoint`, `ConvertKeycode`, `GetKeyMap` (skipped on purpose), `HW3D_*` (6 calls) and `adv_*` (5 calls). Signatures and behavior of the ones we have were not compared.

## 2. Missing 2.x engine features

- [x] **`ClearBuffer`, `GetDroppedFiles`, `GetDroppedFilesPoint`.** Done. The drop point is exact on Windows only; X11 and the browser give the last mouse position. `ClearBuffer(color)` needs the new optional `IColorClearRenderer` (GL33, WGL, D3D11); GDI and XRender only clear to black. Not checked by eye on a real window.
- [ ] **`adv_*`** (`adv_FlushLayer`, `adv_FlushLayerDecals`, `adv_FlushLayerGPUTasks`, `adv_HardwareClip`, `adv_ManualRenderEnable`): manual control of layer rendering; read what they do in 2.30 first, port what is cheap.
- [ ] **`HW3D_*`** (hardware 3D with depth buffer, projection, culling): an optional interface on GPU renderers (D3D11, GL33, WGL), a software fallback decision, a demo and tests.
- [ ] **Decal patches** (experimental in 2.30): do last, only if the diff shows more than `DecalPatch` and `FillTextured*`.

## 3. The 2.x `utilities` folder

- [ ] Check the repository for `olcUTIL_*` files (Geometry2D, Animate2D, Camera2D, QuadTree, DataStructures, Hardware3D) and decide for each: port, skip, or wait. Ask before porting.

## 4. Platform gaps

- [ ] Window placement on browser, framebuffer, Wayland, headless.
- [ ] Dropped files on SDL2, Avalonia, GLUT, Wayland; test a drag from a real Linux file manager.
- [ ] Untested so far: ALSA streaming, AOT publish with NLayer and ModPlayer, Linux window icon.
- macOS stays untracked until there is a Mac to test on.

## Skipped on purpose

- `ConvertKeycode` and `GetKeyMap`: our platforms report `Key` directly.
