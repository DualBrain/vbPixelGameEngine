# PixelGameEngine Class

The main class of vbPixelGameEngine. All games inherit from this class.

## Properties

### AppName
```vb
Public Property AppName As String
```
The name of the application, displayed in the window title.

## Methods

### Construct
```vb
Public Function Construct(screen_w As UInteger, screen_h As UInteger, pixel_w As UInteger, pixel_h As UInteger, Optional full_screen As Boolean = False, Optional vsync As Boolean = False, Optional cohesion As Boolean = False, Optional real_window As Boolean = False) As RCode
```
Initializes the engine with screen dimensions and pixel scaling.

**Parameters:**
- `screen_w`: Screen width in pixels
- `screen_h`: Screen height in pixels
- `pixel_w`: Pixel width scaling
- `pixel_h`: Pixel height scaling
- `full_screen`: Whether to run in fullscreen mode
- `vsync`: Whether to enable VSync
- `cohesion`: When the window is resized, scale the picture by whole numbers of window pixels only (every engine pixel the same size; the rest is border) instead of stretching it to fit
- `real_window`: Make the screen exactly as big as the window, one pixel to one, and follow the window when it is resized (the pixel size then only says how big the window starts: 240 by 135 at 4 by 4 starts as a 960 by 540 screen). The screen changes size between frames, so `ScreenWidth` and `ScreenHeight` stay put during one `OnUserUpdate`

**Returns:** `RCode.Ok` on success, `RCode.Fail` on failure

**Example:**
```vb
If game.Construct(800, 600, 1, 1, False, True) Then
    game.Start()
End If
```

### Start
```vb
Public Function Start() As RCode
```
Starts the game loop. This method blocks until the game ends.

**Returns:** `RCode.Ok` on success

### OnUserCreate (Virtual)
```vb
Protected Overridable Function OnUserCreate() As Boolean
```
Called once when the game starts, before the first frame. Use for initialization.

**Returns:** `True` to continue, `False` to exit

**Example:**
```vb
Protected Overrides Function OnUserCreate() As Boolean
    ' Load resources, initialize variables
    Return True
End Function
```

### OnUserUpdate (Virtual)
```vb
Protected Overridable Function OnUserUpdate(fElapsedTime As Single) As Boolean
```
Called every frame. Contains game logic and rendering.

**Parameters:**
- `fElapsedTime`: Time elapsed since last frame in seconds

**Returns:** `True` to continue, `False` to exit

**Example:**
```vb
Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    ' Handle input
    If GetKey(Key.ESCAPE).Pressed Then Return False

    ' Update game state

    ' Render
    Draw(100, 100, Pixel.White)

    Return True
End Function
```

### OnUserDestroy (Virtual)
```vb
Protected Overridable Sub OnUserDestroy()
```
Called when the game ends. Use for cleanup.

### IsFocused
```vb
Public Function IsFocused() As Boolean
```
Returns whether the game window is currently focused.

**Returns:** `True` if focused

### GetKey
```vb
Public Function GetKey(k As Key) As HWButton
```
Gets the state of a keyboard key.

**Parameters:**
- `k`: The key to check

**Returns:** `HWButton` with `Pressed`, `Released`, `Held` properties

**Example:**
```vb
If GetKey(Key.SPACE).Pressed Then
    ' Jump
End If
```

### GetMouse
```vb
Public Function GetMouse(b As UInteger) As HWButton
```
Gets the state of a mouse button.

**Parameters:**
- `b`: Mouse button (0=left, 1=middle, 2=right)

**Returns:** `HWButton` with `Pressed`, `Released`, `Held` properties

### GetMouseX / GetMouseY / GetMousePos / GetMouseWheel
```vb
Public Function GetMouseX() As Integer
Public Function GetMouseY() As Integer
Public ReadOnly Property GetMousePos() As Vi2d
Public Function GetMouseWheel() As Integer
```
Get mouse position and wheel delta.

**Returns:** Mouse coordinates in pixel space, or wheel delta

### ScreenWidth / ScreenHeight
```vb
Public Function ScreenWidth() As Integer
Public Function ScreenHeight() As Integer
```
Get the screen dimensions.

**Returns:** Screen width/height in pixels

### GetDrawTargetWidth / GetDrawTargetHeight / GetDrawTarget
```vb
Public Function GetDrawTargetWidth() As Integer
Public Function GetDrawTargetHeight() As Integer
Public Function GetDrawTarget() As Sprite
```
Get information about the current drawing target.

**Returns:** Dimensions and sprite of current draw target

