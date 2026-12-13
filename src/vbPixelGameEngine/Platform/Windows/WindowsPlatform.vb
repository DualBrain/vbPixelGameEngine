Imports System.Runtime.InteropServices
Imports Key = VbPixelGameEngine.PixelGameEngine.Key

''' <summary>
''' The built-in Windows platform: a Win32 window, its message loop and keyboard and mouse input.
''' It pairs with <see cref="WglRenderer"/> (OpenGL), which draws into its window.
''' </summary>
Public Class WindowsPlatform
  Implements IPlatform, IWindowControl, IWindowPlacement, IInitialWindowPlacement, IVirtualScreen, IWindowIcon, ILockKeys, IWin32Window, IFileDragSource, IMouseCursorControl

  ' The window procedure is called back from unmanaged code, so it needs a way to find its platform: by the window the message is for.
  ' Messages sent while the window is still being created arrive before its handle is known; the thread that is creating it has it in t_creating.
  Private Shared ReadOnly s_windows As New System.Collections.Concurrent.ConcurrentDictionary(Of IntPtr, WindowsPlatform)
  <ThreadStatic>
  Private Shared t_creating As WindowsPlatform

  ' One window class and one window procedure for every window of the process (a class cannot be replaced while a window of it exists)
  Private Shared ReadOnly m_wndProc As Win32.WndProc = AddressOf WindowEvent
  Private Shared s_atom As UShort
  Private Shared ReadOnly s_classLock As New Object

  Private ReadOnly m_keyMap As New Dictionary(Of Integer, Key)

  Private m_host As IEngineHost
  Private m_hWnd As IntPtr
  Private m_wpPrev As Win32.WINDOWPLACEMENT
  Private m_fullScreen As Boolean ' the window is full screen now
  Private m_frameless As Boolean  ' the application took the frame away (ShowWindowFrame)

  Public ReadOnly Property WindowHandle As IntPtr Implements IWin32Window.WindowHandle
    Get
      Return m_hWnd
    End Get
  End Property

