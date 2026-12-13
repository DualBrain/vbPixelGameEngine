Imports VbPixelGameEngine

' A backend with no window and no display: the smallest thing that satisfies IPlatform and IRenderer.
' It is also a template for writing your own. Read it next to docs/Backends.md.

''' <summary>
''' A platform without a window. Instead of operating system events it runs a script once per frame, and the script
''' reports input to the engine exactly as a real platform would.
''' </summary>
Friend NotInheritable Class HeadlessPlatform
  Implements IPlatform

  Private ReadOnly m_script As Action(Of IEngineHost, Integer)
  Private m_host As IEngineHost
  Private m_frame As Integer

  ''' <summary>What this platform tells the engine about running beside other engines.</summary>
  Public SupportsMultipleEngines As Boolean = True

  ''' <param name="script">Called at the start of every frame with the host and the frame number (from 1).</param>
  Public Sub New(script As Action(Of IEngineHost, Integer))
    m_script = script
  End Sub

  Public Function ApplicationStartUp(host As IEngineHost) As Boolean Implements IPlatform.ApplicationStartUp
    m_host = host ' Everything the platform learns about is reported through this
    If SupportsMultipleEngines Then host.SetSupportsMultipleEngines(True)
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
    ' There is no window. The size asked for is the size we "have", so there is nothing to change.
    Return True
  End Function

  Public Sub SetWindowTitle(title As String) Implements IPlatform.SetWindowTitle
  End Sub

  Public Sub StartSystemEventLoop() Implements IPlatform.StartSystemEventLoop
    ' There is no system event loop to run; returning at once is fine.
    ' The engine waits for its own thread to finish.
  End Sub

  Public Sub HandleSystemEvent() Implements IPlatform.HandleSystemEvent
    ' Called on the engine thread once per frame: this is where a real platform drains its event queue.
    m_frame += 1
    m_script?.Invoke(m_host, m_frame)
  End Sub

End Class

''' <summary>A renderer that does not draw: it keeps a copy of the last frame so the program can look at it.</summary>
Friend NotInheritable Class HeadlessRenderer
  Implements IRenderer

  ''' <summary>The last frame the engine showed, or Nothing before the first.</summary>
  Public ReadOnly Property LastFrame As Sprite

  ''' <summary>The number of frames the engine showed.</summary>
  Public ReadOnly Property FrameCount As Integer

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice
    Return True
  End Function

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame
    ' The engine reuses its frame, so keep a copy
    Dim copy As New Sprite(frame.Width, frame.Height)
    Array.Copy(frame.GetData, copy.GetData, frame.GetData.Length)
    _LastFrame = copy
    _FrameCount += 1
  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
  End Sub

End Class
