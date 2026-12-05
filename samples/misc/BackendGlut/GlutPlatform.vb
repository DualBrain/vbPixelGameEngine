Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

' A platform on GLUT (freeglut on Windows and Linux, GLUT.framework on macOS), the platform olcPixelGameEngine uses on
' macOS. GLUT owns the main loop and calls back into the program, so this platform implements IFrameDriver: the window,
' the OpenGL context and the game all run on the main thread. GLUT makes the OpenGL context itself, so the renderer
' (Gl1Renderer with GlutContext) only draws into it.
'
' GLUT is not part of the library. Linux needs libglut (package freeglut3 / libglut3.12), Windows needs freeglut.dll
' next to the program, and macOS already has the framework.

''' <summary>The window, input and main loop, from GLUT.</summary>
Friend NotInheritable Class GlutPlatform
  Implements IPlatform, IFrameDriver

  Private Const GLUT_RGBA As UInteger = 0
  Private Const GLUT_DOUBLE As UInteger = 2
  Private Const GLUT_DOWN As Integer = 0
  Private Const GLUT_ENTERED As Integer = 1
  Private Const GLUT_ACTIVE_SHIFT As Integer = 1
  Private Const GLUT_ACTIVE_CTRL As Integer = 2
  Private Const GLUT_ACTION_ON_WINDOW_CLOSE As UInteger = &H1F9
  Private Const GLUT_ACTION_CONTINUE_EXECUTION As Integer = 2

  <DllImport("glut")> Private Shared Sub glutInit(ByRef argc As Integer, argv As IntPtr())
  End Sub
  <DllImport("glut")> Private Shared Sub glutInitDisplayMode(mode As UInteger)
  End Sub
  <DllImport("glut")> Private Shared Sub glutInitWindowPosition(x As Integer, y As Integer)
  End Sub
  <DllImport("glut")> Private Shared Sub glutInitWindowSize(width As Integer, height As Integer)
  End Sub
  <DllImport("glut")> Private Shared Function glutCreateWindow(<MarshalAs(UnmanagedType.LPStr)> title As String) As Integer
  End Function
  <DllImport("glut")> Private Shared Sub glutSetWindowTitle(<MarshalAs(UnmanagedType.LPStr)> title As String)
  End Sub
  <DllImport("glut")> Private Shared Sub glutMainLoop()
  End Sub
  <DllImport("glut")> Private Shared Sub glutIgnoreKeyRepeat(ignore As Integer)
  End Sub
  <DllImport("glut")> Private Shared Function glutGetModifiers() As Integer
  End Function
  <DllImport("glut")> Private Shared Sub glutDisplayFunc(callback As VoidCallback)
  End Sub
  <DllImport("glut")> Private Shared Sub glutIdleFunc(callback As VoidCallback)
  End Sub
  <DllImport("glut")> Private Shared Sub glutReshapeFunc(callback As SizeCallback)
  End Sub
  <DllImport("glut")> Private Shared Sub glutKeyboardFunc(callback As KeyCallback)
  End Sub
  <DllImport("glut")> Private Shared Sub glutKeyboardUpFunc(callback As KeyCallback)
  End Sub
  <DllImport("glut")> Private Shared Sub glutSpecialFunc(callback As KeyCallback)
  End Sub
  <DllImport("glut")> Private Shared Sub glutSpecialUpFunc(callback As KeyCallback)
  End Sub
  <DllImport("glut")> Private Shared Sub glutMouseFunc(callback As MouseCallback)
  End Sub
  <DllImport("glut")> Private Shared Sub glutMotionFunc(callback As SizeCallback)
  End Sub
  <DllImport("glut")> Private Shared Sub glutPassiveMotionFunc(callback As SizeCallback)
  End Sub
  <DllImport("glut")> Private Shared Sub glutEntryFunc(callback As StateCallback)
  End Sub

  ' freeglut extensions; Apple's GLUT has neither, so they are looked up when needed
  <DllImport("glut")> Private Shared Sub glutSetOption(what As UInteger, value As Integer)
  End Sub
  <DllImport("glut")> Private Shared Sub glutCloseFunc(callback As VoidCallback)
  End Sub
  <DllImport("glut")> Private Shared Sub glutLeaveMainLoop()
  End Sub

  Private Delegate Sub VoidCallback()
  Private Delegate Sub SizeCallback(x As Integer, y As Integer)
  Private Delegate Sub StateCallback(state As Integer)
  Private Delegate Sub KeyCallback(key As Integer, x As Integer, y As Integer)
  Private Delegate Sub MouseCallback(button As Integer, state As Integer, x As Integer, y As Integer)

  ' GLUT keeps these pointers, so the delegates must stay alive as long as the window does
  Private ReadOnly m_display As VoidCallback = AddressOf OnDisplay
  Private ReadOnly m_idle As VoidCallback = AddressOf OnIdle
  Private ReadOnly m_close As VoidCallback = AddressOf OnClose
  Private ReadOnly m_reshape As SizeCallback = AddressOf OnReshape
  Private ReadOnly m_motion As SizeCallback = AddressOf OnMotion
  Private ReadOnly m_entry As StateCallback = AddressOf OnEntry
  Private ReadOnly m_keyDown As KeyCallback = Sub(key, x, y) OnKey(MapKey(key), True)
  Private ReadOnly m_keyUp As KeyCallback = Sub(key, x, y) OnKey(MapKey(key), False)
  Private ReadOnly m_specialDown As KeyCallback = Sub(key, x, y) OnKey(MapSpecialKey(key), True)
  Private ReadOnly m_specialUp As KeyCallback = Sub(key, x, y) OnKey(MapSpecialKey(key), False)
  Private ReadOnly m_mouse As MouseCallback = AddressOf OnMouse

  Private m_host As IEngineHost
  Private m_runner As IFrameRunner
  Private m_shift As Boolean
  Private m_ctrl As Boolean
  Private m_leaving As Boolean

  Public Function ApplicationStartUp(host As IEngineHost) As Boolean Implements IPlatform.ApplicationStartUp
    m_host = host
    Dim argc = 1
    glutInit(argc, {Marshal.StringToHGlobalAnsi("game"), IntPtr.Zero})
    glutInitDisplayMode(GLUT_RGBA Or GLUT_DOUBLE)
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

    glutInitWindowPosition(x, y)
    glutInitWindowSize(width, height)
    glutCreateWindow("")

    glutIgnoreKeyRepeat(1) ' the engine makes its own key repeats
    glutDisplayFunc(m_display)
    glutIdleFunc(m_idle)
    glutReshapeFunc(m_reshape)
    glutKeyboardFunc(m_keyDown)
    glutKeyboardUpFunc(m_keyUp)
    glutSpecialFunc(m_specialDown)
    glutSpecialUpFunc(m_specialUp)
    glutMouseFunc(m_mouse)
    glutMotionFunc(m_motion)
    glutPassiveMotionFunc(m_motion)
    glutEntryFunc(m_entry)

    ' freeglut would end the process when the window is closed; keep control so the game can shut down
    Try
      glutSetOption(GLUT_ACTION_ON_WINDOW_CLOSE, GLUT_ACTION_CONTINUE_EXECUTION)
      glutCloseFunc(m_close)
    Catch ex As EntryPointNotFoundException
    End Try

    m_host.UpdateWindowSize(width, height)
    m_host.UpdateKeyFocus(True)
    Return True

  End Function

  Public Sub SetWindowTitle(title As String) Implements IPlatform.SetWindowTitle
    glutSetWindowTitle(title)
  End Sub

  ' GLUT runs the loop from RunFrames instead
  Public Sub StartSystemEventLoop() Implements IPlatform.StartSystemEventLoop
  End Sub

  ' GLUT delivers events through callbacks inside its main loop
  Public Sub HandleSystemEvent() Implements IPlatform.HandleSystemEvent
  End Sub

  Public Sub RunFrames(runner As IFrameRunner) Implements IFrameDriver.RunFrames
    m_runner = runner
    glutMainLoop()
  End Sub

  ''' <summary>Makes GLUT's loop return (freeglut only; Apple's GLUT has no way to leave its loop).</summary>
  Private Sub LeaveMainLoop()
    If m_leaving Then Return
    m_leaving = True
    Try
      glutLeaveMainLoop()
    Catch ex As EntryPointNotFoundException
      ' Apple's glutMainLoop never returns, so the process ends here
      Environment.Exit(0)
    End Try
  End Sub

  Private Sub OnDisplay()
    ' the engine draws each frame from the idle callback
  End Sub

  Private Sub OnIdle()
    If m_leaving Then Return
    If Not m_runner.Frame() Then LeaveMainLoop()
  End Sub

  Private Sub OnClose()
    ' The window is about to go: let the game finish while it still has a drawing surface
    m_host.Terminate()
    Dim unused = m_runner.Frame()
    LeaveMainLoop()
  End Sub

  Private Sub OnReshape(width As Integer, height As Integer)
    m_host.UpdateWindowSize(width, height)
  End Sub

  Private Sub OnMotion(x As Integer, y As Integer)
    m_host.UpdateMouse(x, y)
  End Sub

  Private Sub OnEntry(state As Integer)
    m_host.UpdateMouseFocus(state = GLUT_ENTERED)
  End Sub

  Private Sub OnMouse(button As Integer, state As Integer, x As Integer, y As Integer)
    m_host.UpdateMouse(x, y)
    Dim pressed = (state = GLUT_DOWN)
    Select Case button
      Case 0 : m_host.UpdateMouseButton(0, pressed) ' left
      Case 2 : m_host.UpdateMouseButton(1, pressed) ' right
      Case 1 : m_host.UpdateMouseButton(2, pressed) ' middle
      Case 3 : If pressed Then m_host.UpdateMouseWheel(120) ' freeglut reports the wheel as buttons 3 and 4
      Case 4 : If pressed Then m_host.UpdateMouseWheel(-120)
    End Select
    UpdateModifiers()
  End Sub

  Private Sub OnKey(key As PixelGameEngine.Key, pressed As Boolean)
    If key <> PixelGameEngine.Key.NONE Then m_host.UpdateKey(key, pressed)
    UpdateModifiers()
  End Sub

  ' GLUT has no events for Shift and Control, only their state while another event arrives
  Private Sub UpdateModifiers()
    Dim modifiers = glutGetModifiers()
    Dim shift = (modifiers And GLUT_ACTIVE_SHIFT) <> 0
    Dim ctrl = (modifiers And GLUT_ACTIVE_CTRL) <> 0
    If shift <> m_shift Then m_shift = shift : m_host.UpdateKey(PixelGameEngine.Key.SHIFT, shift)
    If ctrl <> m_ctrl Then m_ctrl = ctrl : m_host.UpdateKey(PixelGameEngine.Key.CTRL, ctrl)
  End Sub

  Private Shared Function MapKey(code As Integer) As PixelGameEngine.Key
    Select Case code
      Case AscW("a") To AscW("z") : Return CType(PixelGameEngine.Key.A + code - AscW("a"), PixelGameEngine.Key)
      Case AscW("A") To AscW("Z") : Return CType(PixelGameEngine.Key.A + code - AscW("A"), PixelGameEngine.Key)
      Case AscW("0") To AscW("9") : Return CType(PixelGameEngine.Key.K0 + code - AscW("0"), PixelGameEngine.Key)
      Case 8 : Return PixelGameEngine.Key.BACK
      Case 9 : Return PixelGameEngine.Key.TAB
      Case 13 : Return PixelGameEngine.Key.ENTER
      Case 27 : Return PixelGameEngine.Key.ESCAPE
      Case 32 : Return PixelGameEngine.Key.SPACE
      Case 127 : Return PixelGameEngine.Key.DEL
      Case AscW(",") : Return PixelGameEngine.Key.COMMA
      Case AscW(".") : Return PixelGameEngine.Key.PERIOD
      Case AscW("-") : Return PixelGameEngine.Key.MINUS
      Case AscW("=") : Return PixelGameEngine.Key.EQUALS
      Case Else : Return PixelGameEngine.Key.NONE
    End Select
  End Function

  Private Shared Function MapSpecialKey(code As Integer) As PixelGameEngine.Key
    Select Case code
      Case 1 To 12 : Return CType(PixelGameEngine.Key.F1 + code - 1, PixelGameEngine.Key)
      Case 100 : Return PixelGameEngine.Key.LEFT
      Case 101 : Return PixelGameEngine.Key.UP
      Case 102 : Return PixelGameEngine.Key.RIGHT
      Case 103 : Return PixelGameEngine.Key.DOWN
      Case 104 : Return PixelGameEngine.Key.PGUP
      Case 105 : Return PixelGameEngine.Key.PGDN
      Case 106 : Return PixelGameEngine.Key.HOME
      Case 107 : Return PixelGameEngine.Key.[END]
      Case 108 : Return PixelGameEngine.Key.INS
      Case Else : Return PixelGameEngine.Key.NONE
    End Select
  End Function

End Class
