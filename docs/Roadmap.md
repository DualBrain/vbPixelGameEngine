# Roadmap: parity with olcPixelGameEngine 2.30

The rule for everything here: 1.24 code keeps compiling and behaving the same, and the engine's own additions (backends, audio engines, extensions) are not broken. Each item is done, tested and committed on its own.

Done so far: the 1.24 API, decals and layers (software and GPU), the console, window and display sizes, window placement, the backend registry, the extension hooks, and every extension in olc's `extensions` folder.

## 1. Compatibility first

- [x] **Public surface audit.** Compared every public member of the 1.24 header (`PixelGameEngine`, `Sprite`, `ResourcePack`, `Pixel`, `Key`) and of 2.30's `PixelGameEngine` with ours. 1.24 is complete: only `Draw(pos)` and `Draw(pos, color)` were not public, and are now. From 2.30 the text helpers `GetTextSize`, `GetTextSizeProp`, `DrawStringProp` and `GetElapsedTime` were not public (now are). The remaining `Friend` members are our own extras (the `Vf2d` overloads for TransformedView and Wireframe), and `OnUser*` are Protected on purpose. A test (`PublicSurfaceTests`) calls them from another assembly.
- [x] **API diff against 2.30** (names only, by script). Missing from 2.30's engine: `ClearBuffer`, `GetDroppedFiles`, `GetDroppedFilesPoint`, `ConvertKeycode`, `GetKeyMap` (skipped on purpose), `HW3D_*` (6 calls) and `adv_*` (5 calls). Signatures and behavior of the ones we have were not compared.

## 2. Missing 2.x engine features

- [x] **`ClearBuffer`, `GetDroppedFiles`, `GetDroppedFilesPoint`.** Done. The drop point is exact on Windows only; X11 and the browser give the last mouse position. `ClearBuffer(color)` needs the new optional `IColorClearRenderer` (GL33, WGL, D3D11); GDI and XRender only clear to black. Not checked by eye on a real window.
- [x] **`adv_*`** ("adv" is "advanced": the program takes over drawing the layers each frame). Done, with the names `ManualRendering`, `SetRenderViewport`, `DrawLayer`, `FlushLayerDecals`, `FlushLayerGPUTasks`. The new optional `IManualRenderer` (begin, viewport, layer, tasks, end) is implemented by D3D11, GL33 and WGL, whose `DisplayLayers` is now built from the same pieces; other backends ignore the calls and draw normally. `ClearBuffer(color, depth)` now clears depth too. Tests draw the 3D scene by hand on each GPU renderer and compare it with the normal frame, and check a split window (left half, top right quarter in region coordinates) on all three, on Windows and Linux (GLX); sample `SplitScreenDemo`. Not checked by eye by the user yet. Differences from 2.30: one queue instead of two (see Decals.md), regions have a top left origin on every renderer, and 2.30's "clip and scale" flag is the inverse `regionCoordinates`.
- [x] **`HW3D_*`** (hardware 3D with depth buffer, projection, culling). Done, with flat names: `SetProjection3D`, `DepthTest3D`, `CullMode3D`, `DrawMesh3D`, `DrawLine3D`, `DrawBox3D`. A 3D `GPUTask` (model view and projection matrices, depth, cull); the optional `IHardware3DRenderer` is implemented by D3D11, GL33 and WGL, and every other backend gets a software 3D rasterizer with a depth buffer (`Rasterizer3D`), so it works everywhere. Tests compare each GPU renderer with the software one on a 3D scene (about 0.2% of pixels differ), on Windows and on Linux (GLX); sample `Hardware3DDemo`. Not checked by eye by the user yet. The standalone sample renderers (`BackendGl33`, `BackendD3d11`) stay 2D, so they use the software path for 3D.
- [x] **Decal and sprite patches** (experimental in 2.30): `SpritePatch`, `DecalPatch`, `Patch(...)`, `DrawSprite` / `DrawDecal` with a patch, `FillTexturedTriangle`, `FillTexturedPolygon` and an `EnablePixelTransfer` stub, done in 86ad010. (This line was left unticked by mistake.)
- [x] **Found by the 2.30 review (2026-12-07), now done:** `Construct` takes 2.30's `cohesion` and `realWindow` flags (cohesion uses the smaller of the across and down whole factors, so pixels stay square; the original lets them differ), and `Vf2d`, `Vi2d` and `Vd2d` have `Area()`. Checks in `WindowModeTests`; sample `WindowModeDemo`. 

