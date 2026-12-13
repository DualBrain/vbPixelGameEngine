# Backends

A **backend** is everything the engine needs from the operating system: a window, keyboard and mouse input, and a way to put the finished frame on the screen. The engine itself (drawing, text, sprites, input state, the game loop) knows nothing about any of that. It talks to a backend through a few interfaces, so you can choose one of the built-in backends or write your own, for any window system or graphics library.

A backend is made of two parts, as in olcPixelGameEngine's `Platform` and `Renderer`:

| Part | Interface | Owns |
|---|---|---|
| Platform | `IPlatform` | The window, its events, the title |
| Renderer | `IRenderer` | The drawing surface: showing a frame |

One class can be both (SDL2 is a good example), or each can be separate (X11 plus XRender, or X11 plus a future OpenGL renderer).

## Choosing a backend

With no choice at all, the engine tries the built-in backends in order until one starts, so a machine without Direct3D 11 still runs, on OpenGL, and one without OpenGL on GDI:

| Key | Backend | Platform | Renderer | Needs |
|---|---|---|---|---|
| `d3d11` | `Backend.WindowsDirect3D11` | `WindowsPlatform` (Win32) | `D3d11Renderer` (Direct3D 11) | Windows 7 or later |
| `gl33` | `Backend.WindowsOpenGL33` | `WindowsPlatform` | `Gl33Renderer` (OpenGL 3.3, shaders) | an OpenGL 3.3 driver |
| `wgl` | `Backend.WindowsOpenGL` | `WindowsPlatform` | `WglRenderer` (OpenGL, fixed-function) | Windows |
| `gdi` | `Backend.WindowsGdi` | `WindowsPlatform` | `GdiRenderer` (GDI) | Windows; no graphics driver at all |
| `gl33` | `Backend.LinuxOpenGL33` | `X11Platform` | `Gl33Renderer` through GLX | libX11, libGL |
| `xrender` | `Backend.LinuxXRender` | `X11Platform` | `XRenderRenderer` | libX11, libXrender; no OpenGL |

That is the order they are tried in on each system (Windows: the first four; Linux: the last two). The first three Windows renderers and the Linux OpenGL one draw layers and decals on the GPU (see [Decals](Decals.md)); GDI and XRender show the engine's own composition. `Backend.Available` lists the ones that can run on the current system, `Backend.Default` is the first of those, and `Backend.Find("gl33")` finds one by key. The engine's `ActiveBackend` says which one is running.

You can choose, at three levels of insistence:

```vb
' Insist: this one or nothing. If it cannot start, Start reports why and fails.
game.Backend = Backend.WindowsGdi

' Prefer: the first of these that starts. Keys with no backend on this system are skipped, so one list serves every system.
game.BackendPreference = Backend.Choose("gl33", "d3d11", "gdi")

' From outside the program (the same keys, one or a comma separated list), for testing or for a user's own machine:
'   VBPGE_BACKEND=gdi
'   VBPGE_BACKEND=gl33,gdi
```
`Backend` wins over `BackendPreference`, which wins over `VBPGE_BACKEND`, which wins over the built-in order. An unknown key in `VBPGE_BACKEND` is an error, not a guess. A backend that "cannot start" is one whose window or renderer could not be created (no driver, no library); the engine says `NOTE: The backend '...' could not start; trying '...'` and goes on to the next. The game's own code (`OnUserCreate`) has not run yet when that happens, so nothing runs twice.

Built-in backends only use what the operating system already has, so they add nothing to ship with a game. A backend that needs a library of its own (SDL2, for one) lives in your project and brings that library with it.

Some features need a particular backend. The `Shade` extension (pixel shaders, see [Extensions](Extensions.md)) runs GLSL, so it needs `gl33`, and the automatic order tries Direct3D 11 first on Windows: ask for `Backend.Find("gl33")` (or set `VBPGE_BACKEND=gl33`) before `Start`. `Shade.IsSupported` tells a program whether the running backend can; on any other, using it throws an error that says so.

To plug in your own:

```vb
game.Backend = New Backend("My backend", Function() New MyPlatform, Function() New MyRenderer)
```

The factories are called each time an engine starts, so a backend can be used by more than one engine in turn. If one class is both parts, have the second factory return the object the first created (see `BackendSdl2`).

