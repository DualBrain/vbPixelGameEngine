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
Helpers modeled on SpecBAS (the ZX Spectrum-style BASIC): a 256-color palette, ink/paper state and an angle mode.

**Key Functions:**
- `INK(i)`, `PAPER(i)`, `CLS()`, `CLS(i)` - Select colors by palette index (indexes wrap into 0 to 255) and clear the screen
- `PLOT(x, y)`, `PLOT(ink, x, y)`, `PLOT(array)` - Plot pixels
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
* `samples/misc/ModDemo` is a module player in the style of MOD4WIN with a WinAmp style playlist editor, on Windows, Linux and in a web page (`ModDemo/Web`). It has clickable transport buttons, a display of the time, song position, speed and tempo, a meter for each channel (click a number to mute it), and a playlist you add to by dropping modules or folders on the window, select, reorder (sort, shuffle), remove, and play with a double click; it goes on to the next module when one ends. Space pauses, `N` switches between PAL and NTSC pitch. It ships no modules; they are the property of their composers.
* `samples/misc/DecalDemo` shows decals and layers (see [Decals](Decals.md)): turned and scaled pictures, a warped quad, a glow blended in three ways, text at odd sizes, and a background layer.
* `samples/misc/ConsoleDemo` shows the engine's console (`ConsoleShow`, `OnConsoleCommand`, `ConsoleOut`, `ConsoleCaptureStdOut`): F1 opens it, and `help` lists what it understands.
* `samples/misc/WindowIcon` shows `SetWindowIcon`: the engine's icon, a sprite drawn in code, a clock redrawn every second, or an image file. It runs on Windows, Linux and in a web page (the tab's icon).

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

See the `36 - CarCrimeCity1` and `40 - CarCrimeCity2` samples.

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
m_gui.Draw(Me)
```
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

Differences from the original: the target is a value you set each frame (`SetTarget(position)`) or a function the camera asks (`SetTarget(Function() player.Position)`), where the original keeps a pointer to your variable. `ScreenSize` (16 by 15 by default) is settable, where the original fixes it. The two screen modes snap the view to a grid of that size, so set it to the size of the view (a view of 320 by 200 wants a `ScreenSize` of 320 by 200); with a view that is not the size of a screen the view jumps by a screen's size each time the target crosses a cell edge. `Update` is `Overridable`, as it is `virtual` there. `LazyFollow` and `SlideScreens` cover at most the whole distance in one frame, so a very long frame (a rate times the elapsed time above 1) puts the camera on the target instead of overshooting it and swinging back and forth.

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
| `Closest(a, b)` | the point on `a` nearest `b` | any shape and a point; a ray and a point; a circle and a line, a line and a circle, a circle and a circle; a point and anything |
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
- Pairs the original has only as unfinished stubs, which return a zero point or nothing, are left out: `Closest` between two lines, or a rect, circle or triangle and a line, rect or triangle (apart from the circle and line ones above), and `Reflect` of a ray off a point or another ray. `Closest(ray, point)`, a stub there, is worked out here.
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
