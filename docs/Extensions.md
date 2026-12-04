# Extensions (PGEX)

vbPixelGameEngine supports extensions that add additional functionality. Extensions are implemented as separate modules that can be imported.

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
2D graphics utilities including collision detection and geometric operations.

**Import:** `Imports VbPixelGameEngine.Gfx2D`

**Key Functions:**
- Triangle/quad rendering
- Collision detection (point, line, circle, triangle)
- Geometric utilities

### PopUpMenu
Keyboard-driven pop-up menus with nested, scrollable tables (port of olcPGEX_PopUpMenu).

**Import:** `Imports VbPixelGameEngine.PopUp`

**Key Types:**
- `Menu` - a menu item; give it children (and `SetTable`) to make a submenu
- `Manager` - tracks the open panels and handles `OnUp`, `OnDown`, `OnLeft`, `OnRight`, `OnBack` and `OnConfirm`

Menus are drawn from a 9-patch sprite sheet of 8x8 patches; the `PopUpMenuDemo` sample includes one.

### Sound
Wave playback and a user synth through a software mixer (port of olcPGEX_Sound v0.4).

**Import:** `Imports VbPixelGameEngine`

**Key Members:**
- `Sound.InitialiseAudio()` / `Sound.DestroyAudio()`: start and stop the mixer (Windows uses `waveOut`; Linux uses ALSA and needs `libasound2`)
- `Sound.LoadAudioSample(file)` returns an id; `PlaySample(id, looping)`, `StopSample(id)`, `StopAll()`
- `Sound.SetUserSynthFunction` / `SetUserFilterFunction`: generate or filter sound on the audio thread
- `Sound.IAudioOutput`: implement it and pass it to `InitialiseAudio` to play through another library

Waves must be 16-bit PCM. See the `SoundDemo` sample.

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

### Gfx3D
3D graphics pipeline with meshes, cameras, and lighting.

**Import:** `Imports VbPixelGameEngine.Gfx3D`

**Key Classes:**
- `Mesh` - 3D model data
- `Camera` - View/projection matrices
- `Pipeline` - Rendering pipeline

### SpecBAS
Spectrum BASIC compatible graphics.

**Import:** `Imports VbPixelGameEngine.SpecBAS`

### Stella
Atari 2600 style graphics.

**Import:** `Imports VbPixelGameEngine.Stella`

### QuickGUI
Simple GUI components.

**Import:** `Imports VbPixelGameEngine.PGEX.QuickGui`

**Components:**
- Buttons
- Text boxes
- Sliders
- Checkboxes

**Example:**
```vb
Imports VbPixelGameEngine.PGEX.QuickGui

Dim gui As New QuickGui()
Dim button As New GuiButton("Click me", 10, 10, 100, 20)
gui.AddControl(button)
```

## Creating Extensions

Extensions inherit from `PGEX` and can access the main engine via `pge`.

```vb
Public Class MyExtension
    Inherits PGEX

    Public Sub DoSomething()
        pge.Draw(10, 10, Pixel.Red) ' Access main engine
    End Sub
End Class
```