### SetDrawTarget
```vb
Public Sub SetDrawTarget(target As Sprite)
```
Set the drawing target. Pass `Nothing` to draw to screen.

**Parameters:**
- `target`: Sprite to draw to, or `Nothing` for screen

**Example:**
```vb
Dim buffer As New Sprite(100, 100)
SetDrawTarget(buffer)
' Draw to buffer
SetDrawTarget(Nothing) ' Back to screen
DrawSprite(0, 0, buffer)
```

### SetPixelMode
```vb
Public Sub SetPixelMode(m As Pixel.Mode)
Public Sub SetPixelMode(pixelMode As Func(Of Integer, Integer, Pixel, Pixel, Pixel))
Public Function GetPixelMode() As Pixel.Mode
```
Set the pixel blending mode for drawing operations.

**Parameters:**
- `m`: Pixel mode (Normal, Mask, Alpha, Custom)
- `pixelMode`: Custom blending function

### SetPixelBlend
```vb
Public Sub SetPixelBlend(fBlend As Single)
```
Set the blend factor for alpha blending (0.0 to 1.0).

### Draw
```vb
Public Function Draw(x As Integer, y As Integer, p As Pixel) As Boolean
Public Function Draw(pos As Vi2d, p As Pixel) As Boolean
```
Draw a single pixel.

**Parameters:**
- `x`, `y`: Position
- `pos`: Position vector
- `p`: Pixel color

**Returns:** `True` if pixel was drawn

**Example:**
```vb
Draw(10, 10, Pixel.White)
Draw(New Vi2d(20, 20), Pixel.Red)
```

### DrawLine
```vb
Public Sub DrawLine(x1 As Integer, y1 As Integer, x2 As Integer, y2 As Integer, p As Pixel, Optional pattern As UInteger = &HFFFFFFFFUI)
Public Sub DrawLine(pos1 As Vi2d, pos2 As Vi2d, p As Pixel, Optional pattern As UInteger = &HFFFFFFFFUI)
```
Draw a line between two points.

**Parameters:**
- `x1`, `y1`, `x2`, `y2`: Start and end coordinates
- `pos1`, `pos2`: Start and end vectors
- `p`: Color
- `pattern`: Bit pattern for dashed lines

As in olcPixelGameEngine 2.x, the line is clipped to the draw target first, so a line that runs off the edge ends at the edge. (1.24 drew the whole line and dropped the pixels outside, which put a clipped diagonal on slightly different pixels.)

### DrawCircle / FillCircle
```vb
Public Sub DrawCircle(x As Integer, y As Integer, radius As Integer, p As Pixel, Optional mask As Byte = &HFF)
Public Sub DrawCircle(pos As Vi2d, radius As Integer, p As Pixel, Optional mask As Byte = &HFF)
Public Sub FillCircle(x As Integer, y As Integer, radius As Integer, p As Pixel)
Public Sub FillCircle(pos As Vi2d, radius As Integer, p As Pixel)
```
Draw or fill circles.

**Parameters:**
- `x`, `y`: Center position
- `pos`: Center vector
- `radius`: Circle radius (0 is a single pixel; a circle wholly off the draw target draws nothing, and no point is drawn twice, which matters in alpha mode)
- `p`: Color
- `mask`: Octant mask for partial circles

### DrawRect / FillRect
```vb
Public Sub DrawRect(x As Integer, y As Integer, w As Integer, h As Integer, p As Pixel)
Public Sub DrawRect(pos As Vi2d, size As Vi2d, p As Pixel)
Public Sub FillRect(x As Integer, y As Integer, w As Integer, h As Integer, p As Pixel)
Public Sub FillRect(pos As Vi2d, size As Vi2d, p As Pixel)
```
Draw or fill rectangles.

### DrawTriangle / FillTriangle
```vb
Public Sub DrawTriangle(x1 As Integer, y1 As Integer, x2 As Integer, y2 As Integer, x3 As Integer, y3 As Integer, p As Pixel)
Public Sub DrawTriangle(pos1 As Vi2d, pos2 As Vi2d, pos3 As Vi2d, p As Pixel)
Public Sub FillTriangle(x1 As Integer, y1 As Integer, x2 As Integer, y2 As Integer, x3 As Integer, y3 As Integer, p As Pixel)
Public Sub FillTriangle(pos1 As Vi2d, pos2 As Vi2d, pos3 As Vi2d, p As Pixel)
```
Draw or fill triangles.

### DrawSprite
```vb
Public Sub DrawSprite(x As Integer, y As Integer, sprite As Sprite, Optional scale As Integer = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)
Public Sub DrawSprite(pos As Vi2d, sprite As Sprite, Optional scale As Integer = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)
```
Draw a sprite at the specified position.

