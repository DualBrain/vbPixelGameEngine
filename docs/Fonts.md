# Fonts

Text is drawn in the engine's **font**, a `PgeFont` object, kept in the engine's `Font` property. It starts as the built-in 8x8 font, so a program that never touches fonts draws exactly what it did before. Set `Font` to change what every text call uses: `DrawString`, `DrawStringProp`, the decal text calls (`DrawStringDecal`, `DrawRotatedStringPropDecal` and the others), `GetTextSize` and `GetTextSizeProp`.

```vb
Font = PgeFont.Vga()                  ' 8x16, as in DOS
DrawString(10, 10, "Hello", Presets.White)
```

A font holds a picture (an atlas) with one picture per character, and a table saying where each character is, how wide it is and how far to move after it. Every text call works with any font, on the canvas and as decals.

## Fixed and proportional text

`DrawString` puts every character in a cell of the same size (the font's `CellWidth`). `DrawStringProp` uses each character's own width, so an `i` takes less room than a `W`. Both exist for every font. The built-in font's proportional widths are the ones from olcPixelGameEngine 2.x.

A font also has a `LineHeight` (where the next line starts after a line feed) and a `TabWidth` in cells (default 4; a tab moves to the next multiple of it).

`TextColumns` and `TextRows` say how many cells of the current font fit on the screen, which is what a text-mode program wants:

```vb
Font = PgeFont.Ega()                  ' 8x14: 80 columns by 25 rows on a 640x350 screen
Dim columns = TextColumns, rows = TextRows
```

## The fonts that come with the engine

| Call | Cell | What |
| --- | --- | --- |
| `PgeFont.Builtin()` | 8x8 | The engine's own font: letters, digits and punctuation (codes 32 to 127) |
| `PgeFont.Cga()` | 8x8 | The DOS 8x8 font, 256 characters |
| `PgeFont.Ega()` | 8x14 | The DOS 8x14 font, 256 characters |
| `PgeFont.Vga()` | 8x16 | The DOS 8x16 font, 256 characters |

Each call makes a new font object, so changing one (see below) does not change the next.

The DOS fonts have 256 slots, with the box-drawing characters, blocks and symbols of code page 437. Their `Encoding` is `FontEncoding.Cp437`, so a Visual Basic string with `"é"`, `"░"` or `"♥"` in it draws the right glyph. `PgeFont.Cp437Character(slot)` gives the character for a slot, for something like QBasic's `CHR$(n)`. Characters the font does not have are not drawn (a fixed-width call still moves along one cell). The line feed, carriage return and tab are never shown as symbols.

## Your own font from a picture

Draw the characters in a grid in a `Sprite` (draw in white, or any color with some red in it, on a black or clear background: a pixel counts as ink when its red is above 0 and it is not clear) and make a font from it:

```vb
Dim sheet As New Sprite("myfont.spr")                    ' 16 x 8 cells of 8x12 pixels
Dim myFont = PgeFont.FromGrid(sheet, 8, 12, 32, "My font")   ' the first cell is character 32
myFont.AutoSpace(1)                                       ' proportional widths from the ink, 1 pixel apart
Font = myFont
```

- `FromGrid(atlas, cellWidth, cellHeight, firstCode, name)` takes cells left to right, then down, with codes from `firstCode` up to 255.
- `AutoSpace(gap, spaceWidth)` works out each character's proportional width from where its ink is. Without it `DrawStringProp` uses the whole cell.
- `SetGlyph(code, x, y, width, height, ...)` places a single character anywhere in the picture, for a font whose characters are different sizes, or to add one (a heart, say) to a font that has none. A `Glyph` structure can be given instead, and `TryGetGlyph(code, glyph)` reads one. Offsets (`offsetX`, `offsetY`) move a character from where the pen is, `propAdvance` and `monoAdvance` say how far to move after it in each mode.
- `Atlas` is the picture; changing its pixels changes the text. For the built-in font, `GetFontSprite()` gives the same picture.
- `Encoding` is `Identity` (the character's code is its number) or `Cp437`.

The first 256 characters are in a fast table. A font made with `SetGlyph` can have characters up to 65535, kept in a dictionary.

## TrueType fonts (extension)

`TrueTypeFont.Load` turns a `.ttf` file into a `PgeFont`. Characters are drawn into the font's picture the first time they are used, so any character the file has works (Greek, accented letters, the euro sign) and nothing is made until it is needed. The edges are anti-aliased.

```vb
Imports VbPixelGameEngine.TrueType

Font = TrueTypeFont.Load("C:\Windows\Fonts\arial.ttf", 20)    ' 20 pixels high
DrawStringProp(10, 10, "Hello, " & ChrW(&H3A9), Presets.White)
```

- Use the proportional calls (`DrawStringProp`, `DrawStringPropDecal`, `GetTextSizeProp`). The fixed-width ones put each character in a cell as wide as a digit, so wide letters overlap their neighbors.
- Sizes from 4 to 200 pixels. A file that is not a TrueType font gives `InvalidDataException`, an `.otf` with CFF outlines gives `NotSupportedException`, and a size out of range gives `ArgumentOutOfRangeException`.
- `TrueTypeFont.Load(bytes, size)` takes the file's bytes (a font in your resources, for one).
- `TrueTypeFont.MeasureWidth(font, text, start, length)`, `Ascent(font)`, `Descent(font)` and `IndexAtX(font, text, x)` (which character is at a pixel, for a caret) are there for a program that lays out its own text.
- `FontCatalog.Scan()` lists the installed fonts as `FontFace` objects (`Family`, `Style`, `Path`), which is what a font chooser needs.
- A font made this way keeps its own picture, which grows when it fills up (to at most 4096 by 4096). Make one font per size you use and keep it; making a new one every frame throws the drawn characters away.
- Not supported: `.otf` with CFF outlines, font collections, hinting, kerning, right-to-left text and combining marks.

## Clipping text

The calls with a clip rectangle draw only the pixels inside it (left and top included, right and bottom not), which keeps text inside a list or a text box:

```vb
DrawStringProp(x, y, text, Presets.White, 1, boxLeft, boxTop, boxRight, boxBottom)
DrawString(x, y, text, Presets.White, 1, boxLeft, boxTop, boxRight, boxBottom)
```

## Notes

- A font belongs to the engine that draws with it: its decal is made on first use. To use the same design in two engines, make a font for each.
- `TransformedView.DrawString` draws in the engine's current font too.
- The design, with the choices made and the ones still open, is in [FontDesign.md](FontDesign.md).