#Region "IPlatform"

  Public Function ApplicationStartUp(host As IEngineHost) As Boolean Implements IPlatform.ApplicationStartUp
    m_host = host
    ' The window class and the window procedure are shared by every window of the process, and each window finds its platform by its handle
    ' (tried with three engines at once on Direct3D 11, OpenGL 3.3, OpenGL and GDI)
    host.SetSupportsMultipleEngines(True)
    Return True
  End Function

  Public Sub ApplicationCleanUp() Implements IPlatform.ApplicationCleanUp
    ' The window goes with the engine, so that another engine (a backend that fell back, or a second game) can open its own
    If m_hWnd <> IntPtr.Zero Then
      Win32.DestroyWindow(m_hWnd)
      m_hWnd = IntPtr.Zero
    End If
  End Sub

  Public Function ThreadStartUp() As Boolean Implements IPlatform.ThreadStartUp
    Return True
  End Function

  Public Sub ThreadCleanUp() Implements IPlatform.ThreadCleanUp
    ' Ends the message loop that StartSystemEventLoop is running on the main thread
    Win32.PostMessage(m_hWnd, WM_DESTROY, IntPtr.Zero, IntPtr.Zero)
  End Sub

  Private m_icons As New List(Of IntPtr)

  Private m_cursorHandle As IntPtr = IntPtr.Zero

  Public Sub SetMouseCursor(cursor As MouseCursor) Implements IMouseCursorControl.SetMouseCursor
    Dim id As Integer
    Select Case cursor
      Case MouseCursor.IBeam : id = 32513
      Case MouseCursor.Hand : id = 32649
      Case MouseCursor.ResizeHorizontal : id = 32644
      Case MouseCursor.ResizeVertical : id = 32645
      Case MouseCursor.ResizeAll : id = 32646
      Case Else : id = IDC_ARROW
    End Select
    m_cursorHandle = Win32.LoadCursor(IntPtr.Zero, id)
    Win32.SetCursor(m_cursorHandle)      ' at once; WM_SETCURSOR keeps it while the pointer moves
  End Sub

  Private Const WM_FILEDRAG As Integer = &H8001      ' WM_APP + 1: start the drag on the window's thread
  Private m_dragFiles As IReadOnlyList(Of String)

  Public Function BeginFileDrag(files As IReadOnlyList(Of String)) As Boolean Implements IFileDragSource.BeginFileDrag
    If m_hWnd = IntPtr.Zero OrElse files Is Nothing OrElse files.Count = 0 Then Return False
    m_dragFiles = files.ToList()
    Return Win32.PostMessage(m_hWnd, CUInt(WM_FILEDRAG), IntPtr.Zero, IntPtr.Zero)
  End Function

  ' The window's icon: the application's own, or (Nothing) the engine's, through EngineIcon.RenderFor. A small one for the title
  ' bar and a larger one for the task bar and Alt+Tab.
  Public Sub SetWindowIcon(icon As Sprite) Implements IWindowIcon.SetWindowIcon
    If m_hWnd = IntPtr.Zero Then Return
    Const WM_SETICON As UInteger = &H80UI
    Const ICON_SMALL As Integer = 0
    Const ICON_BIG As Integer = 1
    Dim old = m_icons
    m_icons = New List(Of IntPtr)
    For Each size In {16, 32}
      Dim rgba = EngineIcon.RenderFor(icon, size)
      ' An icon image is a bitmap header (the height counts the mask too), the pixels as BGRA from the bottom row up, and a 1-bit mask
      Dim maskRow = ((size + 31) \ 32) * 4
      Dim data(40 + size * size * 4 + maskRow * size - 1) As Byte
      BitConverter.GetBytes(40).CopyTo(data, 0)
      BitConverter.GetBytes(size).CopyTo(data, 4)
      BitConverter.GetBytes(size * 2).CopyTo(data, 8)
      BitConverter.GetBytes(CShort(1)).CopyTo(data, 12)
      BitConverter.GetBytes(CShort(32)).CopyTo(data, 14)
      For y = 0 To size - 1
        For x = 0 To size - 1
          Dim src = (y * size + x) * 4
          Dim dst = 40 + ((size - 1 - y) * size + x) * 4
          data(dst) = rgba(src + 2) : data(dst + 1) = rgba(src + 1) : data(dst + 2) = rgba(src) : data(dst + 3) = rgba(src + 3)
        Next
      Next
      Dim handle = Win32.CreateIconFromResourceEx(data, CUInt(data.Length), True, &H30000UI, size, size, 0UI)
      If handle <> IntPtr.Zero Then
        Win32.SendMessage(m_hWnd, WM_SETICON, CType(If(size = 16, ICON_SMALL, ICON_BIG), IntPtr), handle)
        m_icons.Add(handle)
      End If
    Next
    ' The window no longer uses the icons it had
    For Each handle In old
      Win32.DestroyIcon(handle)
    Next
  End Sub

  Private m_initialClient As (X As Integer, Y As Integer)?

  Public Sub SetInitialClientPosition(x As Integer, y As Integer) Implements IInitialWindowPlacement.SetInitialClientPosition
    m_initialClient = (x, y)
  End Sub

  Public Function CreateWindowPane(x As Integer, y As Integer, ByRef width As Integer, ByRef height As Integer, fullScreen As Boolean) As Boolean Implements IPlatform.CreateWindowPane

    Dim wc As New Win32.WNDCLASS With {
      .hIcon = Win32.LoadIcon(IntPtr.Zero, IDI_APPLICATION),
      .hCursor = Win32.LoadCursor(IntPtr.Zero, IDC_ARROW),
      .Style = CS_HREDRAW Or CS_VREDRAW Or CS_OWNDC,
      .hInstance = Win32.GetModuleHandle(Nothing),
      .WndProc = Marshal.GetFunctionPointerForDelegate(m_wndProc),
      .ClsExtra = 0,
      .WndExtra = 0,
      .MenuName = Nothing,
      .hBackground = CType(COLOR_BACKGROUND, IntPtr) + 1, 'Nothing
      .ClassName = "VB_PIXEL_GAME_ENGINE"}

    ' Registered once; a backend that fell back, or a second window in the same process, uses the class that is there
    Dim atom As UShort
    SyncLock s_classLock
      If s_atom = 0 Then s_atom = Win32.RegisterClass(wc)
      atom = s_atom
    End SyncLock
    If atom = 0 Then Return False

    ' Define window furniture
    Dim dwExStyle = WS_EX_APPWINDOW Or WS_EX_WINDOWEDGE
    Dim dwStyle = WS_CAPTION Or WS_SYSMENU Or WS_VISIBLE Or WS_THICKFRAME Or WS_MINIMIZEBOX Or WS_MAXIMIZEBOX

    ' Handle Fullscreen
    m_fullScreen = fullScreen
    If fullScreen Then
      dwExStyle = 0
      dwStyle = WS_VISIBLE Or WS_POPUP
      x = 0
      y = 0
      Dim hmon = Win32.MonitorFromWindow(IntPtr.Zero, MONITOR_DEFAULTTONEAREST)
      Dim mi = New Win32.MONITORINFO With {.cbSize = Marshal.SizeOf(GetType(Win32.MONITORINFO))}
      If Not Win32.GetMonitorInfo(hmon, mi) Then Return False
      width = mi.rcMonitor.Right
      height = mi.rcMonitor.Bottom
    End If

    ' Keep client size as requested
    Dim rWndRect = New Win32.RECT With {.Left = 0, .Top = 0, .Right = width, .Bottom = height}
    Win32.AdjustWindowRectEx(rWndRect, dwStyle, False, dwExStyle)

    ' The application asked for a place for the client area: the window's own corner is the frame's width and title bar's height before it
    If m_initialClient.HasValue AndAlso Not fullScreen Then
      x = m_initialClient.Value.X + rWndRect.Left
      y = m_initialClient.Value.Y + rWndRect.Top
    End If

    t_creating = Me
    m_hWnd = Win32.CreateWindowEx(dwExStyle, atom, "", dwStyle,
                                  x, y, rWndRect.Right - rWndRect.Left, rWndRect.Bottom - rWndRect.Top, Nothing, Nothing,
                                  Win32.GetModuleHandle(Nothing), IntPtr.Zero)
    t_creating = Nothing
    If m_hWnd <> IntPtr.Zero Then s_windows(m_hWnd) = Me

    SetWindowIcon(m_host.WindowIcon)

    ' Let files be dropped on the window
    Win32.DragAcceptFiles(m_hWnd, True)

    ' Create Keyboard Mapping
    m_keyMap(&H0) = Key.NONE
    m_keyMap(&H41) = Key.A : m_keyMap(&H42) = Key.B : m_keyMap(&H43) = Key.C : m_keyMap(&H44) = Key.D : m_keyMap(&H45) = Key.E
    m_keyMap(&H46) = Key.F : m_keyMap(&H47) = Key.G : m_keyMap(&H48) = Key.H : m_keyMap(&H49) = Key.I : m_keyMap(&H4A) = Key.J
    m_keyMap(&H4B) = Key.K : m_keyMap(&H4C) = Key.L : m_keyMap(&H4D) = Key.M : m_keyMap(&H4E) = Key.N : m_keyMap(&H4F) = Key.O
    m_keyMap(&H50) = Key.P : m_keyMap(&H51) = Key.Q : m_keyMap(&H52) = Key.R : m_keyMap(&H53) = Key.S : m_keyMap(&H54) = Key.T
    m_keyMap(&H55) = Key.U : m_keyMap(&H56) = Key.V : m_keyMap(&H57) = Key.W : m_keyMap(&H58) = Key.X : m_keyMap(&H59) = Key.Y
    m_keyMap(&H5A) = Key.Z

    m_keyMap(VK_F1) = Key.F1 : m_keyMap(VK_F2) = Key.F2 : m_keyMap(VK_F3) = Key.F3 : m_keyMap(VK_F4) = Key.F4
    m_keyMap(VK_F5) = Key.F5 : m_keyMap(VK_F6) = Key.F6 : m_keyMap(VK_F7) = Key.F7 : m_keyMap(VK_F8) = Key.F8
    m_keyMap(VK_F9) = Key.F9 : m_keyMap(VK_F10) = Key.F10 : m_keyMap(VK_F11) = Key.F11 : m_keyMap(VK_F12) = Key.F12

    m_keyMap(VK_DOWN) = Key.DOWN : m_keyMap(VK_LEFT) = Key.LEFT : m_keyMap(VK_RIGHT) = Key.RIGHT : m_keyMap(VK_UP) = Key.UP
    m_keyMap(VK_RETURN) = Key.ENTER 'mapKeys(VK_RETURN) = Key.RETURN

    m_keyMap(VK_BACK) = Key.BACK : m_keyMap(VK_ESCAPE) = Key.ESCAPE : m_keyMap(VK_RETURN) = Key.ENTER : m_keyMap(VK_PAUSE) = Key.PAUSE
    m_keyMap(VK_SCROLL) = Key.SCROLL : m_keyMap(VK_TAB) = Key.TAB : m_keyMap(VK_DELETE) = Key.DEL : m_keyMap(VK_HOME) = Key.HOME
    m_keyMap(VK_END) = Key.END : m_keyMap(VK_PRIOR) = Key.PGUP : m_keyMap(VK_NEXT) = Key.PGDN : m_keyMap(VK_INSERT) = Key.INS
    m_keyMap(VK_SHIFT) = Key.SHIFT : m_keyMap(VK_CONTROL) = Key.CTRL
    m_keyMap(VK_SPACE) = Key.SPACE
    m_keyMap(VK_MENU) = Key.ALT
    m_keyMap(VK_CAPITAL) = Key.CAPS_LOCK


    m_keyMap(&H30) = Key.K0 : m_keyMap(&H31) = Key.K1 : m_keyMap(&H32) = Key.K2 : m_keyMap(&H33) = Key.K3 : m_keyMap(&H34) = Key.K4
    m_keyMap(&H35) = Key.K5 : m_keyMap(&H36) = Key.K6 : m_keyMap(&H37) = Key.K7 : m_keyMap(&H38) = Key.K8 : m_keyMap(&H39) = Key.K9

    m_keyMap(VK_NUMPAD0) = Key.NP0 : m_keyMap(VK_NUMPAD1) = Key.NP1 : m_keyMap(VK_NUMPAD2) = Key.NP2 : m_keyMap(VK_NUMPAD3) = Key.NP3 : m_keyMap(VK_NUMPAD4) = Key.NP4
    m_keyMap(VK_NUMPAD5) = Key.NP5 : m_keyMap(VK_NUMPAD6) = Key.NP6 : m_keyMap(VK_NUMPAD7) = Key.NP7 : m_keyMap(VK_NUMPAD8) = Key.NP8 : m_keyMap(VK_NUMPAD9) = Key.NP9
    m_keyMap(VK_MULTIPLY) = Key.NP_MUL : m_keyMap(VK_ADD) = Key.NP_ADD : m_keyMap(VK_DIVIDE) = Key.NP_DIV : m_keyMap(VK_SUBTRACT) = Key.NP_SUB : m_keyMap(VK_DECIMAL) = Key.NP_DECIMAL

    m_keyMap(VK_OEM_1) = Key.OEM_1
    m_keyMap(VK_OEM_COMMA) = Key.COMMA
    m_keyMap(VK_OEM_MINUS) = Key.MINUS
    m_keyMap(VK_OEM_PLUS) = Key.EQUALS
    m_keyMap(VK_OEM_PERIOD) = Key.PERIOD
    m_keyMap(VK_OEM_2) = Key.OEM_2
    m_keyMap(VK_OEM_3) = Key.OEM_3
    m_keyMap(VK_OEM_4) = Key.OEM_4
    m_keyMap(VK_OEM_5) = Key.OEM_5
    m_keyMap(VK_OEM_6) = Key.OEM_6
    m_keyMap(VK_OEM_7) = Key.OEM_7


    ' The console window that hosts the program is not wanted next to the game
    Win32.ShowWindow(Win32.GetConsoleWindow, 0)

    Return m_hWnd <> IntPtr.Zero

  End Function

  Public Sub SetWindowTitle(title As String) Implements IPlatform.SetWindowTitle
    Win32.SetWindowText(m_hWnd, title)
  End Sub

  Public Sub StartSystemEventLoop() Implements IPlatform.StartSystemEventLoop
    Dim m = New Win32.MSG With {.message = 0, ' Set the message parameter to zero to retrieve any message.
                                .hWnd = IntPtr.Zero, ' Set the window handle parameter to zero to retrieve messages for any window.
                                .wParam = IntPtr.Zero, ' Set the wParam parameter to zero.
                                .lParam = IntPtr.Zero, ' Set the lParam parameter to zero.
                                .time = 0, ' Set the time parameter to zero.
                                .pt = New Win32.Point(0, 0)} ' Set the cursor position to (0,0).
    While Win32.GetMessage(m, IntPtr.Zero, 0, 0) > 0
      Win32.TranslateMessage(m)
      Dim unused = Win32.DispatchMessage(m)
    End While
  End Sub

  Public Sub HandleSystemEvent() Implements IPlatform.HandleSystemEvent
    ' Windows delivers its events to the window procedure on the main thread
  End Sub

