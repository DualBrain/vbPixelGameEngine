Imports System.Runtime.InteropServices
Imports System.Threading

''' <summary>The most recently made engine, and whether an engine has been running. Kept for programs that read them; with several engines in one process
''' they say "the last one" only. The engine itself keeps its own running flag, and code that runs on an engine's thread finds its engine with <see cref="CurrentPge"/>.</summary>
Public Module Singleton

  Public Property AtomActive As Boolean
  Public Property Pge As PixelGameEngine

  ' The engine that the calling thread belongs to: the one it constructed, or the one whose frames it runs
  <ThreadStatic>
  Friend t_pge As PixelGameEngine

  ''' <summary>The engine of the calling thread, or else the most recently made one.</summary>
  Friend Function CurrentPge() As PixelGameEngine
    Return If(t_pge, Pge)
  End Function

End Module

Partial Public MustInherit Class PixelGameEngine
  Implements IEngineHost
  Implements IFrameRunner


  Public Delegate Function PixelModeDelegate(x As Integer, y As Integer, p1 As Pixel, p2 As Pixel) As Pixel
  Private funcPixelMode As PixelModeDelegate

  Public Property AppName As String

  ''' <summary>The version of vbPixelGameEngine, such as 1.0.0 (the library's assembly version, set in its project file).</summary>
  Public Shared ReadOnly Property EngineVersion As String
    Get
      Dim v = GetType(PixelGameEngine).Assembly.GetName().Version
      Return If(v Is Nothing, "0.0.0", $"{v.Major}.{v.Minor}.{v.Build}")
    End Get
  End Property


  Private m_pixelMode As Pixel.Mode
  Private m_blendFactor As Single = 1.0F

  Private m_lastElapsed As Single
  Private m_screenWidth As Integer
  Private m_screenHeight As Integer
  Private m_pixelWidth As Integer
  Private m_pixelHeight As Integer
  Private m_fullScreen As Boolean
  Private m_enableVSYNC As Boolean
  Private m_cohesion As Boolean
  Private m_realWindow As Boolean
  Private m_resizeRequested As Boolean
  Private m_framesRunning As Boolean
  Private ReadOnly m_resizeShown As New System.Threading.ManualResetEventSlim(False)
  Private m_pixelX As Single
  Private m_pixelY As Single
  Private m_defaultDrawTarget As Sprite
  Private m_drawTarget As Sprite

  'Private Shared m_shutdown As Boolean
  Private m_windowWidth As Integer
  Private m_windowHeight As Integer
  Private m_hasInputFocus As Boolean
  Private m_hasMouseFocus As Boolean
  Private m_frameTimer As Single = 1.0F
  Private m_frameCount As Integer
  Private m_totalFrameCount As Integer
  'Private m_totalFrames As Integer

  Private ReadOnly m_keyNewState(255) As Boolean
  Private ReadOnly m_keyRepeat(255) As Boolean
  Private ReadOnly m_keyOldState(255) As Boolean
  Private m_frameStamp As Long
  Private ReadOnly m_droppedFiles As New System.Collections.Concurrent.ConcurrentQueue(Of DroppedBatch)
  Private m_droppedThisFrame As IReadOnlyList(Of String) = Array.Empty(Of String)()
  Private m_droppedPoint As Vi2d
  Private m_droppedInside As Boolean = True

  Private Structure DroppedBatch
    Public Files As String()
    Public HasPoint As Boolean
    Public X As Integer
    Public Y As Integer
  End Structure
  Private m_f11WasHeld As Boolean
  Private ReadOnly m_keyboardState(255) As HwButton
  Private m_capsLockState As Boolean = False ' Tracks CapsLock lock state, not key press state

  Private ReadOnly m_mouseNewState(4) As Boolean
  Private ReadOnly m_mouseOldState(4) As Boolean
  Private ReadOnly m_mouseState(4) As HwButton
  ' What the window's thread tells the engine thread is kept so that a frame always sees whole values: the mouse's x and y travel together in
  ' one number, the wheel's notches are added and taken with atomic operations, and each key or button is read once to decide its edge.
  Private m_mouseCache As Long
  'Private m_mousePosX As Integer
  'Private m_mousePosY As Integer
  Private m_mousePos As Vi2d
  Private m_mouseWheelDelta As Integer
  Private m_mouseWheelDeltaCache As Integer
  Private m_viewX As Integer
  Private m_viewY As Integer
  Private m_viewW As Integer
  Private m_viewH As Integer


  Private m_subPixelOffsetX As Single
  Private m_subPixelOffsetY As Single

  Friend Enum Mouse
    Left
    Right
    Middle
  End Enum

  Public Structure HwButton
    Public Pressed As Boolean ' Set once during the frame the event occurs
    Public Released As Boolean ' Set once during the frame the event occurs
    Public Held As Boolean ' Set true for all frames between pressed and released events
    Public ElapsedTime As Single
  End Structure

  Public Enum RCode
    Fail = 0
    Ok = 1
    NoFile = -1
  End Enum

  Public Enum Key
    NONE
    A
    B
    C
    D
    E
    F
    G
    H
    I
    J
    K
    L
    M
    N
    O
    P
    Q
    R
    S
    T
    U
    V
    W
    X
    Y
    Z
    K0
    K1
    K2
    K3
    K4
    K5
    K6
    K7
    K8
    K9
    F1
    F2
    F3
    F4
    F5
    F6
    F7
    F8
    F9
    F10
    F11
    F12
    UP
    DOWN
    LEFT
    RIGHT
    SPACE
    TAB
    SHIFT
    CTRL
    INS
    DEL
    HOME
    [END]
    PGUP
    PGDN
    BACK
    ESCAPE
    [RETURN]
    ENTER
    PAUSE
    SCROLL
    NP0
    NP1
    NP2
    NP3
    NP4
    NP5
    NP6
    NP7
    NP8
    NP9
    NP_MUL
    NP_DIV
    NP_ADD
    NP_SUB
    NP_DECIMAL
    PERIOD
    EQUALS
    COMMA
    MINUS
    OEM_1
    OEM_2
    OEM_3
    OEM_4
    OEM_5
    OEM_6
    OEM_7
    OEM_8
    CAPS_LOCK
    ENUM_END
    ALT
  End Enum

  Private m_mouseButtons As Byte = 5
  Private m_defaultAlpha As Byte = &HFF
  Private m_defaultPixel As Integer = m_defaultAlpha << 24
  Private Const OLC_MAX_VERTS = 128

  Private m_font As PgeFont
  Private m_KeyboardMap As Dictionary(Of Key, String())

  ' Each engine has its own running flag, so that engines in one process (one per window) do not stop one another
  Private m_atomActive As Boolean

  Private Sub SetActive(value As Boolean)
    m_atomActive = value
    Singleton.AtomActive = value
  End Sub

  ''' <summary>True while the engine is running (not stopped, not failed).</summary>
  Friend ReadOnly Property IsActive As Boolean
    Get
      Return m_atomActive
    End Get
  End Property

  Protected Friend Sub New()
    AppName = "Undefined"
    Singleton.Pge = Me
    Singleton.t_pge = Me
  End Sub

  ''' <summary>
  ''' Forces the backend to run on. Choose it before <see cref="Start"/>. Nothing else is tried: if this one cannot start, an error
  ''' naming it is reported and <see cref="Start"/> fails. When it is not set the engine goes by <see cref="BackendPreference"/>,
  ''' then the <c>VBPGE_BACKEND</c> environment variable, then <see cref="VbPixelGameEngine.Backend.Available"/> in order.
  ''' </summary>
  Public Property Backend As Backend

  ''' <summary>
  ''' Backends to try, in order, the first that starts being used (make the list with <see cref="VbPixelGameEngine.Backend.Choose"/>).
  ''' Use it to say what you would like without insisting: <c>BackendPreference = Backend.Choose("gl33", "gdi")</c>.
  ''' Ignored when <see cref="Backend"/> is set.
  ''' </summary>
  Public Property BackendPreference As IReadOnlyList(Of Backend)

  ''' <summary>The backend the game is running on (Nothing before <see cref="Start"/> has chosen it).</summary>
  Public ReadOnly Property ActiveBackend As Backend
    Get
      Return m_activeBackend
    End Get
  End Property

  Private m_activeBackend As Backend

  Private ReadOnly m_extensions As New List(Of PgeExtension)

  Friend Sub AddExtension(extension As PgeExtension)
    m_extensions.Add(extension)
  End Sub

  ''' <summary>The renderer in use, for extensions that need more of it than <see cref="IRenderer"/> (such as <see cref="IGlHost"/>).</summary>
  Friend ReadOnly Property ActiveRenderer As IRenderer
    Get
      Return m_renderer
    End Get
  End Property
  Private m_deviceFailed As Boolean

  Private m_platform As IPlatform
  Private m_renderer As IRenderer

  ''' <summary>The size of the engine's screen, the canvas the game draws on, in engine pixels (the same as <see cref="ScreenWidth"/> and <see cref="ScreenHeight"/>, as olcPixelGameEngine 2.x's GetScreenSize).</summary>
  Public Function GetScreenSize() As Vi2d
    Return New Vi2d(m_screenWidth, m_screenHeight)
  End Function

  ''' <summary>
  ''' The size of the display the window is on, in screen pixels. (0, 0) when the platform cannot tell (it needs
  ''' <see cref="IWindowControl"/>; a browser page has none). On X11 it is the whole X screen, which spans every monitor.
  ''' </summary>
  Public Function GetDisplaySize() As Vi2d
    Dim control = TryCast(m_platform, IWindowControl)
    If control Is Nothing Then Return New Vi2d(0, 0)
    Dim size = control.GetMonitorSize()
    Return New Vi2d(size.Width, size.Height)
  End Function

  Public ReadOnly Property IsFullScreen As Boolean
    Get
      Dim control = TryCast(m_platform, IWindowControl)
      Return control IsNot Nothing AndAlso control.IsFullScreen
    End Get
  End Property

  Private m_windowIcon As Sprite

  ''' <summary>
  ''' Gives the window an icon of the application's own: the title bar and task bar on Windows and Linux, the tab's favicon in a
  ''' browser. The sprite can be any size (it is scaled, proportions kept; a square one of 64 x 64 or more gives the best
  ''' result) and its alpha is the icon's transparency. Nothing returns to the engine's default icon (three blocks, see
  ''' <see cref="EngineIcon"/>). It can be called before <see cref="Start"/> or at any time, as often as you like.
  ''' What it does is up to the backend (see <see cref="IWindowIcon"/>): one that cannot show an icon ignores it.
  ''' </summary>
  Public Sub SetWindowIcon(icon As Sprite)
    m_windowIcon = icon
    TryCast(m_platform, IWindowIcon)?.SetWindowIcon(icon)
  End Sub

  ''' <summary>
  ''' Starts dragging files (all in one folder) out of the window to Explorer or another application, as a copy. Call it when the
  ''' user starts a drag with the left mouse button down. It returns at once; the drag runs until the button is released.
  ''' False when the backend cannot do it (see <see cref="IFileDragSource"/>).
  ''' </summary>
  Public Function BeginFileDrag(files As IReadOnlyList(Of String)) As Boolean
    Dim src = TryCast(m_platform, IFileDragSource)
    Return src IsNot Nothing AndAlso src.BeginFileDrag(files)
  End Function

  ''' <summary>
  ''' Sets the shape of the mouse pointer while it is over the window (it stays until changed). A backend that cannot change the
  ''' pointer ignores the call.
  ''' </summary>
  Public Sub SetMouseCursor(cursor As MouseCursor)
    TryCast(m_platform, IMouseCursorControl)?.SetMouseCursor(cursor)
  End Sub

  Private ReadOnly Property HostWindowIcon As Sprite Implements IEngineHost.WindowIcon
    Get
      Return m_windowIcon
    End Get
  End Property

  Public Sub ToggleFullScreen()
    TryCast(m_platform, IWindowControl)?.ToggleFullScreen()
  End Sub

  Public Sub DecreasePixelSize()
    If m_pixelWidth > 1 AndAlso m_pixelHeight > 1 Then ChangePixelSize(-1)
  End Sub

  Public Sub IncreasePixelSize()
    'TODO: Possibly limit to a maximum?
    ChangePixelSize(1)
  End Sub

  Private Sub ChangePixelSize(delta As Integer)
    Dim control = TryCast(m_platform, IWindowControl)
    If control Is Nothing Then Return
    m_pixelWidth += delta
    m_pixelHeight += delta
    m_windowWidth = m_screenWidth * m_pixelWidth
    m_windowHeight = m_screenHeight * m_pixelHeight
    control.SetWindowClientSize(m_windowWidth, m_windowHeight)
  End Sub

  Private Sub InitializeCapsLockState()
    ' Get CapsLock lock state from the platform, when it can tell
    Dim isOn As Boolean
    Dim lockKeys = TryCast(m_platform, ILockKeys)
    If lockKeys IsNot Nothing AndAlso lockKeys.TryGetLockKeyState(LockKey.CapsLock, isOn) Then m_capsLockState = isOn

    ' Initialize the keyboard state arrays with CapsLock lock state
    m_keyNewState(Key.CAPS_LOCK) = m_capsLockState
    m_keyOldState(Key.CAPS_LOCK) = m_capsLockState
    m_keyboardState(Key.CAPS_LOCK).Held = m_capsLockState
  End Sub

  Private Sub SyncCapsLockState()

    Dim newCapsLockState As Boolean
    Dim lockKeys = TryCast(m_platform, ILockKeys)
    If lockKeys Is Nothing OrElse Not lockKeys.TryGetLockKeyState(LockKey.CapsLock, newCapsLockState) Then Return

    ' Update the CapsLock lock state if it changed
    If m_capsLockState <> newCapsLockState Then
      m_capsLockState = newCapsLockState
      ' Update the keyboard state arrays with new lock state
      m_keyNewState(Key.CAPS_LOCK) = m_capsLockState
      m_keyOldState(Key.CAPS_LOCK) = m_capsLockState
      m_keyboardState(Key.CAPS_LOCK).Held = m_capsLockState
      ' Reset pressed/released flags to avoid false events during sync
      m_keyboardState(Key.CAPS_LOCK).Pressed = False
      m_keyboardState(Key.CAPS_LOCK).Released = False
    End If

  End Sub

  Public Function CapsLock() As Boolean
    Return m_capsLockState
  End Function

  Public Function NumLock() As Boolean
    Dim isOn As Boolean
    Dim lockKeys = TryCast(m_platform, ILockKeys)
    Return lockKeys IsNot Nothing AndAlso lockKeys.TryGetLockKeyState(LockKey.NumLock, isOn) AndAlso isOn
  End Function

  Public Overloads Function Construct(screenW As Integer, screenH As Integer, Optional fullScreen As Boolean = False, Optional vsync As Boolean = False) As Boolean 'RCode
    Return Construct(screenW, screenH, 1, 1, fullScreen, vsync)
  End Function

  ''' <summary>
  ''' Sets the size of the screen (in engine pixels), of each pixel (in window pixels) and a few options. Two more are for 2.x programs:
  ''' <paramref name="cohesion"/> keeps every engine pixel the same whole number of window pixels across when the window is resized
  ''' (the picture is then smaller than the window, with a border, instead of stretched to fit); <paramref name="realWindow"/> makes the
  ''' screen exactly as big as the window, one pixel to one, and follows the window when it is resized (the pixel size you give is
  ''' taken as a way to say how big the window starts: a 240 by 135 screen of 4 by 4 pixels is a 960 by 540 screen).
  ''' </summary>
  Public Overloads Function Construct(screenW As Integer, screenH As Integer, pixelW As Integer, pixelH As Integer, Optional fullScreen As Boolean = False, Optional vsync As Boolean = False, Optional cohesion As Boolean = False, Optional realWindow As Boolean = False) As Boolean 'RCode

    m_cohesion = cohesion
    m_realWindow = realWindow
    m_screenWidth = screenW
    m_screenHeight = screenH
    m_pixelWidth = pixelW
    m_pixelHeight = pixelH
    m_fullScreen = fullScreen
    m_enableVSYNC = vsync

    m_pixelX = 2.0F / m_screenWidth
    m_pixelY = 2.0F / m_screenHeight

    If m_pixelWidth = 0 OrElse m_pixelHeight = 0 OrElse m_screenWidth = 0 OrElse m_screenHeight = 0 Then
      Return False 'RCode.FAIL
    End If

    ' Load the default font sheet
    Pge_ConstructFontSheet()

    ' Create a sprite that represents the primary drawing target
    m_defaultDrawTarget = New Sprite(m_screenWidth, m_screenHeight)
    ResetLayers()
    SetDrawTarget(Nothing)

    Return True 'RCode.OK

  End Function

  Public Sub SetScreenSize(w As Integer, h As Integer)
    ApplyScreenSize(w, h, True)
  End Sub

  ' clearDisplay: blank the window to black as well. A window that follows its size must not, or every step of a drag-resize shows a black frame.
  Private Sub ApplyScreenSize(w As Integer, h As Integer, clearDisplay As Boolean)

    m_defaultDrawTarget = Nothing '.Dispose()
    m_screenWidth = w
    m_screenHeight = h
    m_defaultDrawTarget = New Sprite(m_screenWidth, m_screenHeight)
    m_pixelX = 2.0F / m_screenWidth
    m_pixelY = 2.0F / m_screenHeight
    ResetLayers()
    SetDrawTarget(Nothing)

    If clearDisplay Then m_renderer?.ClearBuffer()

    Pge_UpdateViewport()

  End Sub

  ''' <summary>The backends to try, in order, and whether the choice was forced (a failure is then final).</summary>
  Private Function BackendCandidates() As List(Of Backend)

    Dim list As New List(Of Backend)
    If Backend IsNot Nothing Then
      list.Add(Backend)
    ElseIf BackendPreference IsNot Nothing AndAlso BackendPreference.Count > 0 Then
      list.AddRange(BackendPreference)
    Else
      Dim text = Environment.GetEnvironmentVariable("VBPGE_BACKEND")
      If Not String.IsNullOrWhiteSpace(text) Then
        For Each key In text.Split({","c, ";"c, " "c}, StringSplitOptions.RemoveEmptyEntries)
          Dim found = VbPixelGameEngine.Backend.Find(key)
          If found Is Nothing Then
            Console.WriteLine($"ERROR: VBPGE_BACKEND names '{key}', which is not a backend here. Available: {String.Join(", ", VbPixelGameEngine.Backend.Available.Select(Function(b) b.Key))}.")
            Return New List(Of Backend)
          End If
          If Not list.Contains(found) Then list.Add(found)
        Next
      Else
        list.AddRange(VbPixelGameEngine.Backend.Available)
        If list.Count = 0 AndAlso VbPixelGameEngine.Backend.Fallback IsNot Nothing Then list.Add(VbPixelGameEngine.Backend.Fallback)
      End If
    End If
    Return list

  End Function

  <DebuggerNonUserCode, DebuggerStepThrough>
  Public Function Start() As RCode

    Dim candidates = BackendCandidates()
    If candidates.Count = 0 Then Return RCode.Fail

    ' The first backend that can start runs the game; a failure before the game's own code runs goes on to the next
    For i = 0 To candidates.Count - 1
      m_deviceFailed = False
      m_activeBackend = candidates(i)
      Dim result = StartWith(candidates(i))
      If Not m_deviceFailed Then Return result
      Console.WriteLine($"{If(i < candidates.Count - 1, "NOTE", "ERROR")}: The backend '{candidates(i).Name}' could not start{If(i < candidates.Count - 1, $"; trying '{candidates(i + 1).Name}'.", ".")}")
    Next
    Return RCode.Fail

  End Function

  ' Engines running in this process: how many, and how many of them are on a backend that does not say it can run beside others
  Private Shared ReadOnly s_runLock As New Object
  Private Shared s_runningEngines As Integer
  Private Shared s_singleEngineBackends As Integer
  Private m_supportsMultipleEngines As Boolean
  Private m_registeredRunning As Boolean
  Private m_runningOwnedByCallback As Boolean

  ''' <summary>
  ''' True when the backend this engine runs on has said it can run beside other engines in the same process, so a program may open
  ''' more than one window, each a <see cref="PixelGameEngine"/> of its own. Known once <see cref="Start"/> has chosen a backend (from
  ''' <see cref="OnUserCreate"/> on); False before that. A backend that does not say is treated as one that cannot, and an engine
  ''' that is started while another runs, on such a backend, does not start.
  ''' </summary>
  Public Function SupportsMultipleEngines() As Boolean
    Return m_supportsMultipleEngines
  End Function

  Private Function TryRegisterRunning() As Boolean
    SyncLock s_runLock
      If s_runningEngines > 0 AndAlso (Not m_supportsMultipleEngines OrElse s_singleEngineBackends > 0) Then Return False
      s_runningEngines += 1
      If Not m_supportsMultipleEngines Then s_singleEngineBackends += 1
      m_registeredRunning = True
      Return True
    End SyncLock
  End Function

  Private Sub UnregisterRunning()
    SyncLock s_runLock
      If Not m_registeredRunning Then Return
      m_registeredRunning = False
      s_runningEngines -= 1
      If Not m_supportsMultipleEngines Then s_singleEngineBackends -= 1
    End SyncLock
  End Sub

  Private Function StartWith(chosen As Backend) As RCode

    ' Let the backend create its window
    m_platform = chosen.CreatePlatform()
    m_renderer = chosen.CreateRenderer()

    m_supportsMultipleEngines = False
    m_runningOwnedByCallback = False
    If Not m_platform.ApplicationStartUp(Me) Then m_deviceFailed = True : Return RCode.Fail

    ' One engine at a time, unless the backend has said that it can share the process
    If Not TryRegisterRunning() Then
      Console.WriteLine($"NOTE: The backend '{chosen.Name}' cannot run beside another engine in the same process.")
      m_deviceFailed = True
      m_platform.ApplicationCleanUp()
      Return RCode.Fail
    End If

    Try
      Return RunStarted()
    Finally
      If Not m_runningOwnedByCallback Then UnregisterRunning()
    End Try

  End Function

  Private Function RunStarted() As RCode

    If m_realWindow Then
      ' The screen is the window, a pixel to a pixel: what was asked for becomes the size of the window to begin with
      If m_initialWindowSize.x > 0 Then
        m_screenWidth = m_initialWindowSize.x \ m_pixelWidth
        m_screenHeight = m_initialWindowSize.y \ m_pixelHeight
      End If
      m_screenWidth *= m_pixelWidth
      m_screenHeight *= m_pixelHeight
      m_pixelWidth = 1
      m_pixelHeight = 1
      m_pixelX = 2.0F / m_screenWidth
      m_pixelY = 2.0F / m_screenHeight
      m_defaultDrawTarget = New Sprite(m_screenWidth, m_screenHeight)
      ResetLayers()
      SetDrawTarget(Nothing)
    End If

    Dim width = m_screenWidth * m_pixelWidth
    Dim height = m_screenHeight * m_pixelHeight
    If m_realWindow AndAlso m_initialWindowSize.x > 0 Then TryCast(m_platform, IInitialWindowPlacement)?.SetInitialClientPosition(m_initialWindowPos.x, m_initialWindowPos.y)
    If Not m_platform.CreateWindowPane(30, 30, width, height, m_fullScreen) Then
      m_deviceFailed = True
      m_platform.ApplicationCleanUp()
      Return RCode.Fail
    End If
    m_windowWidth = width
    m_windowHeight = height
    Pge_UpdateViewport()

    SetActive(True)
    Singleton.t_pge = Me
    Dim callbackDriver = TryCast(m_platform, IFrameCallbackDriver)
    Dim driver = TryCast(m_platform, IFrameDriver)
    If callbackDriver IsNot Nothing Then

      ' The platform cannot be blocked (a web browser): it calls back for each frame, so Start returns as soon as the first
      ' frame is scheduled, and the game is shut down from the callback when it finishes
      If EngineStartUp() Then
        m_runningOwnedByCallback = True
        callbackDriver.StartFrames(Me, Sub()
                                         EngineShutDown()
                                         m_platform.ApplicationCleanUp()
                                         UnregisterRunning()
                                       End Sub)
        Return RCode.Ok
      End If
      m_runningOwnedByCallback = False
      EngineShutDown()

    ElseIf driver IsNot Nothing Then

      ' The platform owns the loop (GLUT, or any system that needs the main thread): everything runs here
      If EngineStartUp() Then driver.RunFrames(Me)
      EngineShutDown()

    Else

      ' Start the thread
      Dim t As New Thread(AddressOf EngineThread)
      t.Start()

      ' Run the system's event loop (if the platform has one) until the window has closed
      m_platform.StartSystemEventLoop()

      ' Wait for the engine thread to exit
      t.Join()

    End If

    m_platform.ApplicationCleanUp()

    Return RCode.Ok

  End Function

  Public Sub SetDrawTarget(target As Sprite)
    If target IsNot Nothing Then
      m_drawTarget = target
    Else
      m_drawTarget = m_defaultDrawTarget
      m_targetLayer = 0
    End If
  End Sub

  Public ReadOnly Property GetDrawTarget() As Sprite
    Get
      Return m_drawTarget
    End Get
  End Property

  Public ReadOnly Property GetDrawTargetWidth() As Integer
    Get
      If m_drawTarget IsNot Nothing Then
        Return m_drawTarget.Width
      Else
        Return 0
      End If
    End Get
  End Property

  Public ReadOnly Property GetDrawTargetHeight() As Integer
    Get
      If m_drawTarget IsNot Nothing Then
        Return m_drawTarget.Height
      Else
        Return 0
      End If
    End Get
  End Property

  Public ReadOnly Property IsFocused() As Boolean
    Get
      Return m_hasInputFocus
    End Get
  End Property

  Public ReadOnly Property GetKey(k As Key) As HwButton
    Get
      Return m_keyboardState(k)
    End Get
  End Property

  Public ReadOnly Property GetMouse(b As Integer) As HwButton
    Get
      Return m_mouseState(b)
    End Get
  End Property

  Public ReadOnly Property GetMouseX() As Integer
    Get
      Return m_mousePos.x
    End Get
  End Property

  Public ReadOnly Property GetMouseY() As Integer
    Get
      Return m_mousePos.y
    End Get
  End Property

  ''' <summary>Where the mouse is, in engine pixels (as <see cref="GetMouseX"/> and <see cref="GetMouseY"/> together).</summary>
  Public ReadOnly Property GetMousePos() As Vi2d
    Get
      Return m_mousePos
    End Get
  End Property

  Public ReadOnly Property GetMouseWheel() As Integer
    Get
      Return m_mouseWheelDelta
    End Get
  End Property

  Public ReadOnly Property ScreenWidth As Integer
    Get
      Return m_screenWidth
    End Get
  End Property

  Public ReadOnly Property ScreenHeight As Integer
    Get
      Return m_screenHeight
    End Get
  End Property

  Public Function GetElapsedTime() As Single
    Return m_lastElapsed
  End Function

  Private m_lastFps As Integer
  Private m_windowMouseCache As Long

  ''' <summary>Where the mouse is in the window's client area, in screen pixels (not engine pixels, and not clamped to the picture).</summary>
  Public Function GetWindowMouse() As Vi2d
    Dim packed = Volatile.Read(m_windowMouseCache)
    Return New Vi2d(PackedX(packed), PackedY(packed))
  End Function

  ''' <summary>
  ''' Where the window's client area is on the screen. Needs a platform that knows (<see cref="IWindowPlacement"/>, as Windows
  ''' does); otherwise it is (0, 0).
  ''' </summary>
  Private m_initialWindowPos As Vi2d
  Private m_initialWindowSize As Vi2d

  ''' <summary>
  ''' Asks for the window to be made with its client area at this place and size, so it never shows anywhere else first. Call it after the constructor and before
  ''' <see cref="Start"/>. In a real window (Construct with realWindow) the size replaces the one given to Construct; the place needs a
  ''' platform that takes it (<see cref="IInitialWindowPlacement"/>, as Windows does) and is otherwise ignored.
  ''' </summary>
  Public Sub SetInitialWindowPlacement(pos As Vi2d, size As Vi2d)
    m_initialWindowPos = pos
    m_initialWindowSize = size
  End Sub

  ''' <summary>
  ''' The area of the whole desktop (all monitors together) as X, Y, Width, Height in screen coordinates; for a platform that does not say, the
  ''' monitor the window is on, at the origin. Use it to keep a window that is moved or grown on the screen.
  ''' </summary>
  Public Function GetVirtualScreen() As (X As Integer, Y As Integer, Width As Integer, Height As Integer)
    Dim virtual = TryCast(m_platform, IVirtualScreen)
    If virtual IsNot Nothing Then Return virtual.GetVirtualScreen()
    Dim control = TryCast(m_platform, IWindowControl)
    If control Is Nothing Then Return (0, 0, 0, 0)
    Dim size = control.GetMonitorSize()
    Return (0, 0, size.Width, size.Height)
  End Function

  Public Function GetWindowPos() As Vi2d
    Dim placement = TryCast(m_platform, IWindowPlacement)
    If placement Is Nothing Then Return New Vi2d(0, 0)
    Dim pos = placement.GetWindowPosition()
    Return New Vi2d(pos.X, pos.Y)
  End Function

  ''' <summary>
  ''' Puts the window's client area at <paramref name="pos"/> on the screen, <paramref name="size"/> big. Returns Fail
  ''' when the platform cannot (it needs <see cref="IWindowPlacement"/>: Windows has it, X11 does not yet).
  ''' </summary>
  Public Function SetWindowSize(pos As Vi2d, size As Vi2d) As RCode
    Dim placement = TryCast(m_platform, IWindowPlacement)
    Return If(placement IsNot Nothing AndAlso placement.SetWindowPlacement(pos.x, pos.y, size.x, size.y), RCode.Ok, RCode.Fail)
  End Function

  ''' <summary>Shows or hides the window's frame (border, title bar and buttons) while the picture stays where it is. Returns Fail when the platform cannot (see <see cref="SetWindowSize"/>).</summary>
  Public Function ShowWindowFrame(Optional show As Boolean = True) As RCode
    Dim placement = TryCast(m_platform, IWindowPlacement)
    Return If(placement IsNot Nothing AndAlso placement.ShowWindowFrame(show), RCode.Ok, RCode.Fail)
  End Function

  ''' <summary>How many frames were drawn during the last whole second (0 until the first second has passed).</summary>
  Public Function GetFPS() As Integer
    Return m_lastFps
  End Function

  ''' <summary>The size of each engine pixel as given to Construct, in screen pixels.</summary>
  Public Function GetPixelSize() As Vi2d
    Return New Vi2d(m_pixelWidth, m_pixelHeight)
  End Function

  ''' <summary>The size one engine pixel really has on the display now, which differs from <see cref="GetPixelSize"/> when the window was resized or is full screen.</summary>
  Public Function GetScreenPixelSize() As Vi2d
    If m_screenWidth <= 0 OrElse m_screenHeight <= 0 Then Return New Vi2d(m_pixelWidth, m_pixelHeight)
    Return New Vi2d(m_viewW \ m_screenWidth, m_viewH \ m_screenHeight)
  End Function

  ''' <summary>The size of the window's client area, in screen pixels.</summary>
  Public Function GetWindowSize() As Vi2d
    Return New Vi2d(m_windowWidth, m_windowHeight)
  End Function

  ''' <summary>The font text is drawn in by <see cref="DrawString(Vi2d, String)"/>, <see cref="DrawStringProp(Vi2d, String)"/> and the decal text calls. It starts as the engine's own 8x8 font; <c>PgeFont.Cga()</c>, <c>PgeFont.Ega()</c> and <c>PgeFont.Vga()</c> make the DOS fonts.</summary>
  Public Property Font As PgeFont
    Get
      Return m_font
    End Get
    Set(value As PgeFont)
      If value Is Nothing Then Throw New ArgumentNullException(NameOf(value))
      m_font = value
    End Set
  End Property

  ''' <summary>How many characters of the current font's width fit across the screen.</summary>
  Public ReadOnly Property TextColumns As Integer
    Get
      Return m_screenWidth \ m_font.CellWidth
    End Get
  End Property

  ''' <summary>How many lines of the current font fit down the screen.</summary>
  Public ReadOnly Property TextRows As Integer
    Get
      Return m_screenHeight \ m_font.LineHeight
    End Get
  End Property

  ''' <summary>The sprite that holds the current font's glyphs (the built in font: 128 by 48, white on black: a character's pixels are the ones with a red value above 0). Change it and the text changes with it.</summary>
  Public Function GetFontSprite() As Sprite
    Return m_font.Atlas
  End Function

  ''' <summary>
  ''' Cuts a line to the draw target (Cohen-Sutherland). Returns False when none of it is inside; otherwise the points are moved
  ''' to where the line enters and leaves.
  ''' </summary>
  Public Function ClipLineToDrawTarget(ByRef p1 As Vi2d, ByRef p2 As Vi2d) As Boolean

    If m_drawTarget Is Nothing Then Return False
    Dim width = m_drawTarget.Width, height = m_drawTarget.Height
    Const SegLeft = 1, SegRight = 2, SegBottom = 4, SegTop = 8
    Dim segment = Function(x As Integer, y As Integer) As Integer
                    Dim s = 0
                    If x < 0 Then s = s Or SegLeft Else If x > width Then s = s Or SegRight
                    If y < 0 Then s = s Or SegBottom Else If y > height Then s = s Or SegTop
                    Return s
                  End Function

    Dim x1 = p1.x, y1 = p1.y, x2 = p2.x, y2 = p2.y
    Dim s1 = segment(x1, y1), s2 = segment(x2, y2)

    For attempt = 0 To 8
      If (s1 Or s2) = 0 Then
        p1 = New Vi2d(x1, y1)
        p2 = New Vi2d(x2, y2)
        Return True
      End If
      If (s1 And s2) <> 0 Then Return False
      Dim s3 = If(s2 > s1, s2, s1)
      Dim nx, ny As Integer
      If (s3 And SegTop) <> 0 Then
        nx = CInt(x1 + CLng(x2 - x1) * (height - y1) \ (y2 - y1)) : ny = height
      ElseIf (s3 And SegBottom) <> 0 Then
        nx = CInt(x1 + CLng(x2 - x1) * (0 - y1) \ (y2 - y1)) : ny = 0
      ElseIf (s3 And SegRight) <> 0 Then
        nx = width : ny = CInt(y1 + CLng(y2 - y1) * (width - x1) \ (x2 - x1))
      Else
        nx = 0 : ny = CInt(y1 + CLng(y2 - y1) * (0 - x1) \ (x2 - x1))
      End If
      If s3 = s1 Then
        x1 = nx : y1 = ny : s1 = segment(x1, y1)
      Else
        x2 = nx : y2 = ny : s2 = segment(x2, y2)
      End If
    Next
    Return False

  End Function

  Private ReadOnly m_keyPressCache As New List(Of Key)
  Private ReadOnly m_pendingPresses As New List(Of Key)

  ''' <summary>The keys that were pressed since the last frame, in the order they came (a held key shows up again each time it repeats, after those). A key tapped and released within one frame is there too.</summary>
  Public Function GetKeyPressCache() As IReadOnlyList(Of Key)
    Return m_keyPressCache
  End Function

  ''' <summary>True for the frame a key is pressed and again each time it repeats while held (after about 0.275 seconds, then every 0.075). Use it for things that should keep stepping while a key is held, such as moving through a list; <c>GetKey(k).Pressed</c> is true once only.</summary>
  Public Function KeyRepeated(k As Key) As Boolean
    Return m_keyPressCache.Contains(k)
  End Function

  ''' <summary>
  ''' The text a key types: with <paramref name="shift"/>, or else <paramref name="ctrl"/>, or else <paramref name="alt"/> held (as in
  ''' olcPixelGameEngine 2.x, where the letters keep their plain form with ctrl or alt). An empty string for a key with no text. Text entry's
  ''' editing keys give a name instead: "_L", "_R", "_U", "_D" (the arrows), "_X" (delete), vbBack and vbLf.
  ''' </summary>
  Public Function GetKeySymbol(key As Key, Optional shift As Boolean = False, Optional ctrl As Boolean = False, Optional alt As Boolean = False) As String
    Dim symbols As String() = Nothing
    If Not m_KeyboardMap.TryGetValue(key, symbols) Then Return ""
    If shift Then Return symbols(1)
    If ctrl Then Return symbols(2)
    If alt Then Return symbols(3)
    Return symbols(0)
  End Function

  Protected Function GetPixel(x As Double, y As Double) As Pixel
    Return GetPixel(CInt(Fix(x)), CInt(Fix(y)))
  End Function

  Protected Function GetPixel(x As Integer, y As Integer) As Pixel
    Return m_drawTarget.GetPixel(x, y)
  End Function

  Public Function Draw(pos As Vi2d) As Boolean
    Return Draw(pos.x, pos.y, Presets.White)
  End Function

  Public Function Draw(pos As Vi2d, p As Pixel) As Boolean
    Return Draw(pos.x, pos.y, p)
  End Function

  Protected Overridable Function Draw(x As Double, y As Double) As Boolean
    Return Draw(x, y, Presets.White)
  End Function

  Protected Overridable Function Draw(x As Integer, y As Integer) As Boolean
    Return Draw(x, y, Presets.White)
  End Function

  Public Function Draw(x As Double, y As Double, p As Pixel) As Boolean
    ' a position that is not a number or far outside the screen draws nothing (instead of overflowing)
    If Not (Math.Abs(x) < 1000000000.0 AndAlso Math.Abs(y) < 1000000000.0) Then Return False
    Return Draw(CInt(Fix(x)), CInt(Fix(y)), p)
  End Function

  Public Function Draw(x As Integer, y As Integer, p As Pixel) As Boolean

    If m_drawTarget Is Nothing Then
      Return False
    End If

    If m_pixelMode = Pixel.Mode.Normal Then
      Return m_drawTarget.SetPixel(x, y, p)
    End If

    If m_pixelMode = Pixel.Mode.Mask Then
      If p.A = 255 Then
        Return m_drawTarget.SetPixel(x, y, p)
      End If
    End If

    If m_pixelMode = Pixel.Mode.Alpha Then
      Dim d = m_drawTarget.GetPixel(x, y)
      Dim a = (p.A / 255.0F) * m_blendFactor
      Dim c = 1.0F - a
      Dim r = a * p.R + c * d.R
      Dim g = a * p.G + c * d.G
      Dim b = a * p.B + c * d.B
      Return m_drawTarget.SetPixel(x, y, New Pixel(CByte(Fix(r)), CByte(Fix(g)), CByte(Fix(b))))
    End If

    If m_pixelMode = Pixel.Mode.Custom Then
      Return m_drawTarget.SetPixel(x, y, funcPixelMode(x, y, p, m_drawTarget.GetPixel(x, y)))
    End If

    Return False

  End Function

  Public Sub SetSubPixelOffset(ox As Single, oy As Single)
    m_subPixelOffsetX = ox * m_pixelX
    m_subPixelOffsetY = oy * m_pixelY
  End Sub

  Public Sub DrawLine(pos1 As Vi2d, pos2 As Vi2d)
    DrawLine(pos1.x, pos1.y, pos2.x, pos2.y, Presets.White, &HFFFFFFFFUI)
  End Sub

  Public Sub DrawLine(pos1 As Vi2d, pos2 As Vi2d, p As Pixel, Optional pattern As UInteger = &HFFFFFFFFUI)
    DrawLine(pos1.x, pos1.y, pos2.x, pos2.y, p, pattern)
  End Sub

  Friend Sub DrawLine(pos1 As Vf2d, pos2 As Vi2d, p As Pixel, Optional pattern As UInteger = &HFFFFFFFFUI)
    DrawLine(pos1.x, pos1.y, pos2.x, pos2.y, p, pattern)
  End Sub

  Public Sub DrawLine(x1 As Double, y1 As Double, x2 As Double, y2 As Double)
    DrawLine(x1, y1, x2, y2, Presets.White, &HFFFFFFFFUI)
  End Sub

  Public Sub DrawLine(x1 As Integer, y1 As Integer, x2 As Integer, y2 As Integer)
    DrawLine(x1, y1, x2, y2, Presets.White, &HFFFFFFFFUI)
  End Sub

  Public Sub DrawLine(x1 As Double, y1 As Double, x2 As Double, y2 As Double, p As Pixel, Optional pattern As UInteger = &HFFFFFFFFUI)
    DrawLine(CInt(Fix(x1)), CInt(Fix(y1)), CInt(Fix(x2)), CInt(Fix(y2)), p, pattern)
  End Sub

  Public Sub DrawLine(x1 As Integer, y1 As Integer, x2 As Integer, y2 As Integer, p As Pixel, Optional pattern As UInteger = &HFFFFFFFFUI)

    Dim dx = x2 - x1
    Dim dy = y2 - y1

    Dim rol = New Func(Of Boolean)(Function()
                                     pattern = (pattern << 1) Or (pattern >> 31)
                                     Return CInt(pattern And 1) <> 0
                                   End Function)

    ' As in 2.x, the line is first cut to the draw target (the steps below then run on the cut ends)
    Dim c1 = New Vi2d(x1, y1)
    Dim c2 = New Vi2d(x2, y2)
    If Not ClipLineToDrawTarget(c1, c2) Then Return
    x1 = c1.x : y1 = c1.y
    x2 = c2.x : y2 = c2.y

    ' straight line idea by gurkanctn
    If dx = 0 Then ' Line is vertical
      If y2 < y1 Then Swap(y1, y2)
      For y = y1 To y2
        If rol() Then Draw(x1, y, p)
      Next
      Return
    End If

    If dy = 0 Then ' Line is horizontal
      If x2 < x1 Then Swap(x1, x2)
      For x = x1 To x2
        If rol() Then Draw(x, y1, p)
      Next
      Return
    End If

    ' Line is Funk-aye
    Dim dx1 = Math.Abs(dx) : Dim dy1 = Math.Abs(dy)
    Dim px = 2 * dy1 - dx1 : Dim py = 2 * dx1 - dy1

    If dy1 <= dx1 Then

      Dim x, y As Integer
      Dim xe As Integer

      If dx >= 0 Then
        x = x1 : y = y1 : xe = x2
      Else
        x = x2 : y = y2 : xe = x1
      End If
      If rol() Then Draw(x, y, p)

      While x < xe
        x += 1
        If px < 0 Then
          px += 2 * dy1
        Else
          If (dx < 0 AndAlso dy < 0) OrElse (dx > 0 AndAlso dy > 0) Then
            y += 1
          Else
            y -= 1
          End If
          px += 2 * (dy1 - dx1)
        End If
        If rol() Then Draw(x, y, p)
      End While

    Else

      Dim x, y As Integer
      Dim ye As Integer

      If dy >= 0 Then
        x = x1 : y = y1 : ye = y2
      Else
        x = x2 : y = y2 : ye = y1
      End If
      If rol() Then Draw(x, y, p)

      While y < ye
        y += 1
        If py <= 0 Then
          py += 2 * dx1
        Else
          If (dx < 0 AndAlso dy < 0) OrElse (dx > 0 AndAlso dy > 0) Then
            x += 1
          Else
            x -= 1
          End If
          py += 2 * (dx1 - dy1)
        End If
        If rol() Then Draw(x, y, p)
      End While

    End If

  End Sub

  Public Sub DrawCircle(pos As Vi2d, radius As Integer)
    DrawCircle(pos.x, pos.y, radius, Presets.White, &HFF)
  End Sub

  Public Sub DrawCircle(pos As Vi2d, radius As Integer, p As Pixel, Optional mask As Byte = &HFF)
    DrawCircle(pos.x, pos.y, radius, p, mask)
  End Sub

  Public Sub DrawCircle(pos As Vf2d, radius As Integer, p As Pixel, Optional mask As Byte = &HFF)
    DrawCircle(pos.x, pos.y, radius, p, mask)
  End Sub

  Public Sub DrawCircle(pos As Vf2d, radius As Single, p As Pixel, Optional mask As Byte = &HFF)
    DrawCircle(pos.x, pos.y, radius, p, mask)
  End Sub

  Public Sub DrawCircle(x As Double, y As Double, radius As Double)
    DrawCircle(x, y, radius, Presets.White, &HFF)
  End Sub

  Public Sub DrawCircle(x As Integer, y As Integer, radius As Integer)
    DrawCircle(x, y, radius, Presets.White, &HFF)
  End Sub

  Public Sub DrawCircle(x As Double, y As Double, radius As Double, p As Pixel, Optional mask As Byte = &HFF)
    DrawCircle(CInt(Fix(x)), CInt(Fix(y)), CInt(Fix(radius)), p, mask)
  End Sub

  Public Sub DrawCircle(x As Integer, y As Integer, radius As Integer, p As Pixel, Optional mask As Byte = &HFF)

    ' As in 2.x: nothing if it is wholly off the draw target, a single pixel for a radius of 0, and no point drawn twice
    If radius < 0 OrElse x < -radius OrElse y < -radius OrElse x - GetDrawTargetWidth > radius OrElse y - GetDrawTargetHeight > radius Then Return

    If radius = 0 Then
      Draw(x, y, p)
      Return
    End If

    Dim x0 = 0
    Dim y0 = radius
    Dim d = 3 - 2 * radius

    While y0 >= x0 ' only formulate 1/8 of circle
      ' The even octants
      If (mask And &H1) <> 0 Then Draw(x + x0, y - y0, p)
      If (mask And &H4) <> 0 Then Draw(x + y0, y + x0, p)
      If (mask And &H10) <> 0 Then Draw(x - x0, y + y0, p)
      If (mask And &H40) <> 0 Then Draw(x - y0, y - x0, p)
      ' The odd ones, except where they would land on a point already drawn
      If x0 <> 0 AndAlso x0 <> y0 Then
        If (mask And &H2) <> 0 Then Draw(x + y0, y - x0, p)
        If (mask And &H8) <> 0 Then Draw(x + x0, y + y0, p)
        If (mask And &H20) <> 0 Then Draw(x - y0, y + x0, p)
        If (mask And &H80) <> 0 Then Draw(x - x0, y - y0, p)
      End If
      If d < 0 Then
        d += 4 * x0 + 6 : x0 += 1
      Else
        d += 4 * (x0 - y0) + 10 : x0 += 1 : y0 -= 1
      End If
    End While

  End Sub

  Public Sub FloodFill(x As Integer, y As Integer, c As Pixel)

    If x < 0 Then x = 0
    If x > ScreenWidth - 1 Then x = ScreenWidth - 1
    If y < 0 Then y = 0
    If y > ScreenHeight - 1 Then y = ScreenHeight - 1

    Dim p = New Vi2d(x, y)
    Dim stk As New Stack()
    stk.Push(p)
    Dim replacementColor = GetPixel(p.x, p.y)
    Do While stk.Count <> 0
      p = CType(stk.Pop(), Vi2d)
      Dim testColor = GetPixel(p.x, p.y)
      If testColor = replacementColor Then
        Draw(p.x, p.y, c)
        If p.x - 1 > -1 Then stk.Push(New Vi2d(p.x - 1, p.y))
        If p.x + 1 < ScreenWidth Then stk.Push(New Vi2d(p.x + 1, p.y))
        If p.y - 1 > -1 Then stk.Push(New Vi2d(p.x, p.y - 1))
        If p.y + 1 < ScreenHeight Then stk.Push(New Vi2d(p.x, p.y + 1))
      End If
    Loop
  End Sub

  Public Sub FillCircle(pos As Vi2d, radius As Integer)
    FillCircle(pos.x, pos.y, radius, Presets.White)
  End Sub

  Public Sub FillCircle(pos As Vi2d, radius As Integer, p As Pixel)
    FillCircle(pos.x, pos.y, radius, p)
  End Sub

  Friend Sub FillCircle(pos As Vf2d, radius As Integer, p As Pixel)
    FillCircle(pos.x, pos.y, radius, p)
  End Sub

  Public Sub FillCircle(x As Double, y As Double, radius As Double)
    FillCircle(x, y, radius, Presets.White)
  End Sub

  Public Sub FillCircle(x As Integer, y As Integer, radius As Integer)
    FillCircle(x, y, radius, Presets.White)
  End Sub

  Public Sub FillCircle(x As Double, y As Double, radius As Double, p As Pixel)
    FillCircle(CInt(Fix(x)), CInt(Fix(y)), CInt(Fix(radius)), p)
  End Sub

  Public Sub FillCircle(x As Integer, y As Integer, radius As Integer, p As Pixel)

    ' As in 2.x: nothing if wholly off the draw target, one pixel for a radius of 0, and no row drawn twice
    If radius < 0 OrElse x < -radius OrElse y < -radius OrElse x - GetDrawTargetWidth > radius OrElse y - GetDrawTargetHeight > radius Then Return

    If radius = 0 Then
      Draw(x, y, p)
      Return
    End If

    Dim x0 = 0
    Dim y0 = radius
    Dim d = 3 - 2 * radius

    Dim drawLine = Sub(sx As Integer, ex As Integer, ny As Integer)
                     For i = sx To ex
                       Draw(i, ny, p)
                     Next
                   End Sub

    While y0 >= x0
      drawLine(x - y0, x + y0, y - x0)
      If x0 > 0 Then drawLine(x - y0, x + y0, y + x0)
      If d < 0 Then
        d += 4 * x0 + 6 : x0 += 1
      Else
        If x0 <> y0 Then
          drawLine(x - x0, x + x0, y - y0)
          drawLine(x - x0, x + x0, y + y0)
        End If
        d += 4 * (x0 - y0) + 10 : x0 += 1 : y0 -= 1
      End If
    End While

  End Sub
  Public Sub DrawRect(pos As Vi2d, size As Vi2d)
    DrawRect(pos.x, pos.y, size.x, size.y, Presets.White)
  End Sub

  Public Sub DrawRect(pos As Vi2d, size As Vi2d, p As Pixel)
    DrawRect(pos.x, pos.y, size.x, size.y, p)
  End Sub

  Public Sub DrawRect(x As Double, y As Double, w As Double, h As Double)
    DrawRect(x, y, w, h, Presets.White)
  End Sub

  Public Sub DrawRect(x As Integer, y As Integer, w As Integer, h As Integer)
    DrawRect(x, y, w, h, Presets.White)
  End Sub

  Public Sub DrawRect(x As Double, y As Double, w As Double, h As Double, p As Pixel)
    DrawRect(CInt(Fix(x)), CInt(Fix(y)), CInt(Fix(w)), CInt(Fix(h)), p)
  End Sub

  Public Sub DrawRect(pos As Vf2d, size As Vf2d, p As Pixel)
    DrawRect(CInt(Fix(pos.x)), CInt(Fix(pos.y)), CInt(Fix(size.x)), CInt(Fix(size.y)), p)
  End Sub

  Public Sub DrawRect(x As Integer, y As Integer, w As Integer, h As Integer, p As Pixel)
    DrawLine(x, y, x + w, y, p)
    DrawLine(x + w, y, x + w, y + h, p)
    DrawLine(x + w, y + h, x, y + h, p)
    DrawLine(x, y + h, x, y, p)
  End Sub

  Protected Shared Function QBColor(index As Double) As Pixel
    Return QBColor(CInt(index))
  End Function

  Protected Shared Function QBColor(index As Integer) As Pixel
    Select Case index Mod 16
      Case 0 : Return Presets.Black
      Case 1 : Return Presets.DarkBlue
      Case 2 : Return Presets.DarkGreen
      Case 3 : Return Presets.DarkCyan
      Case 4 : Return Presets.DarkRed
      Case 5 : Return Presets.DarkMagenta
      Case 6 : Return Presets.Brown
      Case 7 : Return Presets.DarkGrey
      Case 8 : Return Presets.Grey
      Case 9 : Return Presets.Blue
      Case 10 : Return Presets.Green
      Case 11 : Return Presets.Cyan
      Case 12 : Return Presets.Red
      Case 13 : Return Presets.Magenta
      Case 14 : Return Presets.Yellow
      Case 15 : Return Presets.White
      Case Else
        Return Presets.Black
    End Select
  End Function

  Public Sub Clear()
    Clear(Presets.Black)
  End Sub

  Public Sub Clear(p As Pixel)
    Dim pixels = GetDrawTargetWidth() * GetDrawTargetHeight()
    Dim m() = GetDrawTarget().GetData()
    Array.Fill(m, p, 0, pixels)
  End Sub

  Public Sub FillRect(pos As Vi2d, size As Vi2d)
    FillRect(pos.x, pos.y, size.x, size.y, Presets.White)
  End Sub

  Public Sub FillRect(pos As Vi2d, size As Vi2d, p As Pixel)
    FillRect(pos.x, pos.y, size.x, size.y, p)
  End Sub

  Public Sub FillRect(x As Double, y As Double, w As Double, h As Double)
    FillRect(x, y, w, h, Presets.White)
  End Sub

  Public Sub FillRect(x As Integer, y As Integer, w As Integer, h As Integer)
    FillRect(x, y, w, h, Presets.White)
  End Sub

  Public Sub FillRect(pos As Vf2d, size As Vf2d, p As Pixel)
    FillRect(CInt(Fix(pos.x)), CInt(Fix(pos.y)), CInt(Fix(size.x)), CInt(Fix(size.y)), p)
  End Sub

  Public Sub FillRect(x As Double, y As Double, w As Double, h As Double, p As Pixel)
    FillRect(CInt(Fix(x)), CInt(Fix(y)), CInt(Fix(w)), CInt(Fix(h)), p)
  End Sub

  Public Sub FillRect(x As Integer, y As Integer, w As Integer, h As Integer, p As Pixel)

    Dim x2 = x + w
    Dim y2 = y + h

    If x < 0 Then x = 0
    If x >= GetDrawTargetWidth() Then x = GetDrawTargetWidth()
    If y < 0 Then y = 0
    If y >= GetDrawTargetHeight() Then y = GetDrawTargetHeight()

    If x2 < 0 Then x2 = 0
    If x2 >= GetDrawTargetWidth() Then x2 = GetDrawTargetWidth()
    If y2 < 0 Then y2 = 0
    If y2 >= GetDrawTargetHeight() Then y2 = GetDrawTargetHeight()

    For i = x To x2 - 1
      For j = y To y2 - 1
        Draw(i, j, p)
      Next
    Next

  End Sub

  Public Sub DrawTriangle(pos1 As Vi2d, pos2 As Vi2d, pos3 As Vi2d)
    DrawTriangle(pos1.x, pos1.y, pos2.x, pos2.y, pos3.x, pos3.y, Presets.White)
  End Sub

  Public Sub DrawTriangle(pos1 As Vi2d, pos2 As Vi2d, pos3 As Vi2d, p As Pixel)
    DrawTriangle(pos1.x, pos1.y, pos2.x, pos2.y, pos3.x, pos3.y, p)
  End Sub

  Public Sub DrawTriangle(x1 As Double, y1 As Double, x2 As Double, y2 As Double, x3 As Double, y3 As Double)
    DrawTriangle(x1, y1, x2, y2, x3, y3, Presets.White)
  End Sub

  Public Sub DrawTriangle(x1 As Integer, y1 As Integer, x2 As Integer, y2 As Integer, x3 As Integer, y3 As Integer)
    DrawTriangle(x1, y1, x2, y2, x3, y3, Presets.White)
  End Sub

  Public Sub DrawTriangle(x1 As Double, y1 As Double, x2 As Double, y2 As Double, x3 As Double, y3 As Double, p As Pixel)
    DrawTriangle(CInt(Fix(x1)), CInt(Fix(y1)), CInt(Fix(x2)), CInt(Fix(y2)), CInt(Fix(x3)), CInt(Fix(y3)), p)
  End Sub

  Public Sub DrawTriangle(x1 As Integer, y1 As Integer, x2 As Integer, y2 As Integer, x3 As Integer, y3 As Integer, p As Pixel)
    DrawLine(x1, y1, x2, y2, p)
    DrawLine(x2, y2, x3, y3, p)
    DrawLine(x3, y3, x1, y1, p)
  End Sub

  Public Sub FillTriangle(pos1 As Vi2d, pos2 As Vi2d, pos3 As Vi2d)
    FillTriangle(pos1.x, pos1.y, pos2.x, pos2.y, pos3.x, pos3.y, Presets.White)
  End Sub

  Public Sub FillTriangle(pos1 As Vi2d, pos2 As Vi2d, pos3 As Vi2d, p As Pixel)
    FillTriangle(pos1.x, pos1.y, pos2.x, pos2.y, pos3.x, pos3.y, p)
  End Sub

  Public Sub FillTriangle(x1 As Double, y1 As Double, x2 As Double, y2 As Double, x3 As Double, y3 As Double)
    FillTriangle(x1, y1, x2, y2, x3, y3, Presets.White)
  End Sub

  Public Sub FillTriangle(x1 As Integer, y1 As Integer, x2 As Integer, y2 As Integer, x3 As Integer, y3 As Integer)
    FillTriangle(x1, y1, x2, y2, x3, y3, Presets.White)
  End Sub

  Public Sub FillTriangle(x1 As Double, y1 As Double, x2 As Double, y2 As Double, x3 As Double, y3 As Double, p As Pixel)
    FillTriangle(CInt(Fix(x1)), CInt(Fix(y1)), CInt(Fix(x2)), CInt(Fix(y2)), CInt(Fix(x3)), CInt(Fix(y3)), p)
  End Sub

  Public Sub FillTriangle(x1 As Integer, y1 As Integer, x2 As Integer, y2 As Integer, x3 As Integer, y3 As Integer, p As Pixel)

    Dim drawline = Sub(sx As Integer, ex As Integer, ny As Integer)
                     For i = sx To ex
                       Draw(i, ny, p)
                     Next
                   End Sub

    Dim t1x, t2x, y, minx, maxx, t1xp, t2xp As Integer
    Dim changed1, changed2 As Boolean
    Dim signx1, signx2, dx1, dy1, dx2, dy2 As Integer
    Dim e1, e2 As Integer
    ' Sort vertices
    If y1 > y2 Then Swap(y1, y2) : Swap(x1, x2)
    If y1 > y3 Then Swap(y1, y3) : Swap(x1, x3)
    If y2 > y3 Then Swap(y2, y3) : Swap(x2, x3)

    t1x = x1 : t2x = x1 : y = y1 ' Starting points
    dx1 = x2 - x1
    If dx1 < 0 Then
      dx1 = -dx1
      signx1 = -1
    Else
      signx1 = 1
    End If
    dy1 = y2 - y1

    dx2 = x3 - x1
    If dx2 < 0 Then
      dx2 = -dx2
      signx2 = -1
    Else
      signx2 = 1
    End If
    dy2 = y3 - y1

    If dy1 > dx1 Then ' swap values
      Swap(dx1, dy1) : changed1 = True
    End If
    If dy2 > dx2 Then ' swap values
      Swap(dy2, dx2) : changed2 = True
    End If

    e2 = dx2 >> 1
    ' Flat top, just process the second half
    If y1 = y2 Then GoTo nextx
    e1 = dx1 >> 1

    For i = 0 To dx1 - 1
      t1xp = 0 : t2xp = 0

      If t1x < t2x Then
        minx = t1x : maxx = t2x
      Else
        minx = t2x : maxx = t1x
      End If

      ' process first line until y value is about to change
      While i < dx1
        'i += 1
        e1 += dy1
        While e1 >= dx1
          e1 -= dx1
          If changed1 Then
            t1xp = signx1
          Else
            GoTo next1
          End If
        End While
        If changed1 Then Exit While
        t1x += signx1
      End While
      ' Move line
next1:
      ' Process second line until y value is about to change
      While True
        e2 += dy2
        While e2 >= dx2
          e2 -= dx2
          If changed2 Then
            t2xp = signx2 ' t2x += signx2
          Else
            GoTo next2
          End If
        End While
        If changed2 Then Exit While
        t2x += signx2
      End While
next2:
      If minx > t1x Then minx = t1x
      If minx > t2x Then minx = t2x
      If maxx < t1x Then maxx = t1x
      If maxx < t2x Then maxx = t2x
      drawline(minx, maxx, y)    ' Draw line from min to max points found on the y
      ' Now increase y
      If Not changed1 Then t1x += signx1
      t1x += t1xp
      If Not changed2 Then t2x += signx2
      t2x += t2xp
      y += 1
      If y = y2 Then Exit For
    Next
nextx:
    ' Second half
    dx1 = x3 - x2
    If dx1 < 0 Then
      dx1 = -dx1 : signx1 = -1
    Else
      signx1 = 1
    End If
    dy1 = y3 - y2 : t1x = x2

    If dy1 > dx1 Then ' swap values
      Swap(dy1, dx1) : changed1 = True
    Else
      changed1 = False
    End If

    e1 = dx1 >> 1

    For i = 0 To dx1
      t1xp = 0
      t2xp = 0
      If t1x < t2x Then
        minx = t1x : maxx = t2x
      Else
        minx = t2x : maxx = t1x
      End If
      ' process first line until y value is about to change
      While i < dx1
        e1 += dy1
        While e1 >= dx1
          e1 -= dx1
          If changed1 Then t1xp = signx1 : Exit While ' t1x += signx1
          GoTo next3
        End While
        If changed1 Then Exit While
        t1x += signx1
        If i < dx1 Then i += 1
      End While
next3:
      ' process second line until y value is about to change
      While t2x <> x3
        e2 += dy2
        While e2 >= dx2
          e2 -= dx2
          If changed2 Then
            t2xp = signx2
          Else
            GoTo next4
          End If
        End While
        If changed2 Then Exit While
        t2x += signx2
      End While
next4:

      If minx > t1x Then minx = t1x
      If minx > t2x Then minx = t2x
      If maxx < t1x Then maxx = t1x
      If maxx < t2x Then maxx = t2x
      drawline(minx, maxx, y)
      If Not changed1 Then t1x += signx1
      t1x += t1xp
      If Not changed2 Then t2x += signx2
      t2x += t2xp
      y += 1
      If y > y3 Then Return

    Next

  End Sub

  Public Sub DrawSprite(pos As Vi2d, sprite As Sprite, Optional scale As Integer = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)
    DrawSprite(pos.x, pos.y, sprite, scale, flip)
  End Sub

  Friend Sub DrawSprite(pos As Vf2d, sprite As Sprite, Optional scale As Integer = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)
    DrawSprite(pos.x, pos.y, sprite, scale, flip)
  End Sub

  Public Sub DrawSprite(x As Double, y As Double, sprite As Sprite, Optional scale As Integer = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)
    DrawSprite(CInt(Fix(x)), CInt(Fix(y)), sprite, scale, flip)
  End Sub

  ''' <summary>Draws a sprite, <paramref name="scale"/> times bigger, and mirrored when <paramref name="flip"/> says so.</summary>
  Public Sub DrawSprite(x As Integer, y As Integer, sprite As Sprite, Optional scale As Integer = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)

    If sprite Is Nothing OrElse m_drawTarget Is Nothing Then Return
    If scale < 1 Then scale = 1 ' a scale of 0 draws at normal size, as in the original

    ' Only the part of the sprite that lands on the draw target matters. A sprite can be far bigger than the screen (a scrolling
    ' background, say), and looping over all of it for every frame would cost far more than drawing what shows.
    Dim targetWidth = m_drawTarget.Width, targetHeight = m_drawTarget.Height
    Dim i0 = Math.Max(0, FloorDiv(-x, scale)), i1 = Math.Min(sprite.Width - 1, FloorDiv(targetWidth - x - 1, scale))
    Dim j0 = Math.Max(0, FloorDiv(-y, scale)), j1 = Math.Min(sprite.Height - 1, FloorDiv(targetHeight - y - 1, scale))
    If i0 > i1 OrElse j0 > j1 Then Return

    If flip = Sprite.Flip.None AndAlso scale = 1 AndAlso (m_pixelMode = Pixel.Mode.Normal OrElse m_pixelMode = Pixel.Mode.Mask) Then

      ' The common case, straight into the pixel arrays: a copy, or a copy of the opaque pixels
      Dim source = sprite.GetData(), target = m_drawTarget.GetData()
      Dim count = i1 - i0 + 1
      For j = j0 To j1
        Dim s = j * sprite.Width + i0
        Dim t = (y + j) * targetWidth + x + i0
        If m_pixelMode = Pixel.Mode.Normal Then
          Array.Copy(source, s, target, t, count)
        Else
          For i = 0 To count - 1
            If source(s + i).A = 255 Then target(t + i) = source(s + i)
          Next
        End If
      Next

    Else

      Dim flipX = (flip And Sprite.Flip.Horizontal) <> 0, flipY = (flip And Sprite.Flip.Vertical) <> 0
      For i = i0 To i1
        For j = j0 To j1
          Dim p = sprite.GetPixel(If(flipX, sprite.Width - 1 - i, i), If(flipY, sprite.Height - 1 - j, j))
          For iIs = 0 To scale - 1
            For js = 0 To scale - 1
              Draw(x + (i * scale) + iIs, y + (j * scale) + js, p)
            Next
          Next
        Next
      Next

    End If

  End Sub

  ''' <summary>Integer division that rounds toward negative infinity (the \ operator rounds toward zero).</summary>
  Private Shared Function FloorDiv(a As Integer, b As Integer) As Integer
    Return If(a >= 0, a \ b, -((-a + b - 1) \ b))
  End Function

  Public Sub DrawPartialSprite(pos As Vi2d, sprite As Sprite, sourcepos As Vi2d, size As Vi2d, Optional scale As Integer = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)
    DrawPartialSprite(pos.x, pos.y, sprite, sourcepos.x, sourcepos.y, size.x, size.y, scale, flip)
  End Sub

  Public Sub DrawPartialSprite(x As Double, y As Double, sprite As Sprite, ox As Double, oy As Double, w As Double, h As Double, Optional scale As Integer = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)
    DrawPartialSprite(CInt(Fix(x)), CInt(Fix(y)), sprite, CInt(Fix(ox)), CInt(Fix(oy)), CInt(Fix(w)), CInt(Fix(h)), scale, flip)
  End Sub

  ''' <summary>Draws one part of a sprite, <paramref name="scale"/> times bigger, and mirrored (within that part) when <paramref name="flip"/> says so.</summary>
  Public Sub DrawPartialSprite(x As Integer, y As Integer, sprite As Sprite, ox As Integer, oy As Integer, w As Integer, h As Integer, Optional scale As Integer = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)

    If sprite Is Nothing Then
      Return
    End If

    Dim flipX = (flip And Sprite.Flip.Horizontal) <> 0, flipY = (flip And Sprite.Flip.Vertical) <> 0

    If scale > 1 Then
      For i = 0 To w - 1
        For j = 0 To h - 1
          Dim p = sprite.GetPixel(If(flipX, w - 1 - i, i) + ox, If(flipY, h - 1 - j, j) + oy)
          For iIs = 0 To scale - 1
            For js = 0 To scale - 1
              Draw(x + (i * scale) + iIs, y + (j * scale) + js, p)
            Next
          Next
        Next
      Next
    Else
      For i = 0 To w - 1
        For j = 0 To h - 1
          Draw(x + i, y + j, sprite.GetPixel(If(flipX, w - 1 - i, i) + ox, If(flipY, h - 1 - j, j) + oy))
        Next
      Next
    End If

  End Sub

  ' The rectangle text is kept inside (left and top included, right and bottom not); everything unless a clipped call sets it
  Private m_textClipLeft As Integer = Integer.MinValue
  Private m_textClipTop As Integer = Integer.MinValue
  Private m_textClipRight As Integer = Integer.MaxValue
  Private m_textClipBottom As Integer = Integer.MaxValue

  Private Sub SetTextClip(left As Integer, top As Integer, right As Integer, bottom As Integer)
    m_textClipLeft = left : m_textClipTop = top : m_textClipRight = right : m_textClipBottom = bottom
  End Sub

  Private Sub ClearTextClip()
    SetTextClip(Integer.MinValue, Integer.MinValue, Integer.MaxValue, Integer.MaxValue)
  End Sub

  ''' <summary>As <see cref="DrawString(Integer, Integer, String, Pixel, Integer)"/> but only the pixels inside the rectangle are drawn (left and top included, right and bottom not): for text in a window, a list or a text box.</summary>
  Public Sub DrawString(x As Integer, y As Integer, text As String, col As Pixel, scale As Integer, clipLeft As Integer, clipTop As Integer, clipRight As Integer, clipBottom As Integer)
    SetTextClip(clipLeft, clipTop, clipRight, clipBottom)
    Try
      DrawString(x, y, text, col, scale)
    Finally
      ClearTextClip()
    End Try
  End Sub

  ''' <summary>As <see cref="DrawStringProp(Integer, Integer, String, Pixel, Integer)"/> but only the pixels inside the rectangle are drawn (left and top included, right and bottom not).</summary>
  Public Sub DrawStringProp(x As Integer, y As Integer, text As String, col As Pixel, scale As Integer, clipLeft As Integer, clipTop As Integer, clipRight As Integer, clipBottom As Integer)
    SetTextClip(clipLeft, clipTop, clipRight, clipBottom)
    Try
      DrawStringProp(x, y, text, col, scale)
    Finally
      ClearTextClip()
    End Try
  End Sub

  ' Draws the part of a glyph that shows: the given columns of its rectangle, each pixel scale times as big, from the pen position (x, y)
  Private Sub DrawGlyphPixels(x As Integer, y As Integer, glyph As Glyph, firstColumn As Integer, columns As Integer, col As Pixel, scale As Integer)
    Dim atlas = m_font.Atlas
    For i = 0 To columns - 1
      For j = 0 To glyph.SourceHeight - 1
        Dim p = atlas.GetPixel(glyph.SourceX + firstColumn + i, glyph.SourceY + j)
        If PgeFont.IsInk(p) Then
          ' the edge of an outline font is partly covered: the color is as clear as the pixel is
          Dim c = If(p.A = 255, col, New Pixel(col.R, col.G, col.B, CByte(CInt(col.A) * p.A \ 255)))
          If scale > 1 Then
            For iIs = 0 To scale - 1
              For js = 0 To scale - 1
                Dim px = x + (glyph.OffsetX + i) * scale + iIs
                Dim py = y + (glyph.OffsetY + j) * scale + js
                If px >= m_textClipLeft AndAlso px < m_textClipRight AndAlso py >= m_textClipTop AndAlso py < m_textClipBottom Then Draw(px, py, c)
              Next
            Next
          Else
            Dim px = x + glyph.OffsetX + i
            Dim py = y + glyph.OffsetY + j
            If px >= m_textClipLeft AndAlso px < m_textClipRight AndAlso py >= m_textClipTop AndAlso py < m_textClipBottom Then Draw(px, py, c)
          End If
        End If
      Next
    Next
  End Sub

  ' The glyph for a character in proportional text: a character the font does not have is shown as a space
  Private Function ProportionalGlyph(c As Char) As Glyph
    Dim glyph As Glyph
    If Not m_font.TryGetGlyph(m_font.CodeOf(c), glyph) Then m_font.TryGetGlyph(32, glyph)
    Return glyph
  End Function

  Public Function GetTextSize(text As String) As Vi2d
    Dim width = 0
    Dim x = 0
    Dim lines = 1
    For Each c In text
      If c = vbLf Then
        lines += 1
        x = 0
      ElseIf c = vbTab Then
        x += m_font.TabWidth * m_font.CellWidth
      Else
        Dim glyph As Glyph
        x += If(m_font.TryGetGlyph(m_font.CodeOf(c), glyph), glyph.MonoAdvance, m_font.CellWidth)
      End If
      width = Math.Max(width, x)
    Next
    Return New Vi2d(width, lines * m_font.LineHeight)
  End Function

  Public Sub DrawString(pos As Vi2d, text As String)
    DrawString(pos.x, pos.y, text, Presets.White, 1)
  End Sub

  Public Sub DrawString(pos As Vi2d, text As String, col As Pixel, Optional scale As Integer = 1)
    DrawString(pos.x, pos.y, text, col, scale)
  End Sub

  Public Sub DrawString(x As Double, y As Double, text As String)
    DrawString(x, y, text, Presets.White, 1)
  End Sub

  Public Sub DrawString(x As Integer, y As Integer, text As String)
    DrawString(x, y, text, Presets.White, 1)
  End Sub

  Public Sub DrawString(x As Double, y As Double, text As String, col As Pixel, Optional scale As Integer = 1)
    DrawString(CInt(Fix(x)), CInt(Fix(y)), text, col, scale)
  End Sub

  Public Sub DrawString(x As Integer, y As Integer, text As String, col As Pixel, Optional scale As Integer = 1)

    Dim sx = 0
    Dim sy = 0
    Dim m = m_pixelMode

    ' (a custom pixel mode is left alone, as in 2.x, so text can go through a "shader")
    If m <> Pixel.Mode.Custom Then
      If col.A <> 255 OrElse m_font.AntiAliased Then
        SetPixelMode(Pixel.Mode.Alpha)
      Else
        SetPixelMode(Pixel.Mode.Mask)
      End If
    End If

    For Each c In text
      If c = vbLf Then
        sx = 0
        sy += m_font.LineHeight * scale
      ElseIf c = vbTab Then
        sx += m_font.CellWidth * m_font.TabWidth * scale
      Else
        Dim glyph As Glyph
        If m_font.TryGetGlyph(m_font.CodeOf(c), glyph) Then
          DrawGlyphPixels(x + sx, y + sy, glyph, 0, glyph.SourceWidth, col, scale)
          sx += glyph.MonoAdvance * scale
        Else
          ' Not a character of the font: nothing is drawn, but it takes the room of one
          sx += m_font.CellWidth * scale
        End If
      End If

    Next

    SetPixelMode(m)

  End Sub

  Public Function GetTextSizeProp(text As String) As Vi2d
    Dim width = 0
    Dim x = 0
    Dim lines = 1
    For Each c In text
      If c = vbLf Then
        lines += 1
        x = 0
      ElseIf c = vbTab Then
        x += m_font.TabWidth * m_font.CellWidth
      Else
        x += ProportionalGlyph(c).PropAdvance
      End If
      width = Math.Max(width, x)
    Next
    Return New Vi2d(width, lines * m_font.LineHeight)
  End Function

  Public Sub DrawStringProp(pos As Vi2d, text As String)
    DrawStringProp(pos, text, Presets.White, 1)
  End Sub

  Public Sub DrawStringProp(pos As Vi2d, text As String, col As Pixel, Optional scale As Integer = 1)
    DrawStringProp(pos.x, pos.y, text, col, scale)
  End Sub

  Public Sub DrawStringProp(x As Integer, y As Integer, text As String, col As Pixel, Optional scale As Integer = 1)

    Dim sx = 0
    Dim sy = 0
    Dim m = m_pixelMode

    ' (a custom pixel mode is left alone, as in 2.x, so text can go through a "shader")
    If m <> Pixel.Mode.Custom Then
      If col.A <> 255 OrElse m_font.AntiAliased Then
        SetPixelMode(Pixel.Mode.Alpha)
      Else
        SetPixelMode(Pixel.Mode.Mask)
      End If
    End If

    For Each c In text
      If c = vbLf Then
        sx = 0
        sy += m_font.LineHeight * scale
      ElseIf c = vbTab Then
        sx += m_font.CellWidth * m_font.TabWidth * scale
      Else
        Dim glyph = ProportionalGlyph(c)
        DrawGlyphPixels(x + sx, y + sy, glyph, glyph.Leading, glyph.PropWidth, col, scale)
        sx += glyph.PropAdvance * scale
      End If

    Next

    SetPixelMode(m)

  End Sub

  Public Sub SetPixelMode(m As Pixel.Mode)
    m_pixelMode = m
  End Sub

  Public ReadOnly Property GetPixelMode() As Pixel.Mode
    Get
      Return m_pixelMode
    End Get
  End Property

  ''' <summary>The function of the custom pixel mode (Nothing when none was set); lets an extension put the mode back after changing it.</summary>
  Friend ReadOnly Property PixelModeFunction As PixelModeDelegate
    Get
      Return funcPixelMode
    End Get
  End Property

  Public Sub SetPixelMode(pixelMode As PixelModeDelegate)
    funcPixelMode = pixelMode
    m_pixelMode = Pixel.Mode.Custom
  End Sub

  Public Sub SetPixelBlend(blend As Single)
    m_blendFactor = blend
    If m_blendFactor < 0.0F Then m_blendFactor = 0.0F
    If m_blendFactor > 1.0F Then m_blendFactor = 1.0F
  End Sub

  Public Sub TextEntryEnable(enable As Boolean, Optional text As String = "")
    If enable Then
      m_textEntryCursor = text.Length
      m_textEntryString = text
      m_textEntryEnable = True
    Else
      m_textEntryEnable = False
    End If
  End Sub

  Public Function TextEntryGetString() As String
    Return m_textEntryString
  End Function

  Public Function TextEntryGetCursor() As Integer
    Return m_textEntryCursor
  End Function

  Public Function IsTextEntryEnabled() As Boolean
    Return m_textEntryEnable
  End Function

  Private m_textEntryCursor As Integer
  Private m_textEntryEnable As Boolean
  Private m_textEntryString As String = ""

  Private Sub UpdateTextEntry()

    ' The keys pressed since the last frame, in the order they came, each as the text it types or an editing command (as in 2.x)
    For Each key In GetKeyPressCache()
      If m_consoleShow AndAlso key = m_consoleKeyExit Then Continue For
      Dim sym = GetKeySymbol(key, GetKey(PixelGameEngine.Key.SHIFT).Held, GetKey(PixelGameEngine.Key.CTRL).Held)

      If sym = "_L" Then
        m_textEntryCursor = Math.Max(0, m_textEntryCursor - 1)
      ElseIf sym = "_R" Then
        m_textEntryCursor = Math.Min(m_textEntryString.Length, m_textEntryCursor + 1)
      ElseIf sym = vbBack Then
        If m_textEntryCursor > 0 Then
          m_textEntryString = m_textEntryString.Remove(m_textEntryCursor - 1, 1)
          m_textEntryCursor = Math.Max(0, m_textEntryCursor - 1)
        End If
      ElseIf sym = "_X" Then
        If m_textEntryCursor < m_textEntryString.Length Then m_textEntryString = m_textEntryString.Remove(m_textEntryCursor, 1)
      ElseIf sym = "_U" Then
        ' Up and down walk through the console commands that were understood; past the newest one is an empty line
        If m_commandHistory.Count > 0 Then
          m_commandHistoryPos = Math.Max(0, m_commandHistoryPos - 1)
          m_textEntryString = m_commandHistory(m_commandHistoryPos)
          m_textEntryCursor = m_textEntryString.Length
        End If
      ElseIf sym = "_D" Then
        If m_commandHistory.Count > 0 AndAlso m_commandHistoryPos < m_commandHistory.Count Then
          m_commandHistoryPos += 1
          m_textEntryString = If(m_commandHistoryPos < m_commandHistory.Count, m_commandHistory(m_commandHistoryPos), "")
          m_textEntryCursor = m_textEntryString.Length
        End If
      ElseIf sym = vbLf Then
        If m_consoleShow Then
          Dim command = m_textEntryString
          m_consoleBuffer.WriteLine(">" & command)
          If OnConsoleCommand(command) Then
            m_commandHistory.Add(command)
            m_commandHistoryPos = m_commandHistory.Count
          End If
          m_textEntryString = ""
          m_textEntryCursor = 0
        Else
          OnTextEntryComplete(m_textEntryString)
          TextEntryEnable(False)
        End If
      ElseIf sym.Length = 1 Then
        m_textEntryString = m_textEntryString.Insert(m_textEntryCursor, sym)
        m_textEntryCursor += 1
      End If
    Next

  End Sub

  ''' <summary>
  ''' Called when a text entry is confirmed with "enter" key
  ''' </summary>
  ''' <param name="text"></param>
  Public Overridable Sub OnTextEntryComplete(text As String)
  End Sub


#Region "Console"

  ' The console is an overlay for typing commands and reading text the program writes (a log, or what a command prints). It is drawn
  ' on the screen's own pixels, after OnUserUpdate, with alpha blending (there are no decals here), so it is as sharp as the canvas.

  ''' <summary>Where the console's text goes in: write to it from any thread, and it shows up the next time a frame is drawn.</summary>
  Private NotInheritable Class ConsoleBuffer
    Inherits System.IO.TextWriter

    Private ReadOnly m_text As New System.Text.StringBuilder()

    Public Overrides ReadOnly Property Encoding As System.Text.Encoding
      Get
        Return System.Text.Encoding.UTF8
      End Get
    End Property

    Public Overrides Sub Write(value As Char)
      SyncLock m_text
        m_text.Append(value)
      End SyncLock
    End Sub

    Public Overrides Sub Write(value As String)
      If value Is Nothing Then Return
      SyncLock m_text
        m_text.Append(value)
      End SyncLock
    End Sub

    ''' <summary>Takes what has been written so far.</summary>
    Public Function Take() As String
      SyncLock m_text
        If m_text.Length = 0 Then Return ""
        Dim s = m_text.ToString()
        m_text.Clear()
        Return s
      End SyncLock
    End Function
  End Class

  Private Const ConsoleCellWidth As Integer = 8
  Private Const ConsoleCellHeight As Integer = 10

  Private ReadOnly m_consoleBuffer As New ConsoleBuffer()
  Private ReadOnly m_consoleLines As New List(Of System.Text.StringBuilder)
  Private ReadOnly m_commandHistory As New List(Of String)
  Private m_commandHistoryPos As Integer
  Private m_consoleShow As Boolean
  Private m_consoleSuspendTime As Boolean
  Private m_consoleKeyExit As Key = Key.NONE
  Private m_consoleCols, m_consoleRows As Integer
  Private m_consoleUnit As Single = 1.0F ' how many canvas pixels one console pixel is
  Private m_consoleCursorX, m_consoleCursorY As Integer
  Private m_savedStdOut As System.IO.TextWriter

  ''' <summary>
  ''' Shows the console. Typing goes into it until the exit key is pressed. While it is showing, the elapsed time given to
  ''' OnUserUpdate is 0 if <paramref name="suspendTime"/> is True. Does nothing if it is showing already.
  ''' </summary>
  ''' <param name="keyExit">The key that closes it again (it is not typed into the console).</param>
  Public Sub ConsoleShow(keyExit As Key, Optional suspendTime As Boolean = True)
    If m_consoleShow Then Return
    m_consoleShow = True
    m_consoleSuspendTime = suspendTime
    m_consoleKeyExit = keyExit
    TextEntryEnable(True)
    ' The key that opened the console must not close it in the same frame
    m_keyboardState(CInt(keyExit)).Held = False
    m_keyboardState(CInt(keyExit)).Pressed = False
    m_keyboardState(CInt(keyExit)).Released = True
  End Sub

  ''' <summary>True while the console is showing.</summary>
  Public Function IsConsoleShowing() As Boolean
    Return m_consoleShow
  End Function

  ''' <summary>Empties the console's text.</summary>
  Public Sub ConsoleClear()
    m_consoleBuffer.Take()
    m_consoleLines.Clear()
    m_consoleCursorX = 0
    m_consoleCursorY = 0
  End Sub

  ''' <summary>Where to write text for the console (<c>ConsoleOut.WriteLine("hello")</c>). Safe to use from any thread.</summary>
  Public ReadOnly Property ConsoleOut As System.IO.TextWriter
    Get
      Return m_consoleBuffer
    End Get
  End Property

  ''' <summary>
  ''' Sends what the program writes with <c>Console.Write</c> and <c>Console.WriteLine</c> to the console. Turning it off puts
  ''' standard output back to where it was.
  ''' </summary>
  Public Sub ConsoleCaptureStdOut(capture As Boolean)
    If capture Then
      If m_savedStdOut Is Nothing Then
        m_savedStdOut = System.Console.Out
        System.Console.SetOut(m_consoleBuffer)
      End If
    ElseIf m_savedStdOut IsNot Nothing Then
      System.Console.SetOut(m_savedStdOut)
      m_savedStdOut = Nothing
    End If
  End Sub

  ''' <summary>
  ''' Called with a line typed into the console. Return True if it was understood: it is then added to the history that the up and
  ''' down arrows walk through. What the command prints goes to <see cref="ConsoleOut"/>.
  ''' </summary>
  Public Overridable Function OnConsoleCommand(command As String) As Boolean
    Return False
  End Function

  ' The console's size in characters follows the canvas and the size of a console pixel; a different size keeps the newest text that fits
  Private Sub ConsoleFit()
    Dim cols = Math.Max(1, CInt(Math.Floor(m_screenWidth / m_consoleUnit / ConsoleCellWidth)) - 2)
    Dim rows = Math.Max(1, CInt(Math.Floor(m_screenHeight / m_consoleUnit / ConsoleCellHeight)) - 3) ' the last row of the screen's text is the input line
    If rows <> m_consoleRows OrElse cols <> m_consoleCols OrElse m_consoleLines.Count <> rows Then
      Dim old = m_consoleLines.ToList()
      Dim lastUsed = Math.Min(m_consoleCursorY, old.Count - 1)
      m_consoleCols = cols
      m_consoleRows = rows
      m_consoleLines.Clear()
      Dim first = Math.Max(0, lastUsed - rows + 1)
      For r = first To lastUsed
        Dim text = old(r).ToString()
        m_consoleLines.Add(New System.Text.StringBuilder(If(text.Length > cols, text.Substring(0, cols), text)))
      Next
      m_consoleCursorY = Math.Max(0, m_consoleLines.Count - 1)
      While m_consoleLines.Count < rows
        m_consoleLines.Add(New System.Text.StringBuilder())
      End While
      m_consoleCursorX = If(m_consoleLines.Count > 0 AndAlso old.Count > 0, Math.Min(m_consoleLines(m_consoleCursorY).Length, cols - 1), 0)
    End If
  End Sub

  Private Sub ConsoleType(c As Char)
    If c >= " "c AndAlso c < ChrW(127) Then
      m_consoleLines(m_consoleCursorY).Append(c)
      m_consoleCursorX += 1
    End If
    If c = vbLf OrElse m_consoleCursorX >= m_consoleCols Then
      m_consoleCursorY += 1
      m_consoleCursorX = 0
    End If
    If m_consoleCursorY >= m_consoleRows Then
      m_consoleCursorY = m_consoleRows - 1
      m_consoleLines.RemoveAt(0)
      m_consoleLines.Add(New System.Text.StringBuilder())
    End If
  End Sub

  ' Runs after OnUserUpdate each frame: takes in what was written, and draws the console if it is showing
  Private Sub UpdateConsole()
    If m_consoleShow AndAlso GetKey(m_consoleKeyExit).Pressed Then
      TextEntryEnable(False)
      m_consoleSuspendTime = False
      m_consoleShow = False
    End If

    ' The console is made of decals. Where the renderer draws them at the window's resolution a console pixel is a whole number of
    ' window pixels (more of them for a big window, so the text stays readable); otherwise it is one canvas pixel
    Dim unit As Single = 1.0F
    If IsHardwareDecalsActive AndAlso m_viewW > 0 AndAlso m_viewH > 0 Then
      Dim perCanvasPixel = m_viewW / CSng(m_screenWidth)
      Dim k = Math.Max(1, CInt(Math.Round(m_viewW / 640.0)))
      unit = k / perCanvasPixel
    End If
    m_consoleUnit = unit

    ConsoleFit()
    Dim written = m_consoleBuffer.Take()
    For Each c In written
      ConsoleType(c)
    Next

    If Not m_consoleShow Then Return

    ' Decals on the front layer, whatever the program was drawing on, and its decal state put back after
    Dim layer = m_targetLayer
    Dim mode = m_decalMode
    Dim layout = m_decalStructure
    m_targetLayer = 0
    m_decalMode = DecalMode.Normal
    m_decalStructure = DecalStructure.Fan

    Dim u = m_consoleUnit
    Dim glyph As New Vf2d(u, u)
    Dim cellW = ConsoleCellWidth * u
    Dim cellH = ConsoleCellHeight * u

    ' A shadow over the picture that gets darker toward the bottom
    Dim top As New Pixel(0, 0, 48, 150)
    Dim bottom As New Pixel(0, 0, 88, 210)
    GradientFillRectDecal(New Vf2d(0, 0), New Vf2d(m_screenWidth, m_screenHeight), top, bottom, bottom, top)

    Dim white As Pixel = Presets.White
    For i = 0 To m_consoleRows - 1
      If m_consoleLines(i).Length > 0 Then DrawStringDecal(New Vf2d(cellW, cellH + i * cellH), m_consoleLines(i).ToString(), white, glyph)
    Next

    ' The line being typed: ">" and the text (the end of it, if it is longer than the console is wide), with a block for the cursor
    Dim entry = TextEntryGetString()
    Dim cursor = TextEntryGetCursor()
    Dim room = Math.Max(1, m_consoleCols - 1)
    Dim first = Math.Max(0, cursor - room + 1)
    Dim shown = entry.Substring(first, Math.Min(room, entry.Length - first))
    Dim inputY = cellH + m_consoleRows * cellH
    Dim yellow As Pixel = Presets.Yellow
    DrawStringDecal(New Vf2d(cellW, inputY), ">" & shown, yellow, glyph)
    Dim cursorColor As Pixel = Presets.DarkCyan
    If CInt(Stopwatch.GetTimestamp() \ (Stopwatch.Frequency \ 2)) Mod 2 = 0 Then
      FillRectDecal(New Vf2d(cellW + (cursor - first + 1) * cellW, inputY), New Vf2d(cellW, 8 * u), cursorColor)
    End If

    m_targetLayer = layer
    m_decalMode = mode
    m_decalStructure = layout
  End Sub

#End Region

  Protected Overridable Function OnUserCreate() As Boolean
    Return True
  End Function

  Protected MustOverride Function OnUserUpdate(elapsedTime As Single) As Boolean

  Protected Overridable Function OnUserDestroy() As Boolean
    Return True
  End Function

  ''' <summary>
  ''' Called, on the game's thread just before <see cref="OnUserUpdate"/>, when the user drops files on the window. <paramref name="files"/>
  ''' holds the full paths. (olcPixelGameEngine 1.24 has no such event; this is an addition.) A browser has no folders
  ''' to drag from, so there the files are written to a "dropped" folder first and these are the paths of those copies.
  ''' </summary>
  Protected Overridable Sub OnUserFilesDropped(files As String())
  End Sub

  ''' <summary>The full paths of the files dropped on the window since the last frame (empty most frames), as in olcPixelGameEngine 2.x. See also <see cref="OnUserFilesDropped"/>.</summary>
  Public Function GetDroppedFiles() As IReadOnlyList(Of String)
    Return m_droppedThisFrame
  End Function

  ''' <summary>False when the files of the last drop were dropped outside the window's client area (on its title bar or border); True otherwise, and when the platform cannot say.</summary>
  Public ReadOnly Property DroppedInClientArea As Boolean
    Get
      Return m_droppedInside
    End Get
  End Property

  ''' <summary>Where the last files were dropped, on the canvas. A platform that cannot say where gives the last mouse position (Windows reports the drop point).</summary>
  Public Function GetDroppedFilesPoint() As Vi2d
    Return m_droppedPoint
  End Function

  ' A point in the window's client pixels, on the canvas (kept inside it)
  Private Function WindowToCanvas(x As Integer, y As Integer) As Vi2d
    Dim w = m_windowWidth - (m_viewX * 2)
    Dim h = m_windowHeight - (m_viewY * 2)
    If w <= 0 OrElse h <= 0 Then Return New Vi2d(0, 0)
    Dim cx = CInt(Fix(CSng(x - m_viewX) / CSng(w) * CSng(m_screenWidth))) ' in Single, as 2.x does, so the same pixel is picked at the edges
    Dim cy = CInt(Fix(CSng(y - m_viewY) / CSng(h) * CSng(m_screenHeight)))
    Return New Vi2d(Math.Max(0, Math.Min(m_screenWidth - 1, cx)), Math.Max(0, Math.Min(m_screenHeight - 1, cy)))
  End Function

  ''' <summary>Clears the window, behind and around the picture, to this color now (olcPixelGameEngine 2.x's <c>ClearBuffer</c>). Needs a renderer that can: the OpenGL and Direct3D 11 ones can; on the others only black does anything. <paramref name="depth"/> is accepted for the 2.x signature; the window has no depth buffer yet.</summary>
  Public Sub ClearBuffer(p As Pixel, Optional depth As Boolean = True)
    Dim clearer = TryCast(m_renderer, IColorClearRenderer)
    If clearer IsNot Nothing Then
      clearer.ClearBuffer(p, depth)
    ElseIf p.R = 0 AndAlso p.G = 0 AndAlso p.B = 0 Then
      m_renderer?.ClearBuffer()
    End If
  End Sub

  Private Sub Pge_UpdateViewport()

    If m_realWindow Then
      ' The picture is the window, drawn one to one from the corner: while the screen is catching up with a window that is being
      ' dragged to a new size, the last picture stays as it is instead of being stretched (which makes text and layout jump)
      m_viewW = m_screenWidth
      m_viewH = m_screenHeight
      m_viewX = 0
      m_viewY = 0
      Return
    End If

    If m_cohesion Then
      ' A whole number of window pixels to each engine pixel, the same across and down; the rest of the window is border
      Dim k = Math.Max(1, Math.Min(m_windowWidth \ Math.Max(1, m_screenWidth), m_windowHeight \ Math.Max(1, m_screenHeight)))
      m_viewW = k * m_screenWidth
      m_viewH = k * m_screenHeight
      m_viewX = (m_windowWidth - m_viewW) \ 2
      m_viewY = (m_windowHeight - m_viewH) \ 2
      Return
    End If

    Dim ww = m_screenWidth * m_pixelWidth
    Dim wh = m_screenHeight * m_pixelHeight
    Dim wasp = CSng(ww / wh)

    m_viewW = m_windowWidth
    m_viewH = CInt(Fix(m_viewW / wasp))

    If m_viewH > m_windowHeight Then
      m_viewH = m_windowHeight
      m_viewW = CInt(Fix(m_viewH * wasp))
    End If

    m_viewX = (m_windowWidth - m_viewW) \ 2
    m_viewY = (m_windowHeight - m_viewH) \ 2

  End Sub

  Private Sub Pge_UpdateWindowSize(x As Integer, y As Integer)
    m_windowWidth = x
    m_windowHeight = y
    ' A real window: the screen follows it, but between frames, not under the program's feet
    If m_realWindow AndAlso x > 0 AndAlso y > 0 AndAlso (x <> m_screenWidth OrElse y <> m_screenHeight) Then m_resizeRequested = True
    Pge_UpdateViewport()
    ' This runs on the window's thread while the user drags an edge. Hold the window back until the engine thread has drawn and shown
    ' a picture of the new size (a short wait, in case the engine is busy), so the window never shows a picture of another size.
    If m_resizeRequested AndAlso m_framesRunning Then
      m_resizeShown.Reset()
      m_resizeShown.Wait(100)
    End If
  End Sub

  Private Sub Pge_UpdateMouseWheel(delta As Integer)
    Interlocked.Add(m_mouseWheelDeltaCache, delta)
  End Sub

  ' Two whole numbers in one, so one read or write moves both
  Private Shared Function Pack(x As Integer, y As Integer) As Long
    Return (CLng(x) << 32) Or (CLng(y) And &HFFFFFFFFL)
  End Function

  Private Shared Function PackedX(packed As Long) As Integer
    Return CInt(packed >> 32)
  End Function

  Private Shared Function PackedY(packed As Long) As Integer
    Return CInt(packed And &HFFFFFFFFL)
  End Function

  Public Property ShowEngineName As Boolean = True
  Public Property ShowIPS As Boolean = True

  ''' <summary>
  ''' The most frames the engine runs in a second; 0 (the default) is no limit, as it always was. The engine waits before a frame that
  ''' would come too soon, sleeping most of the time and spinning for the last part, so a window with vsync off does not use a whole
  ''' processor core (more so with several windows). It can be changed at any time. A platform whose frames are called back from the
  ''' system (a web browser) sets its own pace and ignores it.
  ''' </summary>
  Public Property MaxFPS As Integer

  ''' <summary>
  ''' The longest step, in seconds, that <c>OnUserUpdate</c> is given; 0 (the default) is no limit, as it always was. After a stall (a
  ''' pause in a debugger, a window being dragged) the next frame would get one huge step and the game would jump; with a limit it gets
  ''' at most this much. About 0.25 suits most games. The frame rate shown is still the real one. It can be changed at any time.
  ''' </summary>
  Public Property MaxElapsedTime As Single

  ' Waits until MaxFPS allows the next frame: it counts from the start of the last one, so a late frame is not followed by a burst
  Private Sub WaitForFrameTime()
    Dim fps = MaxFPS
    If fps <= 0 Then Return
    Dim target = m_frameStamp + Stopwatch.Frequency \ fps
    While True
      Dim remaining = target - Stopwatch.GetTimestamp()
      If remaining <= 0 Then Return
      If remaining * 1000 \ Stopwatch.Frequency > 2 Then
        Thread.Sleep(1)
      Else
        Thread.SpinWait(20)
      End If
    End While
  End Sub

  Private Sub Pge_UpdateMouse(x As Integer, y As Integer)

    ' Mouse coords come in screen space
    ' But leave in pixel space
    Volatile.Write(m_windowMouseCache, Pack(x, y))

    ' Full Screen mode may have a weird viewport we must clamp to
    x -= m_viewX
    y -= m_viewY

    ' A minimized or zero-sized window would divide by zero below
    If m_windowWidth - (m_viewX * 2) <= 0 OrElse m_windowHeight - (m_viewY * 2) <= 0 Then Return

    ' In Single, as 2.x does, so the same pixel is picked at the edges
    Dim px = CInt(Fix(CSng(x) / CSng(m_windowWidth - (m_viewX * 2)) * CSng(m_screenWidth)))
    Dim py = CInt(Fix(CSng(y) / CSng(m_windowHeight - (m_viewY * 2)) * CSng(m_screenHeight)))

    If px >= m_screenWidth Then px = m_screenWidth - 1
    If py >= m_screenHeight Then py = m_screenHeight - 1

    If px < 0 Then px = 0
    If py < 0 Then py = 0

    ' Written once, finished, so the frames never see it half way
    Volatile.Write(m_mouseCache, Pack(px, py))

  End Sub

#Region "IEngineHost"

  Private Sub HostUpdateMouse(x As Integer, y As Integer) Implements IEngineHost.UpdateMouse
    Pge_UpdateMouse(x, y)
  End Sub

  Private Sub HostUpdateMouseWheel(delta As Integer) Implements IEngineHost.UpdateMouseWheel
    Pge_UpdateMouseWheel(delta)
  End Sub

  Private Sub HostUpdateMouseButton(button As Integer, pressed As Boolean) Implements IEngineHost.UpdateMouseButton
    If button >= 0 AndAlso button < m_mouseNewState.Length Then m_mouseNewState(button) = pressed
  End Sub

  Private Sub HostUpdateKey(key As Key, pressed As Boolean) Implements IEngineHost.UpdateKey
    ' Every fresh press is remembered in the order it came, even one released again before the frame (see GetKeyPressCache)
    If pressed AndAlso Not m_keyNewState(key) Then SyncLock m_pendingPresses : m_pendingPresses.Add(key) : End SyncLock
    m_keyNewState(key) = pressed
    ' CapsLock is a lock: pressing it toggles the lock state, which is what the key then reports
    If key = PixelGameEngine.Key.CAPS_LOCK AndAlso pressed Then
      m_capsLockState = Not m_capsLockState
      m_keyNewState(key) = m_capsLockState
    End If
  End Sub

  Private Sub HostUpdateKeyFocus(hasFocus As Boolean) Implements IEngineHost.UpdateKeyFocus
    m_hasInputFocus = hasFocus
    ' The lock state may have been changed while another program had the keyboard
    If hasFocus Then SyncCapsLockState()
  End Sub

  Private Sub HostUpdateMouseFocus(hasFocus As Boolean) Implements IEngineHost.UpdateMouseFocus
    m_hasMouseFocus = hasFocus
  End Sub

  Private Sub HostUpdateWindowSize(width As Integer, height As Integer) Implements IEngineHost.UpdateWindowSize
    Pge_UpdateWindowSize(width, height)
  End Sub

  Private Sub HostUpdateFilesDropped(files As IReadOnlyList(Of String)) Implements IEngineHost.UpdateFilesDropped
    ' The platform may call from its own thread; the game hears about it on the engine thread, at the start of the next frame
    If files IsNot Nothing AndAlso files.Count > 0 Then m_droppedFiles.Enqueue(New DroppedBatch With {.Files = files.ToArray()})
  End Sub

  Private Sub HostUpdateFilesDroppedAt(files As IReadOnlyList(Of String), windowX As Integer, windowY As Integer) Implements IEngineHost.UpdateFilesDroppedAt
    If files IsNot Nothing AndAlso files.Count > 0 Then m_droppedFiles.Enqueue(New DroppedBatch With {.Files = files.ToArray(), .HasPoint = True, .X = windowX, .Y = windowY})
  End Sub

  Private Sub HostTerminate() Implements IEngineHost.Terminate
    SetActive(False)
  End Sub

  Private Sub HostSetSupportsMultipleEngines(value As Boolean) Implements IEngineHost.SetSupportsMultipleEngines
    m_supportsMultipleEngines = value
  End Sub

#End Region

  ''' <summary>Runs the game on a thread of its own, the way platforms with an event loop of their own need it.</summary>
  Private Sub EngineThread()

    If EngineStartUp() Then
      While EngineFrame()
      End While
    End If
    EngineShutDown()

  End Sub

  ''' <summary>Prepares the thread that draws and runs <see cref="OnUserCreate"/>. Returns False if the engine cannot run.</summary>
  Private Function EngineStartUp() As Boolean

    Singleton.t_pge = Me

    ' Let the platform set up this thread, then create the drawing surface on it (an OpenGL context is owned by one thread)
    If Not m_platform.ThreadStartUp() Then
      m_deviceFailed = True
      SetActive(False)
    ElseIf Not m_renderer.CreateDevice(m_platform, m_screenWidth, m_screenHeight, m_fullScreen, m_enableVSYNC) Then
      m_deviceFailed = True
      SetActive(False)
    End If

    ' Initialize CapsLock state from OS
    InitializeCapsLockState()

    ' Create user resources as part of this thread
    If m_atomActive Then
      For Each ext In m_extensions.ToArray()
        ext.CallBeforeUserCreate()
      Next
      If Not OnUserCreate() Then
        SetActive(False)
      Else
        For Each ext In m_extensions.ToArray()
          ext.CallAfterUserCreate()
        Next
      End If
    End If

    m_frameStamp = Stopwatch.GetTimestamp()
    Return m_atomActive

  End Function

  ''' <summary>Runs one frame. Returns False when the game has finished and allowed itself to be destroyed.</summary>
  Private Function EngineFrame() As Boolean

  m_framesRunning = True
  ' Handle Timing
  If MaxFPS > 0 AndAlso TryCast(m_platform, IFrameCallbackDriver) Is Nothing Then WaitForFrameTime()
  Dim tp2 = Stopwatch.GetTimestamp()
  Dim realElapsed = CSng(Stopwatch.GetElapsedTime(m_frameStamp, tp2).TotalSeconds)
  Dim maxStep = MaxElapsedTime
  Dim elapsedTime = If(maxStep > 0 AndAlso realElapsed > maxStep, maxStep, realElapsed)
  m_frameStamp = tp2

  ' Let the platform deliver its events
  m_platform.HandleSystemEvent()

  ' Handle User Input - Keyboard
  m_keyPressCache.Clear()
  For i = 0 To 255
    m_keyboardState(i).Pressed = False
    m_keyboardState(i).Released = False
    Dim keyDown = m_keyNewState(i) ' once: the window's thread may change it at any moment
    If keyDown <> m_keyOldState(i) Then
      If keyDown Then
        m_keyboardState(i).Pressed = Not m_keyboardState(i).Held
        m_keyboardState(i).Held = True
      Else
        m_keyboardState(i).Released = True
        m_keyboardState(i).Held = False
      End If
    End If
    m_keyOldState(i) = keyDown
    ' Handle Keyboard Repeat (Rate)
    ' Setting to approximately 2-3 10th's of a second
    ' delay (for the initial delay) with a little less
    ' than 10th of a second for continued repeats...
    m_keyRepeat(i) = False
    If m_keyboardState(i).Pressed OrElse m_keyboardState(i).Held Then
      m_keyboardState(i).ElapsedTime += elapsedTime
      If m_keyboardState(i).Held AndAlso
         m_keyboardState(i).ElapsedTime > 0.275 Then
        m_keyboardState(i).ElapsedTime -= 0.075!
        m_keyRepeat(i) = True ' only the press list (text entry) sees a repeat; Pressed stays a single frame edge, as in 1.24 and 2.x
      End If
    Else
      m_keyboardState(i).ElapsedTime = 0
    End If
  Next
  SyncLock m_pendingPresses
    m_keyPressCache.AddRange(m_pendingPresses)
    m_pendingPresses.Clear()
  End SyncLock
  For i = 0 To 255
    If m_keyRepeat(i) AndAlso Not m_keyPressCache.Contains(CType(i, Key)) Then m_keyPressCache.Add(CType(i, Key)) ' a timed repeat
  Next

  ' Handle User Input - Mouse
  For i = 0 To 4
    m_mouseState(i).Pressed = False
    m_mouseState(i).Released = False
    Dim buttonDown = m_mouseNewState(i)
    If buttonDown <> m_mouseOldState(i) Then
      If buttonDown Then
        m_mouseState(i).Pressed = Not m_mouseState(i).Held
        m_mouseState(i).Held = True
      Else
        m_mouseState(i).Released = True
        m_mouseState(i).Held = False
      End If
    End If
    m_mouseOldState(i) = buttonDown
  Next

  ' Cache mouse coordinates so they remain
  ' consistent during frame
  Dim mouseNow = Volatile.Read(m_mouseCache)
  m_mousePos = New Vi2d(PackedX(mouseNow), PackedY(mouseNow))

  m_mouseWheelDelta = Interlocked.Exchange(m_mouseWheelDeltaCache, 0)

  ' Handle F11 key
  ' (only on the initial press: Pressed also fires for key repeat)
  Dim f11Held = GetKey(Key.F11).Held
  If f11Held AndAlso Not m_f11WasHeld Then
    ToggleFullScreen()
  End If
  m_f11WasHeld = f11Held

  ' Collect typed characters while text entry is enabled
  If m_textEntryEnable Then UpdateTextEntry()

  ' Files dropped on the window since the last frame
  m_droppedThisFrame = Array.Empty(Of String)()
  Dim dropped As DroppedBatch = Nothing
  While m_droppedFiles.TryDequeue(dropped)
    m_droppedThisFrame = m_droppedThisFrame.Concat(dropped.Files).ToArray()
    m_droppedInside = Not dropped.HasPoint OrElse (dropped.X >= 0 AndAlso dropped.Y >= 0 AndAlso dropped.X < m_windowWidth AndAlso dropped.Y < m_windowHeight)
    m_droppedPoint = If(dropped.HasPoint, WindowToCanvas(dropped.X, dropped.Y), m_mousePos)
    OnUserFilesDropped(dropped.Files)
  End While

  ' A window that follows its size: the screen takes the window's latest size before the program draws, so the frame it draws fits
  If m_resizeRequested Then
    m_resizeRequested = False
    If m_windowWidth > 0 AndAlso m_windowHeight > 0 Then ApplyScreenSize(m_windowWidth, m_windowHeight, False)
  End If

  ' Handle Frame Update
  Dim userElapsed = If(m_consoleShow AndAlso m_consoleSuspendTime, 0.0F, elapsedTime)
  m_lastElapsed = userElapsed
  ' Extensions that hook the frame may take it over (a splash screen, for one): then the program's own update is skipped
  Dim extensionBlocksFrame = False
  BeginManualFrame()
  For Each ext In m_extensions.ToArray()
    If ext.CallBeforeUserUpdate(userElapsed) Then extensionBlocksFrame = True
  Next
  If Not extensionBlocksFrame AndAlso Not OnUserUpdate(userElapsed) Then
    SetActive(False)
  End If
  For Each ext In m_extensions.ToArray()
    ext.CallAfterUserUpdate(userElapsed)
  Next

  If m_manualBegun AndAlso m_manualRequested Then
    ' The program drew the frame itself (ManualRendering): the engine only shows it
    EndManualFrame()
  Else
    m_manualBegun = False
    ' The console goes on top of whatever the program drew
    UpdateConsole()

    ' Show the frame
    ShowFrame(CurrentView())
  End If

  ' The window is waiting (see Pge_UpdateWindowSize) for a picture of its new size to be on the screen
  If m_screenWidth = m_windowWidth AndAlso m_screenHeight = m_windowHeight Then m_resizeShown.Set()

  ' Update Title Bar
  m_frameTimer += realElapsed
  m_frameCount += 1

  If m_frameTimer >= 1.0F Then

    If m_totalFrameCount + m_frameCount > Integer.MaxValue Then
      m_totalFrameCount = m_frameCount
      'm_totalFrames = 1
    Else
      m_totalFrameCount += m_frameCount
      'm_totalFrames += 1
    End If

    'Dim avg = m_totalFrameCount \ m_totalFrames

    m_frameTimer -= 1.0F
    Dim title As String = Nothing
    'If Not ShowEngineName Then title = If(ShowIPS, $"{AppName} - IPS: {m_frameCount} ({avg})", AppName)
    'If ShowEngineName Then title = If(ShowIPS, $"vbPixelGameEngine v{EngineVersion} - {AppName} - IPS: {m_frameCount} ({avg})", $"vbPixelGameEngine v{EngineVersion} - {AppName}")
    If Not ShowEngineName Then title = If(ShowIPS AndAlso Not m_enableVSYNC, $"{AppName} - IPS: {m_frameCount}", AppName)
    If ShowEngineName Then title = If(ShowIPS AndAlso Not m_enableVSYNC, $"vbPixelGameEngine v{EngineVersion} - {AppName} - IPS: {m_frameCount}", $"vbPixelGameEngine v{EngineVersion} - {AppName}")
    m_lastFps = m_frameCount
    m_frameCount = 0

    m_platform.SetWindowTitle(title)

  End If

    ' The user asked to stop: let them free resources if they have overridden the destroy function
    If Not m_atomActive Then
      If OnUserDestroy() Then
        ' User has permitted destroy, so exit and clean up
        ConsoleCaptureStdOut(False) ' standard output goes back to where it was
        Return False
      End If
      ' User denied destroy for some reason, so continue running
      SetActive(True)
    End If
    Return True

  End Function

  Private Function IFrameRunner_Frame() As Boolean Implements IFrameRunner.Frame
    Return EngineFrame()
  End Function

  Private Sub EngineShutDown()

    ' The renderer's device goes first, then the platform closes the window
    m_renderer.DestroyDevice()
    m_platform.ThreadCleanUp()

  End Sub

  Private Sub Pge_ConstructFontSheet()

    m_font = PgeFont.Builtin()

    ' What each key types: plain, with shift, with ctrl, with alt. The names starting with an underscore are text entry's editing keys (as in 2.x)
    m_KeyboardMap = New Dictionary(Of Key, String()) From {
      {Key.A, New String() {"a", "A", "a", "a"}},
      {Key.B, New String() {"b", "B", "b", "b"}},
      {Key.C, New String() {"c", "C", "c", "c"}},
      {Key.D, New String() {"d", "D", "d", "d"}},
      {Key.E, New String() {"e", "E", "e", "e"}},
      {Key.F, New String() {"f", "F", "f", "f"}},
      {Key.G, New String() {"g", "G", "g", "g"}},
      {Key.H, New String() {"h", "H", "h", "h"}},
      {Key.I, New String() {"i", "I", "i", "i"}},
      {Key.J, New String() {"j", "J", "j", "j"}},
      {Key.K, New String() {"k", "K", "k", "k"}},
      {Key.L, New String() {"l", "L", "l", "l"}},
      {Key.M, New String() {"m", "M", "m", "m"}},
      {Key.N, New String() {"n", "N", "n", "n"}},
      {Key.O, New String() {"o", "O", "o", "o"}},
      {Key.P, New String() {"p", "P", "p", "p"}},
      {Key.Q, New String() {"q", "Q", "q", "q"}},
      {Key.R, New String() {"r", "R", "r", "r"}},
      {Key.S, New String() {"s", "S", "s", "s"}},
      {Key.T, New String() {"t", "T", "t", "t"}},
      {Key.U, New String() {"u", "U", "u", "u"}},
      {Key.V, New String() {"v", "V", "v", "v"}},
      {Key.W, New String() {"w", "W", "w", "w"}},
      {Key.X, New String() {"x", "X", "x", "x"}},
      {Key.Y, New String() {"y", "Y", "y", "y"}},
      {Key.Z, New String() {"z", "Z", "z", "z"}},
      {Key.K0, New String() {"0", ")", "0", "0"}},
      {Key.K1, New String() {"1", "!", "1", "1"}},
      {Key.K2, New String() {"2", """", "2", "2"}},
      {Key.K3, New String() {"3", "#", "3", "3"}},
      {Key.K4, New String() {"4", "$", "4", "4"}},
      {Key.K5, New String() {"5", "%", "5", "5"}},
      {Key.K6, New String() {"6", "^", "6", "6"}},
      {Key.K7, New String() {"7", "&", "7", "7"}},
      {Key.K8, New String() {"8", "*", "8", "8"}},
      {Key.K9, New String() {"9", "(", "9", "9"}},
      {Key.NP0, New String() {"0", "0", "0", "0"}},
      {Key.NP1, New String() {"1", "1", "1", "1"}},
      {Key.NP2, New String() {"2", "2", "2", "2"}},
      {Key.NP3, New String() {"3", "3", "3", "3"}},
      {Key.NP4, New String() {"4", "4", "4", "4"}},
      {Key.NP5, New String() {"5", "5", "5", "5"}},
      {Key.NP6, New String() {"6", "6", "6", "6"}},
      {Key.NP7, New String() {"7", "7", "7", "7"}},
      {Key.NP8, New String() {"8", "8", "8", "8"}},
      {Key.NP9, New String() {"9", "9", "9", "9"}},
      {Key.NP_MUL, New String() {"*", "*", "", ""}},
      {Key.NP_DIV, New String() {"/", "/", "", ""}},
      {Key.NP_ADD, New String() {"+", "+", "", ""}},
      {Key.NP_SUB, New String() {"-", "-", "", ""}},
      {Key.NP_DECIMAL, New String() {".", ".", "", ""}},
      {Key.PERIOD, New String() {".", ">", "", ""}},
      {Key.EQUALS, New String() {"=", "+", "", ""}},
      {Key.COMMA, New String() {",", "<", "", ""}},
      {Key.MINUS, New String() {"-", "_", "", ""}},
      {Key.SPACE, New String() {" ", " ", "", ""}},
      {Key.ENTER, New String() {vbLf, vbLf, vbLf, vbLf}},
      {Key.OEM_1, New String() {";", ":", "", ""}},
      {Key.OEM_2, New String() {"/", "?", "", ""}},
      {Key.OEM_3, New String() {"'", "@", "", ""}},
      {Key.OEM_4, New String() {"[", "{", "", ""}},
      {Key.OEM_5, New String() {"\", "|", "", ""}},
      {Key.OEM_6, New String() {"]", "}", "", ""}},
      {Key.OEM_7, New String() {"#", "~", "", ""}},
      {Key.TAB, New String() {vbTab, vbTab, vbTab, vbTab}},
      {Key.BACK, New String() {vbBack, vbBack, vbBack, vbBack}},
      {Key.DEL, New String() {"_X", "_X", "_X", "_X"}},
      {Key.LEFT, New String() {"_L", "_L", "_L", "_L"}},
      {Key.RIGHT, New String() {"_R", "_R", "_R", "_R"}},
      {Key.UP, New String() {"_U", "_U", "_U", "_U"}},
      {Key.DOWN, New String() {"_D", "_D", "_D", "_D"}}}

  End Sub

#Region "Additional"

  Public Shared Sub Swap(ByRef a As Integer, ByRef b As Integer)
    Dim t = a
    a = b
    b = t
  End Sub

  Public Shared Sub Swap(ByRef a As Single, ByRef b As Single)
    Dim t = a
    a = b
    b = t
  End Sub

  Public Shared Sub Swap(ByRef p1 As Pixel, ByRef p2 As Pixel)
    Dim n = p1.N
    p1.N = p2.N
    p2.N = n
  End Sub

#End Region

#Region "C++'isms"

  ' Since a lot of the olcPGE examples use `rand`,
  ' including similar functionality here to reduce
  ' constantly trying to translate C++ code to VB
  ' for this common scenario.

  Private ReadOnly m_random As New Random
  Protected Const RAND_MAX As Integer = 2147483647

  Protected ReadOnly Property Coin As Integer
    Get
      Return If(Rnd >= 0.5, 1, 0)
    End Get
  End Property

  Protected ReadOnly Property Rnd As Double
    Get
      Return m_random.NextDouble
    End Get
  End Property

  ' Provide for something *similar* to C++.
  Public ReadOnly Property Rand As Integer
    Get
      Return CInt(Fix(m_random.NextDouble * RAND_MAX))
    End Get
  End Property

#End Region

#Region "CGE"

  ' I've added these so that compatibility with CGE can be retained.

  Private Shared Function ConsoleColor2PixelColor(c As Color) As Pixel
    Select Case c
      Case Color.FgBlack : Return Presets.Black
      Case Color.FgDarkBlue : Return Presets.DarkBlue
      Case Color.FgDarkGreen : Return Presets.DarkGreen
      Case Color.FgDarkCyan : Return Presets.DarkCyan
      Case Color.FgDarkRed : Return Presets.DarkRed
      Case Color.FgDarkMagenta : Return Presets.DarkMagenta
      Case Color.FgDarkYellow : Return Presets.DarkYellow
      Case Color.FgGrey : Return Presets.Grey
      Case Color.FgDarkGrey : Return Presets.DarkGrey
      Case Color.FgBlue : Return Presets.Blue
      Case Color.FgGreen : Return Presets.Green
      Case Color.FgCyan : Return Presets.Cyan
      Case Color.FgRed : Return Presets.Red
      Case Color.FgMagenta : Return Presets.Magenta
      Case Color.FgYellow : Return Presets.Yellow
      Case Color.FgWhite : Return Presets.White
      Case Color.BgBlack : Return Presets.Black
      Case Color.BgDarkBlue : Return Presets.DarkBlue
      Case Color.BgDarkGreen : Return Presets.DarkGreen
      Case Color.BgDarkCyan : Return Presets.DarkCyan
      Case Color.BgDarkRed : Return Presets.DarkRed
      Case Color.BgDarkMagenta : Return Presets.DarkMagenta
      Case Color.BgDarkYellow : Return Presets.DarkYellow
      Case Color.BgGrey : Return Presets.Grey
      Case Color.BgDarkGrey : Return Presets.DarkGrey
      Case Color.BgBlue : Return Presets.Blue
      Case Color.BgGreen : Return Presets.Green
      Case Color.BgCyan : Return Presets.Cyan
      Case Color.BgRed : Return Presets.Red
      Case Color.BgMagenta : Return Presets.Magenta
      Case Color.BgYellow : Return Presets.Yellow
      Case Color.BgWhite : Return Presets.White
      Case Else
        Return Presets.White
    End Select
  End Function

  Public Function ConstructConsole(w As Integer, h As Integer, pw As Integer, ph As Integer) As Boolean
    Return Construct(w, h, pw, ph)
  End Function

  Protected Sub Fill(x1 As Integer, y1 As Integer, x2 As Integer, y2 As Integer, dummy As PixelType, c As Color)
    If dummy = PixelType.Half Then
    End If
    Dim w = (x2 - x1) + 1
    Dim h = (y2 - y1) + 1
    FillRect(x1, y1, w, h, ConsoleColor2PixelColor(c))
  End Sub

  Protected Sub FillCircle(x As Single, y As Single, radius As Single, dummy As PixelType, c As Color)
    If dummy = PixelType.Half Then
    End If
    FillCircle(CInt(Fix(x)), CInt(Fix(y)), CInt(Fix(radius)), ConsoleColor2PixelColor(c))
  End Sub

  Protected Sub FillCircle(x As Integer, y As Integer, radius As Single, dummy As PixelType, c As Color)
    If dummy = PixelType.Half Then
    End If
    FillCircle(x, y, CInt(Fix(radius)), ConsoleColor2PixelColor(c))
  End Sub

  Protected Sub DrawLine(x1 As Single, y1 As Single, x2 As Single, y2 As Single, dummy As PixelType, c As Color)
    If dummy = PixelType.Half Then
    End If
    DrawLine(CInt(Fix(x1)), CInt(Fix(y1)), CInt(Fix(x2)), CInt(Fix(y2)), ConsoleColor2PixelColor(c))
  End Sub

  Protected Sub DrawLine(x1 As Integer, y1 As Integer, x2 As Integer, y2 As Integer, dummy As PixelType, c As Color)
    If dummy = PixelType.Half Then
    End If
    DrawLine(x1, y1, x2, y2, ConsoleColor2PixelColor(c))
  End Sub

#End Region

End Class

''' <summary>Base class for engine extensions, like PGEX in olcPixelGameEngine 1.24. An extension reaches the running engine through <see cref="Pge"/>.</summary>
Public MustInherit Class PgeExtension

  ''' <summary>For an extension that takes no part in the program's frames.</summary>
  Protected Sub New()
  End Sub

  ''' <param name="hook">True to be called around <c>OnUserCreate</c> and <c>OnUserUpdate</c> (olcPixelGameEngine 2.x's <c>PGEX(true)</c>). The engine must already exist, which it does for an extension made as a field of the program's engine class.</param>
  Protected Sub New(hook As Boolean)
    If hook Then
      Dim engine = Singleton.CurrentPge()
      If engine Is Nothing Then Throw New InvalidOperationException("An extension that hooks the engine's frames must be made after the engine.")
      engine.AddExtension(Me)
    End If
  End Sub

  ''' <summary>Called just before the program's <c>OnUserCreate</c>.</summary>
  Protected Overridable Sub OnBeforeUserCreate()
  End Sub

  ''' <summary>Called after <c>OnUserCreate</c> succeeded.</summary>
  Protected Overridable Sub OnAfterUserCreate()
  End Sub

  ''' <summary>Called each frame before the program's <c>OnUserUpdate</c>; the elapsed time it will be given may be changed. Return True to take over the frame: the program's update is then skipped.</summary>
  Protected Overridable Function OnBeforeUserUpdate(ByRef elapsedTime As Single) As Boolean
    Return False
  End Function

  ''' <summary>Called each frame after the program's <c>OnUserUpdate</c> (or in its place).</summary>
  Protected Overridable Sub OnAfterUserUpdate(elapsedTime As Single)
  End Sub

  Friend Sub CallBeforeUserCreate()
    OnBeforeUserCreate()
  End Sub

  Friend Sub CallAfterUserCreate()
    OnAfterUserCreate()
  End Sub

  Friend Function CallBeforeUserUpdate(ByRef elapsedTime As Single) As Boolean
    Return OnBeforeUserUpdate(elapsedTime)
  End Function

  Friend Sub CallAfterUserUpdate(elapsedTime As Single)
    OnAfterUserUpdate(elapsedTime)
  End Sub

  ''' <summary>The engine instance, set when the <see cref="PixelGameEngine"/> is constructed (1.24: the protected static <c>pge</c>).</summary>
  Protected Shared ReadOnly Property Pge As PixelGameEngine
    Get
      Return Singleton.CurrentPge()
    End Get
  End Property

End Class

#Region "CGE"

Public Enum Color As Short
  FgBlack = &H0
  FgDarkBlue = &H1
  FgDarkGreen = &H2
  FgDarkCyan = &H3
  FgDarkRed = &H4
  FgDarkMagenta = &H5
  FgDarkYellow = &H6
  FgGrey = &H7
  FgDarkGrey = &H8
  FgBlue = &H9
  FgGreen = &HA
  FgCyan = &HB
  FgRed = &HC
  FgMagenta = &HD
  FgYellow = &HE
  FgWhite = &HF
#Disable Warning CA1069 ' Enums values should not be duplicated
  BgBlack = &H0
#Enable Warning CA1069 ' Enums values should not be duplicated
  BgDarkBlue = &H10
  BgDarkGreen = &H20
  BgDarkCyan = &H30
  BgDarkRed = &H40
  BgDarkMagenta = &H50
  BgDarkYellow = &H60
  BgGrey = &H70
  BgDarkGrey = &H80
  BgBlue = &H90
  BgGreen = &HA0
  BgCyan = &HB0
  BgRed = &HC0
  BgMagenta = &HD0
  BgYellow = &HE0
  BgWhite = &HF0
End Enum

Public Enum PixelType As Short
  Solid = &H2588
  ThreeQuarters = &H2593
  Half = &H2592
  Quarter = &H2591
End Enum

#End Region