- [x] **Behavior check against 2.30, round 1 (text and primitives).** The 2.30 header was compiled windowless and 592 random calls (lines, circles, rectangles, triangles, text, in every pixel mode) were compared pixel by pixel with ours; all are now identical. It found and fixed: lines clipped first as in 2.x, `DrawCircle` and `FillCircle` radius 0 and no repeated points, `DrawString` tabs, a crash on characters outside the font, and a custom pixel mode being overwritten by text. Checks in `BehaviorTests`. Round 2 (sprites): 220 more cases (`DrawSprite` and `DrawPartialSprite` with scale and flip in every pixel mode and sample mode, plus `GetPixel`, `Sample`, `SampleBL` and `Duplicate` probes) are identical; the one difference was a scale of 0, which 2.30 draws at normal size. Round 3 (decals): the 2.30 header cannot draw decals without a GPU, so its queued decals were captured instead (vertices in clip space, texture coordinates, perspective factor, colors, blend mode, structure) and compared with ours: 400 random cases over every `Draw*Decal` call, text, polygon and patch form are identical. The one difference: `DrawPartialDecal(pos, decal, ...)` with a scale (and so the text decals) rounds its corners to the window's pixel grid in 2.x; ours now does the same. Not compared: the pixels the decal rasterizer produces. Round 4 (console and input): 220 scripted scenarios (keys, mouse buttons, position and wheel, text entry, the console with commands, history, wrapping and scrolling, and the table of key symbols) run on the 2.30 header and on ours, state by state, and are now identical. Fixed: text entry typed in key order instead of press order and lost keys tapped within a frame (it now follows the press list, as 2.x does), `TextEntryGetString` was Nothing before first use, ctrl and alt in `GetKeySymbol`, the mouse pixel at edges (Single math). Differences kept on purpose are in `docs/PixelGameEngine.md`. The console's size and look are our own and were not compared; a held key's timed repeat (about 0.275 s, then every 0.075 s) now reaches only the press list that text entry reads, and `GetKey(k).Pressed` is a single frame edge again, as in 1.24 and 2.x.

## 3. The 2.x `utilities` folder

