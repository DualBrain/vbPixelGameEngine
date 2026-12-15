# Fonts: design

Status: steps 1 to 4 of the order of work are built (`PgeFont`, `Glyph`, the built-in font as a `PgeFont`, canvas and decal text reading from it, golden test; the CGA, EGA and VGA fonts, the code page 437 mapping, `pge.Font`, `TextColumns`, `TextRows`; `FromGrid`, `AutoSpace`, `SetGlyph`, `FontDemo`; the TrueType extension with `IGlyphSource`, wide codes, atlas growth and anti-aliased text); the rest is a proposal. Ideas for the glyph table come from reading olcPixelGameEngine v3's font code (ideas only, no code copied); the rest is ours.

## Goals

1. The built-in font stays exactly as it is: `DrawString`, `DrawStringProp`, the decal versions and `GetTextSize*` give the same pixels, sizes and spacing as today (and as 1.24 and 2.30).
2. Switching between the 8x8 (CGA), 8x14 (EGA) and 8x16 (VGA) DOS fonts is one assignment.
3. A program can load its own bitmap font (a PNG atlas plus a few numbers) and use it with the same calls, on the canvas and as decals.
4. Core stays at 256 characters per font. Unicode comes from the TrueType extension, which fills the same font type.

## What exists today

- The font is a 128x48 sprite holding the 96 characters from space to `~`, 16 per row, in 8x8 cells (`Pge_ConstructFontSheet`). Ink is any pixel with `R > 0`.
- `m_fontSpacing(index)` has, per character, a *leading* count (columns skipped on the left) and a *width* (columns drawn, which is also the advance). `DrawStringProp` draws columns `leading` to `leading + width - 1` and advances by `width`. That is how 2.x does it, and ours matches it pixel for pixel (`BehaviorTests`, round 1). **So the roadmap's remark about v3 "dropping the leading space" does not apply to the built-in font: cropping the leading columns is the 2.x behavior and we keep it.** The model below carries both numbers so a custom font can do either.
- Characters are looked up with `AscW(c) - 32`, an unsigned value, so v3's signed-`char` defect cannot happen here. Anything outside 32..127 is handled by a range check.
- A character outside the font: `DrawString` advances one cell and draws nothing, `DrawStringProp` draws a space, and the decal versions skip it without advancing. These three rules differ; see open decisions.
- Tabs advance `m_tabSizeInSpaces` cells; a line feed returns to column 0 and drops one line (8 px times the scale).
- The decal path builds a white/clear copy of the sheet once (`FontDecal`).

## The `PgeFont` type (core)

One class, `PgeFont`, holding:

| Member | Meaning |
|---|---|
| `Name` | for messages and the demo |
| `CellWidth`, `CellHeight` | the fixed-width cell; `CellHeight` is also the line height |
| `LineHeight` | defaults to `CellHeight`; a font may set it lower ("crushed") or higher |
| `TabWidth` | in cells of `CellWidth`, default 4 (what `m_tabSizeInSpaces` is today) |
| `Atlas` | a `Sprite`, white where there is ink (a pixel is ink when its red is above 0 and it is not clear, which is what `GetFontSprite` has always promised); its `Decal` is made on first use |
| `Encoding` | `Identity` (character code is the slot) or `Cp437` (Unicode characters map onto the DOS slots, see below) |
| glyph lookup | `TryGetGlyph(code As Integer, ByRef glyph As Glyph) As Boolean` |

`Glyph` is a small structure:

