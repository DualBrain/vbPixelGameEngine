# Examples

The vbPixelGameEngine repository includes numerous examples demonstrating various features and techniques.

## Example Categories

### Graphics
Located in `samples/graphics/`

- **Shapes** - Basic drawing primitives (lines, circles, rectangles)
- **1500_Circles** - Circle rendering and patterns
- **4501_Polys** - Polygon drawing
- **6502_Boxes** - 3D box rendering
- **AlphaSparkles** - Alpha blending effects
- **ArchSpiral** - Mathematical patterns
- **Fireworks** - Particle systems
- **Hyperspace** - Starfield effects

### Games
Located in `samples/games/`

- Complete game implementations
- Platformers, puzzles, arcade games
- Demonstrate full game architecture

### 3D
Located in `samples/3d/`

- 3D graphics examples
- Mesh rendering, cameras, lighting
- OpenGL integration

### Math
Located in `samples/math/`

- Mathematical visualizations
- Fractals, curves, transformations

### Miscellaneous
Located in `samples/misc/`

- Utility examples
- File I/O, networking, etc.

### OLC (OneLoneCoder)
Located in `samples/olc/`

- Ported examples from the original olcPixelGameEngine
- Direct compatibility demonstrations

## Feature demos (start here to see one thing at a time)

Each of these is a small program in `samples/misc/` that shows a single feature of the library, with a comment at the top saying what the keys do. They are the quickest way to see what the engine offers and to copy from.

| Demo | Shows |
|---|---|
| `DecalDemo` | Decals and layers: turned, scaled and warped pictures, blend modes, text at odd sizes, a scrolling background layer ([Decals](Decals.md)) |
| `ConsoleDemo` | The in-game console: commands, history, and `Console.WriteLine` going to it (F1) |
| `WindowIcon` | Changing the window's icon (and the tab's icon in a web page) |
| `SoundDemo` | The Sound extension with no files: a synth, built-in sounds, music |
| `ModDemo`, `Mp3Demo` | Playing tracker modules and MP3s (the latter shows how to teach the sound engine a new format) |
| `PopUpMenuDemo`, `QuickGuiDemo` | Pop-up menus, and every QuickGui control in one window |
| `WireframeDemo` | Hierarchical wireframe models |
| `TransformedViewDemo` | A map you can pan and zoom, with `TileTransformedView` |
| `ShaderDemo` | Pixel shaders (GLSL) with the `Shade` extension; needs the OpenGL 3.3 backend |
| `SplashDemo` | The splash screen extension, showing the engine's own logo |
| `RayCastDemo` | The RayCastWorld extension: a first person view of a brick room with barrels to push around |
| `Hardware3DDemo` | Hardware 3D: three textured cubes turning in a perspective view, with keys for the depth test, face culling and wire frame |
| `SplitScreenDemo` | Manual rendering: the window split into two views of a turning cube (front and top), each drawn by the program in its own rectangle |
| `CameraDemo` | Camera2D, Palette and Animate2D: a hero walks a world four times the screen's size, the ground colored from a palette, and five camera modes to try |
| `GeometryDemo` | Geometry2D: a circle following the mouse over four shapes (overlaps, contains, outline crossings, nearest points) and a ray that bounces off them |
| `QuadTreeDemo` | QuadTree: thousands of drifting squares, the ones inside the mouse's search area found by a tree and by a plain loop, with the time of each |
| `LayerListDemo` | Container.SingleSelection: a layers panel with one layer selected, moved up and down, added and removed |
| `OrbitCameraDemo` | The Hardware3D helpers: a grid of textured cubes seen through an orbit or first person camera, the cube and floor point under the mouse found with a ray |
| `WindowModeDemo` | Construct's cohesion and real window options (start it with `cohesion` or `real`, then resize the window) |
| `NetworkDemo` | A chat over the Network extension (a console program) |
| `Backend*` | One complete backend each: how to write a platform and a renderer (Direct3D 11, OpenGL 3.3 and GDI renderers, SDL2, Avalonia, GLUT, a browser page, headless...). See [Backends](Backends.md) |

The `ModDemo`, `Mp3Demo`, `WindowIcon` and Shadow of the Beast samples also have a `Web` folder that runs the same game in a browser: `dotnet run` in it.

## Running Examples

1. Open `samples/VbPgeSamples.sln`, or one project file (.vbproj), in Visual Studio or VS Code
2. Build and run (`dotnet run` in a project's folder does the same)
3. Most examples use keyboard controls (see console output or source comments)

## Key Example Patterns

### Basic Game Structure
```vb
Friend Class MyExample
    Inherits PixelGameEngine

    Friend Sub New()
        AppName = "My Example"
    End Sub

    Protected Overrides Function OnUserCreate() As Boolean
        ' Initialization
        Return True
    End Function

    Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
        ' Input handling
        If GetKey(Key.ESCAPE).Pressed Then Return False

        ' Update logic

        ' Render
        Clear(Pixel.Black)
        DrawString(10, 10, "Hello World", Pixel.White)

        Return True
    End Function
End Class
```

### Sprite Usage
```vb
Dim sprite As New Sprite("image.png")

' In OnUserUpdate
DrawSprite(100, 100, sprite)
```

### Input Handling
```vb
' Keyboard
If GetKey(Key.SPACE).Pressed Then
    ' Jump
End If

' Mouse
Dim mouseX = GetMouseX()
Dim mouseY = GetMouseY()
If GetMouse(0).Held Then ' Left mouse button
    Draw(mouseX, mouseY, Pixel.Red)
End If
```

### Timing
```vb
Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    ' elapsedTime is seconds since last frame
    Dim fps = 1.0F / elapsedTime

    ' Smooth movement
    position += velocity * elapsedTime
End Function
```

## Learning Path

1. Start with **Shapes** - Basic drawing
2. Try **AlphaSparkles** - Pixel manipulation
3. Explore **Fireworks** - Particle systems
4. Check out complete games in `samples/games/`
5. Experiment with 3D in `samples/3d/`

Each example includes source code with comments explaining the techniques used.