**Parameters:**
- `x`, `y`: Position
- `pos`: Position vector
- `sprite`: Sprite to draw
- `scale`: Scale factor
- `flip`: Mirror it: `Sprite.Flip.Horizontal`, `Sprite.Flip.Vertical`, or both with `Or`

### DrawPartialSprite
```vb
Public Sub DrawPartialSprite(x As Integer, y As Integer, sprite As Sprite, ox As Integer, oy As Integer, w As Integer, h As Integer, Optional scale As Integer = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)
Public Sub DrawPartialSprite(pos As Vi2d, sprite As Sprite, sourcepos As Vi2d, size As Vi2d, Optional scale As Integer = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)
```
Draw a portion of a sprite. With `flip`, the portion is mirrored within itself.

### MaxFPS / MaxElapsedTime
Two optional limits on the frame loop, both off (0) by default, so a program that sets neither runs as it always did. Set them before `Start`, or at any time.

- `MaxFPS` is the most frames per second the engine runs. It waits before a frame that would come too soon (sleeping most of the time, spinning for the last bit), so a window with vsync off does not use a whole processor core. This matters most with several windows. A platform whose frames are called back by the system (a web browser) sets its own pace and ignores it.
- `MaxElapsedTime` is the longest step, in seconds, that `OnUserUpdate` is given. After a stall (a pause in a debugger, a window being dragged) the next frame would get one huge step and the game would jump; with a limit it gets at most this much. About 0.25 suits most games. `GetFPS` still shows the real rate.

```vb
Public Sub New()
    AppName = "My Game"
    MaxFPS = 60
    MaxElapsedTime = 0.25F
End Sub
```

### GetDrawMetrics / ResetDrawMetrics
```vb
Public Function GetDrawMetrics() As DrawMetrics
Public Sub ResetDrawMetrics()
```
Counts of the work the engine hands the renderer, for finding out where a slow frame goes. They are always on and cost a few additions a frame. `GetDrawMetrics` returns what has been counted since the last `ResetDrawMetrics`; a frame is counted when it is shown, so to see one frame, read at the start of the next update and reset there:

```vb
Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    Dim m = GetDrawMetrics()      ' the frame before
    ResetDrawMetrics()
    DrawString(New Vi2d(2, 2), $"{m.DrawCalls} calls, {m.Vertices} vertices, {m.TextureChanges} binds")
    ...
```

| Field | Counts |
| --- | --- |
| `Frames` | Frames shown. |
| `SoftwareFrames` | Of those, the ones the engine put together itself because the renderer cannot draw decals (or `HardwareDecals` is off). |
| `LayersDrawn` | Layer pictures drawn: the canvas (layer 0) each frame, and each other layer that is shown. |
| `DecalTasks` | Decal and 3D pieces drawn. |
| `Vertices` | Vertices in those pieces. |
| `TextureChanges` | Times the decal picture changed from one piece to the next. Drawing from one sheet in a row binds it once; alternating two pictures binds every time. |
| `StateChanges` | Times the blend mode, vertex layout or 3D setup changed from one piece to the next. |
| `LayerUploads` | Times pixels were sent to the renderer: the canvas every frame, another layer when it changed. A frame put together in software is one upload. |
| `DecalUpdates` | Decals made or `Update`d (a GPU renderer sends the picture again). Counted for the whole process, so with several engines it includes the others'. |
| `DrawCalls` | `LayersDrawn + DecalTasks`: the pieces handed over to be drawn. |

These are counted in the engine, so they read the same on every backend, a custom one included. They are what the engine *submits*; a renderer may merge pieces, and nothing here measures time or GPU-to-CPU reads. Sorting decals so the same picture comes together lowers `TextureChanges`, and keeping one blend mode together lowers `StateChanges`.

### GetFPS
```vb
Public Function GetFPS() As Integer
```
The number of frames drawn during the last whole second (0 until the first second has passed).

### GetScreenSize / GetWindowSize / GetDisplaySize
```vb
Public Function GetScreenSize() As Vi2d
Public Function GetWindowSize() As Vi2d
Public Function GetDisplaySize() As Vi2d
```
Three different sizes. `GetScreenSize` is the engine's canvas, the one `Construct` set up, in engine pixels (the same as `ScreenWidth` and `ScreenHeight`; it is what olcPixelGameEngine 2.x calls `GetScreenSize`). `GetWindowSize` is the client area of the window, in screen pixels. `GetDisplaySize` is the size of the display the window is on, in screen pixels; it is (0, 0) when the platform cannot tell, and on X11 it is the whole X screen, which spans every monitor. In a browser page they are the canvas (`GetScreenSize`), the canvas as the page shows it (`GetWindowSize`) and the visible area of the page (`GetDisplaySize`).