| Field | Meaning |
|---|---|
| `Source` | rectangle in the atlas (the whole cell for a bitmap font, the tight bitmap for TrueType) |
| `Leading` | columns of `Source` skipped on the left in proportional drawing (0 for TrueType) |
| `PropWidth` | columns drawn in proportional drawing |
| `PropAdvance` | how far the pen moves in proportional drawing (equal to `PropWidth` for the built-in font) |
| `MonoAdvance` | how far the pen moves in monospace drawing (equal to `CellWidth` unless a font says otherwise) |
| `Offset` | x and y added to the pen when drawing (0,0 for bitmap fonts, the glyph's bearing for TrueType) |

The built-in font fills this from the existing sheet and spacing table: `Source` is the 8x8 cell, `Leading` and `PropWidth` are the two nibbles, `PropAdvance = PropWidth`, `MonoAdvance = 8`, `Offset = (0,0)`. That reproduces today's drawing exactly.

**Lookup.** A 256-entry array holds the glyphs for codes 0 to 255. A `Dictionary(Of Integer, Glyph)` sits behind it and is `Nothing` for every bitmap font, so a bitmap font costs one array and no hashing. Codes of 256 and above reach the dictionary only if the font has one; otherwise `TryGetGlyph` is `False`. Nothing ever indexes with a signed value.

**Writing a font.** `PgeFont.FromGrid(atlas, cellWidth, cellHeight, firstCode, name)` for the common grid image (one glyph per cell, left to right, top to bottom; codes stop at 255), `AutoSpace(gap, spaceWidth)` to take proportional widths from the ink (the blank columns on the left are left out, the pen moves on by the ink plus the gap), and `SetGlyph(code, sourceX, sourceY, width, height, leading, propWidth, propAdvance, monoAdvance, offsetX, offsetY)` for per-glyph numbers (icons placed anywhere in the atlas). `SetGlyph` refuses a rectangle outside the atlas and negative widths; columns past the rectangle are allowed because the built-in font has a few (they read the pixels next to the cell, as 2.x does). Glyphs may come from any rectangle of the atlas, so a font can hold icons as well as letters. All of a font's glyphs share one atlas, so a string is drawn from one image (one decal texture).

## Using it

- `pge.Font` (property) is the current font, `PgeFont.Builtin` by default. `DrawString`, `DrawStringProp`, the four decal text calls, `GetTextSize` and `GetTextSizeProp` all use it; their signatures do not change.
- Presets: `PgeFont.Cga()` (8x8), `PgeFont.Ega()` (8x14), `PgeFont.Vga()` (8x16), each 256 glyphs, `Encoding = Cp437`. They are methods, not shared properties (VB lets you leave off the brackets), and each call makes a new font, because a font's atlas and decal belong to the engines that use it and `GetFontSprite` lets a program change the atlas. `PgeFont.Cga()` is the IBM glyph set; `PgeFont.Builtin()` is a new copy of the PGE one and stays the default (it has no glyphs for 0..31 or 128..255).
- Helpers for text-mode work: `pge.TextColumns` and `pge.TextRows` (screen size divided by the cell), and `Font.CellWidth` / `CellHeight`.
- Text size follows the font: `GetTextSize` = columns times `CellWidth`, lines times `LineHeight`; `GetTextSizeProp` sums `PropAdvance`.
- Colors: the atlas is a mask. The canvas draws the pen color where `alpha > 0`, as now. For an atlas with partial coverage (anti-aliased TrueType glyphs) it blends coverage times the color's alpha; a built-in or DOS atlas has only 0 and 255, so nothing changes for them.

## 256 characters and the DOS code page

The DOS fonts are code page 437. VB strings are Unicode, so a font with `Encoding = Cp437` maps a character to a slot in this order: codes 32..126 are themselves; the Unicode characters that CP437 shows (`é` to slot 130, `░▒▓│┤` and the other box and block characters, `Θ`, `≡`, `☺` for slot 1, and so on) go to their slots by a table of about 160 entries; anything else is "not in the font". Every slot has exactly one Unicode character, so there is no ambiguity, and a program that wants slot 1 writes `ChrW(&H263A)` (the smiling face). The control characters themselves (`ChrW(1)` to `ChrW(31)`, including carriage return and tab) are *not* mapped to the glyphs in slots 1 to 31, so `vbCrLf` does not draw a note before the line break; `PgeFont.Cp437Character(slot)` gives the character for any slot (for QB's `CHR$(n)`). `Identity` fonts use the character code directly when it is below 256.

## Where the DOS glyphs come from

`QB.Compatibility` (`Video.vb`) has `m_font8x8`, `m_font8x14` and `m_font8x16`, each 256 entries of row bytes. Every code now has a glyph except `0`, `32` and `255`, which are meant to be blank (the last few control-range glyphs were drawn by hand, matching the existing ones; they were not copied from a ROM dump). Plan: move them into core as flat byte arrays (256 times rows) in one file, expanded to an atlas (16x16 cells) when a preset is first used. Not checked yet: the 128..255 half (box drawing, blocks, accented letters) against a reference.

## The TrueType extension

Built. The `winimage` code (`TrueTypeFile`, `GlyphRasterizer`, `FontCatalog`) is now in `Extensions\TrueType` (namespace `VbPixelGameEngine.TrueType`, experimental `PGEX002`), with one entry point that returns a `PgeFont`:

- `TrueTypeFont.Load(path, pixelSize, gamma)` (or from the bytes of a .ttf) makes a `PgeFont` with `AntiAliased = True`, `Encoding = Identity` and an `IGlyphSource` that draws glyphs on demand. `pge.Font = TrueTypeFont.Load(...)` and every text call works with it, on the canvas and as decals (also scaled and rotated).
- The core gained what a producer like this needs: glyph codes up to 65535 (a dictionary behind the 256-slot array), `IGlyphSource` / `Font.GlyphSource` (asked once per missing code, and the answer "none" is remembered), `Font.TryAddBitmap` (shelf packing into the atlas, which starts at 512x512 and grows to 4096x4096 at most, replacing the sprite and the decal), and anti-aliased text: an atlas pixel's alpha is its coverage, the canvas blends the color by it and the decal shows the atlas as it is.
- Each glyph has `Source` = the tight bitmap, `OffsetX` / `OffsetY` = its bearing and its place against the baseline, `PropAdvance` = the font's advance, `MonoAdvance` = `CellWidth` (a digit's width), `Leading = 0`. The space has no bitmap (`SourceWidth = 0`) and only moves the pen. A character the font's table lacks has no glyph (it is not drawn as the font's "missing" box).
- For a toolkit that lays out its own text there are `TrueTypeFont.MeasureWidth(font, text, start, length)`, `Ascent(font)` and `Descent(font)`, and the engine's `DrawString` and `DrawStringProp` have overloads with a clip rectangle (left and top included, right and bottom not), so text can be kept inside a window or a list. CUA (the `winimage` project's controls) was switched to these and its own copy of the extension removed.
- `TrueTypeFont.IndexAtX(font, text, x)` replaces the old `IndexAtX` for carets; the old `DrawString` and `MeasureWidth` are not carried over, since `DrawStringProp` and `GetTextSizeProp` do the same on the same advances.
- Fixed-width text (`DrawString`) with a proportional font puts each character in a digit-wide cell, so wide letters overlap their neighbors; use the proportional calls for such fonts.
- `FontCatalog` lists the installed .ttf fonts (without CUA's embedded Selawik).
- Not in scope: .otf/CFF, collections, hinting, kerning, right-to-left or combining marks. Characters above the BMP are not reachable from a `Char`-based loop.

## Tests

- Golden test: render a corpus (every character 0..255, tabs, line feeds, scales 1 to 4, all pixel modes, alpha colors) through the old code and the `PgeFont`-based code for the built-in font and compare bytes. Keep the old routines in the test project until the comparison is accepted.
- All existing `BehaviorTests` against 2.30 must still pass unchanged.
- Presets: each atlas cell equals the source table row for row; 256 glyphs; the CP437 table is one-to-one (256 slots, 256 distinct characters).
- `TryGetGlyph` for codes -1, 256, 65535 and `ChrW(&HFFFF)` returns `False` and never throws.
- `GetTextSize` and `GetTextSizeProp` for each preset and for a two-line, tabbed string.
- TrueType: a built `PgeFont` renders a known string to the same pixels as the extension's existing `DrawString`, within one coverage step.

## Order of work

1. `PgeFont`, `Glyph`, `PgeFont.Builtin` built from the existing sheet and spacing; the canvas and decal paths read from it. Golden test green. No visible change.
2. DOS fonts (move the tables, expand to atlases, the CP437 map), `pge.Font`, `TextColumns` / `TextRows`.
3. `FromGrid` and `SetGlyph`, a demo (`FontDemo` in examples_private) with a PNG font and the CGA/EGA/VGA switch.
4. TrueType extension as above.
5. Docs (`docs/Fonts.md` for users, `Extensions.md` entry), roadmap ticked, QB.Compatibility switched to the engine's fonts.

## Open decisions

- **Unknown characters.** Canvas, proportional and decal text treat them three ways today. All three match 2.30 for the built-in font, so unifying them would be a visible change. Suggestion: keep the built-in font's rules as they are, and give a font a `MissingGlyph` (default: draw nothing, advance one cell) that new fonts use in all paths.
- **How the font is chosen.** A property on the engine (`pge.Font`) is the least code and keeps every signature. An optional `font` argument on each text call is more flexible and adds overloads. Suggestion: the property now, the argument later if programs ask.
- **Name (decided).** The type is `PgeFont`, because `Font` clashes with `System.Drawing.Font` in programs that import it. The engine's property keeps the name `Font` (`pge.Font` is a `PgeFont`).
- **`TabWidth`** stays in cells (4) for compatibility with `m_tabSizeInSpaces`; v3 uses pixels. A pixel setting could be added later.
- **QB.Compatibility.** Whether it should read glyphs from the engine fonts (one copy of the data) or keep its own tables.