#End Region

#Region "IWindowControl"

  Public ReadOnly Property IsFullScreen As Boolean Implements IWindowControl.IsFullScreen
    Get
      Return m_fullScreen
    End Get
  End Property

  Public Sub ToggleFullScreen() Implements IWindowControl.ToggleFullScreen

    ' Get the current window style
    Dim currentStyle = Win32.GetWindowLong(m_hWnd, GWL_STYLE)

    If m_fullScreen Then
      ' Restore to normal window (without its frame, if the application took that away)
      m_fullScreen = False
      Win32.SetWindowLong(m_hWnd, GWL_STYLE, If(m_frameless, currentStyle, currentStyle Or WS_OVERLAPPEDWINDOW))
      Win32.SetWindowPlacement(m_hWnd, m_wpPrev)
    Else
      m_wpPrev = New Win32.WINDOWPLACEMENT With {.Length = CUInt(Marshal.SizeOf(GetType(Win32.WINDOWPLACEMENT)))}
      Dim mi = New Win32.MONITORINFO With {.cbSize = Marshal.SizeOf(GetType(Win32.MONITORINFO))}

      If Win32.GetWindowPlacement(m_hWnd, m_wpPrev) AndAlso
         Win32.GetMonitorInfo(Win32.MonitorFromWindow(m_hWnd, 0), mi) Then
        m_fullScreen = True
        Win32.SetWindowLong(m_hWnd, GWL_STYLE, currentStyle And (Not WS_OVERLAPPEDWINDOW))
        Win32.SetWindowPos(m_hWnd, IntPtr.Zero,
                           mi.rcMonitor.Left, mi.rcMonitor.Top,
                           mi.rcMonitor.Right - mi.rcMonitor.Left,
                           mi.rcMonitor.Bottom - mi.rcMonitor.Top,
                           SWP_NOOWNERZORDER Or SWP_FRAMECHANGED)
      End If
    End If

  End Sub

  Public Function GetVirtualScreen() As (X As Integer, Y As Integer, Width As Integer, Height As Integer) Implements IVirtualScreen.GetVirtualScreen
    Return (Win32.GetSystemMetrics(76), Win32.GetSystemMetrics(77), Win32.GetSystemMetrics(78), Win32.GetSystemMetrics(79)) ' SM_XVIRTUALSCREEN .. SM_CYVIRTUALSCREEN
  End Function

  Public Function GetMonitorSize() As (Width As Integer, Height As Integer) Implements IWindowControl.GetMonitorSize
    Dim mi = New Win32.MONITORINFO With {.cbSize = Marshal.SizeOf(GetType(Win32.MONITORINFO))}
    If Win32.GetMonitorInfo(Win32.MonitorFromWindow(m_hWnd, 0), mi) Then
      Return (mi.rcMonitor.Right - mi.rcMonitor.Left, mi.rcMonitor.Bottom - mi.rcMonitor.Top)
    End If
    Return (0, 0)
  End Function

  Public Sub SetWindowClientSize(width As Integer, height As Integer) Implements IWindowControl.SetWindowClientSize
    Dim dwExStyle = WS_EX_APPWINDOW Or WS_EX_WINDOWEDGE
    Dim dwStyle = WS_CAPTION Or WS_SYSMENU Or WS_VISIBLE Or WS_THICKFRAME Or WS_MINIMIZEBOX Or WS_MAXIMIZEBOX
    Dim rWndRect = New Win32.RECT With {.Left = 0, .Top = 0, .Right = width, .Bottom = height}
    Win32.AdjustWindowRectEx(rWndRect, dwStyle, False, dwExStyle)
    Win32.SetWindowPos(m_hWnd, IntPtr.Zero, 0, 0, rWndRect.Right - rWndRect.Left, rWndRect.Bottom - rWndRect.Top,
                       SWP_NOOWNERZORDER Or SWP_NOMOVE Or SWP_NOZORDER Or SWP_FRAMECHANGED)
  End Sub