- [x] **Palette, Camera2D, Animate2D** ported (first batch), as extensions in `src/vbPixelGameEngine/Extensions` and the root namespace: plain classes, `Animate2D`'s types nested inside it. Differences from upstream are listed in `docs/Extensions.md` (a camera target as a value or function instead of a pointer, a settable screen size, a bounds fix in `Palette.Sample`); 47 new checks in `UtilityTests`; sample `CameraDemo`.
- [x] **Geometry2D** ported, `Single` only (VB cannot do arithmetic on a generic type), shapes nested in `Geometry2D`, the stub pairs left out and the differences listed in `docs/Extensions.md`; 118 checks in `GeometryTests`; sample `GeometryDemo`.
- [x] **QuadTree** ported as one generic `QuadTree(Of T)` on top of Geometry2D, with entry handles; the upstream defects (relocate, remove, resize, clear) fixed and listed in `docs/Extensions.md`; checks against brute force in `QuadTreeTests`; sample `QuadTreeDemo`.
- [x] **Container** ported: the file only holds `SingleSelection`, here `Container.SingleSelection(Of T)`, a list that keeps its selection right and with the upstream defects fixed; 27 checks in `ContainerTests`; sample `LayerListDemo`.
- [x] **Hardware3D** ported (user's call, despite being work in progress upstream): `Vf3d`, `Mat4`, `Mesh` with cubes and an OBJ loader, ray tests, and the simple, first person and orbit cameras, nested in `Hardware3D`; defects fixed and differences listed in `docs/Extensions.md`; checks in `Hardware3DUtilityTests`; sample `OrbitCameraDemo`.
- DataFile is skipped on purpose: `System.Text.Json` or a plain text file does the same job in .NET.

## 4. Platform gaps

- [x] **Window placement** on browser, framebuffer and headless: not applicable (no window of their own to place). Wayland: a client cannot position its window in the core protocol, so `IWindowPlacement` stays unimplemented there on purpose.
- [x] **Window placement at creation, the virtual screen, file drag-out and the mouse cursor**: `SetInitialWindowPlacement` and `GetVirtualScreen` on Windows and X11; `BeginFileDrag` and `SetMouseCursor` on Windows only. A window that follows its size takes the new size before the program draws and, on Windows, waits for a picture of it, so a drag-resize does not flash or stretch.
- [x] **Dropped files**: done on Windows, X11, the browser, SDL2 and Avalonia. GLUT cannot on Linux (freeglut owns the X event queue) and has no Windows version.
- [x] **ALSA streaming**: checked under WSLg (through its PulseAudio): the output pulls samples at the sample rate (45.5 k/s for 44.1 kHz over 3 s) and shuts down cleanly. Not heard on real hardware.
- [x] **Trimming and AOT flags**: the library sets `IsTrimmable` and `IsAotCompatible`. Published with native AOT on Windows with the whole library kept as a root: no warnings, 4.3 MB, and `ShaderDemo` and `ConsoleDemo` run. Not published on Linux.
- [x] **Experimental marking**: everything under Extensions (`PGEX002`), patches (`PGEX001`), hardware 3D (`PGEX003`) and manual rendering (`PGEX004`) carry `ExperimentalAttribute`, so users are warned that they may change; the library, samples and tests silence the warnings. Listed in `docs/Extensions.md`. The samples that imported both `VbPixelGameEngine` and `VbPixelGameEngine.SpecBAS` now write `SpecBAS.Palette`, since `Palette` (the olc utility) is also a root type.
- [x] **Native AOT with the decoders**: `ModDemo` (ModDecoder) publishes as one 2.7 MB executable with no files beside it and runs; `Mp3Demo` (NLayer) is the 2.5 MB one in Backends.md.
- [ ] Needs a real Linux desktop, so it waits: Wayland file drops (`wl_data_device`; WSLg does not pass drags in from Windows), a drag from a real Linux file manager (X11, SDL2), and the Linux window icon (`_NET_WM_ICON`; the `WindowIcon` sample, checked by eye).
- macOS stays untracked until there is a Mac to test on.

## 5. Ideas from olcPixelGameEngine 3 (review 2026-12-13)

We stay on the 1.24 / 2.x API: v3 is not backward compatible (its own README says so) and moves every primitive onto the GPU, which is a different design from our software canvas plus decal layer. This list holds only ideas that fit under the existing API; the code is our own (v3 is OLC-3 licensed, so ideas, not code). Reviewed from the `olcPixelGameEngine3` beta (3.00 Beta B) against 2.30 and against vbPGE. Nothing here is started; the order is a suggestion.

**Small and safe**
- [ ] **Pixel tint rounding.** v3's tint multiply uses `>>8`, so white tinted by white gives 254 and repeated tinting drifts. Check our `Pixel` `*` (`Pixel.vb`) and the decal rasterizer for the same drift; use `(a*b+127)/255` where it does. Keep 2.30 behavior where the behavior tests require it.
- [ ] **Geometry2D fixes.** Upstream v3 implements `closest(point, rect)` (a stub in v2) and adds vector `round()` and `abs()`. Check our `Geometry2D.Closest`.
- [ ] **Camera2D v3.** `GetWorldTransform`, `GetVisibleArea`, `HandlePanAndZoom` (middle-drag pans, wheel zooms about the cursor), a view scale in the constructor (keep the old overload) and the fix where the Screens and Slides modes used the screen size instead of the scaled view size.
- [ ] **GameMode.** A small generic game-state base class (`Mode(Of TData, TState)`: shared data, `OnCreate`, `OnUpdate` returning the next state, `OnEnterMode`, `OnExitMode`); the user owns the modes, no manager.
- [x] **Frame loop.** A maximum FPS setting (`MaxFPS`, sleep then spin) and a delta-time clamp (`MaxElapsedTime`) are in, both off by default. Still to do: a swap-interval vsync where the backend can.

**Performance and memory** (measure with the metrics first, then again after each step)
- [x] **Draw metrics.** `GetDrawMetrics` / `ResetDrawMetrics`: draw calls, decal tasks, vertices, texture changes, state changes and pixel uploads, counted in the core so they mean the same on every backend. Still to do: time per stage, and GPU-to-CPU reads.
- [ ] **No per-call allocation for decals.** Today each decal call allocates a `GPUTask` and a vertex `List` (`Decal.vb`). Pool the tasks or use one shared vertex array with ranges; scratch buffers that only grow; cache the unit circle per facet count.
- [ ] **Reusable batches.** Image, filled, line and textured batches that collect many shapes into one draw call and can be kept and re-submitted each frame. v3 stops at 8192 vertices per batch; ours should split.
- [ ] **Dirty tracking between sprite and decal.** Know which side holds the current pixels and upload or read back only when the drawing mode changes, with a dirty rectangle (v3 moves the whole image). Would remove most manual `Decal.Update()` calls.
- [ ] **Backend state caching.** Skip redundant blend, cull and depth calls between tasks, cache uniform locations as integers, and avoid binding a texture that is already bound (v3 does only the last one).
- [ ] **Pixel-exact GPU lines and points.** Snap lines and points to pixel centers and bias polygons by a quarter pixel, in the GPU renderers and in the software rasterizer, so both agree; the GPU-versus-software tests should tighten.

**Capabilities**
- [ ] **World transform.** An affine transform with a push/pop stack and a cached inverse, applied to every draw call and to mouse-to-world (v3: `WorldScale`, `WorldOffset`, `WorldRotate`, `SetWorldTransform`). Relates to `Gfx2D.Transform2D` and `TransformedView`.
- [ ] **Image regions.** A source rectangle as four corners, so flip, mirror and rotate are one type for decals and sprites; could also be the frame type for `Animate2D` (keep the current `Frame`).
- [ ] **Custom fonts.** A font as an atlas image plus a glyph table (proportional and monospace sizes, leading space, tab width, line height), for decals and for the canvas. Avoid v3's defects: signed `char` indexing and a dropped leading space in proportional mode.
- [ ] **Per-image options.** Filtered, clamp (and MSAA where a backend supports it, ignored by the software path).
- [ ] **Pen and touch.** Multi-touch with pressure, tilt and orientation, from `WM_POINTER` on Windows; a fixed slot array (v3 allocates per frame); a press and release inside one frame still seen.
- [ ] **One options struct.** A `PGEConfig`-style object for window and renderer options (vsync, resizable, borderless, clear color, MSAA), with the existing `Construct` overloads kept as thin wrappers.
- [ ] **Extension hooks with meaning.** Optional hooks around user update (before can skip the frame and adjust elapsed time; after flushes the extension's decals), keeping the current create / update / destroy hooks.
- [ ] **Text input from the OS.** `GetKeyPressCache` covers key order; layout-correct characters (shifted keys, AltGr, other layouts) should come from the platform (`WM_CHAR` / `ToUnicodeEx`), not from tables as in v3.
- [ ] **Input handoff between threads.** Make sure the window thread only queues input events and the update thread drains them once per frame (v3 shares the state with no lock).

**Looked at and not planned**
- User shaders and MSAA render targets as a core feature (large, GL only; the `Shaders` extension already covers shaders).
- Multi-window (v3's is half commented out), the v3 miniaudio extension (needs a native library; our own mixer covers it), v3 splash screen (empty upstream), `polyform.h` (empty stub), and the v3 hardware 3D utility (superseded in v3 by engine calls we already match with `HW3D`).
- The v3 `Container`, `DataFile`, `Hardware3D` and `Palette` utilities were not carried into v3; ours stay as they are.

## Skipped on purpose

- `ConvertKeycode` and `GetKeyMap`: our platforms report `Key` directly.
