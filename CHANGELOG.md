# Changelog

## 1.1.0

Everything that worked in 1.0.0 still works, with one exception: the experimental `SpecBAS` extension (see "Changed"). The extensions are marked `Experimental` and may change.

### Added

- **Fonts.** `PgeFont` is a font as an atlas plus a glyph table. `pge.Font` sets the font for `DrawString` and its relatives, on the canvas and for decals; `TextColumns` and `TextRows` say how much text fits. Included: the built-in font as a `PgeFont`, the CGA (8x8), EGA (8x14) and VGA (8x16) DOS fonts with a code page 437 mapping (`PgeFont.Cga()`, `Ega()`, `Vga()`, `Cp437Character`), fonts made from an image (`FromGrid`, `AutoSpace`, `SetGlyph`), and clipped `DrawString` and `DrawStringProp` overloads. See `docs/Fonts.md`.
- **TrueType extension.** `TrueTypeFont.Load` draws an outline font into a `PgeFont` (experimental, `PGEX002`).
- **Several engines in one process,** one window each, on backends that say they can (`SupportsMultipleEngines`; Windows and X11 do).
- **Window placement:** `SetInitialWindowPlacement` and `GetVirtualScreen` (Windows and X11), `BeginFileDrag` and `SetMouseCursor` (Windows). Live resizing is smoother.
- **Frame pacing:** `MaxFPS` and `MaxElapsedTime`.
- **Draw metrics:** `GetDrawMetrics` and `ResetDrawMetrics`.
- **QuickGui:** every control draws with decals (`DrawDecal`); `ModalDialog` hooks the engine's frames, as the original does, starts in the folder you give it, and reports `CurrentPath` and `IsOpen`.
- **GameMode,** a small base class for the parts of a game, and the version 3 additions to `Camera2D`.
- **Small helpers:** `Closest(rect, circle)`, vector `Round` and `Abs`, `Reflect(normal)` on `Vf2d`, `Vd2d` and `Vi2d`.
- **SpecBAS:** more of the language, for porting the SpecBAS demos.

### Fixed

- Input from the window thread reaches the engine thread without races: mouse wheel notches were lost, and the mouse position could be torn between x and y.
- A half is rounded up when decals are blended, so a plain white tint is exact.
- `Gfx2D` `Backward` makes its inverse itself (the original reads an inverse that may not have been made).
- Decals reuse their pieces from frame to frame instead of making new ones.

### Changed

- **SpecBAS:** the constructor is now private (use the shared members, as before), and `CLS`, `INK` and `PAPER` take a `Long` where they took an `Integer`. This is the only difference from the 1.0.0 public API; everything else is new members.

### Tests and documentation

- The test suite has 861 windowless checks (915 with `--gpu`), passing on Windows and on Linux. New in this release: Gfx3D, Gfx2D, QuickGui input, PopUpMenu, Geometry2D, QuadTree and the fonts.
- `docs/Fonts.md` is new, and `docs/Extensions.md` lists how Gfx3D, Geometry2D and others differ from the C++ originals.
- The samples live in the [Examples repository](https://github.com/DualBrain/Examples).

## 1.0.0

The first release on NuGet.