#End Region

#Region "IWindowPlacement"

  Public Function GetWindowPosition() As (X As Integer, Y As Integer) Implements IWindowPlacement.GetWindowPosition
    Dim origin As New Win32.Point(0, 0)
    If Win32.ClientToScreen(m_hWnd, origin) Then Return (origin.X, origin.Y)
    Return (0, 0)
  End Function

  Public Function SetWindowPlacement(x As Integer, y As Integer, width As Integer, height As Integer) As Boolean Implements IWindowPlacement.SetWindowPlacement
    If m_hWnd = IntPtr.Zero OrElse width < 1 OrElse height < 1 Then Return False
    ' Leave full screen first, or the frame the placement is worked out with would not be the window's
    If m_fullScreen Then ToggleFullScreen()
    Dim style = CUInt(Win32.GetWindowLong(m_hWnd, GWL_STYLE) And &HFFFFFFFFL)
    Dim exStyle = CUInt(Win32.GetWindowLong(m_hWnd, GWL_EXSTYLE) And &HFFFFFFFFL)
    Dim rect = New Win32.RECT With {.Left = x, .Top = y, .Right = x + width, .Bottom = y + height}
    Win32.AdjustWindowRectEx(rect, style, False, exStyle)
    Return Win32.SetWindowPos(m_hWnd, IntPtr.Zero, rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top,
                              SWP_NOOWNERZORDER Or SWP_NOZORDER Or SWP_FRAMECHANGED)
  End Function

  Public Function ShowWindowFrame(show As Boolean) As Boolean Implements IWindowPlacement.ShowWindowFrame
    If m_hWnd = IntPtr.Zero Then Return False
    If m_fullScreen Then ToggleFullScreen()

    ' Where the client area is now, to put it back in the same place once the frame has changed
    Dim origin As New Win32.Point(0, 0)
    Dim client As Win32.RECT
    If Not Win32.ClientToScreen(m_hWnd, origin) OrElse Not Win32.GetClientRect(m_hWnd, client) Then Return False

    Dim style = CUInt(Win32.GetWindowLong(m_hWnd, GWL_STYLE) And &HFFFFFFFFL)
    Dim exStyle = CUInt(Win32.GetWindowLong(m_hWnd, GWL_EXSTYLE) And &HFFFFFFFFL)
    Const FrameStyle As UInteger = WS_CAPTION Or WS_SYSMENU Or WS_THICKFRAME Or WS_MINIMIZEBOX Or WS_MAXIMIZEBOX
    If show Then
      style = style Or FrameStyle
      exStyle = exStyle Or WS_EX_WINDOWEDGE
    Else
      style = style And Not FrameStyle
      exStyle = exStyle And Not WS_EX_WINDOWEDGE
    End If
    m_frameless = Not show
    Win32.SetWindowLong(m_hWnd, GWL_STYLE, style)
    Win32.SetWindowLong(m_hWnd, GWL_EXSTYLE, exStyle)

    Dim rect = New Win32.RECT With {.Left = origin.X, .Top = origin.Y, .Right = origin.X + client.Right, .Bottom = origin.Y + client.Bottom}
    Win32.AdjustWindowRectEx(rect, style, False, exStyle)
    Return Win32.SetWindowPos(m_hWnd, IntPtr.Zero, rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top,
                              SWP_NOOWNERZORDER Or SWP_NOZORDER Or SWP_FRAMECHANGED)
  End Function

