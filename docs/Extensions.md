# Extensions

vbPixelGameEngine supports extensions that add additional functionality. Extensions are implemented as separate modules that can be imported.

## Experimental

Everything under Extensions is marked `Experimental` (`System.Diagnostics.CodeAnalysis.ExperimentalAttribute`, diagnostic `PGEX002`). Extensions are not part of the core, so their names, signatures and behavior may change. Some may move into the core over time, quite possibly as they are, but that is not a promise.

A few core features that are new in olcPixelGameEngine 2.x are experimental too, as they are upstream:

| ID | What |
| --- | --- |
| `PGEX001` | Decal and sprite patches (`SpritePatch`, `DecalPatch`, `Patch`, and the draw calls that take them) |
| `PGEX002` | Every extension |
| `PGEX003` | Hardware 3D (`SetProjection3D`, `DepthTest3D`, `CullMode3D`, `DrawMesh3D`, `DrawLine3D`, `DrawBox3D`, `CullMode`, `IHardware3DRenderer`) |
| `PGEX004` | Manual rendering (`ManualRendering`, `SetRenderViewport`, `DrawLayer`, `FlushLayerDecals`, `FlushLayerGPUTasks`, `IManualRenderer`) |

Visual Basic reports their use as a warning (C# reports an error). To accept it for a whole project, add the IDs you use to the project file:

```xml
<NoWarn>$(NoWarn);PGEX002</NoWarn>
```

or accept it for a stretch of code with `#Disable Warning PGEX002` and `#Enable Warning PGEX002`.

## Available Extensions

### QB64
Provides QBASIC/QB64 compatible graphics commands.

**Import:** `Imports VbPixelGameEngine.QB64`

**Key Functions:**
- `PSET(x, y)` - Plot a pixel in the current color
- `LINE(x1, y1, x2, y2)` / `LINE(x2, y2)` - Draw a line (the short form starts at the last point drawn)
- `COLOR(c)` - Set the drawing color to a palette index, 0 to 255 (anything else throws `ArgumentOutOfRangeException`)
- `ABS`, `SIN`, `COS`, `SQR`, `_D2R`, `_PI([multiplier])` - Math helpers
- `QB64.Palette` - The default QB64 (VGA SCREEN 13) palette: 0-15 EGA colors, 16-31 greys, 32-247 hue ramps, 248-255 black

**Example:**
```vb
Imports VbPixelGameEngine.QB64

' In OnUserUpdate
QB64.COLOR(15) ' White
QB64.PSET(100, 100)
QB64.LINE(0, 0, 100, 100)
```

### SpecBAS
Helpers modeled on SpecBAS (the ZX Spectrum-style BASIC): a 256-color palette, ink/paper state, an angle mode, a coordinate window and a drawing pen with a turtle.

**Key Functions:**
- `WAITFRAME()`, `FPS` - Call `WAITFRAME()` at the start of each update to hold a program to `FPS` frames a second (60 by default); the engine itself has no frame limiter, so without it `WAIT SCREEN` and `PAUSE` animations run as fast as the machine allows
- `PARTICLE(array, first, friction, heading, strength)` - advances a particle array one step (rows of x, y, colour, radius, mass, dx, dy) as SpecBAS's PARTICLE does: gravity or friction, and bounces between particles that touch. `PLOT` of an array with a fourth column draws a filled circle of that radius
- `TRANSFORM2D(source, ByRef destination, first, ops)` - scales, rotates and moves the x, y columns of an array, the 2D counterpart of `PROJECT3D`
- `POKES(bank, offset, text)`, `PEEKS(bank, offset, length)` - write and read runs of palette indexes of the screen (bank 0) or of a picture, one character per pixel (four bytes a pixel, blue first, on a true color screen)
- `CLSALPHA(color)` - in true color, covers the surface with an `&HAARRGGBB` color blended by its alpha (a fading trail)
- `BEEP(seconds, pitch)` / `BEEP(seconds, note)` / `BEEP(seconds, pitch, format)` - a tone, queued after any beep still playing; the pitch is semitones above middle C or a note name (`"c"`, `"C#3"`), the format is wave (0 square, 1 sine, 2 sawtooth, 3 triangle), attack, decay, sustain, release, noise, roughness. `BEEPQUEUED()` is the seconds still waiting, `NOTEPITCH(name)` the semitones of a note name
- `PRINT(items...)` - SpecBAS's PRINT: text in the 8 by 8 PC font at a cursor each surface keeps, wrapping at the right edge and scrolling the surface up at the bottom (`CLS` homes the cursor). The items are values (numbers print as `STR$` does), the separators `COMMA` (next tab stop of eight cells), `NL` (new line) and `NOCR` (do not end the line), and attributes that last for the statement: `PAT(row, col)`, `PMOVE(x, y)`, `PTAB(col)`, `PCENTRE(row)`, `PINK(n)`, `PPAPER(n)`, `POVER(n)`, `PINVERSE(n)`, `PSCALE(sx, sy)`, `PBOLD(n)`, `PITALIC(n)`, `PTRANSPARENT(n)`. `TEXTSCALE(sx, sy)` sets the scale for later PRINTs; `TXTW()`/`TXTH()` give the size in cells
- `INPUTBEGIN(items...)` / `INPUTECHO(text, cursor)` / `INPUTEND(text)` / `INPUTNUM(text)` - SpecBAS's INPUT on top of the engine's text entry (`TextEntryEnable`, `OnTextEntryComplete`): `INPUTBEGIN` prints the prompt (the items of PRINT, without ending the line), `INPUTECHO` is called each frame with the text so far and draws it with a blinking block cursor, `INPUTEND` leaves the finished line on the screen and moves to the next line, and `INPUTNUM` turns the text into a number for a numeric variable. For `INPUT FORMAT "##/##/####"` pass `PFORMAT(mask)` among the items of `INPUTBEGIN`: the line is typed into the template (only digits are taken, `_` marks the slots that are open) and `INPUTEND` returns the text for the variable, with the fixed characters in place
- `MANDEL(x, y, max)` - SpecBAS's `MANDEL`: the number of steps of z = z * z + c (c being x, y) that it takes z to get further than 2 from the origin, or 0 when it has not by `max` steps
- `UDG(a$)`, `FONTPOKE(address, value)`, `FONTPOKES(address, text)` - SpecBAS's user defined characters: `UDG("a")` is the address in the font of character 225 (the letter plus 128, so `UDG(" ")` is 160; each character is 8 bytes, one row of eight pixels each, the lowest bit on the left), and `FONTPOKE` / `FONTPOKES` (`POKE 1, address, value` and `POKE$ 1, address, text`) change those bytes so that what `PRINT` draws changes
- `FONTNEW(w, h [, mode, trans])`, `FONTSELECT(n)`, `FONTBANKPOKE(font, address, value)`, `FONTW()`, `FONTH()` - SpecBAS's `FONT NEW`, `FONT n` and `POKE font,...`: a font of your own character size (a byte for each pixel, `w * h` bytes a character, 0 for paper); `PRINT` and `TEXT` draw in the selected font, `TXTW` and `TXTH` follow its size, and `FONT 1` is the built in 8 by 8 font. With mode 1 each byte is a palette index drawn in its own color, and the index `trans` is left transparent; otherwise any nonzero byte is ink
- `CURVE(x1, y1, x2, y2 [, x3, y3] [, steps])` - SpecBAS's `CURVE x1,y1 TO x2,y2 TO x3,y3,steps`: a quadratic Bezier curve bent towards the middle point; with two points it starts at the pen, and the pen ends at the last point
- `PATTERNRECT(x, y, w, h, ink, code, transparent)`, `PATTERNCIRCLE(x, y, r, ink, code, transparent)` - SpecBAS's `RECTANGLE ... FILL "c"` and `CIRCLE ... FILL "c"`: the shape is filled with the picture of character `code` in the current font (8 by 8 by default), repeated across the surface from its top left corner: ink where the character has pixels, the paper elsewhere (or left alone when `transparent`, which is `TRANS 1`)
- `EVERY(frames, handler)`, `EVERYOFF()` - SpecBAS's `ON EVERY n statements` and `ON EVERY OFF`: the handler runs every n fiftieths of a second, checked at each frame (`WAITFRAME`); a second `EVERY` replaces the first
- `PRINT` understands SpecBAS's control codes inside text: character 16 `INK`, 17 `PAPER`, 18 `OVER`, 19 `TRANSPARENT` and 20 `INVERSE`, each followed by four bytes (low byte first)
- `DRAWSTRING(a$)` - SpecBAS's `DRAW a$`: a string of drawing commands that steers the pen. `U D L R` and the diagonals `E F G H` (up-right, down-right, down-left, up-left) take a distance (1 if none) and turn with the heading; `S n` sets the step to n / 4; `T n` and `A n` set the heading (degrees the other way round, and quarter turns); `M x, y` goes to a point (relative, and scaled by `S`, when x has a sign); `B` moves without drawing and `N` draws and comes back, for the next command only; `C n` sets the ink; `P n, m` fills the shape the pen is in with ink n up to ink m. Spaces, lowercase and unknown characters are ignored
- `PLAYSTART(a$, b$, ...)` / `PLAYBUSY()` / `PLAYSTOP()` / `PLAYSECONDS(a$, ...)` - SpecBAS's PLAY music language (notes, `O` octaves, `T` tempo, lengths 1 to 12, `_` ties, `(` `)` repeats, `V` volume, `M` mixer, `U`/`W`/`X` waveform effects, `!` comments, `H` halt; the `Y` MIDI commands play as plain tones). Each string is a voice; `PLAYSTART` returns at once and `PLAYBUSY` says whether it is still playing; `PLAYSECONDS` gives the length without playing, or -1 for a mistake in a string
- `SAMPLENEW(rate, bits, size)` / `SAMPLELOAD("file.wav")` / `SAMPLEPOKE(bank, offset, value, bytes)` / `SAMPLEPLAY(bank, rate, looping, volume)` / `CHANNELSTOP(channel)` - sample banks (8 bit unsigned or 16 bit signed) played through the engine's `Sound` class at any rate; `SAMPLEPLAY` returns the channel for `CHANNELSTOP`
- `FILLARRAY(array, value)`, `GETOPT(name)` - `CLEAR a(), v` and `GETOPT "CPAPER"` (also `CINK`, `DRPOSX`, `DRPOSY`); `POLYGON` takes an optional `open` flag that leaves the last edge undrawn
- `INK(i)`, `PAPER(i)`, `CLS()`, `CLS(i)` - Select colors by palette index (indexes wrap into 0 to 255) and clear the screen
- `PLOT(x, y)`, `PLOT(ink, x, y)`, `PLOT(array)` - Plot pixels (through the coordinate window; the point becomes the pen's position)
- `ORIGIN(x, y)`, `ORIGIN(x1, y1, x2, y2, flip)`, `ORIGIN()` - Choose which part of a plane the screen shows (`flip` makes y grow upward); `ORIGIN()` turns it off. `TX`, `TY`, `TW` and `TH` turn a position or a length in those coordinates into pixels, for use with the engine's own drawing methods
- `MOVETO(x, y)`, `MOVE(dx, dy)`, `MOVE(d)` - Move the pen (to a point, by an offset, or along the heading) without drawing
- `DRAW(dx, dy)`, `DRAW(d)`, `DRAW(dx, dy, angle)`, `DRAW(x1, y1, x2, y2)`, `DRAWTO(x, y)`, `DRAWTO(x, y, angle)` - Draw from the pen in the current ink: by an offset, along the heading, an arc, between two points, or to a point
- `POLYGON(points, fill)`, `POLYGON(array, fill, first)` - A closed shape in the current ink (through the coordinate window). With `fill` the inside is filled by the even-odd rule, so concave and self-crossing shapes come out right. The array form takes one corner per row (x in column `first`, y in the next), from row `first` to the last row
- `OVER(mode)`, `INVERSE(on)` - How drawing combines with what is there (0 normal, 1 XOR, 2 add, 3 subtract, 4 AND, 5 OR, 6 invert, 7 average, 8 larger, 9 smaller, 10 multiply, 11 paper on black else ink, 12 add and clamp, 13 subtract and clamp), done on the palette indexes with the engine's custom pixel mode (`OVER(0)` puts the previous pixel mode back); with `INVERSE` on, drawing uses the paper instead of the ink. `OverMode`, `InverseMode` and `DrawColor` read them back
- `INDEXED()`, `REPAINT()` - Call `INDEXED()` once (in `OnUserCreate`) to keep the palette index of everything drawn, using the engine's custom pixel mode; then a palette change shows on what is already on the screen, at the end of the frame (or at once with `REPAINT()`), and `OVER` works on the indexes that are really there. A pixel drawn in a color two entries share counts as the ink's entry, or else the lowest
- `STROKE(n)` - SpecBAS's pen width: while it is more than 1 every pixel drawn (lines, circles, plots) becomes an n by n square, through the engine's custom pixel mode (filled shapes grow by about half the width too). `POINT(x, y)` gives the palette index of a screen pixel (exact after `INDEXED()`)
- `TRANSFORM3D(src, dst, first, ops)`, `PROJECT3D(src, dst, first, ops)`, `PLOT(array, first)`, `FDIST` - SpecBAS's whole-array 3D: rows of x, y, z moved, rotated and scaled (`("MOVE", a, b, c)`, `("ROTATE", ...)`, `("SCALE", ...)`), then put in perspective on the screen (points behind the viewer are left out); `first` is the lowest array index (1, or 0 after `BASE 0`)
- `DEPTH(32)`, `ColorOf(n)`, `ALPHA(on)` - SpecBAS's true color screen (`WINDOW DEPTH 0,32`): INK, PAPER and CLS take 24 bit `&HRRGGBB` values (`RGBTOINT`) instead of palette numbers, and while `ALPHA(True)` the top byte (`&HAARRGGBB`) is how opaque what is drawn is. `DEPTH(8)` goes back to the palette
- `PALETTESET(n, r, g, b)`, `PALETTESET(n, rgb)`, `PALETTEHSV(n, h, s, v)`, `PALETTESHL(count, first, last)`, `PALETTESHR(count, first, last)` - SpecBAS's `PALETTE n,r,g,b`, `PALETTE n,rgb`, `PALETTE HSV n,h,s,v` (hue in degrees, saturation and value 0 to 255) and `PALETTE SHL/SHR count, first TO last` (rotate a range of entries, the way colors are cycled); `PALETTERAINBOW(first, last)` makes the entries between two a gradient (`RAINBOW`) and `PALETTEDEFAULT()` puts the starting colors back
- `ROTATE(a)`, `ROTATETO(a)`, `DRPOSX()`, `DRPOSY()` - Turn the turtle (in the current angle mode) or set its heading; read the pen position
- `InkColor`, `PaperColor`, `InkIndex` - The current ink and paper
- `RADIANS()`, `DEGREES()`, `TURNS()`, `GRADIANS()` - Select the angle mode used by `SIN`, `COS`, `TAN`; `ATN`, `ASN` and `ACS` return angles in that mode
- `INC(n, amount, min, max)`, `DEC(n, amount, min, max)` - Add or subtract, wrapping round between `min` and `max`
- `NOISE(x, y, z)`, `OCTNOISE(x, y, z, octaves, persistence)` - Perlin noise in the range 0 to 1
- `MAP`, `MID`, `CEIL`, `ABS`, `SQR`, `RGBTOINT`, `MSECS`, `SCRW`, `SCRH` - Other helpers
- `SpecBAS.Palette` - The 256-color palette


### Stella
The Atari 2600 (Stella) NTSC color palette: 128 colors, as 16 hues with 8 luminances each.

**Key Members:**
- `Stella.Palette` - A list of 128 `Pixel` values; index = luminance * 16 + hue

**Example:**
```vb
Clear(Stella.Palette(0))
FillRect(10, 10, 20, 20, Stella.Palette(42))
```


### Gfx2D
Affine 2D sprite transforms (port of olcPGEX_Graphics2D).

**Import:** `Imports VbPixelGameEngine` (the extension is the `Gfx2D` class)

**Key Members:**
- `Gfx2D.Transform2D` - A 3x3 transform. Build it with `Rotate`, `Translate`, `Scale`, `Shear` and `Perspective`; `Forward` and `Backward` map points through it, `Invert` inverts it and `Reset` clears it
- `Gfx2D.DrawSprite(sprite, transform)` - Draw a sprite through a transform

**Example:**
```vb
SetPixelMode(Pixel.Mode.Alpha) ' Pixels outside the sprite are transparent
Dim t As New Gfx2D.Transform2D
t.Translate(-sprite.Width / 2.0F, -sprite.Height / 2.0F)
t.Rotate(angle)
t.Translate(100, 100)
Gfx2D.DrawSprite(sprite, t)
SetPixelMode(Pixel.Mode.Normal)
```
See the `34 - SpriteTransforms` sample.

### PopUpMenu
Keyboard-driven pop-up menus with nested, scrollable tables (port of olcPGEX_PopUpMenu).

**Import:** `Imports VbPixelGameEngine.PopUp`

**Key Types:**
- `Menu` - a menu item; give it children (and `SetTable`) to make a submenu
- `Manager` - tracks the open panels and handles `OnUp`, `OnDown`, `OnLeft`, `OnRight`, `OnBack` and `OnConfirm`

Menus are drawn from a 9-patch sprite sheet of 8x8 patches; the `PopUpMenuDemo` sample includes one.

### Sound
Sound playback through a replaceable audio engine (port of olcPGEX_Sound v0.4, with additions).

**Import:** `Imports VbPixelGameEngine`

**Key Members:**
- `Sound.InitialiseAudio()` / `Sound.DestroyAudio()`: start and stop the audio engine (by default the software mixer; Windows uses `waveOut`, Linux uses ALSA and needs `libasound2`)
- `Sound.LoadAudioSample(file)` returns an id for a short sound; `Sound.LoadMusic(file)` returns one for a long sound that is decoded as it plays. `PlaySample(id, looping, volume)`, `StopSample(id)`, `StopAll()` work for both. Initialise the audio first.
- `Sound.AddDecoder(decoder)`: teach the software mixer a file format (WAV is built in; an MP3 decoder is a library of your own)
- `Sound.SetUserSynthFunction` / `SetUserFilterFunction`: generate or filter sound on the audio thread (engines that mix in software)
- `Sound.Paused`: put all sound on hold and carry on from the same place (the software mixer does this; sound already queued to the card plays out first, a fraction of a second)
- `Sound.MasterVolume`: the overall volume of everything playing (0 silence, 1 the default, more amplifies), for a volume setting or a fade out
- `Sound.SoftLimit`: on by default. When sounds pile up, peaks above 0.8 bend smoothly toward the limit instead of being cut off (a single sound at full scale comes out at about 0.95). Set it to False for the original's hard cut. Both properties need an engine that has them (`IMasterMixer`; the software mixer does)

**Replacing the audio, as with the picture** (see `docs/Backends.md` for the video side):
- `IAudioEngine`: the whole engine (load, play, stop). Make your own and pass it, or an `AudioBackend` made from it, to `InitialiseAudio`; an engine can use a library or the platform's own audio and decoding. `AudioBackend.Default`, `.Available` and `.Fallback` work like their `Backend` counterparts.
- `Sound.IAudioOutput`: only the sound card, under the built-in software mixer
- `IAudioDecoder` / `IAudioSource`: only a file format, read a piece at a time

Waves must be 16-bit PCM. See the `SoundDemo` sample.

### ModPlayer

Plays Amiga ProTracker modules (`.mod`), the tracker music of the early 1990s games: four channels of 8-bit samples and a pattern sheet, a few tens of kilobytes for minutes of music. This is a vbPixelGameEngine extension; olcPixelGameEngine has no equivalent.

```vb
Sound.AddDecoder(New ModDecoder)
Sound.InitialiseAudio(44100, 2, 8, 2048)
Dim music = Sound.LoadMusic("beast.mod")
Sound.PlaySample(music, True)            ' loops where the song itself loops
```

The module is a decoder for the audio engine, so it plays like any other music, through whatever `IAudioEngine` is in use, and it is rendered as it plays. `ModSong` reads a file, `ModPlayer` plays one (use it directly to render to your own buffer, or to show `Order`, `Row` and `ChannelLevel` on screen) and `ModDecoder.Opened` hands you the player the engine is using.

* Only the original format is supported: 4 channels, 31 samples (`M.K.`, `M!K!`, `4CHN`, `FLT4`). Other formats are refused.
* All the ProTracker effects are played except E0 (the filter switch), E3 (glissando) and EF (invert loop), which are ignored.
* `ModPlayer.Interpolate` and `StereoSeparation` choose between a smooth sound and the Amiga's rougher, hard-panned one.
* `ModPlayer.Ntsc` plays at the pitch of an NTSC Amiga, 0.9% (about a sixth of a semitone) sharper than the default PAL one, which is what many PC players use. It does not change the speed. With `Ntsc`, `Interpolate` and a `StereoSeparation` of 1 the output matches `mod4win` sample for sample (checked on a four minute module). `ChannelMuted(channel)` silences one of the four channels while the song carries on.
* Finetune periods are calculated rather than read from ProTracker's table, so a few can differ by one.
* `ModDemo` is a module player in the style of MOD4WIN with a WinAmp style playlist editor, on Windows, Linux and in a web page (`ModDemo/Web`). It has clickable transport buttons, a display of the time, song position, speed and tempo, a meter for each channel (click a number to mute it), and a playlist you add to by dropping modules or folders on the window, select, reorder (sort, shuffle), remove, and play with a double click; it goes on to the next module when one ends. Space pauses, `N` switches between PAL and NTSC pitch. It ships no modules; they are the property of their composers.
* `DecalDemo` shows decals and layers (see [Decals](Decals.md)): turned and scaled pictures, a warped quad, a glow blended in three ways, text at odd sizes, and a background layer.
* `ConsoleDemo` shows the engine's console (`ConsoleShow`, `OnConsoleCommand`, `ConsoleOut`, `ConsoleCaptureStdOut`): F1 opens it, and `help` lists what it understands.
* `WindowIcon` shows `SetWindowIcon`: the engine's icon, a sprite drawn in code, a clock redrawn every second, or an image file. It runs on Windows, Linux and in a web page (the tab's icon).

### Network
A small TCP client/server messaging library (port of olcPGEX_Network v1.0). It does not need the engine.

**Import:** `Imports VbPixelGameEngine.Network`

**Key Types:**
- `Message(Of T)` - an id (your own 32-bit `Enum`) and a body; `Push` and `Pop` values like a stack, plus `PushString` and `PopString`
- `ClientInterface(Of T)` - `Connect`, `Send`, `Incoming`, `Disconnect`
- `ServerInterface(Of T)` - derive from it, override `OnClientConnect`, `OnClientValidated`, `OnMessage` and `OnClientDisconnect`, then call `Start` and `Update`
- `NetworkLog.Handler` - set it to see what the network code is doing

The wire format matches the C++ original. The handshake only checks that the other end speaks the protocol, and nothing is encrypted, so use it on a trusted network. See the `NetworkDemo` sample.

### Wireframe
Hierarchical 2D wireframe models (port of olcPGEX_Wireframe v1.0).

**Import:** `Imports VbPixelGameEngine.Wireframe`

**Key Types:**
- `Model` - an outline plus position, rotation and attached child models
- `Matrix2D` - 3x3 transform matrix
- `IWireRenderer` - what `DrawModel` draws through (a plain engine overload is provided)
- `MeshCircle`, `MeshRectangle`, `MeshGear` - outline factories

### SplashScreen
A logo that holds, shakes and bursts apart into its pixels before the program starts (inspired by olcPGEX_SplashScreen; not associated with or endorsed by OneLoneCoder).

Make one as a field of the engine class and nothing else is needed:

```vb
Private ReadOnly m_splash As New SplashScreen                                                          ' the engine's own wordmark
Private ReadOnly m_splash As New SplashScreen(SplashScreen.EngineWordmark(), "Made with vbPixelGameEngine") ' the same, with a line of text under it
Private ReadOnly m_splash As New SplashScreen(mySprite, "My Studio")                                   ' any picture, and a line under it
```

For about five seconds it draws the logo as decals, and the program's `OnUserUpdate` is not called; then the program runs as usual. `IsComplete` says when the splash has finished. A custom picture's fully transparent pixels are left out, and the text may be Nothing for none. `EngineWordmark()` is the logo of the web loading screen (platform badges, the "vb" disc, "PixelGameEngine" in pixel letters and the three blocks; 240 x 62 pixels), and `EngineLogo(size)` is just the three blocks of the window icon (96 pixels square unless you say otherwise). Leave the extension out and nothing is shown. See the `SplashDemo` sample, which shows the engine's wordmark.

It is built on the engine's extension hooks (olcPixelGameEngine 2.x's `PGEX(true)`), which any extension can use: derive from `PgeExtension`, call `MyBase.New(True)`, and override `OnBeforeUserCreate`, `OnAfterUserCreate`, `OnBeforeUserUpdate(ByRef elapsedTime)` (change the elapsed time the program gets, or return True to take over the frame and skip the program's update) and `OnAfterUserUpdate`. The engine must exist first, so make the extension as a field of the program's engine class.

### RayCastWorld
A first person view of a tile map drawn by ray casting, with textured walls, floors and ceilings, objects drawn as billboards and a simple physics step (port of olcPGEX_RayCastWorld v1.02). Namespace `Rcw`.

You describe the world and the extension draws it. Inherit from `Engine` and implement:

| Method | Returns |
|---|---|
| `IsLocationSolid(x, y)` | whether the map cell holding the point is a wall (it is asked about cells outside your map too) |
| `SelectSceneryPixel(tileX, tileY, side, sampleX, sampleY, distance)` | the color of a point of a wall (`CellSide.North/East/South/West`), the floor (`Bottom`) or the ceiling (`Top`) |
| `GetObjectWidth(id)`, `GetObjectHeight(id)` | the size of that kind of object, in cells |
| `SelectObjectPixel(id, sampleX, sampleY, distance, angle)` | the color of a point of an object's picture; an alpha below 255 leaves the pixel out |

Then each frame call `SetCamera(pos, heading)`, `Update(elapsedTime)` (moves the objects and keeps them out of the walls) and `Render()`. `Render` does not clear the screen. Objects are `WorldObject`s in the engine's `Objects` dictionary: position, velocity, heading, radius and flags for whether they are drawn, collide with the scenery or with other objects, can be pushed, and want to be told about collisions (override `HandleObjectVsScenery` and `HandleObjectVsObject`). `Walk`, `Strafe`, `Turn` and `Stop` move one along or across its heading. An object that moves farther than its radius in a frame is moved in steps, so it cannot jump through a wall.

Differences from the original: the object class is `WorldObject`, the members have .NET names, and the infinitely far row of the horizon (a world with no walls in view) gives a tile of 0 instead of an undefined one. Make sure your `SelectSceneryPixel` can take a tile outside your map. See the `RayCastDemo` sample (walk around a brick room and push barrels; all textures are drawn by functions).

### TransformedView
A pannable, zoomable view of a world (port of olcPGEX_TransformedView v1.10). You draw in world units; the view turns them into screen pixels (`screen = (world - offset) * scale`).

**Key Types:**
- `TransformedView` - `Initialise(viewArea[, pixelScale])`, `HandlePanAndZoom` (pan with a mouse button, zoom with the wheel, once a frame), `ZoomAtScreenPos`, `SetZoom`, `SetWorldOffset`, `SetWorldScale`, `SetScaleExtents` with `EnableScaleClamp`, `WorldToScreen`, `ScreenToWorld`, `ScaleToWorld`, `ScaleToScreen`, `IsPointVisible`, `IsRectVisible`, `GetWorldTL`, `GetWorldBR`
- Drawing in world units: `Draw`, `DrawLine`, `DrawCircle`, `FillCircle`, `DrawRect`, `FillRect`, `DrawTriangle`, `FillTriangle`, `DrawSprite`, `DrawPartialSprite` (sampled for each screen pixel, and only the visible part), `DrawString`, and every decal call (`DrawDecal`, `DrawPartialDecal`, `DrawRotatedDecal`, `DrawWarpedDecal`, `DrawStringDecal`, `FillRectDecal`, `DrawPolygonDecal` and the rest)
- `TileTransformedView` - a view where one world unit is one tile: `GetTopLeftTile`, `GetBottomRightTile`, `GetVisibleTiles`, `GetTileUnderScreenPos`, `GetTileOffset`
- It implements `Wireframe.IWireRenderer`, so `Wireframe` models can be drawn through a view

`DrawDecal` and `DrawPartialDecal` also come in versions that take a `Shade` first, to draw through a shader. A color left out is white. `DrawSprite` and `DrawPartialSprite` also accept `flip`. See the `TransformedViewDemo` sample.

```vb
Dim view As New TileTransformedView(New Vi2d(ScreenWidth, ScreenHeight), New Vi2d(16, 16))
' In OnUserUpdate
view.HandlePanAndZoom(1) ' right button pans
For y = view.GetTopLeftTile().y To view.GetBottomRightTile().y
  For x = view.GetTopLeftTile().x To view.GetBottomRightTile().x
    view.FillRectDecal(New Vf2d(x, y), New Vf2d(1, 1), TileColor(x, y))
  Next
Next
```

### Shaders
Pixel shaders on the GPU (port of olcPGEX_Shaders v1.00): draws decals into other decals through a GLSL program.

**Needs the OpenGL 3.3 backend.** Shaders are GLSL, so Direct3D 11 and the others cannot run them, and the engine picks Direct3D 11 first on Windows. Ask for OpenGL before `Start`:

```vb
game.Backend = Backend.Find("gl33")   ' or set the VBPGE_BACKEND environment variable to gl33
```

`Shade.IsSupported` says whether the running backend can; on any other, `MakeEffect` throws an `InvalidOperationException` that says what to set.

**Key Types:**
- `EffectConfig` - the source of an effect: vertex and pixel shader bodies, the number of inputs and outputs, and settings (uniforms) with their defaults
- `Fx` - ready-made effects: `Normal`, `Greyscale`, `BoxBlur`, `Threshold`, `Scanline`, `Sobel`
- `Effect` - a compiled effect. Check `IsOK` and read `GetStatus` for the compiler's message. `SetUniform(name, value)` changes a setting
- `Shade` - `MakeEffect`, `SetSourceDecal`, `SetTargetDecal`, `Start`, `End`, then `DrawQuad` (clip space) or the simplified `Clear`, `DrawDecal`, `DrawPartialDecal` and `DrawPolygonDecal` (pixels of the target); `ReadBack(decal)` copies the result into the decal's sprite

```vb
Dim shade As New Shade
Dim blur = shade.MakeEffect(Fx.BoxBlur)
blur.SetUniform("box_width", 6)
' In OnUserUpdate
shade.SetSourceDecal(picture)
shade.SetTargetDecal(result)
If shade.Start(blur) = 0 Then
  shade.DrawQuad(New Vf2d(-1, -1), New Vf2d(2, 2))
  shade.End()
End If
DrawDecal(New Vf2d(0, 0), result)
```

Use `Shade` on the thread that runs the game (`OnUserCreate`, `OnUserUpdate`); another thread gets an `InvalidOperationException`. `Effect.Dispose` frees an effect's program and `Shade.Dispose` frees the extension's own buffers; both are optional, since everything goes when the game ends. An effect made in an earlier run of the engine (a second `Start` in the same process) will not start. The result lives on the graphics card: call `ReadBack` if the program needs the pixels, and do not call `Decal.Update` on a decal you drew into before that, since it sends the sprite to the card again and overwrites the result. The renderer does not blend the output with the target; it replaces it. Compared with the original (whose author calls it unfinished), several inputs get a texture unit each and the same texture coordinates, a compile failure is read from the driver's status instead of from there being any message, the box blur starts its sum from zero, the Sobel filter uses `texture()` (`texture2D` is not in core GLSL 3.30), and `DrawPartialDecal` with a size uses that size. `TransformedView` has `DrawDecal` and `DrawPartialDecal` overloads that take a `Shade`. See the `ShaderDemo` sample.

### Gfx3D
A software 3D pipeline (port of olcPGEX_Graphics3D).

**Import:** `Imports VbPixelGameEngine.Gfx3D` (the extension is the `Gfx3D` class; `Gfx3D.Math` holds the vector and matrix helpers)

**Key Classes:**
- `Mesh` - Triangle mesh; `LoadOBJFile` loads a Wavefront OBJ file
- `PipeLine` - `SetProjection`, `SetCamera`, `SetTransform`, `SetTexture`, `SetLightSource` and `Render` (also `RenderLine` and `RenderCircleXZ`); `RenderFlags` selects wireframe, textured or flat rendering
- `Vec3d`, `Mat4x4`, `Triangle`, `Math` - Vector and matrix types (`Mat_*` and `Vec_*` functions)

**Differences from the C++ original to know about:**
- `Vec2d`, `Vec3d`, `Triangle` and `Mat4x4` are classes here, where the original's are structs. `b = a` makes both names refer to one object, so changing one changes the other; copy with `New Vec3d(a)` (or `New Triangle(a)`, `New Mat4x4(a)`) when you need your own. The `Gfx3D.Math` functions return new objects and do not change what they are given, and `PipeLine.SetTransform` keeps its own copy of the matrix.
- The depth buffer is shared by everything in the process, as in the original: `ConfigureDisplay` sizes it from the engine's screen and `ClearDepth` clears it. Call both once the engine exists (`ConfigureDisplay` again if the screen size changes), and `ClearDepth` at the start of each frame that renders with `RenderDepth`. Two engines running at once would share and overwrite one buffer, so only one of them should render 3D with depth.
- A triangle with all three points on the inside of a clipping plane is copied into the caller's output triangle, so clipping against a plane never changes the triangle it was given.
- `RenderLine` and `RenderCircleXZ` clip at the near plane, where the original divides by a zero or negative `w`.

See the `CarCrimeCity1` and `CarCrimeCity2` samples in the Examples repository.

### QuickGUI
Simple GUI controls (port of olcPGEX_QuickGUI).

**Import:** `Imports VbPixelGameEngine.QuickGui`

**Components:** `Manager` (owns the controls; call `Update` and `Draw` each frame), `Label`, `Button`, `ImageButton`, `CheckBox`, `ImageCheckBox`, `TextBox`, `Slider`, `ListBox` and `ModalDialog`. Controls raise events such as `Button.Clicked`.

**Example:**
```vb
Private ReadOnly m_gui As New Manager
Private m_button As Button

' In OnUserCreate
m_button = New Button(m_gui, "Click me", New Vf2d(10, 40), New Vf2d(110, 20))
AddHandler m_button.Clicked, Sub() m_clicks += 1

' In OnUserUpdate
m_gui.Update(Me)
m_gui.Draw(Me)      ' with pixels; or m_gui.DrawDecal(Me) to draw the same controls with decals
```
`Manager.DrawDecal` draws every control with decal calls (filled and outlined rectangles, proportional decal text), as the original does; a control of your own that does not override `DrawDecal` is drawn with `Draw`. `ImageButton.IconDecal` is the icon as a decal, made on first use. In the original, the decal version of `ImageCheckBox` draws its frame even when the box is not checked; here it is drawn only when checked, as in the pixel version.
`ModalDialog` is a small file picker (two lists, folders and files) that takes over the screen: `Dim dialog As New ModalDialog()` once the engine exists, then `dialog.ShowFileOpen(folder)`. While it is shown your `OnUserUpdate` is not called; click a folder to open it, Backspace goes up, Escape closes it. It is a sketch, as in the original: it does not return the chosen file yet. It is experimental (`PGEX002`).

See the `QuickGuiDemo` sample.

### Palette
Interpolated color palettes (port of olcUTIL_Palette v1.00, from olc's `utilities` folder).

A palette is colors at positions from 0 to 1. `Sample(t)` blends the two colors either side of `t` (smooth, a little slower); `Index(0..255)` reads a table made from the palette (not smooth, very fast). The ready-made ones are `Palette.Stock.Greyscale`, `ColdHot` and `Spectrum`.

```vb
Dim pal As New Palette(Palette.Stock.Spectrum)
pal.Clear()
pal.SetColour(0.0, New Pixel(0, 0, 0))
pal.SetColour(0.5, New Pixel(200, 240, 255))
pal.SetColour(1.0, New Pixel(0, 0, 0))
Dim smooth As Pixel = pal.Sample(0.2)
Dim fast As Pixel = pal.Index(10)
```

Differences from the original: `SetColor` is there too; `Count` says how many colors are set; and sampling past the last color of a palette that stops short of 1 gives that last color (the original reads past the end of its list).

### Camera2D
A 2D camera for a world bigger than the screen (port of olcUTIL_Camera2D v1.01).

It works out where the visible part of the world starts (`GetViewPosition`); subtract that from a world position to get where to draw it. `Update(elapsedTime)` returns True when the target is in view. Modes (`SetMode`): `Simple` (the camera is where the target is), `EdgeMove` (moves when the target gets farther than `SetEdgeTriggerDistance` from the middle), `LazyFollow` (drifts toward it at `SetLazyFollowRate`), `FixedScreens` (jumps between whole screens) and `SlideScreens` (slides quickly between them). `SetWorldBoundary` and `EnableWorldBoundary` keep the view inside the world.

```vb
Dim camera As New Camera2D(New Vf2d(ScreenWidth, ScreenHeight))
camera.SetMode(Camera2D.Mode.LazyFollow)
camera.SetWorldBoundary(New Vf2d(0, 0), New Vf2d(1000, 800))
camera.EnableWorldBoundary(True)
' every frame:
camera.SetTarget(player.Position)
camera.Update(elapsedTime)
Dim screenPos = worldPos - camera.GetViewPosition()
```

**Version 3 additions.** A view scale (`New Camera2D(viewSize, viewPos, viewScale)` or `ViewScale`) is the number of screen pixels one world unit is, so 2 shows half as much of the world, twice as big; `GetViewSize` is then the visible area in world units (the screen size divided by the scale) and `GetScreenSize` the size in pixels. The world boundary and the two screen modes use that scaled size. `GetVisibleArea` is the visible part of the world as a `Geometry2D.Rect`; `WorldToScreen` and `ScreenToWorld` convert a position; `GetWorldTransform` gives the same as a `Gfx2D.Transform2D` (translate, then scale; `Forward` and `Backward` both work). `Mode.Free` is a camera that goes nowhere by itself; `SetPosition` puts it somewhere. `HandlePanAndZoom(Pge)` (or `HandlePanAndZoom(mousePos, pressed, held, wheel)`, which needs no engine) drags the world with the middle button and zooms about the cursor with the wheel; use it with `Free` mode, because any other mode moves the camera back on the next `Update`. `SetScaleLimits(min, max)` bounds the zoom.

```vb
camera.SetMode(Camera2D.Mode.Free)
camera.SetScaleLimits(0.25F, 8.0F)
' every frame:
camera.HandlePanAndZoom(Me)
camera.Update(elapsedTime)
Dim screenPos = camera.WorldToScreen(worldPos)
```

Differences from the original: the target is a value you set each frame (`SetTarget(position)`) or a function the camera asks (`SetTarget(Function() player.Position)`), where the original keeps a pointer to your variable. `ScreenSize` (16 by 15 by default) is settable, where the original fixes it. The two screen modes snap the view to a grid of that size, so set it to the size of the view (a view of 320 by 200 wants a `ScreenSize` of 320 by 200); with a view that is not the size of a screen the view jumps by a screen's size each time the target crosses a cell edge. `Update` is `Overridable`, as it is `virtual` there. `LazyFollow` and `SlideScreens` cover at most the whole distance in one frame, so a very long frame (a rate times the elapsed time above 1) puts the camera on the target instead of overshooting it and swinging back and forth.

### TrueType
Draws text in a TrueType (`.ttf`) font. `TrueTypeFont.Load(path, pixelSize)` returns a `PgeFont`; set the engine's `Font` property to it and every text call uses it, on the canvas and as decals. Characters are drawn the first time they are used, so any character in the file works, with smooth edges.

```vb
Imports VbPixelGameEngine.TrueType

Font = TrueTypeFont.Load("C:\Windows\Fonts\arial.ttf", 20)
DrawStringProp(10, 10, "Hello, " & ChrW(&H3A9), Presets.White)
```

`FontCatalog.Scan()` lists the installed fonts (`Family`, `Style`, `Path`); `TrueTypeFont.MeasureWidth`, `Ascent`, `Descent` and `IndexAtX` are for programs that lay out their own text. Use the proportional calls (`DrawStringProp`). Not supported: `.otf` with CFF outlines, collections, hinting and kerning. See [Fonts](Fonts.md).

### GameMode
A small base class for the parts of a game: a title screen, the game, a pause menu, game over (after the one in olcPixelGameEngine 3, where it is called `Mode`). `GameMode(Of TData, TState)` knows the data every mode shares (`Data`, usually a class holding the engine and what the parts pass to each other) and its own state (`State`, usually an enum). `OnUpdate(elapsedTime)` does a frame of the mode's work and returns the state the game should be in next: `Stay()` for its own, another to switch. `OnCreate` (once, when every mode has been made), `OnEnterMode(previous)` and `OnExitMode(next)` are there to override.

There is no manager: you keep the modes, and the switching is a few lines of your own.

```vb
Dim modes As New Dictionary(Of Screen, GameMode(Of GameData, Screen)) From {{Screen.Title, New TitleMode(data)}, {Screen.Play, New PlayMode(data)}}
For Each m In modes.Values : m.OnCreate() : Next
Dim current = Screen.Title
modes(current).OnEnterMode(current)
' every frame:
Dim [next] = modes(current).OnUpdate(elapsedTime)
If [next] <> current Then
  modes(current).OnExitMode([next])
  modes([next]).OnEnterMode(current)
  current = [next]
End If
```

### Animate2D
Animated sprites (port of olcUTIL_Animate2D v1.01). The types are inside `Animate2D`, so the names `Frame` and `Style` stay out of your way.

- `Animate2D.Frame` - a rectangle of a `Renderable` (a frame can have no picture, to use one animation on several pictures laid out alike)
- `Animate2D.FrameSequence` - frames played one after the other, in a `Animate2D.Style`: `Repeat`, `OneShot`, `PingPong` or `Reverse`
- `Animate2D.Animation(Of TState)` - one sequence for each value of an enum of your own
- `Animate2D.AnimationState` - the small token each animated thing carries; `Animation` changes it (`ChangeState`, `UpdateState`) and reads the frame for it (`GetFrame`)

```vb
Dim walk As New Animate2D.FrameSequence(0.1F, Animate2D.Style.Repeat)
walk.AddFrame(New Animate2D.Frame(sheet, New Vi2d(0, 0), New Vi2d(16, 16)))
walk.AddFrame(New Animate2D.Frame(sheet, New Vi2d(16, 0), New Vi2d(16, 16)))

Dim hero As New Animate2D.Animation(Of Pose)
hero.AddState(Pose.Walk, walk)

Dim state As New Animate2D.AnimationState     ' one for each animated thing
hero.ChangeState(state, Pose.Walk)
' every frame:
hero.UpdateState(state, elapsedTime)
Dim frame = hero.GetFrame(state)
DrawPartialDecal(pos, frame.SourceImage.Decal(), frame.SourcePosition, frame.SourceSize)
```

As in the original, a `PingPong` sequence shows its last frame twice in a row, and `AnimationState.Complete` is only true while the state's time is within a hundredth of a second of the end of the sequence (frames times frame duration), so it is a moment, not a lasting flag: read it right after `UpdateState`. An empty sequence throws when a frame is asked of it, and a state that was never added throws `KeyNotFoundException`.

These three come from olc's `utilities` folder, not the `extensions` folder. In this project they are extensions like the rest: plain classes in the root namespace that you create and call.

### Geometry2D
2D shapes and the questions you can ask of them (port of olcUTIL_Geometry2D v2.0). A point is a `Vf2d`. The shapes are structures nested inside `Geometry2D`, so the names `Line`, `Rect` and `Circle` stay out of your way:

- `Geometry2D.Line` (`Start`, `Finish`), `Geometry2D.Ray` (`Origin`, `Direction`; keep the direction at length 1), `Geometry2D.Rect` (`Pos`, `Size`), `Geometry2D.Circle` (`Pos`, `Radius`), `Geometry2D.Triangle` (`A`, `B`, `C`) and `Geometry2D.Polygon` (a list of points; as in the original it has no functions yet)
- Each has the helpers of the original: lengths, areas, perimeters, sides by index (`Rect.Side(i)` starts at the top and goes clockwise), `Line.Side(point)`, `Line.Coefficients()` and so on

The questions are shared functions named for what they ask, and the types you give them pick the one that answers:

| Function | Answers | Pairs it has |
|---|---|---|
| `Contains(a, b)` | does shape `a` wholly hold `b` (the edge counts) | point, line, rect, circle, triangle, each with point, line, rect, circle, triangle (a point or line holds nothing bigger than a point or line); and `Contains(ray, point)` |
| `Overlaps(a, b)` | does any of `a` touch any of `b` | the same, without rays |
| `Intersects(a, b)` | a list of the points where the outlines cross | the same, and a ray with a ray, point, line, circle, rect or triangle; `Intersects(line, line, True)` takes the lines as endless |
| `Closest(a, b)` | the point on `a` nearest `b` | any shape and a point; a ray and a point; a circle and a line, a line and a circle, a circle and a circle; a rect and a circle (the nearest point of the whole rect to the circle's center, as v3 does); a point and anything |
| `Collision(ray, shape)` | where a ray first hits it, and the surface normal there, or Nothing | line, rect, circle, triangle |
| `Reflect(ray, shape)` | the ray that bounces off, starting where it hit, or Nothing | line, rect, circle, triangle |
| `Project(circle, shape, ray)` | where the circle's middle is when it has traveled along the ray as far as it can before it touches the shape, or Nothing | point, circle, line, rect, triangle |
| `EnvelopeC` / `BoundingCircle`, `EnvelopeR` / `BoundingBox` | the smallest circle or rectangle that holds the shape | point, line, rect, circle, triangle |

```vb
Dim box As New Geometry2D.Rect(New Vf2d(10, 10), New Vf2d(50, 30))
Dim ball As New Geometry2D.Circle(New Vf2d(55, 20), 8)
If Geometry2D.Overlaps(box, ball) Then
  Dim hits = Geometry2D.Intersects(box, ball)   ' where their outlines cross
End If

Dim q As New Geometry2D.Ray(New Vf2d(0, 20), New Vf2d(1, 0))
Dim bounce = Geometry2D.Reflect(q, box)          ' a Ray? : Nothing when it misses
```

Differences from the original, which is generic over the number type (VB cannot do arithmetic on a generic type):

- Everything is `Single`, with `Vf2d` for points. `Double` and `Integer` shapes are not provided.
- Pairs the original has only as unfinished stubs, which return a zero point or nothing, are left out: `Closest` between two lines, or a rect, circle or triangle and a line, rect or triangle (apart from the circle and line ones above, and the rect and circle one), and `Reflect` of a ray off a point or another ray. `Closest(ray, point)`, a stub there, is worked out here.
- `Intersects(ray, point)` means a point on the ray; the original takes any point on the endless line through it. Two circles that just touch from outside give one point (the original's check for it never fires, so it gave two equal points).
- The original lists `Reflect` off a triangle as always failing; here it works, as it only needs the collision.
- A rectangle's or triangle's collision normal can point either way (into or out of the shape, depending on which side was hit, as in the original); `Reflect` bounces the same either way.
- `Overlaps(circle, rect)` is false for a circle that only just touches the rectangle, and `Overlaps(line, line)` is false for two parallel lines even when they lie along one another; both as in the original.

### QuadTree
A tree for finding which of many rectangles touch a given area without looking at all of them (port of olcUTIL_QuadTree v1.0). `QuadTree(Of T)` keeps items of any type, each with a `Geometry2D.Rect`:

```vb
Dim tree As New QuadTree(Of Enemy)(New Geometry2D.Rect(New Vf2d(0, 0), New Vf2d(1000, 1000)))
Dim entry = tree.Insert(enemy, New Geometry2D.Rect(enemy.Pos, enemy.Size))

tree.Relocate(entry, New Geometry2D.Rect(enemy.Pos, enemy.Size))   ' it moved
For Each e In tree.Search(New Geometry2D.Rect(New Vf2d(100, 100), New Vf2d(50, 50)))
  Console.WriteLine(e.Item)                                       ' each e is an Entry
Next
tree.Remove(entry)
```

- `Insert(item, area)` returns an `Entry` (`Item`, `Area`, `IsRemoved`); keep it to move or remove the item later. `Remove(entry)` and `Relocate(entry, area)` take it back.
- `Search(area)` returns the entries whose rectangle overlaps the area (touching counts), or `Search(area, list)` adds them to a list you reuse so a frame allocates nothing.
- `Count`, `Entries` (in the order inserted), `Area`, `Clear()`, and `Resize(area)`, which keeps every item and files it again.
- `New(area, maxDepth)` sets how deep the tree may divide (default 8). Items that do not fit in one quarter stay in the cell above; items outside the area are kept and found too.

Differences from the original:

- One class takes the place of its `DynamicQuadTree` and `QuadTreeContainer`, and entries replace iterators and pointers into a list.
- The original's removal, relocation, `Resize` and `Clear` have defects (items lost or left behind, empty cells never freed); here every answer is checked against looking at each item, after inserts, removals, moves, resizes and at several depths.
- Empty cells are freed as items leave, so a tree that is moved through every frame does not grow.
- Built on `Geometry2D`, so it takes `Single` rectangles like the rest.

### Container
A list with one item selected, such as the layers of an image editor (port of olcUTIL_Container v1.00). `Container.SingleSelection(Of T)` is an `IList(Of T)`, so it works wherever a list does, and adds:

```vb
Dim layers As New Container.SingleSelection(Of String)({"background", "shadow", "text"})
layers.Select(1)                  ' clamped to the list; layers.Selection is the index, layers.Selected the item
layers.MoveUp()                   ' swap the selected item with the next; the selection goes with it
layers.MoveDown(2)                ' swap item 2 with the one before it (True if there was one)
layers.InsertAfter(0, "glow")
```

"Up" means toward the end of the list (a higher index), as in the original.

Differences from the original, which derives from `std::vector` and so cannot keep its selection right:

- It wraps a list instead of deriving from one, and the selection stays on the same item when you add, insert, remove or clear.
- The indexed `MoveUp(index)` and `MoveDown(index)` also keep the selection on its item (the original left the index where it was, so it could end up on a different item).
- `InsertAfter` works; the original does not compile when called.
- An empty list is handled: `Select` does nothing and `Selected` is an `InvalidOperationException` (the original wraps around or reads past the end).
- The original's header promises "an assortment of containers", but `SingleSelection` is the only one in it.

### Hardware3D
Helpers for the engine's 3D drawing (`SetProjection3D`, `DrawMesh3D`, `DrawLine3D`; see Decals.md), a port of olcUTIL_Hardware3D v1.01. Everything is nested in `Hardware3D` (`Hardware3D.Vf3d`, `Hardware3D.Mat4` and so on; add `Imports VbPixelGameEngine.Hardware3D` to use the short names). The world is left handed, as in the original: +x to the right, +y up, +z away from you.

- **`Vf3d`** and **`Mat4`**: a 3D vector (`Dot`, `Cross`, `Norm`, `Lerp`, the arithmetic operators) and a 4x4 matrix (`Translation`, `Scaling`, `RotationX/Y/Z`, `Projection`, `PointAt`, `QuickInvert`, `Invert`, `Transpose`, `*` with a matrix or a point). `Mat4.ToArray()` is the 16 numbers the engine's calls take, column by column.
- **Meshes**: `Mesh` is lists of positions, normals, texture coordinates and colors, which is what `DrawMesh3D(modelView, decal, mesh.Layout, mesh.Pos, mesh.UV, mesh.Col)` takes. `CreateCube(size, offset)`, `CreateSanityCube()` (a unit cube whose sides take their pictures from one cross shaped texture) and `LoadObj(path)` / `ParseObj(lines)`.
- **Rays**: `RayVsTriangle`, `RayVsPlane` and `RayVsMesh` (every triangle hit, nearest first), each giving a `RayHit` (`Point`, `T`).
- **Cameras**: `Camera3D` (position, target, field of view, screen size, clipping planes, `Projection`, `View`, `ScreenRay(screenPos)`), `Camera3DSimpleFPS` (walk, strafe, turn) and `Camera3DOrbit` (`Spin`, `Pan`, `Zoom` about a target).

```vb
Dim cam As New Camera3DOrbit With {.Target = New Vf3d(0, 0, 0), .Position = New Vf3d(0, 3, -10)}
cam.ScreenSize = New Vi2d(ScreenWidth, ScreenHeight)

' every frame
If GetMouse(0).Held Then cam.Spin(New Vf2d(mouseDx, mouseDy))
cam.Update()
SetProjection3D(cam.Projection.ToArray())
DrawMesh3D((cam.View * Mat4.Translation(2, 0, 0)).ToArray(), texture, mesh.Layout, mesh.Pos, mesh.UV, mesh.Col)

Dim ray = cam.ScreenRay(New Vf2d(GetMouseX, GetMouseY))
Dim hits = RayVsMesh(cam.Position - New Vf3d(2, 0, 0), ray, mesh)   ' the mesh sits at 2, 0, 0
```

Differences from the original:

- `Vf3d` and `Mat4` are `Single` only and are not the engine's `Vf2d` family; the matrix is a class with `m(column, row)`. `Mat4.Projection` gives the clip space the engine takes (the original's put depth from 0 to 1).
- `Invert` returns Nothing for a matrix with no inverse, and the original's reference-returning `GetViewForward` and `GetViewRight` (which hand back a destroyed temporary) are plain properties.
- `LoadObj` handles `v//vn`, `v/vt`, negative indices and faces with more than three corners (cut into triangles), where the original read past the end on `v//vn`, dropped everything but triangles and threw on bad numbers.
- `RayVsPlane` only gives points in front of the ray, `RayVsMesh` also tests fans and strips (the original had empty stubs), and `ScreenRay` needs `ScreenSize`.
- A spin on the orbit camera is used up by one `Update`; in the original it kept turning until told zero. `Pan(Vf2d)` takes the pixels the mouse moved, so the scene follows the mouse (the original's `Pan(Vf3d)` is there too).
- Both cubes wind counterclockwise as seen from outside, so `CullMode.CCW` hides only the inside (the original's two cubes wound opposite ways).
- `ELLIPSE(cx, cy, rx, ry, fill)` - an ellipse about a center in the draw color (so STROKE, OVER and ALPHA apply to it); the engine's own `DrawCircle` has no elliptical form
- `TEXT(x, y, s)`, `TEXTPAPER(n)` / `TEXTPAPEROFF()` - SpecBAS's `TEXT MOVE x,y;s` in the 8 by 8 font at a pixel position, in the ink, on a background while a paper is set
- `HSVTORGB(h, s, v)`, `POLAR(dx, dy)`, `POLARDIST(dx, dy)` - the 24 bit color for a hue, saturation and value; the angle of a point (in the current angle mode) and its distance from the origin
- Windows and pictures (`SpecBAS.Surfaces.vb`): `GRAPHICNEW(w, h, trans)` makes a picture that is not shown, `WINDOWNEW(x, y, w, h, trans)` a window laid over the screen, each answering with a number. `WINDOWTARGET(n)` chooses the window that drawing, `WINDOWPUTGRAPHIC` (with optional rotate and scale), `WINDOWGRAB` and `WINDOWSCROLL` work on (0 is the screen); `WINDOWGRAPHIC(n)` sends drawing to a picture instead. Also `WINDOWMOVE`, `WINDOWHIDE`, `WINDOWSHOW`, `WINDOWERASE`, `WINDOWROLL`, `WINDOWCOPY` (scaling copy between windows) and `GRAPHICERASE`. Every surface keeps palette indexes, so PALETTE changes show on all of them. The windows are laid over the screen after each frame's update and taken off again before the next, so what the program drew on the screen is never damaged. They need `INDEXED()`, which the calls make themselves. `WINDOWNEWDEEP(x, y, w, h, alpha)` makes a 32 bit window (`WINDOW NEW .. BPP 32 [ALPHA]`): colors there are 24 bit values and the PALETTE statements leave it alone; with `alpha` the top byte of a color (`&HAARRGGBB`) is how see-through that pixel is (0 is solid, as in SpecBAS), CLS makes the window see-through, it starts out see-through and is blended over what is below it
- Pictures from files (`SpecBAS.Images.vb`): `GRAPHICLOAD(name, trans)` and `WINDOWNEWLOAD(x, y, w, h, trans, name)`. An 8-bit or 4-bit indexed PNG, an 8-bit PNG in gray and an 8 or 4-bit BMP are read directly, so the pixels stay palette indexes and the file's own palette is kept; `PALETTECOPY(id, first, count, to)` then installs entries of it on the screen palette and `GRAPHICREMAP(id)` matches the pixels to the screen palette instead. (`Sprite` is not used for these because it decodes to RGBA and drops the palette.) Any other file (a true color PNG, a GIF, a JPEG) goes through `Sprite` and each pixel is matched to the nearest color of the current palette. Files are looked up by name, ignoring the folder and the case, in `SpecBAS.AssetFolder` (the `assets` folder beside the program). `GFXW`, `GFXH`, `WINW`, `WINH`, `GPOINT` and `RGBN` answer sizes, a picture's pixel and the nearest palette entry to a 24 bit color
- Menus (`SpecBAS.Menus.vb`): `MENUNEW(items...)` answers with the number of a new menu (an item of `"-"` is a line), `MENUADDMENU(parent, item, child)` hangs a submenu off an item, `MENUFONT(id, sx, sy)` scales the text (submenus included), `MENUSHOW(id, x, y)` opens it as a popup (x and y of -1 mean where the mouse is) and `MENUHIDE()` closes it. The popup is drawn over the screen after each frame and follows the mouse: moving over an item with a submenu opens it, a click on a plain item chooses it and a click anywhere else closes the menu. `LASTM()` and `LASTMI()` tell which menu and which item (from 1; 0 for none) were chosen, and `ONMENU(0, handler)` / `ONMENU(1, handler)` / `ONMENU(2, handler)` run a handler when the menu is shown, when an item is chosen and when it closes (`Nothing` turns one off). The handlers run from `WAITFRAME`, where `ON EVERY` runs too.
- Fonts from pictures and palette files (`SpecBAS.Images.vb`): `FONTNEWLOAD(w, h, mode, name)` cuts a font from a picture (w by h cells, left to right and top to bottom, from character 32; the color at the picture's top left corner is see-through, and a font of mode 1 keeps the picture's own colors), and `LOADPALETTE(name)` sets the colors of a palette file SpecBAS keeps (only `pico8` is known). Each window remembers the font chosen while it was the one drawn on. A picture loaded on a true color screen shows its own colors, and a window bigger than its picture holds the picture at its top left corner. A line of text ended at the bottom of the screen no longer scrolls it; the screen scrolls when the next character is written.
- Sprites (`SpecBAS.Sprites.vb`): `SPRITENEW(x, y)` answers with a sprite's number, `SPRITEADDFRAME(id, picture, pause)` adds a picture to its animation (each frame is shown for `pause` fiftieths of a second, then the next, round and round), `SPRITESHOW`, `SPRITEHIDE` and `SPRITEERASE` show, hide and remove it, and `SPRITEMOVE(id, x, y, frames)`, `SPRITESCALE(id, factor, frames)` and `SPRITEROTATE(id, angle, frames)` take it to a place, size and angle (about its middle, in the program's angle mode) at once (frames 0) or over that many frames. Sprites are drawn over the screen and windows after each frame.
- Window and picture extras (`SpecBAS.Surfaces.vb`): `WINDOWFRONT`/`WINDOWBACK` stack windows, `WINDOWMIRROR`/`WINDOWFLIP` turn a window's contents, `GRAPHICGRAB` cuts a part of a picture into a new one, `GRAPHICSCALE`/`GRAPHICSCALETO` resize a picture, and `LOGW`/`LOGH` give the screen size in ORIGIN coordinates.
- Zones and nubs (`SpecBAS.Zones.vb`): `ZONENEW(x, y, w, h)`, `ZONEERASE(id)` and `INZONE(x, y)` (the newest zone holding the point, or -1) test points against rectangles. `NUBX(n)` and `NUBY(n)` answer from -32768 to 32767 like SpecBAS's thumb sticks; the engine has no game controller, so nub 1 is the arrow keys and nub 2 is the mouse pointer.
- `ELLIPSETEXT`, `RECTTEXT` and `POLYGONTEXT` (`SpecBAS.FillText.vb`) are `FILL text`: the shape is filled with the characters of the text, row after row from its top left, using the ink codes in the text; only the dots inside the shape are drawn.
- `PLAY` MIDI strings (`Y`): notes are numbered the SpecBAS way ((octave + 1) * 12 + the note), played as plucked tones, and track 10 plays General MIDI drums (kick, snare, hi-hats, toms, cymbals, clicks) as synthesized noise and tones.
- `GRAPHICMIRROR` and `GRAPHICFLIP` turn a picture left to right or upside down (the picture version of `WINDOWMIRROR` and `WINDOWFLIP`); `RECTTOPEN(x, y, fill)` is `RECTANGLE TO x, y`, a rectangle with one corner at the pen.
- `BANKPICKOPEN`, `BANKPICKDONE` and `BANKPICKRESULT` stand in for SpecBAS's file dialog (`LOAD "" BANK NEW id`): the file is the first command line argument, or the first file dropped on the window; `BANKLENGTH` is the size of a bank.
- `TEXTINVERSE(True)` makes the next `TEXT` draw the other way round (the paper color on a box of the ink color); `TEXTINVERSE(False)` puts it back. This is `TEXT INVERSE n;`.
- `MENUBOXSHOW(title, items...)` opens a popup in the middle of the screen (title, a line, then the items); `MENUBOXOPEN` says whether it is still up and `MENUBOXRESULT` gives the item chosen (from 1) or -1 if it was closed without one. This is what SpecBAS's `MENUBOX` becomes.
- Raw memory (`SpecBAS.Memory.vb`): `STRADDR(text)`, `DATADDR(picture)` and `WINADDR(window)` give an address in a made-up address space (there is no real memory to point into); `MEMRD`, `DMEMRD` and `FMEMRD` read a byte, two bytes and a float there, `MEMWRT`, `MEMWRTD` and `MEMWRTF` write them. The address of a text is a copy of its bytes (with room to spare); the address of a picture or window reaches its pixels, a byte being a palette index.
- Banks and splitting (`SpecBAS.vb`): `BANKNEW(size)` makes a block of bytes (answers with its number), `BANKPEEK(bank, address)` and `BANKPOKE(bank, address, value)` read and write it (a byte wraps into 0 to 255; outside the block nothing happens), and `SPLITTEXT(text, base, separators...)` cuts a text at any of the separators into the pieces for `DIM a$(SPLIT ...)` (empty pieces are left out).
- Mouse picture and master volume: `MOUSEGRAPHIC(id, hotX, hotY)` draws a picture at the mouse (id 0 stops it; the pointer of the system is not hidden, since the engine cannot do that) and `VOLUME(v)` sets the master volume of everything played, 0 to 1. `BREV(n, bits)` reverses the bits of a number.
- The default field of view is 60 degrees (the original's was 180). The orbit camera's turn follows the p5.js trackball gesture, as in the original.

## Creating Extensions

Extensions inherit from `PgeExtension` and reach the running engine through the protected `Pge` property.

```vb
Public Class MyExtension
  Inherits PgeExtension

  Public Shared Sub DoSomething()
    Pge.Draw(10, 10, Presets.Red) ' Access the main engine
  End Sub
End Class
```
