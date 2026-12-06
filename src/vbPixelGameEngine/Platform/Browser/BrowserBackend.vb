Imports System.IO
Imports System.Runtime.InteropServices
Imports Key = VbPixelGameEngine.PixelGameEngine.Key
Imports VbPixelGameEngine

' The engine in a web page: the "window" is a canvas, the keyboard and mouse are the page's events, and the browser decides
' when each frame is drawn. A browser never lets a program block, so this platform does not own a loop the engine can run:
' it implements IFrameCallbackDriver, and a task that waits for the next animation frame stands in for the loop.

''' <summary>A canvas in a web page, as a platform.</summary>
Public NotInheritable Class BrowserPlatform
  Implements IPlatform, IFrameCallbackDriver, IWindowControl, IWindowIcon

  ' The event types in pge.js
  Private Const MouseMove As Integer = 0
  Private Const MouseButton As Integer = 1
  Private Const MouseWheel As Integer = 2
  Private Const KeyEvent As Integer = 3
  Private Const KeyFocus As Integer = 4
  Private Const MouseFocus As Integer = 5
  Private Const FilesDropped As Integer = 6
  Private Const SizeChanged As Integer = 7

  Private m_host As IEngineHost
  Private ReadOnly m_keyMap As New Dictionary(Of Integer, Key)

  Public Shared ReadOnly Property Backend As Backend
    Get
      Return New Backend("Browser canvas", Function() New BrowserPlatform, Function() New BrowserRenderer)
    End Get
  End Property

  Public Function ApplicationStartUp(host As IEngineHost) As Boolean Implements IPlatform.ApplicationStartUp
    m_host = host
    BuildKeyMap()
    Return True
  End Function

  Public Sub ApplicationCleanUp() Implements IPlatform.ApplicationCleanUp
  End Sub

  Public Function ThreadStartUp() As Boolean Implements IPlatform.ThreadStartUp
    Return True
  End Function

  Public Sub ThreadCleanUp() Implements IPlatform.ThreadCleanUp
  End Sub

  Public Function CreateWindowPane(x As Integer, y As Integer, ByRef width As Integer, ByRef height As Integer, fullScreen As Boolean) As Boolean Implements IPlatform.CreateWindowPane
    BrowserInterop.Init(width, height)
    m_host.UpdateWindowSize(width, height)
    If m_host.WindowIcon IsNot Nothing Then SetWindowIcon(m_host.WindowIcon)
    Return True
  End Function

  ' A page's "window" is the canvas as it is shown, which the page sizes to fit (a resize arrives as an event). The display is the
  ' visible area of the page. The browser owns full screen (F11 in the browser itself), so nothing is toggled from here.
  Public ReadOnly Property IsFullScreen As Boolean Implements IWindowControl.IsFullScreen
    Get
      Return BrowserInterop.IsFullscreen()
    End Get
  End Property

  Public Sub ToggleFullScreen() Implements IWindowControl.ToggleFullScreen
  End Sub

  Public Function GetMonitorSize() As (Width As Integer, Height As Integer) Implements IWindowControl.GetMonitorSize
    Return BrowserInterop.Viewport()
  End Function

  ' The page decides the size, so the engine's request is answered with what the window really is
  Public Sub SetWindowClientSize(width As Integer, height As Integer) Implements IWindowControl.SetWindowClientSize
    Dim size = BrowserInterop.CanvasSize()
    If size.Width > 0 AndAlso size.Height > 0 Then m_host.UpdateWindowSize(size.Width, size.Height)
  End Sub

  ' A page has an icon of its own (its <link rel="icon">), so this backend only changes it when the application asks to; it
  ' leaves the page's alone otherwise, and Nothing puts the page's back. EngineIcon.RenderFor scales the application's icon.
  Public Sub SetWindowIcon(icon As Sprite) Implements IWindowIcon.SetWindowIcon
    BrowserInterop.SetIcon(If(icon Is Nothing, Array.Empty(Of Byte)(), EngineIcon.RenderFor(icon, 64)), 64)
  End Sub

  Public Sub SetWindowTitle(title As String) Implements IPlatform.SetWindowTitle
    BrowserInterop.SetTitle(title)
  End Sub

  ' Nothing to run: the page delivers its events and HandleSystemEvent collects them
  Public Sub StartSystemEventLoop() Implements IPlatform.StartSystemEventLoop
  End Sub

  Public Sub HandleSystemEvent() Implements IPlatform.HandleSystemEvent
    Dim events = BrowserInterop.DrainEvents()
    For i = 0 To events.Length - 3 Step 3
      Dim a = events(i + 1)
      Dim b = events(i + 2)
      Select Case events(i)
        Case MouseMove : m_host.UpdateMouse(a, b)
        Case MouseButton : m_host.UpdateMouseButton(a, b = 1)
        Case MouseWheel : m_host.UpdateMouseWheel(a)
        Case KeyEvent
          Dim key As Key
          If m_keyMap.TryGetValue(a, key) Then m_host.UpdateKey(key, b = 1)
        Case KeyFocus : m_host.UpdateKeyFocus(a = 1)
        Case MouseFocus : m_host.UpdateMouseFocus(a = 1)
        Case FilesDropped : ReceiveDroppedFiles()
        Case SizeChanged : m_host.UpdateWindowSize(a, b)
      End Select
    Next
  End Sub

  ' A page has no folders to drag from: what was dropped is bytes in the browser. They are written to a "dropped" folder in the
  ' runtime's in-memory file system, so the game gets what it would on a desktop: paths of files it can open.
  Private Sub ReceiveDroppedFiles()
    Dim count = BrowserInterop.TakeDropped()
    If count = 0 Then Return
    Directory.CreateDirectory("dropped")
    Dim paths As New List(Of String)
    For i = 0 To count - 1
      Dim path = System.IO.Path.GetFullPath(System.IO.Path.Combine("dropped", System.IO.Path.GetFileName(BrowserInterop.DroppedName(i))))
      File.WriteAllBytes(path, BrowserInterop.DroppedBytes(i))
      paths.Add(path)
    Next
    m_host.UpdateFilesDropped(paths)
  End Sub

  ' The frame loop: run a frame, then wait for the browser's next one. This returns as soon as the loop is started
  Public Sub StartFrames(runner As IFrameRunner, finished As Action) Implements IFrameCallbackDriver.StartFrames
    RunFrames(runner, finished)
  End Sub

  Private Async Sub RunFrames(runner As IFrameRunner, finished As Action)
    Try
      Do While runner.Frame()
        Sound.Pump() ' a page has no sound thread: this mixes what the sound output is short of
        Await BrowserInterop.NextFrame()
      Loop
      finished()
    Catch ex As Exception
      Console.Error.WriteLine(ex.ToString())
    End Try
  End Sub

  ' The browser's key codes (KeyboardEvent.keyCode, which match the Windows virtual key codes)
  Private Sub BuildKeyMap()
    For i = 0 To 25 : m_keyMap(65 + i) = CType(Key.A + i, Key) : Next
    For i = 0 To 9 : m_keyMap(48 + i) = CType(Key.K0 + i, Key) : Next
    For i = 0 To 11 : m_keyMap(112 + i) = CType(Key.F1 + i, Key) : Next
    For i = 0 To 9 : m_keyMap(96 + i) = CType(Key.NP0 + i, Key) : Next
    m_keyMap(27) = Key.ESCAPE : m_keyMap(8) = Key.BACK : m_keyMap(9) = Key.TAB : m_keyMap(13) = Key.ENTER : m_keyMap(32) = Key.SPACE
    m_keyMap(20) = Key.CAPS_LOCK : m_keyMap(19) = Key.PAUSE : m_keyMap(145) = Key.SCROLL
    m_keyMap(16) = Key.SHIFT : m_keyMap(17) = Key.CTRL : m_keyMap(18) = Key.ALT
    m_keyMap(38) = Key.UP : m_keyMap(40) = Key.DOWN : m_keyMap(37) = Key.LEFT : m_keyMap(39) = Key.RIGHT
    m_keyMap(36) = Key.HOME : m_keyMap(35) = Key.[END] : m_keyMap(33) = Key.PGUP : m_keyMap(34) = Key.PGDN
    m_keyMap(45) = Key.INS : m_keyMap(46) = Key.DEL
    m_keyMap(106) = Key.NP_MUL : m_keyMap(111) = Key.NP_DIV : m_keyMap(107) = Key.NP_ADD : m_keyMap(109) = Key.NP_SUB : m_keyMap(110) = Key.NP_DECIMAL
    m_keyMap(189) = Key.MINUS : m_keyMap(187) = Key.EQUALS : m_keyMap(188) = Key.COMMA : m_keyMap(190) = Key.PERIOD
    m_keyMap(186) = Key.OEM_1 : m_keyMap(191) = Key.OEM_2 : m_keyMap(192) = Key.OEM_3 : m_keyMap(219) = Key.OEM_4
    m_keyMap(220) = Key.OEM_5 : m_keyMap(221) = Key.OEM_6 : m_keyMap(222) = Key.OEM_7
  End Sub

End Class

''' <summary>Hands each frame to the canvas.</summary>
Public NotInheritable Class BrowserRenderer
  Implements IRenderer

  Private m_bytes As Byte()

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice
    Return TypeOf platform Is BrowserPlatform
  End Function

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame
    ' The engine's pixels are R,G,B,A bytes, which is what the canvas wants
    Dim pixels = frame.GetData
    If m_bytes Is Nothing OrElse m_bytes.Length <> pixels.Length * 4 Then m_bytes = New Byte(pixels.Length * 4 - 1) {}
    MemoryMarshal.AsBytes(pixels.AsSpan()).CopyTo(m_bytes.AsSpan())
    BrowserInterop.Present(m_bytes, frame.Width, frame.Height, view.ViewX, view.ViewY, view.ViewWidth, view.ViewHeight)
  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    BrowserInterop.Clear()
  End Sub

End Class
