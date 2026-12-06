Imports System.Runtime.InteropServices
Imports SDL2
Imports VbPixelGameEngine
Imports Key = VbPixelGameEngine.PixelGameEngine.Key

' An SDL2 backend for the engine, written entirely outside the library: the library knows nothing about SDL2.
' It is one class that is both the platform (window and input) and the renderer (an SDL texture drawn into the window).
' SDL2 comes from the ppy.SDL2-CS NuGet package, which carries the native library for Windows, Linux and macOS.
'
' Everything that touches SDL runs on the engine thread, because on Windows a window's events go to the thread that
' created it. macOS wants SDL on the main thread instead, so there the backend is Sdl2MainThread (below), which asks the
' engine to run on the main thread with IFrameDriver.

''' <summary>An SDL2 window drawn with an SDL renderer. Choose it with <c>game.Backend = BackendSdl2.Backend</c>.</summary>
Friend Class BackendSdl2
  Implements IPlatform, IRenderer, IWindowControl, IWindowPlacement, IWindowIcon, ILockKeys

  ''' <summary>The backend to give to the engine.</summary>
  Public Shared ReadOnly Property Backend As New Backend("SDL2", Function() If(OperatingSystem.IsMacOS(), New Sdl2MainThread, New BackendSdl2), Function() CType(s_current, IRenderer))

  ' The platform and the renderer are the same object, so the second factory hands back the first one's result
  Private Shared s_current As BackendSdl2

  Private ReadOnly m_keyMap As New Dictionary(Of Integer, Key)

  Private m_host As IEngineHost
  Private m_window As IntPtr
  Private m_renderer As IntPtr
  Private m_texture As IntPtr
  Private m_textureWidth As Integer
  Private m_textureHeight As Integer
  Private m_requestedWidth As Integer
  Private m_requestedHeight As Integer
  Private m_x As Integer
  Private m_y As Integer
  Private m_fullScreen As Boolean
  Private ReadOnly m_dropped As New List(Of String) ' the files of a drop, which SDL reports one event at a time

  Public Sub New()
    s_current = Me
    BuildKeyMap()
  End Sub

