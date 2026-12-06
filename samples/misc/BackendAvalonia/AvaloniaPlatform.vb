Imports System.Threading
Imports Avalonia
Imports Avalonia.Controls
Imports Avalonia.Input
Imports Avalonia.Platform.Storage
Imports Avalonia.Styling
Imports Avalonia.Threading
Imports Avalonia.Themes.Fluent
Imports VbPixelGameEngine

' An Avalonia backend for the engine, written entirely outside the library: the library knows nothing about Avalonia.
' The engine's screen becomes a PixelScreen control (see PixelScreen.vb) in an ordinary Avalonia window, so the same code runs
' wherever Avalonia does: Windows, Linux (X11) and macOS.
'
' Avalonia wants to own the main thread and its event loop, and the window and the game have to stay on that one thread. That is
' what IFrameDriver is for (GLUT and SDL on macOS work the same way): the engine runs everything on the main thread, and
' RunFrames runs Avalonia's loop, calling the engine once for each frame the display shows.
'
' No XAML is used. Avalonia's XAML needs a code generator that Visual Basic projects do not get, but everything XAML does can be
' written as code, which is all this takes: a window with one control in it.

''' <summary>The application object Avalonia needs. It only has to say which theme the window is drawn with.</summary>
Friend NotInheritable Class PgeApplication
  Inherits Application

  Public Overrides Sub Initialize()
    Styles.Add(New FluentTheme())
    RequestedThemeVariant = ThemeVariant.Dark
  End Sub

End Class

''' <summary>An Avalonia window drawn with a bitmap. Choose it with <c>game.Backend = AvaloniaPlatform.Backend</c>.</summary>
Friend NotInheritable Class AvaloniaPlatform
  Implements IPlatform, IRenderer, IFrameDriver, IWindowControl, IWindowPlacement, IWindowIcon, ILockKeys

  ''' <summary>The backend to give to the engine.</summary>
  Public Shared ReadOnly Property Backend As New Backend("Avalonia", Function() New AvaloniaPlatform, Function() CType(s_current, IRenderer))

  ' The platform and the renderer are the same object, so the second factory hands back the first one's result
  Private Shared s_current As AvaloniaPlatform

  Private m_host As IEngineHost
  Private m_window As Window
  Private m_screen As PixelScreen
  Private m_runner As IFrameRunner
  Private m_stop As CancellationTokenSource
  Private m_title As String = "vbPixelGameEngine"

  Public Sub New()
    s_current = Me
  End Sub

#Region "IPlatform"

  Public Function ApplicationStartUp(host As IEngineHost) As Boolean Implements IPlatform.ApplicationStartUp
    m_host = host
    Return True
  End Function

  Public Sub ApplicationCleanUp() Implements IPlatform.ApplicationCleanUp
  End Sub

  Public Function ThreadStartUp() As Boolean Implements IPlatform.ThreadStartUp
    Return m_window IsNot Nothing
  End Function

  Public Sub ThreadCleanUp() Implements IPlatform.ThreadCleanUp
    If m_window IsNot Nothing Then m_window.Close()
    m_window = Nothing
  End Sub

  Public Function CreateWindowPane(x As Integer, y As Integer, ByRef width As Integer, ByRef height As Integer, fullScreen As Boolean) As Boolean Implements IPlatform.CreateWindowPane

    ' Start Avalonia without handing it the program: this backend runs its loop itself, from RunFrames
    Try
      AppBuilder.Configure(Of PgeApplication)().UsePlatformDetect().SetupWithoutStarting()
    Catch ex As Exception
      Console.WriteLine($"Avalonia could not start: {ex.Message}")
      Return False
    End Try

    m_screen = New PixelScreen()
    m_window = New Window With {
      .Title = m_title,
      .Content = m_screen,
      .Background = Media.Brushes.Black,
      .WindowStartupLocation = WindowStartupLocation.Manual,
      .Position = New PixelPoint(x, y),
      .CanResize = True
    }
    If fullScreen Then m_window.WindowState = WindowState.FullScreen
    SetWindowIcon(m_host.WindowIcon)

    AddHandler m_window.Closed, AddressOf OnClosed
    AddHandler m_window.Activated, Sub(s, e) m_host.UpdateKeyFocus(True)
    AddHandler m_window.Deactivated, Sub(s, e) m_host.UpdateKeyFocus(False)
    AddHandler m_window.KeyDown, Sub(s, e) OnKey(e, True)
    AddHandler m_window.KeyUp, Sub(s, e) OnKey(e, False)
    AddHandler m_screen.PointerMoved, AddressOf OnPointerMoved
    AddHandler m_screen.PointerPressed, AddressOf OnPointerPressed
    AddHandler m_screen.PointerReleased, AddressOf OnPointerReleased
    AddHandler m_screen.PointerWheelChanged, AddressOf OnPointerWheel
    AddHandler m_screen.PointerEntered, Sub(s, e) m_host.UpdateMouseFocus(True)
    AddHandler m_screen.PointerExited, Sub(s, e) m_host.UpdateMouseFocus(False)
    AddHandler m_screen.SizeChanged, AddressOf OnScreenSizeChanged

    ' Files dropped on the window go to the engine (OnUserFilesDropped)
    DragDrop.SetAllowDrop(m_screen, True)
    m_screen.AddHandler(DragDrop.DragOverEvent, Sub(s, e) e.DragEffects = If(e.DataTransfer.Contains(DataFormat.File), DragDropEffects.Copy, DragDropEffects.None))
    m_screen.AddHandler(DragDrop.DropEvent, AddressOf OnDrop)

    ' The window is sized in Avalonia's units; the engine asked for pixels, so the display's scaling matters. It is only known
    ' once the window exists, so show it first, then size it, and tell the engine the size it really got.
    m_window.Show()
    Dim scaling = m_window.RenderScaling
    m_window.Width = width / scaling
    m_window.Height = height / scaling
    If Not fullScreen Then
      width = CInt(Math.Round(m_window.ClientSize.Width * scaling))
      height = CInt(Math.Round(m_window.ClientSize.Height * scaling))
    End If

    Return True

  End Function

  ' A window made by a backend gets no icon unless it sets one. This one passes on the application's (SetWindowIcon) through
  ' EngineIcon.RenderFor, which draws the engine's own (the three blocks of the logo) when there is none, so no icon file is needed.
  Public Sub SetWindowIcon(icon As Sprite) Implements IWindowIcon.SetWindowIcon
    If m_window Is Nothing Then Return
    Const size = 64
    Dim rgba = EngineIcon.RenderFor(icon, size)
    Dim bitmap As New Media.Imaging.WriteableBitmap(New PixelSize(size, size), New Vector(96, 96), Platform.PixelFormat.Rgba8888, Platform.AlphaFormat.Unpremul)
    Using locked = bitmap.Lock()
      System.Runtime.InteropServices.Marshal.Copy(rgba, 0, locked.Address, rgba.Length)
    End Using
    Dim windowIcon = New WindowIcon(bitmap)
    ' Avalonia's window is for its own thread
    If Avalonia.Threading.Dispatcher.UIThread.CheckAccess() Then
      m_window.Icon = windowIcon
    Else
      Avalonia.Threading.Dispatcher.UIThread.Post(Sub() m_window.Icon = windowIcon)
    End If
  End Sub

  Public Sub SetWindowTitle(title As String) Implements IPlatform.SetWindowTitle
    m_title = title
    If m_window IsNot Nothing Then m_window.Title = title
  End Sub

  Public Sub StartSystemEventLoop() Implements IPlatform.StartSystemEventLoop
    ' Not used: RunFrames runs the loop
  End Sub

  Public Sub HandleSystemEvent() Implements IPlatform.HandleSystemEvent
    ' Not used: Avalonia delivers its events from its own loop, and the handlers above pass them on
  End Sub

#End Region

#Region "IFrameDriver"

  Public Sub RunFrames(runner As IFrameRunner) Implements IFrameDriver.RunFrames

    m_runner = runner
    m_stop = New CancellationTokenSource()

    ' Ask for a frame each time the display is ready for one. The engine decides when the game is over (the user closed the
    ' window, or OnUserUpdate returned False); either way the window is closed and the loop below ends.
    RequestFrame()

    Dispatcher.UIThread.MainLoop(m_stop.Token)

  End Sub

  Private Sub RequestFrame()
    Dim top = TopLevel.GetTopLevel(m_window)
    If top IsNot Nothing Then top.RequestAnimationFrame(AddressOf OnFrame)
  End Sub

  Private Sub OnFrame(time As TimeSpan)
    If m_stop.IsCancellationRequested Then Return
    If m_runner.Frame() Then
      RequestFrame()
    Else
      m_stop.Cancel()
    End If
  End Sub

  Private Sub OnClosed(sender As Object, e As EventArgs)
    ' The user closed the window: the engine finishes the frame it is in, and the loop ends
    m_host.Terminate()
    m_stop?.Cancel()
  End Sub

#End Region

#Region "Input"

  Private Sub OnKey(e As KeyEventArgs, pressed As Boolean)
    Dim mapped As VbPixelGameEngine.PixelGameEngine.Key
    If AvaloniaKeys.TryMap(e.Key, mapped) Then
      ' The engine makes its own key repeats, and ignores the repeats Avalonia sends while a key is held
      m_host.UpdateKey(mapped, pressed)
      e.Handled = True
    End If
  End Sub

  ' The mouse is reported in pixels of the window, not Avalonia's units
  Private Function Pixels(e As PointerEventArgs) As (X As Integer, Y As Integer)
    Dim p = e.GetPosition(m_screen)
    Dim scaling = m_screen.Scaling
    Return (CInt(Math.Floor(p.X * scaling)), CInt(Math.Floor(p.Y * scaling)))
  End Function

  Private Sub OnPointerMoved(sender As Object, e As PointerEventArgs)
    Dim p = Pixels(e)
    m_host.UpdateMouse(p.X, p.Y)
  End Sub

  Private Sub OnPointerPressed(sender As Object, e As PointerPressedEventArgs)
    Dim p = Pixels(e)
    m_host.UpdateMouse(p.X, p.Y)
    ' Capturing means the release is seen even when the button goes up outside the window
    e.Pointer.Capture(m_screen)
    Select Case e.GetCurrentPoint(m_screen).Properties.PointerUpdateKind
      Case PointerUpdateKind.LeftButtonPressed : m_host.UpdateMouseButton(0, True)
      Case PointerUpdateKind.RightButtonPressed : m_host.UpdateMouseButton(1, True)
      Case PointerUpdateKind.MiddleButtonPressed : m_host.UpdateMouseButton(2, True)
    End Select
  End Sub

  Private Sub OnPointerReleased(sender As Object, e As PointerReleasedEventArgs)
    Select Case e.InitialPressMouseButton
      Case MouseButton.Left : m_host.UpdateMouseButton(0, False)
      Case MouseButton.Right : m_host.UpdateMouseButton(1, False)
      Case MouseButton.Middle : m_host.UpdateMouseButton(2, False)
    End Select
    e.Pointer.Capture(Nothing)
  End Sub

  Private Sub OnPointerWheel(sender As Object, e As PointerWheelEventArgs)
    ' One notch is a delta of 1; the engine counts 120 to a notch
    m_host.UpdateMouseWheel(CInt(Math.Round(e.Delta.Y * 120)))
  End Sub

  Private Sub OnDrop(sender As Object, e As DragEventArgs)
    Dim paths As New List(Of String)
    For Each item In If(e.DataTransfer.TryGetFiles(), Array.Empty(Of IStorageItem)())
      Dim path = item.TryGetLocalPath()
      If path IsNot Nothing Then paths.Add(path)
    Next
    If paths.Count > 0 Then m_host.UpdateFilesDropped(paths)
    e.Handled = True
  End Sub

  Private Sub OnScreenSizeChanged(sender As Object, e As SizeChangedEventArgs)
    Dim scaling = m_screen.Scaling
    m_host.UpdateWindowSize(CInt(Math.Round(e.NewSize.Width * scaling)), CInt(Math.Round(e.NewSize.Height * scaling)))
  End Sub

#End Region

#Region "IRenderer"

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice
    ' This renderer only draws into its own window. (Avalonia presents in step with the display, so vsync is always on.)
    Return ReferenceEquals(platform, Me) AndAlso m_screen IsNot Nothing
  End Function

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame
    m_screen.Show(frame, view)
  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    m_screen?.Clear()
  End Sub

#End Region

#Region "ILockKeys"

  Public Function TryGetLockKeyState(lockKey As LockKey, ByRef isOn As Boolean) As Boolean Implements ILockKeys.TryGetLockKeyState
    Return LockKeys.TryGet(lockKey, isOn)
  End Function

#End Region

#Region "IWindowControl"

  Public ReadOnly Property IsFullScreen As Boolean Implements IWindowControl.IsFullScreen
    Get
      Return m_window IsNot Nothing AndAlso m_window.WindowState = WindowState.FullScreen
    End Get
  End Property

  Public Sub ToggleFullScreen() Implements IWindowControl.ToggleFullScreen
    If m_window Is Nothing Then Return
    m_window.WindowState = If(IsFullScreen, WindowState.Normal, WindowState.FullScreen)
  End Sub

  Public Function GetMonitorSize() As (Width As Integer, Height As Integer) Implements IWindowControl.GetMonitorSize
    Dim screen = m_window?.Screens?.ScreenFromWindow(m_window)
    If screen Is Nothing Then Return (0, 0)
    Return (screen.Bounds.Width, screen.Bounds.Height)
  End Function

  Public Sub SetWindowClientSize(width As Integer, height As Integer) Implements IWindowControl.SetWindowClientSize
    If m_window Is Nothing Then Return
    Dim scaling = m_window.RenderScaling
    m_window.Width = width / scaling
    m_window.Height = height / scaling
  End Sub

#End Region

#Region "IWindowPlacement"

  ' The game runs on the UI thread here (the platform is an IFrameDriver), so the window can be used directly.

  ' Where the client area (the control that fills the window) is on the screen, in pixels
  Public Function GetWindowPosition() As (X As Integer, Y As Integer) Implements IWindowPlacement.GetWindowPosition
    If m_screen Is Nothing OrElse m_window Is Nothing Then Return (0, 0)
    Dim origin = m_screen.PointToScreen(New Point(0, 0))
    Return (origin.X, origin.Y)
  End Function

  Public Function SetWindowPlacement(x As Integer, y As Integer, width As Integer, height As Integer) As Boolean Implements IWindowPlacement.SetWindowPlacement
    If m_window Is Nothing OrElse width < 1 OrElse height < 1 Then Return False
    If IsFullScreen Then ToggleFullScreen()
    SetWindowClientSize(width, height)
    ' Window.Position is where the frame goes: put it there, then correct by how far the client area ended up from where it was asked
    m_window.Position = New PixelPoint(x, y)
    For attempt = 0 To 2
      Dim actual = GetWindowPosition()
      If actual.X = x AndAlso actual.Y = y Then Exit For
      m_window.Position = New PixelPoint(m_window.Position.X + x - actual.X, m_window.Position.Y + y - actual.Y)
    Next
    Return True
  End Function

  Public Function ShowWindowFrame(show As Boolean) As Boolean Implements IWindowPlacement.ShowWindowFrame
    If m_window Is Nothing Then Return False
    If IsFullScreen Then ToggleFullScreen()
    ' Without its decorations the client area keeps its size, and the window moves so that it keeps its place
    Dim before = GetWindowPosition()
    Dim scaling = m_window.RenderScaling
    Dim clientWidth = CInt(Math.Round(m_screen.Bounds.Width * scaling)), clientHeight = CInt(Math.Round(m_screen.Bounds.Height * scaling))
    m_window.WindowDecorations = If(show, WindowDecorations.Full, WindowDecorations.None)
    SetWindowClientSize(clientWidth, clientHeight)
    For attempt = 0 To 2
      Dim actual = GetWindowPosition()
      If actual.X = before.X AndAlso actual.Y = before.Y Then Exit For
      m_window.Position = New PixelPoint(m_window.Position.X + before.X - actual.X, m_window.Position.Y + before.Y - actual.Y)
    Next
    Return True
  End Function

#End Region

End Class