You can also mix built-in parts, such as `New Backend("X11 + mine", Function() New X11Platform, Function() New MyRenderer)`. A renderer asks the platform for what it needs by testing for an interface (`IWin32Window` or `IX11Window` for the built-in platforms) and refuses to start if the platform cannot give it.

## What a backend must do

### `IPlatform`

The engine calls these in this order:

| Call | Thread | What to do |
|---|---|---|
| `ApplicationStartUp(host)` | main | Keep `host`; everything the platform learns is reported through it |
| `CreateWindowPane(x, y, ByRef width, ByRef height, fullScreen)` | main | Create the window with that client size. For full screen you may change `width` and `height` to the size you got |
| `StartSystemEventLoop()` | main | Run the system's event loop until the window closes, or return at once if events are polled elsewhere |
| `ThreadStartUp()` | engine | Last chance to prepare the thread that draws; return False to stop |
| `HandleSystemEvent()` | engine | Once per frame: drain the event queue here if that is how the platform works |
| `SetWindowTitle(title)` | engine | About once a second |
| `ThreadCleanUp()` | engine | After the renderer's device is destroyed: close the window |
| `ApplicationCleanUp()` | main | Last call |

Two threads are involved. The **main thread** is the one that called `Start`; the **engine thread** runs your game's `OnUserUpdate` and draws. Windows delivers a window's messages to the thread that created it, so the built-in Windows backend creates its window on the main thread and runs the message loop in `StartSystemEventLoop`, while X11 and SDL2 handle events on the engine thread in `HandleSystemEvent`. Choose whichever suits your window system. A window system that insists everything runs on the main thread, as macOS does, or that owns the main loop and calls back into the program, as GLUT does, uses the other mode described next.

### Platforms that drive the frames: `IFrameDriver`

A platform can implement `IFrameDriver` to own the loop. The engine then creates no second thread: `ThreadStartUp`, `CreateDevice`, `OnUserCreate`, every frame and the shutdown all run on the main thread, and `StartSystemEventLoop` is not called. The engine calls `RunFrames(runner)` once the window exists; run the system's loop there and call `runner.Frame()` once per iteration (from an idle callback, say), returning when it gives False.

```vb
Public Sub RunFrames(runner As IFrameRunner) Implements IFrameDriver.RunFrames
  While runner.Frame() ' a platform that polls: events are read in HandleSystemEvent
  End While
End Sub
```

A callback-based platform such as GLUT leaves `HandleSystemEvent` empty and reports input from its callbacks, which now arrive on the same thread as the game. See `BackendGlut`.

### Platforms that cannot be blocked: `IFrameCallbackDriver`