### GetPixelSize / GetScreenPixelSize
```vb
Public Function GetPixelSize() As Vi2d
Public Function GetScreenPixelSize() As Vi2d
```
`GetPixelSize` is the pixel size given to `Construct`. `GetScreenPixelSize` is what one engine pixel measures on the display now (different after the window is resized or goes full screen).

### GetWindowPos / SetWindowSize / ShowWindowFrame / GetWindowMouse
```vb
Public Function GetWindowPos() As Vi2d
Public Function SetWindowSize(pos As Vi2d, size As Vi2d) As RCode
Public Function ShowWindowFrame(Optional show As Boolean = True) As RCode
Public Function GetWindowMouse() As Vi2d
```
`GetWindowPos` is where the window's client area is on the screen. `SetWindowSize` puts the client area at `pos`, `size` big. `ShowWindowFrame(False)` takes away the border, title bar and buttons while the picture stays where it is; `True` brings them back. `GetWindowMouse` is the mouse in the client area, in screen pixels (`GetMouseX` and `GetMouseY` are in engine pixels). The first three need a platform that supports it (`IWindowPlacement`): Windows, X11, SDL2 and Avalonia do; on the others (the browser, the framebuffer, Wayland, headless) `GetWindowPos` is (0, 0) and the other two return `RCode.Fail`. On X11 the window manager decides the frame, so `ShowWindowFrame` asks it with the Motif hints (most follow them), and `SetWindowSize` measures where the window landed and corrects for the frame.

### SetInitialWindowPlacement / GetVirtualScreen
```vb
Public Sub SetInitialWindowPlacement(pos As Vi2d, size As Vi2d)
Public Function GetVirtualScreen() As (X As Integer, Y As Integer, Width As Integer, Height As Integer)
```
`SetInitialWindowPlacement` asks for the window to be made with its client area at `pos`, `size` big, so it never shows anywhere else first (a program that remembers where it was last closed). Call it after the constructor and before `Start`. In a real window (`Construct` with `realWindow`) the size replaces the one given to `Construct`; Windows and X11 take the place, other backends ignore it. `GetVirtualScreen` is the area of the whole desktop, every monitor together, in the same screen coordinates as `GetWindowPos`; use it to keep a saved or moved window on the screen. A backend that does not say gives the size of the monitor at the origin.

### SetMouseCursor
```vb
Public Sub SetMouseCursor(cursor As MouseCursor)
```
Sets the shape of the pointer over the window: `Arrow`, `IBeam`, `Hand`, `ResizeHorizontal`, `ResizeVertical` or `ResizeAll`. It stays until changed. Windows has it; a backend without `IMouseCursorControl` ignores the call.

### BeginFileDrag / DroppedInClientArea
```vb
Public Function BeginFileDrag(files As IReadOnlyList(Of String)) As Boolean
Public ReadOnly Property DroppedInClientArea As Boolean
```
`BeginFileDrag` starts dragging files out of the window to Explorer or another application, as a copy. The files must all be in one folder. Call it when the user starts a drag with the left mouse button down; it returns at once and the drag runs until the button is released. `False` when the backend cannot do it (only Windows can, through `IFileDragSource`). `DroppedInClientArea` is `False` when the last files dropped on the window landed on its title bar or border instead of the client area, `True` otherwise and when the platform cannot say.