#Region "IPlatform"

  Public Function ApplicationStartUp(host As IEngineHost) As Boolean Implements IPlatform.ApplicationStartUp
    m_host = host
    Return True
  End Function

  Public Sub ApplicationCleanUp() Implements IPlatform.ApplicationCleanUp
  End Sub

  Public Function ThreadStartUp() As Boolean Implements IPlatform.ThreadStartUp

    ' The window is made here, on the thread that will also poll its events
    If SDL.SDL_Init(SDL.SDL_INIT_VIDEO) < 0 Then
      Console.WriteLine($"SDL could not start: {SDL.SDL_GetError()}")
      Return False
    End If

    Dim flags = SDL.SDL_WindowFlags.SDL_WINDOW_RESIZABLE
    If m_fullScreen Then flags = flags Or SDL.SDL_WindowFlags.SDL_WINDOW_FULLSCREEN_DESKTOP
    m_window = SDL.SDL_CreateWindow("vbPixelGameEngine", m_x, m_y, m_requestedWidth, m_requestedHeight, flags)
    If m_window = IntPtr.Zero Then
      Console.WriteLine($"SDL could not create the window: {SDL.SDL_GetError()}")
      Return False
    End If

    SetWindowIcon(m_host.WindowIcon)

    ' Tell the engine the size the window really has
    Dim w, h As Integer
    SDL.SDL_GetWindowSize(m_window, w, h)
    m_host.UpdateWindowSize(w, h)

    Return True

  End Function

  ' A window made by a backend has no icon unless the backend sets one; this one passes on the application's (SetWindowIcon)
  ' through EngineIcon.RenderFor, which draws the engine's own (the three blocks of the logo) when there is none. The pixels go
  ' in as an SDL surface; their bytes are R, G, B, A, which with masks for a little endian 32 bit value are these.
  Public Sub SetWindowIcon(icon As Sprite) Implements IWindowIcon.SetWindowIcon
    If m_window = IntPtr.Zero Then Return
    Const size = 64
    Dim rgba = EngineIcon.RenderFor(icon, size)
    Dim pixels = GCHandle.Alloc(rgba, GCHandleType.Pinned)
    Try
      Dim surface = SDL.SDL_CreateRGBSurfaceFrom(pixels.AddrOfPinnedObject(), size, size, 32, size * 4, &HFFUI, &HFF00UI, &HFF0000UI, &HFF000000UI)
      If surface <> IntPtr.Zero Then
        SDL.SDL_SetWindowIcon(m_window, surface) ' SDL copies it
        SDL.SDL_FreeSurface(surface)
      End If
    Finally
      pixels.Free()
    End Try
  End Sub

  Public Sub ThreadCleanUp() Implements IPlatform.ThreadCleanUp
    If m_window <> IntPtr.Zero Then SDL.SDL_DestroyWindow(m_window)
    m_window = IntPtr.Zero
    SDL.SDL_Quit()
  End Sub

  Public Function CreateWindowPane(x As Integer, y As Integer, ByRef width As Integer, ByRef height As Integer, fullScreen As Boolean) As Boolean Implements IPlatform.CreateWindowPane
    ' Only remember what was asked for; the window is created on the engine thread (see ThreadStartUp)
    m_x = x
    m_y = y
    m_requestedWidth = width
    m_requestedHeight = height
    m_fullScreen = fullScreen
    Return True
  End Function

  Public Sub SetWindowTitle(title As String) Implements IPlatform.SetWindowTitle
    If m_window <> IntPtr.Zero Then SDL.SDL_SetWindowTitle(m_window, title)
  End Sub

  Public Sub StartSystemEventLoop() Implements IPlatform.StartSystemEventLoop
    ' Events are polled on the engine thread, in HandleSystemEvent
  End Sub

  Public Sub HandleSystemEvent() Implements IPlatform.HandleSystemEvent

    Dim e As SDL.SDL_Event
    While SDL.SDL_PollEvent(e) <> 0

      Select Case e.type

        Case SDL.SDL_EventType.SDL_QUIT
          m_host.Terminate()

        Case SDL.SDL_EventType.SDL_KEYDOWN, SDL.SDL_EventType.SDL_KEYUP
          ' The engine makes its own key repeats
          If e.key.repeat = 0 Then
            Dim mapped As Key
            If m_keyMap.TryGetValue(CInt(e.key.keysym.scancode), mapped) Then
              m_host.UpdateKey(mapped, e.type = SDL.SDL_EventType.SDL_KEYDOWN)
            End If
          End If

        Case SDL.SDL_EventType.SDL_MOUSEMOTION
          m_host.UpdateMouse(e.motion.x, e.motion.y)

        Case SDL.SDL_EventType.SDL_MOUSEBUTTONDOWN, SDL.SDL_EventType.SDL_MOUSEBUTTONUP
          Dim pressed = e.type = SDL.SDL_EventType.SDL_MOUSEBUTTONDOWN
          Select Case e.button.button
            Case CByte(SDL.SDL_BUTTON_LEFT) : m_host.UpdateMouseButton(0, pressed)
            Case CByte(SDL.SDL_BUTTON_RIGHT) : m_host.UpdateMouseButton(1, pressed)
            Case CByte(SDL.SDL_BUTTON_MIDDLE) : m_host.UpdateMouseButton(2, pressed)
          End Select

        Case SDL.SDL_EventType.SDL_MOUSEWHEEL
          m_host.UpdateMouseWheel(e.wheel.y * 120)

        Case SDL.SDL_EventType.SDL_DROPFILE
          ' SDL allocates the name; the program frees it
          m_dropped.Add(Marshal.PtrToStringUTF8(e.drop.file))
          SDL_free(e.drop.file)

        Case SDL.SDL_EventType.SDL_DROPCOMPLETE
          FlushDropped()

        Case SDL.SDL_EventType.SDL_WINDOWEVENT
          Select Case e.window.windowEvent
            Case SDL.SDL_WindowEventID.SDL_WINDOWEVENT_SIZE_CHANGED
              m_host.UpdateWindowSize(e.window.data1, e.window.data2)
            Case SDL.SDL_WindowEventID.SDL_WINDOWEVENT_FOCUS_GAINED
              m_host.UpdateKeyFocus(True)
            Case SDL.SDL_WindowEventID.SDL_WINDOWEVENT_FOCUS_LOST
              m_host.UpdateKeyFocus(False)
            Case SDL.SDL_WindowEventID.SDL_WINDOWEVENT_ENTER
              m_host.UpdateMouseFocus(True)
            Case SDL.SDL_WindowEventID.SDL_WINDOWEVENT_LEAVE
              m_host.UpdateMouseFocus(False)
          End Select

      End Select

    End While

    ' An SDL older than 2.0.5 has no "drop complete" event
    FlushDropped()

  End Sub

  ' The package has no SDL_free, and the name of a dropped file is memory SDL allocated for the program to free ("SDL2" is the
  ' library name the package itself uses)
  <DllImport("SDL2", CallingConvention:=CallingConvention.Cdecl)>
  Private Shared Sub SDL_free(mem As IntPtr)
  End Sub

  ' The files dropped on the window, all at once, as the engine wants them (OnUserFilesDropped)
  Private Sub FlushDropped()
    If m_dropped.Count = 0 Then Return
    Dim files = m_dropped.ToArray()
    m_dropped.Clear()
    m_host.UpdateFilesDropped(files)
  End Sub

