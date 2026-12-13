' The contract between the engine and the code that talks to the operating system (the window, the
' input devices and the display). The built-in Windows and Linux backends implement it, and so can
' any other backend: pass instances to PixelGameEngine.Platform and PixelGameEngine.Renderer before Start.
'
' The split follows olcPixelGameEngine, where olc::Platform owns the window and the event loop and
' olc::Renderer owns the drawing surface. One class may implement both.

''' <summary>
''' What a platform tells the engine. The engine implements this and hands it to <see cref="IPlatform.ApplicationStartUp"/>.
''' Calls may be made from any thread the platform runs its event loop on.
''' </summary>
Public Interface IEngineHost

  ''' <summary>
  ''' The icon the application has set with SetWindowIcon, or Nothing for none. A backend that shows an icon reads it when it
  ''' makes its window (it may be Nothing, and <see cref="EngineIcon.RenderFor"/> then gives the engine's own), and
  ''' <see cref="IWindowIcon"/> tells it of a later change.
  ''' </summary>
  ReadOnly Property WindowIcon As Sprite

  ''' <summary>The mouse moved; x and y are in window client pixels.</summary>
  Sub UpdateMouse(x As Integer, y As Integer)

  ''' <summary>The mouse wheel turned; 120 is one notch forward, -120 one notch back.</summary>
  Sub UpdateMouseWheel(delta As Integer)

  ''' <summary>A mouse button changed; button is 0 (left), 1 (right) or 2 (middle).</summary>
  Sub UpdateMouseButton(button As Integer, pressed As Boolean)

  ''' <summary>A key changed. The platform translates its native key codes to <see cref="PixelGameEngine.Key"/>.</summary>
  Sub UpdateKey(key As PixelGameEngine.Key, pressed As Boolean)

  ''' <summary>The window gained or lost keyboard focus.</summary>
  Sub UpdateKeyFocus(hasFocus As Boolean)

  ''' <summary>The mouse entered or left the window.</summary>
  Sub UpdateMouseFocus(hasFocus As Boolean)

  ''' <summary>The window's client area changed size, in pixels.</summary>
  Sub UpdateWindowSize(width As Integer, height As Integer)

  ''' <summary>
  ''' Files were dropped on the window (dragged there from a file manager). Give the paths of ordinary files that exist on this
  ''' system; a platform with no file system to drag from (a browser) first writes what was dropped somewhere the program can read.
  ''' The engine passes them to <see cref="PixelGameEngine.OnUserFilesDropped"/> on its own thread, before the next frame.
  ''' </summary>
  Sub UpdateFilesDropped(files As IReadOnlyList(Of String))

  ''' <summary>
  ''' As <see cref="UpdateFilesDropped"/>, with where in the window (client pixels) the files were dropped, for
  ''' <see cref="PixelGameEngine.GetDroppedFilesPoint"/>. A platform that cannot say uses the other call, and the engine then reports the mouse position.
  ''' </summary>
  Sub UpdateFilesDroppedAt(files As IReadOnlyList(Of String), windowX As Integer, windowY As Integer)

  ''' <summary>The user asked to close the window; the engine will stop after the current frame.</summary>
  Sub Terminate()

  ''' <summary>
  ''' Tells the engine whether this backend can run beside other engines in the same process (a program with more than one window,
  ''' each a <see cref="PixelGameEngine"/> of its own). A platform calls it from <see cref="IPlatform.ApplicationStartUp"/>. A backend that
  ''' never calls it says no, and the engine then refuses to run it while another engine is running (and refuses another engine while it runs).
  ''' Say yes only when everything the backend uses, the platform and the renderer, belongs to the one engine: no process-wide window class,
  ''' message routing, graphics context or other state that a second engine would take over.
  ''' </summary>
  Sub SetSupportsMultipleEngines(value As Boolean)

End Interface

''' <summary>
''' The window and the input devices. Calls arrive in this order: <see cref="ApplicationStartUp"/>,
''' <see cref="CreateWindowPane"/> and <see cref="StartSystemEventLoop"/> on the main thread; and on the
''' engine's own thread <see cref="ThreadStartUp"/>, <see cref="HandleSystemEvent"/> (once per frame),
''' <see cref="SetWindowTitle"/> (about once a second) and <see cref="ThreadCleanUp"/>.
''' </summary>
Public Interface IPlatform

  ''' <summary>Called first, on the main thread. Keep <paramref name="host"/> and report input through it.</summary>
  Function ApplicationStartUp(host As IEngineHost) As Boolean

  ''' <summary>Called last, on the main thread, after the event loop has finished.</summary>
  Sub ApplicationCleanUp()

  ''' <summary>Called first on the engine thread. Return False to stop the engine.</summary>
  Function ThreadStartUp() As Boolean

  ''' <summary>Called last on the engine thread, after the renderer's device has been destroyed.</summary>
  Sub ThreadCleanUp()

  ''' <summary>
  ''' Creates the window with a client area of the given size. When <paramref name="fullScreen"/> is set the platform
  ''' may choose another size (typically the monitor's); it reports it back through <paramref name="width"/> and <paramref name="height"/>.
  ''' </summary>
  Function CreateWindowPane(x As Integer, y As Integer, ByRef width As Integer, ByRef height As Integer, fullScreen As Boolean) As Boolean

  ''' <summary>Sets the window title.</summary>
  Sub SetWindowTitle(title As String)

  ''' <summary>
  ''' Runs the system's event loop on the main thread and returns when the window has closed. Platforms that
  ''' pump events from <see cref="HandleSystemEvent"/> instead can return immediately.
  ''' </summary>
  Sub StartSystemEventLoop()

  ''' <summary>Called once per frame on the engine thread, so a platform can drain its event queue there.</summary>
  Sub HandleSystemEvent()

End Interface

''' <summary>The size of the view the renderer draws into, in window client pixels.</summary>
Public Structure RenderView

  ''' <summary>The window's client size.</summary>
  Public WindowWidth As Integer
  Public WindowHeight As Integer

  ''' <summary>The rectangle of the window the screen fills (the screen is letterboxed to keep its aspect ratio).</summary>
  Public ViewX As Integer
  Public ViewY As Integer
  Public ViewWidth As Integer
  Public ViewHeight As Integer

  ''' <summary>The sub pixel offset requested through <see cref="PixelGameEngine.SetSubPixelOffset"/>, in clip space.</summary>
  Public SubPixelOffsetX As Single
  Public SubPixelOffsetY As Single

End Structure

''' <summary>
''' The drawing surface. A renderer is given the platform it will draw into; it can ask for whatever it needs from that
''' platform by testing for interfaces such as <see cref="IWin32Window"/> or <see cref="IX11Window"/>, and refuse (return False)
''' when it cannot work with it.
''' </summary>
Public Interface IRenderer

  ''' <summary>Called on the engine thread once the window exists. Return False if the device cannot be created.</summary>
  Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean

  ''' <summary>Called on the engine thread when the engine stops.</summary>
  Sub DestroyDevice()

  ''' <summary>Shows a frame. <paramref name="frame"/> holds RGBA pixels, left to right, top to bottom.</summary>
  Sub DisplayFrame(frame As Sprite, view As RenderView)

  ''' <summary>Clears the display (both buffers, if there are two).</summary>
  Sub ClearBuffer()

End Interface

''' <summary>Optional: a renderer that can clear the window to a color of the program's choosing (what shows around the picture, and behind it).</summary>
Public Interface IColorClearRenderer

  ''' <summary>Clears the window now, without showing it. <paramref name="depth"/> also clears a depth buffer, where there is one.</summary>
  Sub ClearBuffer(color As Pixel, depth As Boolean)

End Interface

''' <summary>
''' Optional: a renderer the program can drive itself, a step at a time, instead of having the engine draw the frame at its end
''' (<see cref="PixelGameEngine.ManualRendering"/>). It is the same drawing <see cref="IDecalRenderer.DisplayLayers"/> does, in pieces.
''' </summary>
''' <remarks>
''' All of these are called on the engine thread, during the program's update. Between <see cref="BeginManualFrame"/> and
''' <see cref="EndManualFrame"/> the renderer keeps its state (viewport, blending, bound pictures) as the pieces leave it. Window
''' rectangles have their origin at the window's top left corner, as everything in the engine does.
''' </remarks>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX004")>
Public Interface IManualRenderer

  ''' <summary>Starts a frame: the whole view is the viewport and blending is on. Nothing is cleared.</summary>
  Sub BeginManualFrame(view As RenderView)

  ''' <summary>Draws into a rectangle of the window from now on; <paramref name="clear"/> also clears the whole window to black (and the depth buffer).</summary>
  Sub SetViewport(x As Integer, y As Integer, width As Integer, height As Integer, clear As Boolean)

  ''' <summary>Draws a layer as <see cref="IDecalRenderer"/> does: its <see cref="LayerDesc.Hook"/> is called if it has one, otherwise its picture (sent again first when <paramref name="refresh"/>) fills the viewport. Its tasks are not drawn.</summary>
  Sub DrawLayer(layer As LayerDesc, refresh As Boolean)

  ''' <summary>Draws the tasks, in order, in the current viewport.</summary>
  Sub DrawTasks(tasks As IReadOnlyList(Of GPUTask))

  ''' <summary>Ends the frame: shows it.</summary>
  Sub EndManualFrame()

End Interface

''' <summary>Optional: a platform that can report and change its window.</summary>
Public Interface IWindowControl

  ReadOnly Property IsFullScreen As Boolean

  Sub ToggleFullScreen()

  ''' <summary>The size of the monitor the window is on, in pixels.</summary>
  Function GetMonitorSize() As (Width As Integer, Height As Integer)

  ''' <summary>Resizes the window so that its client area has the given size.</summary>
  Sub SetWindowClientSize(width As Integer, height As Integer)

End Interface

''' <summary>
''' Optional: a platform that can report where its window is and move, resize and strip it while the program runs.
''' <see cref="PixelGameEngine.GetWindowPos"/>, <see cref="PixelGameEngine.SetWindowSize"/> and
''' <see cref="PixelGameEngine.ShowWindowFrame"/> use it. Positions are in screen pixels, and all of it is about the
''' window's client area (what the game draws in), not its frame.
''' </summary>
Public Interface IWindowPlacement

  ''' <summary>Where the top left corner of the client area is on the screen.</summary>
  Function GetWindowPosition() As (X As Integer, Y As Integer)

  ''' <summary>Puts the client area at a position on the screen, with a size. Returns False if that could not be done.</summary>
  Function SetWindowPlacement(x As Integer, y As Integer, width As Integer, height As Integer) As Boolean

  ''' <summary>Shows or hides the frame (the border, title bar and buttons) while the client area stays where it is. Returns False if that could not be done.</summary>
  Function ShowWindowFrame(show As Boolean) As Boolean

End Interface

''' <summary>
''' Optional: a platform that can create its window where the application wants it. Set before the window is made, so the window
''' never shows at a default place first (<see cref="PixelGameEngine.SetInitialWindowPlacement"/>). A backend without it is left alone.
''' </summary>
Public Interface IInitialWindowPlacement

  ''' <summary>Where the top left corner of the client area is to be on the screen when the window is created.</summary>
  Sub SetInitialClientPosition(x As Integer, y As Integer)

End Interface

''' <summary>
''' Optional: the area of the whole desktop (every monitor together), in the same screen coordinates as the window's position. An application
''' uses it to keep a window it moves or grows on the screen. A backend without it is taken to have one monitor at the origin.
''' </summary>
Public Interface IVirtualScreen

  ''' <summary>The top left corner and the size of the desktop.</summary>
  Function GetVirtualScreen() As (X As Integer, Y As Integer, Width As Integer, Height As Integer)

End Interface

''' <summary>
''' Optional: a platform that can change its window's icon while the program runs (the title bar and task bar, or a browser
''' tab's favicon). Whether and how a backend shows an application icon is the backend's own business, and one that does
''' not implement this is simply left alone. The engine calls it each time the application sets an icon (Nothing: none).
''' To get the pixels at the size the window system wants, a backend calls <see cref="EngineIcon.RenderFor"/>, which scales
''' the application's icon and, when there is none, bubbles up to the engine's default, so the backend gets that without
''' any icon of its own. The initial icon is read from <see cref="IEngineHost.WindowIcon"/> when the window is made.
''' </summary>
Public Interface IWindowIcon

  Sub SetWindowIcon(icon As Sprite)

End Interface

''' <summary>
''' Dragging files out of the window to other applications. Optional: <see cref="PixelGameEngine.BeginFileDrag"/> does nothing on a
''' backend that does not implement it.
''' </summary>
Public Interface IFileDragSource

  ''' <summary>
  ''' Starts a copy drag of the files, all of which must be in one folder. It returns at once; the drag runs on the window's
  ''' thread and the engine sees the left mouse button released when it ends. False when it could not start.
  ''' </summary>
  Function BeginFileDrag(files As IReadOnlyList(Of String)) As Boolean

End Interface

''' <summary>The shape of the mouse pointer over the window.</summary>
Public Enum MouseCursor
  Arrow
  IBeam
  Hand
  ResizeHorizontal
  ResizeVertical
  ResizeAll
End Enum

''' <summary>Optional: a backend that can change the mouse pointer's shape. See <see cref="PixelGameEngine.SetMouseCursor"/>.</summary>
Public Interface IMouseCursorControl

  Sub SetMouseCursor(cursor As MouseCursor)

End Interface

''' <summary>The keyboard's lock keys.</summary>
Public Enum LockKey
  CapsLock
  NumLock
End Enum

''' <summary>Optional: a platform that can read the state of the keyboard's lock keys.</summary>
Public Interface ILockKeys

  ''' <summary>Reads a lock key's state. Returns False when the state cannot be determined.</summary>
  Function TryGetLockKeyState(lockKey As LockKey, ByRef isOn As Boolean) As Boolean

End Interface

''' <summary>Implemented by a platform whose window is a Win32 window (HWND).</summary>
Public Interface IWin32Window

  ReadOnly Property WindowHandle As IntPtr

End Interface

''' <summary>Implemented by a platform whose window is an X11 window.</summary>
Public Interface IX11Window

  ReadOnly Property Display As IntPtr

  ReadOnly Property Window As IntPtr

  ''' <summary>The visual the window was created with.</summary>
  ReadOnly Property Visual As IntPtr

  ReadOnly Property Depth As Integer

End Interface

''' <summary>What a frame-driven platform calls to run the game; the engine implements it.</summary>
Public Interface IFrameRunner

  ''' <summary>Runs one frame (input, <see cref="PixelGameEngine.OnUserUpdate"/>, drawing). Returns False when the game has finished.</summary>
  Function Frame() As Boolean

End Interface

''' <summary>
''' Optional: a platform that owns the main loop, as GLUT does, or that needs the window system and the game on the same
''' (main) thread, as macOS does. When a platform implements this the engine starts, runs and stops everything on the
''' main thread, and no second thread is created. <see cref="IPlatform.StartSystemEventLoop"/> is not called.
''' </summary>
Public Interface IFrameDriver

  ''' <summary>
  ''' Called on the main thread once the window exists and the game has been created. Run the system's loop, calling
  ''' <see cref="IFrameRunner.Frame"/> once per iteration, and return when it returns False (or the loop has ended).
  ''' </summary>
  Sub RunFrames(runner As IFrameRunner)

End Interface

''' <summary>
''' Optional: a platform whose loop cannot be run by the program, because it must not block: a web browser, where the page
''' calls the program back once per displayed frame. When a platform implements this the engine starts everything on the main
''' thread and <see cref="PixelGameEngine.Start"/> returns as soon as the frames are scheduled, while the game goes on running.
''' </summary>
Public Interface IFrameCallbackDriver

  ''' <summary>
  ''' Called on the main thread once the window exists and the game has been created. Arrange for
  ''' <see cref="IFrameRunner.Frame"/> to be called once per frame and return at once. When it returns False, stop calling it
  ''' and call <paramref name="finished"/>, which shuts the game down.
  ''' </summary>
  Sub StartFrames(runner As IFrameRunner, finished As Action)

End Interface