### GetFontSprite
```vb
Public Function GetFontSprite() As Sprite
```
The sprite holding the built in font (128 by 48, a character's pixels are those with a red value above 0).

### ClipLineToDrawTarget
```vb
Public Function ClipLineToDrawTarget(ByRef p1 As Vi2d, ByRef p2 As Vi2d) As Boolean
```
Cuts a line to the draw target. Returns `False` when none of it is inside; otherwise the points are moved to where the line enters and leaves.

### GetKeyPressCache / GetKeySymbol
```vb
Public Function GetKeyPressCache() As IReadOnlyList(Of Key)
Public Function GetKeySymbol(key As Key, Optional shift As Boolean = False, Optional ctrl As Boolean = False, Optional alt As Boolean = False) As String
```
`GetKeyPressCache` lists the keys pressed since the last frame, in the order they came (a key tapped and released inside one frame is there too, and a held key appears again each time it repeats, after those; `GetKey(k).Pressed` itself is true for one frame only, as in 1.24 and 2.x; `KeyRepeated(k)` is true on the press and on each repeat, for stepping through a list while a key is held). `GetKeySymbol` gives the text a key types on a US keyboard: the shifted form with `shift`, else the `ctrl` form, else the `alt` form (as in 2.x the letters keep their plain form with `ctrl` or `alt`); it is an empty string for a key with no text. The editing keys give a name that text entry understands: `"_L"`, `"_R"`, `"_U"`, `"_D"` (the arrows), `"_X"` (delete), a backspace character and a line feed (enter).

Text entry and the console type from this list, as 2.x does. Two defects of 2.30 are not copied: backspace at the start of the line does nothing (2.30 types a backspace character into the text), and shift with enter finishes the line (2.30's table has a typo that ignores it). Unlike 2.30 the console always shows the line you typed (2.30 shows it only after `ConsoleCaptureStdOut(True)`), and `ConsoleClear` also drops text written but not yet shown.

### DrawString
```vb
Public Sub DrawString(x As Integer, y As Integer, sText As String, col As Pixel, Optional scale As UInteger = 1)
Public Sub DrawString(pos As Vi2d, sText As String, col As Pixel, Optional scale As UInteger = 1)
```
Draw text at the specified position.

### Clear
```vb
Public Sub Clear(Optional p As Pixel = Nothing)
```
Clear the screen to a color.

**Parameters:**
- `p`: Color to clear to (default black)

### SetScreenSize
```vb
Public Sub SetScreenSize(w As Integer, h As Integer)
```
Change the screen size at runtime.

### Console
```vb
Public Sub ConsoleShow(keyExit As Key, Optional suspendTime As Boolean = True)
Public Function IsConsoleShowing() As Boolean
Public Sub ConsoleClear()
Public ReadOnly Property ConsoleOut As TextWriter
Public Sub ConsoleCaptureStdOut(capture As Boolean)
Public Overridable Function OnConsoleCommand(command As String) As Boolean
```
A console to type commands into and to read what the program writes, drawn over the picture after `OnUserUpdate` as decals on the front layer, so it never touches the canvas's own pixels. Where the renderer draws decals itself (Direct3D 11 and OpenGL) it is crisp at the window's resolution, with each character 8 by 10 window pixels, or larger by a whole number in a big window (one step for each 640 pixels of width); elsewhere (GDI, XRender, `HardwareDecals = False`) it is drawn at the canvas's resolution, as big as the canvas's pixels.

- `ConsoleShow` opens it; typing then goes into it until `keyExit` is pressed (that key is not typed). It does nothing if the console is showing already. With `suspendTime`, `OnUserUpdate` is given an elapsed time of 0 while it is open, so a game stands still. A typical call is `If GetKey(Key.F1).Pressed Then ConsoleShow(Key.F1)`.
- Enter echoes the line (`>` and the text) and calls `OnConsoleCommand`. Return `True` if the command was understood: it is then kept in the history, which the Up and Down arrows walk through (past the newest is an empty line). Left, Right, Backspace and Delete edit the line as in any text entry.
- `ConsoleOut` is where a program writes for the console (`ConsoleOut.WriteLine("hello")`); any thread may. Text is collected while the console is closed and is there when it opens. Printable ASCII only; a line that is full wraps.
- `ConsoleCaptureStdOut(True)` sends `Console.Write` and `Console.WriteLine` to the console too, `False` puts standard output back (the engine does it when the program ends).
- `ConsoleClear` empties the text. The console's size in characters follows the canvas and the size of a character on the screen; when that changes (the window is resized, say) the newest text that fits is kept.

`ConsoleDemo` is a ball that obeys `color`, `speed`, `clear` and `help`.


## Enums

### Key
```vb
Public Enum Key
    NONE
    A, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z
    K0, K1, K2, K3, K4, K5, K6, K7, K8, K9
    F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12
    UP, DOWN, LEFT, RIGHT
    SPACE, TAB, SHIFT, CTRL, INS, DEL, HOME, END, PGUP, PGDN
    BACK, ESCAPE, RETURN, ENTER, PAUSE, SCROLL
    NP0, NP1, NP2, NP3, NP4, NP5, NP6, NP7, NP8, NP9
    NP_MUL, NP_DIV, NP_ADD, NP_SUB, NP_DECIMAL
End Enum
```

### RCode
```vb
Public Enum RCode
    Fail = 0
    Ok = 1
    NoFile = -1
End Enum
```

## Structures

### HWButton
```vb
Public Structure HWButton
    Public Pressed As Boolean  ' Set once during frame event occurs
    Public Released As Boolean ' Set once during frame event occurs
    Public Held As Boolean     ' Set true for all frames between pressed and released
End Structure
```