#End Region

#Region "IRenderer"

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice

    ' This renderer only draws into its own window
    If Not ReferenceEquals(platform, Me) OrElse m_window = IntPtr.Zero Then Return False

    ' Nearest neighbor, so the pixels stay square
    SDL.SDL_SetHint(SDL.SDL_HINT_RENDER_SCALE_QUALITY, "0")

    Dim flags = SDL.SDL_RendererFlags.SDL_RENDERER_ACCELERATED
    If vsync Then flags = flags Or SDL.SDL_RendererFlags.SDL_RENDERER_PRESENTVSYNC
    m_renderer = SDL.SDL_CreateRenderer(m_window, -1, flags)
    If m_renderer = IntPtr.Zero Then
      Console.WriteLine($"SDL could not create the renderer: {SDL.SDL_GetError()}")
      Return False
    End If

    Return CreateTexture(screenWidth, screenHeight)

  End Function

  Private Function CreateTexture(width As Integer, height As Integer) As Boolean
    If m_texture <> IntPtr.Zero Then SDL.SDL_DestroyTexture(m_texture)
    ' The engine's pixels are the bytes R, G, B, A; in SDL's words (little endian) that is ABGR
    m_texture = SDL.SDL_CreateTexture(m_renderer, SDL.SDL_PIXELFORMAT_ABGR8888, CInt(SDL.SDL_TextureAccess.SDL_TEXTUREACCESS_STREAMING), width, height)
    m_textureWidth = width
    m_textureHeight = height
    Return m_texture <> IntPtr.Zero
  End Function

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
    If m_texture <> IntPtr.Zero Then SDL.SDL_DestroyTexture(m_texture)
    If m_renderer <> IntPtr.Zero Then SDL.SDL_DestroyRenderer(m_renderer)
    m_texture = IntPtr.Zero
    m_renderer = IntPtr.Zero
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame

    ' The screen size can change while the program runs
    If frame.Width <> m_textureWidth OrElse frame.Height <> m_textureHeight Then
      If Not CreateTexture(frame.Width, frame.Height) Then Return
    End If

    Dim pixels = GCHandle.Alloc(frame.GetData, GCHandleType.Pinned)
    Try
      SDL.SDL_UpdateTexture(m_texture, IntPtr.Zero, pixels.AddrOfPinnedObject(), frame.Width * 4)
    Finally
      pixels.Free()
    End Try

    ' The screen fills the view; the rest of the window (the letterbox) stays black
    SDL.SDL_SetRenderDrawColor(m_renderer, 0, 0, 0, 255)
    SDL.SDL_RenderClear(m_renderer)
    Dim target As New SDL.SDL_Rect With {.x = view.ViewX, .y = view.ViewY, .w = view.ViewWidth, .h = view.ViewHeight}
    SDL.SDL_RenderCopy(m_renderer, m_texture, IntPtr.Zero, target)
    SDL.SDL_RenderPresent(m_renderer)

  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    If m_renderer = IntPtr.Zero Then Return
    SDL.SDL_SetRenderDrawColor(m_renderer, 0, 0, 0, 255)
    SDL.SDL_RenderClear(m_renderer)
    SDL.SDL_RenderPresent(m_renderer)
  End Sub