A web browser never lets a program wait: the page calls the program back for each displayed frame. A platform for such a system implements `IFrameCallbackDriver` instead. The engine starts and creates the game on the main thread as before, then calls `StartFrames(runner, finished)`, which must return at once. The platform arranges for `runner.Frame()` to be called once per frame (an `Async Sub` that awaits the browser's next animation frame does it) and, when that returns False, calls `finished()`, which shuts the game down. `Start` itself returns as soon as the frames are scheduled, while the game goes on running. The browser backend, `BrowserPlatform`, is in the library (`src/vbPixelGameEngine/Platform/Browser`).

### Reporting input: `IEngineHost`

The host is the engine. Call it from wherever your events arrive:

| Call | Meaning |
|---|---|
| `UpdateMouse(x, y)` | Mouse position in window client pixels (the engine maps it to screen pixels) |
| `UpdateMouseButton(button, pressed)` | 0 left, 1 right, 2 middle |
| `UpdateMouseWheel(delta)` | 120 per notch forward, -120 back |
| `UpdateKey(key, pressed)` | Translate your key code to `PixelGameEngine.Key` first. Do not generate key repeats; the engine makes its own |
| `UpdateKeyFocus(hasFocus)`, `UpdateMouseFocus(hasFocus)` | The window gained or lost the keyboard, or the mouse entered or left |
| `UpdateWindowSize(width, height)` | The client area changed; call it once after creating the window as well |
| `Terminate()` | The user closed the window |

### `IRenderer`

| Call | What to do |
|---|---|
| `CreateDevice(platform, screenWidth, screenHeight, fullScreen, vsync)` | Called on the engine thread once the window exists (an OpenGL context belongs to one thread). Return False if you cannot draw into `platform` |
| `DisplayFrame(frame, view)` | Show the frame. `frame.GetData()` is RGBA bytes, row by row. `view` is the part of the window the screen fills: draw the frame into `ViewX, ViewY, ViewWidth, ViewHeight` and leave the rest black |
| `ClearBuffer()` | Clear the display (both buffers, if there are two) |
| `DestroyDevice()` | Release what `CreateDevice` made |

`RenderView` also carries the window size and the sub pixel offset from `SetSubPixelOffset`.

### Optional interfaces

Implement these on the platform when the window system supports them; the engine uses them when present.

| Interface | Gives the engine |
|---|---|
| `IWindowControl` | Full screen toggling (F11), the size of the display (`GetDisplaySize`), window resizing (`IncreasePixelSize`) |
| `IColorClearRenderer` (a renderer) | Clearing the window to a color on the program's call, `ClearBuffer(color)`. The OpenGL 3.3, OpenGL 1.x and Direct3D 11 renderers have it; on the others only black does anything |
| `IWindowPlacement` | The window's position on the screen, moving and resizing it (`GetWindowPos`, `SetWindowSize`), and taking its frame away (`ShowWindowFrame`). Windows, X11, the SDL2 sample and the Avalonia sample have it; the other backends have no window to place |
| `IInitialWindowPlacement` | Creating the window with its client area where the application asked (`SetInitialWindowPlacement`). Windows and X11 |
| `IVirtualScreen` | The area of the whole desktop, every monitor together (`GetVirtualScreen`). Windows and X11 |
| `IFileDragSource` | Dragging files out of the window to other applications (`BeginFileDrag`). Windows only (OLE) |
| `IMouseCursorControl` | Changing the pointer's shape (`SetMouseCursor`). Windows only |
| `ILockKeys` | The real state of Caps Lock and Num Lock |
| `IWin32Window`, `IX11Window` | Native handles, for renderers that need them |

### Running beside other engines

A program can open more than one window by running more than one engine in the process, each a `PixelGameEngine` of its own on its own thread. A backend says whether it can take part: call `host.SetSupportsMultipleEngines(True)` from `ApplicationStartUp`. The default is no, as it always was. Say yes only when nothing the platform or the renderer uses is shared by the whole process (a window class that is replaced, one global graphics context, a static that "the current window" is read from) and you have tried several engines at once on it. The engine then reports the answer as `SupportsMultipleEngines()`, and an engine that is started while another runs is refused, with the next backend tried, unless both are on backends that said yes. The Windows backends (Direct3D 11, OpenGL 3.3, OpenGL 1.x, GDI) and the X11 ones (OpenGL 3.3, XRender) say yes; the browser does not.

Renderers have optional interfaces too. `IDecalRenderer` lets one draw layers and decals itself (see [Decals](Decals.md)). `IManualRenderer` lets the program draw the frame itself, a step at a time (begin, viewport, layer, tasks, end), see [Decals](Decals.md#manual-rendering); the Direct3D 11, OpenGL 3.3 and OpenGL 1.x renderers have it, and `DisplayLayers` of each is built from the same pieces. `IHardware3DRenderer` marks a renderer that also draws 3D tasks (`DrawMesh3D` and the rest, see [Decals](Decals.md#hardware-3d)) with a depth buffer; without it the engine draws a frame that has 3D in software. The Direct3D 11, OpenGL 3.3 and fixed-function OpenGL renderers have it. `IGlHost` is for an OpenGL 3.3 renderer that lets an extension do some OpenGL of its own on the game's thread: it gives the address of a GL function, the GL texture that holds a decal's picture, and `RestoreState`, which puts back what the renderer relies on afterwards. `Gl33Renderer` has it; the `Shade` extension is built on it.

## Dropped files

A user can drag files from a file manager onto the window. The engine tells the game through `OnUserFilesDropped(files As String())`, on the game's thread just before `OnUserUpdate`, with full paths (olcPixelGameEngine 1.24 has no such event). `GetDroppedFiles()` gives the same paths during that frame (empty on other frames) and `GetDroppedFilesPoint()` where on the canvas they were dropped, as in olcPixelGameEngine 2.x. A platform reports a drop with `IEngineHost.UpdateFilesDropped`, or with `UpdateFilesDroppedAt` when it knows the point in the window (Windows does; the others give the last mouse position):

* `WindowsPlatform` handles `WM_DROPFILES`.
* `X11Platform` speaks XDND: it tells the window system it can take drops, answers the drag's position messages, then asks the source for a `text/uri-list` and decodes the `file://` addresses. (This also meant `ClientMessage` could no longer simply mean "close the window"; only `WM_DELETE_WINDOW` does.) It has not been tried with a real drag from a Linux file manager.
* `BrowserPlatform` has no folders to drag from, so `pge.js` reads the dropped files and the platform writes them to a `dropped` folder in the runtime's in-memory file system, then reports those paths, so the game sees the same thing as on a desktop. A page can also give files to the program with `pge.dropFiles(files)`, as `ModDemo`'s page does when you click it and choose files.
* `BackendSdl2` (`SDL_DROPFILE`) and `BackendAvalonia` (`DragDrop.DropEvent`) pass drops on. `BackendGlut` cannot on Linux, since freeglut owns the X event queue, and has not been written for Windows. `BackendWayland` does not yet (it needs `wl_data_device`; WSLg's compositor offers it, but WSLg does not pass drags in from Windows, so it could only be tested on a real desktop).

## Window icon

An application sets its window's icon with one call, and returns to the engine's own with another:

```vb
SetWindowIcon(New Sprite("icon.png")) ' or any Sprite, drawn in code or loaded; a square one of 64 x 64 or more is best
SetWindowIcon(Nothing)                ' the engine's icon: the three blocks of the logo
```

It can be called before `Start` or at any time, as often as you like (the `WindowIcon` sample draws a new icon every second). Other sizes are scaled to fit with their proportions kept, and a pixel's alpha is the icon's transparency.

What a backend does with it is the backend's own business. `IWindowIcon` is optional: a backend that does not implement it ignores icons, and one that does is told each time the application sets one. The icon set before `Start` is waiting in `IEngineHost.WindowIcon` when the backend makes its window. To get pixels, a backend calls `EngineIcon.RenderFor(icon, size)`, which gives `size` x `size` RGBA bytes (top row first, transparent background): the application's icon scaled to fit, or, when the application set none, the engine's own drawn at run time, so a backend shows the engine's icon without shipping one and without a line of its own about defaults.

| Backend | Icon |
| --- | --- |
| Built-in Windows and Linux, and the Direct3D 11, GDI, OpenGL and EGL samples (they reuse those platforms) | Implemented by the platform (Windows: `WM_SETICON`; Linux: `_NET_WM_ICON`, in four sizes) |
| `BackendAvalonia`, `BackendSdl2` | Implemented in the sample (`Window.Icon`, `SDL_SetWindowIcon`) |
| `BackendWayland` | The icon in the title bar this backend draws itself (the engine's, until the application sets one). A taskbar icon is not something a Wayland client can set in the core protocol: the shell takes it from the `.desktop` file that matches the app id (`vbPixelGameEngine`), and the newer `xdg_toplevel_icon_v1` protocol is offered by few compositors (not by WSLg's, which shows its generic Linux icon) |
| `BackendBrowser`, `SotB` web, `Mp3Demo` web, `ModDemo` web | The tab's favicon, only when the application sets an icon; otherwise the page's own `<link rel="icon">` stays, and `SetWindowIcon(Nothing)` puts it back |
| `BackendGlut` | None: GLUT has no call for it; the window's native handle would have to be reached around GLUT |
| `BackendFramebuffer`, `BackendHeadless` | No window |

This sets the icon of the window and the taskbar, not of the `.exe` file; that one comes from `ApplicationIcon` in the project.

## Examples

These samples live outside the library, in the [Examples repository](https://github.com/DualBrain/Examples), and use only the public interfaces:

* `BackendHeadless` has no window at all. It feeds scripted key presses to a game and prints the frame it drew. It is the smallest complete backend, and a handy way to test a game.
* `BackendSdl2` is a full backend on SDL2, using the `ppy.SDL2-CS` NuGet package (which includes the native library for Windows, Linux and macOS). The library knows nothing about SDL2.
* `BackendAvalonia` is a backend on [Avalonia](https://avaloniaui.net) (the `Avalonia`, `Avalonia.Desktop` and `Avalonia.Themes.Fluent` NuGet packages), so the game runs in an ordinary Avalonia window on Windows, Linux and macOS. The engine's screen is a small control, `PixelScreen`, that copies each frame into a `WriteableBitmap` and draws it with nearest neighbor sampling inside the letterbox the engine asks for; it can sit in any Avalonia layout. Avalonia insists on owning the main thread and its loop, so the platform implements `IFrameDriver` (as GLUT does): the whole game runs on the main thread, and `RunFrames` runs Avalonia's loop and calls the engine once for each frame the display shows. No XAML is used. Avalonia's XAML needs a code generator that Visual Basic projects do not get, but a window with one control is a few lines of code. Avalonia sizes things in device independent units and the engine counts pixels, so the backend multiplies by the display's scaling for the mouse and the window size and divides by it for drawing. Avalonia reports key presses but not the state of the lock keys, so the sample asks the system (`LockKeys.vb`: `GetKeyState` on Windows, the X keyboard extension on Linux), and `CapsLock()` and `NumLock()` work on Windows and Linux; elsewhere the engine goes by its own count of the presses.
* `BackendGl1x` is one sample for Windows and Linux: the fixed-function OpenGL renderer olcPixelGameEngine uses, with a small `IGlContext` per window system (WGL for `WindowsPlatform`, GLX for `X11Platform`). It shows a renderer taking its window from a platform through `IWin32Window` or `IX11Window`.
* `BackendGlut` runs on GLUT (freeglut on Linux and Windows, GLUT.framework on macOS): the platform owns the window, the input and the main loop and implements `IFrameDriver`, so the whole game runs on the main thread. GLUT is not part of the library; the sample needs it installed. The macOS path has not been tested.
* The Direct3D 11, OpenGL 3.3 and GDI renderers are in the library, and the samples `BackendD3d11`, `BackendGl33` and `BackendGdi` keep a complete, plain copy of each, without the decals, as a worked example of writing a renderer: they are the shortest way to see what a renderer has to do. They compile into the sample's own namespace, so a sample's own `D3d11Renderer` is the one it uses, and the library's has the same name.
* `BackendGdi` pairs `WindowsPlatform` with a renderer that copies each frame to the window with GDI's `StretchDIBits`: no OpenGL and no graphics library, the Windows counterpart of the XRender backend. Windows only, as GDI is.
* `BackendD3d11` pairs `WindowsPlatform` with a Direct3D 11 renderer: each frame goes to a texture and one triangle draws it, with the shaders compiled at start up by the `d3dcompiler_47.dll` that ships with Windows. It calls the COM interfaces directly, so it needs no wrapper library, and it falls back to the software rasterizer when there is no hardware device. Windows only.
* The browser backend (`Backend.WebBrowser`, key `browser`) is built into the library, in `Platform/Browser`: on a system that is a web page `Backend.Available` is just that, so a game written without any thought for backends runs there unchanged, and `AudioBackend.Available` is the software mixer streaming to Web Audio, and sprites load with a managed PNG decoder (`ManagedPngLoader`). What a game still needs is a project of its own of the type `Microsoft.NET.Sdk.WebAssembly` (the SDK builds the runtime packaging, which a library cannot) holding the game and the page's `wwwroot` (`index.html`, `main.js` and a copy of the library's `Platform/Browser/pge.js`, because the SDK only serves files that are really in that folder). `BackendBrowser` is that project, with a small demo game, and the others below are the same with a real game: it runs the game in a web page on .NET's WebAssembly runtime (the project type `Microsoft.NET.Sdk.WebAssembly`, not Blazor and not Emscripten). The window is a `<canvas>`, the frame goes across as RGBA bytes and is drawn with `putImageData` and `drawImage`, and the keyboard, mouse and focus events are queued in `wwwroot/pge.js` and collected once per frame, so nothing has to call into .NET from the page. Visual Basic has no source generators, so the library's `BrowserInterop.vb` does by hand what C#'s `[JSImport]` generates (`JSFunctionBinding`). The platform implements `IFrameCallbackDriver`. It has to be served over http, because browsers will not load a page's modules or the runtime's files from `file://`, so opening `index.html` from the disk does not work: `dotnet run` in the project serves it and opens the page. To check what a real site would serve (trimmed, with pre-compressed copies), `tools/web-publish-test` publishes a web sample and serves the result with a small Python file server (`play.cmd` or `play.sh` with the project's path); the published folder is plain static files that any static web host can serve. The page shows a splash screen (the logo, `docs/logo.svg` in its animated form, a download progress bar and a status line) and keeps the canvas hidden until the game draws its first frame; `InvariantGlobalization` drops the culture data to keep the download small (about 2 MB over the wire for Shadow of the Beast). It only runs in a browser, so unlike the other samples it has no desktop fallback, but it builds everywhere. The interpreter runs the game at roughly 30 frames a second; ahead-of-time compilation (the `wasm-tools` workload) would be faster and has not been tried.
* `vbpge/games/SotB/Web` in the Examples repository runs the Shadow of the Beast game in a web page, from the same folder as the Windows and Linux game. The game is the `SotB` project (it ignores `Web`); `SotB.Web` is a second project, because the WebAssembly SDK needs its own, that links the game's `Program.vb` (compiled, never copied) and adds the browser backend around it. A tiny `WebHost` writes the pictures, which travel inside the program as embedded resources, into the runtime's in-memory file system, and calls the game's own `Main`. Run it with `dotnet run`.
* `BackendFramebuffer` runs on the Linux console with no window system, and shows two ways to reach the screen with the same renderer and input code: `DrmPlatform` (DRM/KMS: it finds the connected display and its preferred mode, creates a dumb buffer, maps it and shows it with `SETCRTC`, putting the old mode back on exit; no Mesa or libdrm, only ioctls) and `FramebufferPlatform` (the older `/dev/fb0`). The whole screen is the window, the keyboard and mouse come from the kernel's evdev devices, and the console is put in graphics mode with its keyboard off while the game runs and restored on exit. The renderer reaches the screen's memory through a small `IFramebuffer` interface, converts to the device's 32 or 16 bit format and scales with nearest neighbor. It needs a virtual console and the `video` and `input` groups, and it is only plugged in when no desktop session is running (or with `--drm` or `--fbdev`). Setting `VBPGE_FB_FILE=/path/frame.raw:640x400` draws into an ordinary file instead, for testing. The drawing is tested; DRM, the console switching and the input handling have not been run on real hardware.
* `BackendEgl` draws with OpenGL ES 2 through EGL, the graphics API of the Raspberry Pi, Android and embedded Linux. An `EglContext` takes the native window from `X11Platform` or `WindowsPlatform`, so the same renderer serves both. Linux needs EGL (Mesa has it); Windows needs ANGLE's `libEGL.dll` and `libGLESv2.dll` beside the program, and without them the sample runs the default backend. The Linux path is tested; the Windows ANGLE path is not.
* `BackendWayland` is a native Wayland window using only `libwayland-client`: an xdg-shell toplevel, frames copied into shared-memory buffers, and pointer and keyboard input. It describes the xdg-shell protocol by hand (`WaylandProtocol.vb`), and because some compositors (WSLg, GNOME) do not decorate windows it draws its own title bar, border, resize zones and cursors. It runs on Linux when a Wayland compositor is available and otherwise uses the default backend.
* `BackendGl33` is one sample for Windows and Linux: an OpenGL 3.3 core profile renderer (shaders and a vertex array) written once, with a small `IGlContext` per window system (WGL for `WindowsPlatform`, GLX for `X11Platform`). Another system's context, such as EGL, would be one more class.

Every sample builds on every system. Each one plugs in its backend only on the systems where it applies and otherwise runs on the library's default (`BackendGdi` on Linux runs XRender, `BackendGl1x` on Windows runs the library's default backend, `BackendGlut` on Windows needs `freeglut.dll` beside the program and otherwise falls back), and says so when there is nothing to fall back to.

A new backend is best written as an example like these first. If it turns out to be broadly useful and needs nothing that has to ship with the library, it can move into the library later.

### Image loading and the fallback backend

Sprites load image files with what the system offers: GDI+ on Windows, libpng on Linux. Set `Sprite.ImageLoader` to an `IImageLoader` (one method, `Decode`, from file bytes to RGBA pixels) to use another decoder or to load images where the system has none, as the browser backend does with its managed PNG decoder (it is the default there). `Backend.Fallback` is the backend a program gets on a system with no built-in one, when it did not choose a backend: set it once at start up and a game that never mentions backends runs unchanged (the browser no longer needs it).

## Audio engines

Sound is pluggable the same way. `Sound` (in `Extensions/Sound.vb`) is a facade over an `IAudioEngine`: load a sample, load music, play (looping, with a volume), stop. The engine comes from `AudioBackend`, which works like `Backend`: `AudioBackend.Software` is the built-in engine, `Default` is the first of `Available` that works, and `Fallback` is what a system with no built-in output gets (set it once at start up, as `Backend.Fallback`). To replace sound completely, write an `IAudioEngine` and make an `AudioBackend` for it.

Most programs only want another way to reach the speakers or another file format, and the built-in `SoftwareAudioEngine` keeps those separate:

| Interface | Gives the engine |
|---|---|
| `IAudioOutput` | The sound card: waveOut on Windows and ALSA on Linux are built in; pass your own to `Sound.InitialiseAudio` |
| `IAudioDecoder` | A file format. WAV is built in; `Sound.AddDecoder` adds more, such as MP3 |
| `IAudioSource` | What a decoder returns: sample rate, channels, `Read` and `Rewind`. Music is streamed from it, never decoded whole |
| `IUserSound` | The synthesizer and filter hooks of olcPGEX_Sound, applied to the mix |

The queue depth matters: Windows' waveOut breaks up when less than about 100 ms is queued, so `InitialiseAudio(44100, 2, 8, 4096)` (8 blocks of 4096 values, about 370 ms) is a safe choice for music, and a smaller queue trades that safety for a quicker response.

* `SotB` plays its music, an Amiga module, through `SoftwareAudioEngine` and the `ModDecoder` extension (see `docs/Extensions.md`). A decoder for another format, such as MP3, is an `IAudioDecoder` in the game's own project; a managed library like NLayer works with native AOT and adds no file to deploy.
* `BrowserAudioOutput` (in the library's `Platform/Browser`) is how the web samples make sound, and the browser's default: the same software mixer as on the desktop, with an output that streams to Web Audio. A page has no sound thread, so the output is *pumped* (`IPumpedAudioOutput`): the browser backend's frame loop calls `Sound.Pump()`, which mixes blocks for as long as the page is short of sound, and the blocks are queued as Web Audio buffers. Every engine feature works as on the desktop (any decoder, such as the tracker module player; changing songs while sound effects play; the user synth and filter), and the sample rate is the program's choice. Browsers start sound only after a click or a key press, so the first blocks wait in the queue until then.
* `BrowserAudioEngine` (`Platform/Browser/BrowserAudio.vb`, set as `AudioBackend.Fallback` or chosen by hand) is the other way: an `IAudioEngine` that gives the browser the files and lets it decode and play them (WAV, MP3, Ogg, whatever it knows), with music in an `<audio>` element and short sounds through `decodeAudioData`. Nothing is mixed in .NET, so the browser's formats work but a tracker module or the user synth do not. `pge.soundState()` in the page's console shows what is playing.
* `Mp3Demo` shows how to teach the engine a format it does not have: `Mp3Decoder.vb` is an `IAudioDecoder` around NLayer, a decoder written entirely in managed code, so the result still publishes as one native AOT executable (2.5 MB) with no files beside it. The same sample runs in a web page: `Mp3Demo/Web` is a second, small project that links the same `Program.vb` and `Mp3Decoder.vb` and adds the browser backend and the streamed sound output; the page asks for MP3 files, which stay in the browser. The library has no MP3 support of its own, so that no game carries a decoder it does not use.

## Compatibility with olcPixelGameEngine 2.x

The interfaces follow olcPixelGameEngine's `Platform` and `Renderer`, and the callbacks follow its `olc_Update*` functions, so a backend written for one maps closely to the other. The 2.x renderer features (layers, decals, GPU tasks) are not part of 1.24 and are not required of a backend yet; when they arrive they will be optional interfaces, so existing backends keep working.
