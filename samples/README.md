# Samples

Everything here builds with `VbPgeSamples.sln` (or one project at a time: `dotnet run` in a project's folder). The samples that only open a window are built without a console window; the backend samples and the console tools keep theirs.

New to the library? Go through these in order. Each program is short, and the comment at the top of the demos says what the keys do.

## 1. A window and some drawing

| Sample | Shows |
|---|---|
| `olc/01 - Empty`, `olc/02 - HelloWorld` | The smallest programs: `Construct`, `OnUserCreate`, `OnUserUpdate`, `Start` |
| `olc/03 - Mazes`, `olc/04 - GameOfLife` | Drawing pixels, keyboard and mouse input, timing |
| `graphics/` | Drawing and effects: lines, circles, polygons, alpha blending (`AlphaSparkles`), particles (`Fireworks`), fractals and patterns. Pick any |

## 2. One feature at a time (`misc/`)

| Sample | Shows |
|---|---|
| `DecalDemo` | Decals and layers: turned, scaled and warped pictures, blend modes, text at odd sizes, a scrolling layer ([docs](../docs/Decals.md)) |
| `ConsoleDemo` | The in-game console: F1 to open, commands, history, `Console.WriteLine` going to it |
| `WindowIcon` | Changing the window's icon |
| `SoundDemo` | Sound with no files: a synth and built-in sounds |
| `ModDemo`, `Mp3Demo` | Tracker modules and MP3s (`Mp3Demo` shows how to add a format the sound engine lacks) |
| `PopUpMenuDemo`, `QuickGuiDemo` | Menus, and every QuickGui control in one window |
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
| `NetworkDemo` | A chat over the Network extension (a console program: run it with no arguments for a server and two clients in one program) |

## 3. Whole games

`games/` has complete games: `Breakout2`, and `SotB` (Shadow of the Beast, with sound, music and scrolling backgrounds; it also runs in a browser, see below). The ported olcPixelGameEngine programs in `olc/` are the other long examples.

## 4. Backends: how the window and the drawing are plugged in

The `misc/Backend*` samples are one complete backend each, written only against the public interfaces. Read them to learn how to put the engine on another window system or graphics library, or to see how the built-in Direct3D 11, OpenGL 3.3 and GDI renderers work in their plain form (`BackendD3d11`, `BackendGl33`, `BackendGdi`, without the decals). `BackendHeadless` has no window at all and prints what the game drew, which makes it the smallest backend and a good way to test a game. [Backends](../docs/Backends.md) explains the interfaces and how the engine chooses between backends.

## In a browser

`misc/ModDemo`, `misc/Mp3Demo`, `misc/WindowIcon` and `games/SotB` each have a `Web` folder: the same game as a web page. Run `dotnet run` in it. `misc/BackendBrowser` is the smallest one, a demo that only draws. The browser backend itself is part of the library.

## Not every sample is a lesson

`graphics/_playground` is a scratch project, and some of the `misc/` programs (`Chip8` and `GwBasic`, for two) are larger ports or experiments rather than tutorials.