#End Region

#Region "IWindowControl"

  Public ReadOnly Property IsFullScreen As Boolean Implements IWindowControl.IsFullScreen
    Get
      Return m_window <> IntPtr.Zero AndAlso (SDL.SDL_GetWindowFlags(m_window) And CUInt(SDL.SDL_WindowFlags.SDL_WINDOW_FULLSCREEN_DESKTOP)) <> 0
    End Get
  End Property

  Public Sub ToggleFullScreen() Implements IWindowControl.ToggleFullScreen
    If m_window = IntPtr.Zero Then Return
    SDL.SDL_SetWindowFullscreen(m_window, If(IsFullScreen, 0UI, CUInt(SDL.SDL_WindowFlags.SDL_WINDOW_FULLSCREEN_DESKTOP)))
  End Sub

  Public Function GetMonitorSize() As (Width As Integer, Height As Integer) Implements IWindowControl.GetMonitorSize
    Dim mode As SDL.SDL_DisplayMode
    If m_window <> IntPtr.Zero AndAlso SDL.SDL_GetDesktopDisplayMode(SDL.SDL_GetWindowDisplayIndex(m_window), mode) = 0 Then
      Return (mode.w, mode.h)
    End If
    Return (0, 0)
  End Function

  Public Sub SetWindowClientSize(width As Integer, height As Integer) Implements IWindowControl.SetWindowClientSize
    If m_window <> IntPtr.Zero Then SDL.SDL_SetWindowSize(m_window, width, height)
  End Sub

#End Region

#Region "IWindowPlacement"

  ' SDL's window position and size are those of the client area, which is what the engine asks about

  Public Function GetWindowPosition() As (X As Integer, Y As Integer) Implements IWindowPlacement.GetWindowPosition
    Dim x, y As Integer
    If m_window <> IntPtr.Zero Then SDL.SDL_GetWindowPosition(m_window, x, y)
    Return (x, y)
  End Function

  Public Function SetWindowPlacement(x As Integer, y As Integer, width As Integer, height As Integer) As Boolean Implements IWindowPlacement.SetWindowPlacement
    If m_window = IntPtr.Zero OrElse width < 1 OrElse height < 1 Then Return False
    If IsFullScreen Then ToggleFullScreen()
    SDL.SDL_SetWindowSize(m_window, width, height)
    SDL.SDL_SetWindowPosition(m_window, x, y)
    Return True
  End Function

  Public Function ShowWindowFrame(show As Boolean) As Boolean Implements IWindowPlacement.ShowWindowFrame
    If m_window = IntPtr.Zero Then Return False
    If IsFullScreen Then ToggleFullScreen()
    SDL.SDL_SetWindowBordered(m_window, If(show, SDL.SDL_bool.SDL_TRUE, SDL.SDL_bool.SDL_FALSE))
    Return True
  End Function