#End Region

#Region "ILockKeys"

  Public Function TryGetLockKeyState(lockKey As LockKey, ByRef isOn As Boolean) As Boolean Implements ILockKeys.TryGetLockKeyState
    Select Case lockKey
      Case LockKey.CapsLock : isOn = (Win32.GetKeyState(VK_CAPITAL) And 1) <> 0 : Return True
      Case LockKey.NumLock : isOn = (Win32.GetKeyState(VK_NUMLOCK) And 1) <> 0 : Return True
      Case Else : Return False
    End Select
  End Function

#End Region

  Private Shared Function GET_WHEEL_DELTA_WPARAM(wParam As IntPtr) As Integer
    Dim l = wParam.ToInt64
    Dim v = CInt(If(l > Integer.MaxValue, l - UInteger.MaxValue, l))
    Return CShort(v >> 16)
  End Function

  ' Windows Event Handler
  Private Shared Function WindowEvent(hWnd As IntPtr, uMsg As UInt32, wParam As IntPtr, lParam As IntPtr) As IntPtr

    Dim p As WindowsPlatform = Nothing
    If Not s_windows.TryGetValue(hWnd, p) Then p = t_creating
    If p Is Nothing OrElse p.m_host Is Nothing Then Return Win32.DefWindowProc(hWnd, uMsg, wParam, lParam)
    Dim host = p.m_host

    Select Case uMsg
      Case WM_CREATE
        Return IntPtr.Zero
      Case WM_MOUSEMOVE
        host.UpdateMouseFocus(True)
        Dim v = CInt(lParam)
        Dim x = v And &HFFFF
        Dim y = (v >> 16) And &HFFFF
        Dim ix = BitConverter.ToInt16(BitConverter.GetBytes(x), 0)
        Dim iy = BitConverter.ToInt16(BitConverter.GetBytes(y), 0)
        host.UpdateMouse(ix, iy)
        Return IntPtr.Zero
      Case WM_ERASEBKGND
        ' The renderer paints every pixel of the window; erasing it first (to the desktop color) shows as flicker while resizing
        Return New IntPtr(1)
      Case WM_SIZE
        Dim v = CInt(lParam)
        host.UpdateWindowSize(v And &HFFFF, (v >> 16) And &HFFFF)
        Return IntPtr.Zero
      Case WM_MOUSEWHEEL
        host.UpdateMouseWheel(GET_WHEEL_DELTA_WPARAM(wParam))
        Return IntPtr.Zero
      Case WM_MOUSELEAVE
        'TODO: WM_MOUSELEAVE is working *once*, not sure why...
        host.UpdateMouseFocus(False)
        Return IntPtr.Zero
      Case WM_SETFOCUS
        host.UpdateKeyFocus(True)
        Return IntPtr.Zero
      Case WM_KILLFOCUS
        host.UpdateKeyFocus(False)
        Return IntPtr.Zero
      Case WM_SYSCOMMAND
        If (wParam.ToInt32 And &HFFF0) = SC_KEYMENU Then
          Return IntPtr.Zero
        End If
      Case WM_SYSKEYDOWN, WM_KEYDOWN
        Dim value As Key
        If p.m_keyMap.TryGetValue(wParam.ToInt32(), value) Then host.UpdateKey(value, True)
        Return IntPtr.Zero
      Case WM_SYSKEYUP, WM_KEYUP
        Dim value As Key
        If p.m_keyMap.TryGetValue(wParam.ToInt32(), value) Then host.UpdateKey(value, False)
        Return IntPtr.Zero
      Case WM_LBUTTONDOWN
        host.UpdateMouseButton(0, True)
        Return IntPtr.Zero
      Case WM_LBUTTONUP
        host.UpdateMouseButton(0, False)
        Return IntPtr.Zero
      Case WM_RBUTTONDOWN
        host.UpdateMouseButton(1, True)
        Return IntPtr.Zero
      Case WM_RBUTTONUP
        host.UpdateMouseButton(1, False)
        Return IntPtr.Zero
      Case WM_MBUTTONDOWN
        host.UpdateMouseButton(2, True)
        Return IntPtr.Zero
      Case WM_MBUTTONUP
        host.UpdateMouseButton(2, False)
        Return IntPtr.Zero
      Case &H20       ' WM_SETCURSOR: the client area shows the cursor the program chose
        If (lParam.ToInt64() And &HFFFF) = 1 AndAlso p.m_cursorHandle <> IntPtr.Zero Then
          Win32.SetCursor(p.m_cursorHandle)
          Return New IntPtr(1)
        End If
      Case WM_FILEDRAG
        Dim files = p.m_dragFiles
        p.m_dragFiles = Nothing
        If files IsNot Nothing Then
          Try
            Win32Drag.DragFiles(files)
          Catch ex As Exception When TypeOf ex Is COMException OrElse TypeOf ex Is InvalidOperationException OrElse TypeOf ex Is DllNotFoundException
            ' no drag: the button release below still reaches the engine
          End Try
          ' the drag swallowed the button release
          host.UpdateMouseButton(0, False)
        End If
        Return IntPtr.Zero
      Case Win32.WM_DROPFILES
        Dim files As New List(Of String)
        Dim count = Win32.DragQueryFile(wParam, &HFFFFFFFFUI, Nothing, 0UI) ' 0xFFFFFFFF asks how many
        For i = 0UI To count - 1UI
          Dim length = Win32.DragQueryFile(wParam, i, Nothing, 0UI)
          Dim path As New System.Text.StringBuilder(CInt(length) + 1)
          Win32.DragQueryFile(wParam, i, path, length + 1UI)
          files.Add(path.ToString())
        Next
        Dim dropPoint As Win32.Point
        Win32.DragQueryPoint(wParam, dropPoint)
        Win32.DragFinish(wParam)
        host.UpdateFilesDroppedAt(files, dropPoint.X, dropPoint.Y)
        Return IntPtr.Zero
      Case WM_CLOSE
        host.Terminate()
        Return IntPtr.Zero
      Case WM_DESTROY
        s_windows.TryRemove(hWnd, p)
        Win32.PostQuitMessage(0)
        Return IntPtr.Zero
    End Select

    Return Win32.DefWindowProc(hWnd, uMsg, wParam, lParam)

  End Function

End Class