#End Region

#Region "ILockKeys"

  Public Function TryGetLockKeyState(lockKey As LockKey, ByRef isOn As Boolean) As Boolean Implements ILockKeys.TryGetLockKeyState
    Dim state = SDL.SDL_GetModState()
    Select Case lockKey
      Case LockKey.CapsLock : isOn = (state And SDL.SDL_Keymod.KMOD_CAPS) <> 0 : Return True
      Case LockKey.NumLock : isOn = (state And SDL.SDL_Keymod.KMOD_NUM) <> 0 : Return True
      Case Else : Return False
    End Select
  End Function

#End Region

  ' SDL names keys by scancode, which does not change with the keyboard layout. These are the USB HID values SDL uses.
  Private Sub BuildKeyMap()

    For i = 0 To 25 : m_keyMap(4 + i) = CType(CInt(Key.A) + i, Key) : Next ' A-Z
    For i = 0 To 8 : m_keyMap(30 + i) = CType(CInt(Key.K1) + i, Key) : Next ' 1-9
    m_keyMap(39) = Key.K0
    For i = 0 To 11 : m_keyMap(58 + i) = CType(CInt(Key.F1) + i, Key) : Next ' F1-F12
    For i = 0 To 8 : m_keyMap(89 + i) = CType(CInt(Key.NP1) + i, Key) : Next ' keypad 1-9
    m_keyMap(98) = Key.NP0

    m_keyMap(40) = Key.ENTER : m_keyMap(88) = Key.ENTER : m_keyMap(41) = Key.ESCAPE : m_keyMap(42) = Key.BACK
    m_keyMap(43) = Key.TAB : m_keyMap(44) = Key.SPACE : m_keyMap(57) = Key.CAPS_LOCK
    m_keyMap(71) = Key.SCROLL : m_keyMap(72) = Key.PAUSE : m_keyMap(73) = Key.INS : m_keyMap(74) = Key.HOME
    m_keyMap(75) = Key.PGUP : m_keyMap(76) = Key.DEL : m_keyMap(77) = Key.END : m_keyMap(78) = Key.PGDN
    m_keyMap(79) = Key.RIGHT : m_keyMap(80) = Key.LEFT : m_keyMap(81) = Key.DOWN : m_keyMap(82) = Key.UP
    m_keyMap(84) = Key.NP_DIV : m_keyMap(85) = Key.NP_MUL : m_keyMap(86) = Key.NP_SUB : m_keyMap(87) = Key.NP_ADD : m_keyMap(99) = Key.NP_DECIMAL
    m_keyMap(224) = Key.CTRL : m_keyMap(228) = Key.CTRL : m_keyMap(225) = Key.SHIFT : m_keyMap(229) = Key.SHIFT
    m_keyMap(226) = Key.ALT : m_keyMap(230) = Key.ALT

    m_keyMap(45) = Key.MINUS : m_keyMap(46) = Key.EQUALS : m_keyMap(47) = Key.OEM_4 : m_keyMap(48) = Key.OEM_6
    m_keyMap(49) = Key.OEM_5 : m_keyMap(51) = Key.OEM_1 : m_keyMap(52) = Key.OEM_7 : m_keyMap(53) = Key.OEM_3
    m_keyMap(54) = Key.COMMA : m_keyMap(55) = Key.PERIOD : m_keyMap(56) = Key.OEM_2

  End Sub

End Class

''' <summary>
''' The same backend for systems that need SDL on the main thread (macOS): by implementing <see cref="IFrameDriver"/> it makes
''' the engine run the window, the events and the game on one thread. SDL polls its events inside every frame, so the loop is trivial.
''' </summary>
Friend NotInheritable Class Sdl2MainThread
  Inherits BackendSdl2
  Implements IFrameDriver

  Public Sub RunFrames(runner As IFrameRunner) Implements IFrameDriver.RunFrames
    While runner.Frame()
    End While
  End Sub

End Class
