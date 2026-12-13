Imports System.Runtime.InteropServices
Imports Key = VbPixelGameEngine.PixelGameEngine.Key

''' <summary>
''' The built-in Linux platform: an X11 window and its keyboard and mouse events. It pairs with
''' <see cref="XRenderRenderer"/>, which draws into its window without needing OpenGL.
''' Events are drained on the engine thread, from <see cref="HandleSystemEvent"/>.
''' </summary>
Public Class X11Platform
  Implements IPlatform, IWindowControl, IWindowPlacement, IInitialWindowPlacement, IVirtualScreen, IWindowIcon, ILockKeys, IX11Window

  Private ReadOnly m_keyMap As New Dictionary(Of Integer, Key)

  Private m_host As IEngineHost
  Private m_display As IntPtr
  Private m_windowRoot As IntPtr
  Private m_window As IntPtr
  Private m_colorMap As IntPtr
  Private m_setWindowAttribs As X11.XSetWindowAttributes
  Private m_visual As IntPtr
  Private m_depth As Integer
  Private m_eventBuffer As IntPtr
  Private m_fullScreen As Boolean

  ' Dropped files (XDND): the atoms of the protocol, and the state of the drag that is over the window
  Private m_wmProtocols, m_wmDelete As ULong
  Private m_xdndEnter, m_xdndPosition, m_xdndStatus, m_xdndLeave, m_xdndDrop, m_xdndFinished As ULong
  Private m_xdndSelection, m_xdndActionCopy, m_uriList As ULong
  Private m_dragSource As IntPtr
  Private m_dragAccepts As Boolean

  Public ReadOnly Property Display As IntPtr Implements IX11Window.Display
    Get
      Return m_display
    End Get
  End Property

  Public ReadOnly Property Window As IntPtr Implements IX11Window.Window
    Get
      Return m_window
    End Get
  End Property

  Public ReadOnly Property Visual As IntPtr Implements IX11Window.Visual
    Get
      Return m_visual
    End Get
  End Property

  Public ReadOnly Property Depth As Integer Implements IX11Window.Depth
    Get
      Return m_depth
    End Get
  End Property

#Region "IPlatform"

  Public Function ApplicationStartUp(host As IEngineHost) As Boolean Implements IPlatform.ApplicationStartUp
    m_host = host
    ' Each platform opens its own connection to the X server and its own window, and no state is shared between them (tried with three
    ' engines at once on XRender and on OpenGL 3.3)
    host.SetSupportsMultipleEngines(True)
    Return True
  End Function

  Public Sub ApplicationCleanUp() Implements IPlatform.ApplicationCleanUp
  End Sub

  Public Function ThreadStartUp() As Boolean Implements IPlatform.ThreadStartUp
    m_eventBuffer = Marshal.AllocHGlobal(Marshal.SizeOf(GetType(X11.XEvent)))
    Return True
  End Function

  Public Sub ThreadCleanUp() Implements IPlatform.ThreadCleanUp
    If m_eventBuffer <> IntPtr.Zero Then
      Marshal.FreeHGlobal(m_eventBuffer)
      m_eventBuffer = IntPtr.Zero
    End If
    X11.XDestroyWindow(m_display, m_window)
    X11.XCloseDisplay(m_display)
  End Sub

  Private Function Atom(name As String) As ULong
    Return CULng(CUInt(X11.XInternAtom(m_display, name, False)))
  End Function

  ' Files can be dropped on the window, from a file manager that speaks XDND (they all do): the window says it understands the
  ' protocol (version 5), and the source sends client messages as the drag enters, moves over and drops on the window.
  Private Sub EnableFileDrops()
    m_wmProtocols = Atom("WM_PROTOCOLS")
    m_wmDelete = Atom("WM_DELETE_WINDOW")
    m_xdndEnter = Atom("XdndEnter") : m_xdndPosition = Atom("XdndPosition") : m_xdndStatus = Atom("XdndStatus")
    m_xdndLeave = Atom("XdndLeave") : m_xdndDrop = Atom("XdndDrop") : m_xdndFinished = Atom("XdndFinished")
    m_xdndSelection = Atom("XdndSelection") : m_xdndActionCopy = Atom("XdndActionCopy") : m_uriList = Atom("text/uri-list")
    Const XA_ATOM As ULong = 4UL
    X11.XChangeProperty(m_display, m_window, New UIntPtr(Atom("XdndAware")), New UIntPtr(XA_ATOM), 32, 0, {New UIntPtr(5UL)}, 1)
  End Sub

  ' A client message the window system or a drag source sent to the window
  Private Sub HandleClientMessage(message As X11.XClientMessageEvent)

    Dim type = message.Message_Type
    If type = m_wmProtocols Then
      If CULng(message.L0) = m_wmDelete Then m_host.Terminate() ' the close button
    ElseIf type = m_xdndEnter Then
      ' The drag has the data in up to three formats, or says (bit 0) that there are more; it is wanted as a list of file names
      m_dragSource = New IntPtr(message.L0)
      m_dragAccepts = (message.L1 And 1L) <> 0 OrElse CULng(message.L2) = m_uriList OrElse CULng(message.L3) = m_uriList OrElse CULng(message.L4) = m_uriList
    ElseIf type = m_xdndPosition Then
      ' Say whether a drop here would be taken (a copy of the files)
      SendDragMessage(m_xdndStatus, If(m_dragAccepts, 1L, 0L), 0, 0, If(m_dragAccepts, CLng(m_xdndActionCopy), 0L))
    ElseIf type = m_xdndLeave Then
      m_dragSource = IntPtr.Zero
    ElseIf type = m_xdndDrop Then
      If m_dragAccepts Then
        ' Ask the source for the list; it arrives as a SelectionNotify
        X11.XConvertSelection(m_display, m_xdndSelection, m_uriList, m_xdndSelection, m_window, CULng(message.L2))
        X11.XFlush(m_display)
      Else
        SendDragMessage(m_xdndFinished, 0, 0, 0, 0)
        m_dragSource = IntPtr.Zero
      End If
    End If

  End Sub

  ' The list of dropped files has come from the drag source: a text/uri-list, one file:// address a line
  Private Sub HandleSelectionNotify(selection As X11.XSelectionEvent)

    If selection.Selection <> m_xdndSelection Then Return

    Dim files As New List(Of String)
    If selection.Property <> 0 Then
      Dim actualType As ULong, actualFormat As Integer, count As ULong, remaining As ULong, data As IntPtr
      If X11.XGetWindowProperty(m_display, m_window, selection.Property, 0, 65536, True, 0UL, actualType, actualFormat, count, remaining, data) = 0 AndAlso data <> IntPtr.Zero Then
        Dim bytes(CInt(count) - 1) As Byte
        Marshal.Copy(data, bytes, 0, bytes.Length)
        X11.XFree(data)
        For Each line In Text.Encoding.UTF8.GetString(bytes).Split({vbCr, vbLf}, StringSplitOptions.RemoveEmptyEntries)
          If line.StartsWith("file://", StringComparison.Ordinal) Then
            ' file:///path, or file://localhost/path; spaces and the like come percent-encoded
            Dim path = line.Substring(7)
            If Not path.StartsWith("/", StringComparison.Ordinal) Then path = path.Substring(Math.Max(0, path.IndexOf("/"c)))
            files.Add(Uri.UnescapeDataString(path))
          End If
        Next
      End If
    End If

    ' Tell the source it is done, and whether the drop was taken
    SendDragMessage(m_xdndFinished, If(files.Count > 0, 1L, 0L), If(files.Count > 0, CLng(m_xdndActionCopy), 0L), 0, 0)
    m_dragSource = IntPtr.Zero
    If files.Count > 0 Then m_host.UpdateFilesDropped(files)

  End Sub

  ' A client message to the window the drag came from
  Private Sub SendDragMessage(type As ULong, l1 As Long, l2 As Long, l3 As Long, l4 As Long)

    If m_dragSource = IntPtr.Zero Then Return
    Dim message As X11.XClientMessageEvent
    message.Type = X11.XEventType.ClientMessage
    message.Display = m_display
    message.Window = m_dragSource
    message.Message_Type = type
    message.Format = 32
    message.L0 = m_window.ToInt64()
    message.L1 = l1
    message.L2 = l2
    message.L3 = l3
    message.L4 = l4
    Dim buffer = Marshal.AllocHGlobal(Marshal.SizeOf(Of X11.XEvent)())
    Try
      Marshal.StructureToPtr(message, buffer, False)
      X11.XSendEvent(m_display, m_dragSource, False, 0, buffer)
      X11.XFlush(m_display)
    Finally
      Marshal.FreeHGlobal(buffer)
    End Try

  End Sub

  ' The window's icon (_NET_WM_ICON: width, height, then ARGB pixels, each as a C long): the application's own, or (Nothing) the
  ' engine's, through EngineIcon.RenderFor
  Public Sub SetWindowIcon(icon As Sprite) Implements IWindowIcon.SetWindowIcon
    If m_window = IntPtr.Zero Then Return
    ' Several sizes, so the window system can take a native one for the title bar and another for the task bar
    Dim sizes = {16, 32, 48, 64}
    Dim total = 0
    For Each size In sizes
      total += 2 + size * size
    Next
    Dim data(total - 1) As UIntPtr
    Dim at = 0
    For Each size In sizes
      Dim rgba = EngineIcon.RenderFor(icon, size)
      data(at) = CType(size, UIntPtr) : data(at + 1) = CType(size, UIntPtr)
      For i = 0 To size * size - 1
        Dim argb = (CUInt(rgba(i * 4 + 3)) << 24) Or (CUInt(rgba(i * 4)) << 16) Or (CUInt(rgba(i * 4 + 1)) << 8) Or rgba(i * 4 + 2)
        data(at + 2 + i) = CType(argb, UIntPtr)
      Next
      at += 2 + size * size
    Next
    Dim prop = New UIntPtr(CUInt(X11.XInternAtom(m_display, "_NET_WM_ICON", False)))
    X11.XChangeProperty(m_display, m_window, prop, New UIntPtr(6UL), 32, 0, data, data.Length) ' XA_CARDINAL, PropModeReplace
    X11.XFlush(m_display) ' a change made after the window opened goes out now
  End Sub

  Private m_initialClient As (X As Integer, Y As Integer)?

  Public Sub SetInitialClientPosition(x As Integer, y As Integer) Implements IInitialWindowPlacement.SetInitialClientPosition
    m_initialClient = (x, y)
  End Sub

  Public Function CreateWindowPane(x As Integer, y As Integer, ByRef width As Integer, ByRef height As Integer, fullScreen As Boolean) As Boolean Implements IPlatform.CreateWindowPane

    m_fullScreen = fullScreen

    Dim rslt = X11.XInitThreads()

    ' Grab the default display and window
    m_display = X11.XOpenDisplay(Nothing)
    If m_display = IntPtr.Zero Then
      Console.WriteLine("ERROR: Unable to open the X display.")
      Return False
    End If
    m_windowRoot = X11.XDefaultRootWindow(m_display)

    ' Choose a TrueColor visual
    Dim vi As X11.XVisualInfo
    Dim screen = X11.XDefaultScreen(m_display)
    If X11.XMatchVisualInfo(m_display, screen, 24, X11.TrueColor, vi) = 0 AndAlso
       X11.XMatchVisualInfo(m_display, screen, 32, X11.TrueColor, vi) = 0 Then
      Console.WriteLine("ERROR: No suitable visual found.")
      Return False
    End If
    m_visual = vi.Visual
    m_depth = vi.Depth
    m_colorMap = X11.XCreateColormap(m_display, m_windowRoot, vi.Visual, AllocNone)
    m_setWindowAttribs.Colormap = m_colorMap

    ' Register which events we are interested in receiving
    m_setWindowAttribs.EventMask = X11.XEventMask.ExposureMask Or
                                   X11.XEventMask.KeyPressMask Or
                                   X11.XEventMask.KeyReleaseMask Or
                                   X11.XEventMask.ButtonPressMask Or
                                   X11.XEventMask.ButtonReleaseMask Or
                                   X11.XEventMask.PointerMotionMask Or
                                   X11.XEventMask.FocusChangeMask Or
                                   X11.XEventMask.StructureNotifyMask

    ' Create the window
    m_window = X11.XCreateWindow(m_display, m_windowRoot, x, y, width, height, 0, vi.Depth, InputOutput, vi.Visual, X11.XWindowAttributeFlags.CWColormap Or X11.XWindowAttributeFlags.CWEventMask, m_setWindowAttribs)

    Dim wmDelete = X11.XInternAtom(m_display, "WM_DELETE_WINDOW", True)
    X11.XSetWMProtocols(m_display, m_window, {wmDelete}, 1)

    ' A place the application asked for: tell the window manager so before the window shows, so it does not choose one of its own
    If m_initialClient.HasValue AndAlso Not fullScreen Then
      Dim hints As New X11.XSizeHints With {.Flags = New IntPtr(X11.USPosition Or X11.USSize), .X = m_initialClient.Value.X, .Y = m_initialClient.Value.Y, .Width = width, .Height = height}
      X11.XSetWMNormalHints(m_display, m_window, hints)
    End If

    X11.XMapWindow(m_display, m_window)
    If m_initialClient.HasValue AndAlso Not fullScreen Then
      m_fullScreen = False
      SetWindowPlacement(m_initialClient.Value.X, m_initialClient.Value.Y, width, height)   ' the frame the window manager adds moves the client area; this puts it exactly where it was asked to be
    End If
    X11.XStoreName(m_display, m_window, "vbPixelGameEngine")
    SetWindowIcon(m_host.WindowIcon)
    EnableFileDrops()

    If fullScreen Then ' Thanks DragonEye, again :D
      X11.XMapWindow(m_display, m_window)
      SetWmFullScreen(True)
      Dim gwa As X11.XWindowAttributes
      rslt = X11.XGetWindowAttributes(m_display, m_window, gwa)
      width = gwa.Width
      height = gwa.Height
    End If

    ' Create Keyboard Mapping
    m_keyMap(&H0) = Key.NONE
    m_keyMap(&H61) = Key.A : m_keyMap(&H62) = Key.B : m_keyMap(&H63) = Key.C : m_keyMap(&H64) = Key.D : m_keyMap(&H65) = Key.E
    m_keyMap(&H66) = Key.F : m_keyMap(&H67) = Key.G : m_keyMap(&H68) = Key.H : m_keyMap(&H69) = Key.I : m_keyMap(&H6A) = Key.J
    m_keyMap(&H6B) = Key.K : m_keyMap(&H6C) = Key.L : m_keyMap(&H6D) = Key.M : m_keyMap(&H6E) = Key.N : m_keyMap(&H6F) = Key.O
    m_keyMap(&H70) = Key.P : m_keyMap(&H71) = Key.Q : m_keyMap(&H72) = Key.R : m_keyMap(&H73) = Key.S : m_keyMap(&H74) = Key.T
    m_keyMap(&H75) = Key.U : m_keyMap(&H76) = Key.V : m_keyMap(&H77) = Key.W : m_keyMap(&H78) = Key.X : m_keyMap(&H79) = Key.Y
    m_keyMap(&H7A) = Key.Z

    m_keyMap(XK_F1) = Key.F1 : m_keyMap(XK_F2) = Key.F2 : m_keyMap(XK_F3) = Key.F3 : m_keyMap(XK_F4) = Key.F4
    m_keyMap(XK_F5) = Key.F5 : m_keyMap(XK_F6) = Key.F6 : m_keyMap(XK_F7) = Key.F7 : m_keyMap(XK_F8) = Key.F8
    m_keyMap(XK_F9) = Key.F9 : m_keyMap(XK_F10) = Key.F10 : m_keyMap(XK_F11) = Key.F11 : m_keyMap(XK_F12) = Key.F12

    m_keyMap(XK_Down) = Key.DOWN : m_keyMap(XK_Left) = Key.LEFT : m_keyMap(XK_Right) = Key.RIGHT : m_keyMap(XK_Up) = Key.UP
    m_keyMap(XK_KP_Enter) = Key.ENTER : m_keyMap(XK_Return) = Key.ENTER

    m_keyMap(XK_BackSpace) = Key.BACK : m_keyMap(XK_Escape) = Key.ESCAPE : m_keyMap(XK_Linefeed) = Key.ENTER : m_keyMap(XK_Pause) = Key.PAUSE
    m_keyMap(XK_Scroll_Lock) = Key.SCROLL : m_keyMap(XK_Tab) = Key.TAB : m_keyMap(XK_Delete) = Key.DEL : m_keyMap(XK_Home) = Key.HOME
    m_keyMap(XK_End) = Key.END : m_keyMap(XK_Page_Up) = Key.PGUP : m_keyMap(XK_Page_Down) = Key.PGDN : m_keyMap(XK_Insert) = Key.INS
    m_keyMap(XK_Shift_L) = Key.SHIFT : m_keyMap(XK_Shift_R) = Key.SHIFT : m_keyMap(XK_Control_L) = Key.CTRL : m_keyMap(XK_Control_R) = Key.CTRL
    m_keyMap(XK_Alt_L) = Key.ALT : m_keyMap(XK_Alt_R) = Key.ALT
    m_keyMap(XK_space) = Key.SPACE

    m_keyMap(XK_0) = Key.K0 : m_keyMap(XK_1) = Key.K1 : m_keyMap(XK_2) = Key.K2 : m_keyMap(XK_3) = Key.K3 : m_keyMap(XK_4) = Key.K4
    m_keyMap(XK_5) = Key.K5 : m_keyMap(XK_6) = Key.K6 : m_keyMap(XK_7) = Key.K7 : m_keyMap(XK_8) = Key.K8 : m_keyMap(XK_9) = Key.K9

    m_keyMap(XK_KP_0) = Key.NP0 : m_keyMap(XK_KP_1) = Key.NP1 : m_keyMap(XK_KP_2) = Key.NP2 : m_keyMap(XK_KP_3) = Key.NP3 : m_keyMap(XK_KP_4) = Key.NP4
    m_keyMap(XK_KP_5) = Key.NP5 : m_keyMap(XK_KP_6) = Key.NP6 : m_keyMap(XK_KP_7) = Key.NP7 : m_keyMap(XK_KP_8) = Key.NP8 : m_keyMap(XK_KP_9) = Key.NP9
    m_keyMap(XK_KP_Multiply) = Key.NP_MUL : m_keyMap(XK_KP_Add) = Key.NP_ADD : m_keyMap(XK_KP_Divide) = Key.NP_DIV : m_keyMap(XK_KP_Subtract) = Key.NP_SUB : m_keyMap(XK_KP_Decimal) = Key.NP_DECIMAL

    m_keyMap(X11.XKeySym.XK_semicolon) = Key.OEM_1
    m_keyMap(X11.XKeySym.XK_equal) = Key.EQUALS
    m_keyMap(X11.XKeySym.XK_comma) = Key.COMMA
    m_keyMap(X11.XKeySym.XK_minus) = Key.MINUS
    m_keyMap(X11.XKeySym.XK_period) = Key.PERIOD
    m_keyMap(X11.XKeySym.XK_slash) = Key.OEM_2
    m_keyMap(X11.XKeySym.XK_grave) = Key.OEM_3
    m_keyMap(X11.XKeySym.XK_bracketleft) = Key.OEM_4
    m_keyMap(X11.XKeySym.XK_backslash) = Key.OEM_5
    m_keyMap(X11.XKeySym.XK_bracketright) = Key.OEM_6
    m_keyMap(X11.XKeySym.XK_apostrophe) = Key.OEM_7

    m_keyMap(&HFFE5) = Key.CAPS_LOCK ' XK_Caps_Lock

    Return True

  End Function

  Public Sub SetWindowTitle(title As String) Implements IPlatform.SetWindowTitle
    X11.XStoreName(m_display, m_window, title)
  End Sub

  Public Sub StartSystemEventLoop() Implements IPlatform.StartSystemEventLoop
    ' Events are handled on the engine thread, from HandleSystemEvent
  End Sub

  ' Handle Xlib Message Loop - we do this in the same thread that the renderer draws on,
  ' so we don't need to worry too much about multithreading with X11
  Public Sub HandleSystemEvent() Implements IPlatform.HandleSystemEvent

    While X11.XPending(m_display) > 0

      Dim status = X11.XNextEvent(m_display, m_eventBuffer)
      Dim xevent = CType(Marshal.PtrToStructure(m_eventBuffer, GetType(X11.XEvent)), X11.XEvent)

      Select Case xevent.Type
        Case X11.XEventType.Expose
          Dim gwa As X11.XWindowAttributes
          Dim rslt = X11.XGetWindowAttributes(m_display, m_window, gwa)
          m_host.UpdateWindowSize(gwa.Width, gwa.Height)
        Case X11.XEventType.ConfigureNotify
          Dim xce = CType(Marshal.PtrToStructure(m_eventBuffer, GetType(X11.XConfigureEvent)), X11.XConfigureEvent)
          m_host.UpdateWindowSize(xce.Width, xce.Height)
        Case X11.XEventType.KeyPress
          Dim key = CType(Marshal.PtrToStructure(m_eventBuffer, GetType(X11.XKeyEvent)), X11.XKeyEvent)
          Dim sym = X11.XLookupKeysym(key, 0)
          Dim mapped As Key
          If m_keyMap.TryGetValue(CInt(sym), mapped) Then m_host.UpdateKey(mapped, True)
          ' Because DragonEye loves numpads: with NumLock on, the keypad digits only show up here
          Dim numSym As Long
          X11.XLookupString(key, IntPtr.Zero, 0, numSym, IntPtr.Zero)
          If numSym <> sym AndAlso m_keyMap.TryGetValue(CInt(numSym), mapped) Then m_host.UpdateKey(mapped, True)
        Case X11.XEventType.KeyRelease
          Dim key = CType(Marshal.PtrToStructure(m_eventBuffer, GetType(X11.XKeyEvent)), X11.XKeyEvent)
          Dim sym = X11.XLookupKeysym(key, 0)
          Dim mapped As Key
          If m_keyMap.TryGetValue(CInt(sym), mapped) Then m_host.UpdateKey(mapped, False)
          Dim numSym As Long
          X11.XLookupString(key, IntPtr.Zero, 0, numSym, IntPtr.Zero)
          If numSym <> sym AndAlso m_keyMap.TryGetValue(CInt(numSym), mapped) Then m_host.UpdateKey(mapped, False)
        Case X11.XEventType.ButtonPress
          Dim btn = CType(Marshal.PtrToStructure(m_eventBuffer, GetType(X11.XButtonEvent)), X11.XButtonEvent)
          Select Case btn.Button
            Case 1 : m_host.UpdateMouseButton(0, True)
            Case 2 : m_host.UpdateMouseButton(2, True)
            Case 3 : m_host.UpdateMouseButton(1, True)
            Case 4 : m_host.UpdateMouseWheel(120)
            Case 5 : m_host.UpdateMouseWheel(-120)
            Case Else
          End Select
        Case X11.XEventType.ButtonRelease
          Dim btn = CType(Marshal.PtrToStructure(m_eventBuffer, GetType(X11.XButtonEvent)), X11.XButtonEvent)
          Select Case btn.Button
            Case 1 : m_host.UpdateMouseButton(0, False)
            Case 2 : m_host.UpdateMouseButton(2, False)
            Case 3 : m_host.UpdateMouseButton(1, False)
            Case Else
          End Select
        Case X11.XEventType.MotionNotify
          Dim motion = CType(Marshal.PtrToStructure(m_eventBuffer, GetType(X11.XMotionEvent)), X11.XMotionEvent)
          m_host.UpdateMouse(motion.X, motion.Y)
        Case X11.XEventType.FocusIn
          m_host.UpdateKeyFocus(True)
        Case X11.XEventType.FocusOut
          m_host.UpdateKeyFocus(False)
        Case X11.XEventType.ClientMessage
          HandleClientMessage(CType(Marshal.PtrToStructure(m_eventBuffer, GetType(X11.XClientMessageEvent)), X11.XClientMessageEvent))
        Case X11.XEventType.SelectionNotify
          HandleSelectionNotify(CType(Marshal.PtrToStructure(m_eventBuffer, GetType(X11.XSelectionEvent)), X11.XSelectionEvent))
        Case Else
      End Select

    End While

  End Sub

#End Region

#Region "IWindowControl"

  ' Only what the engine needs is provided: the window is a fixed size and its full screen state is set when it is created.

  Public ReadOnly Property IsFullScreen As Boolean Implements IWindowControl.IsFullScreen
    Get
      Return m_fullScreen
    End Get
  End Property

  ' Full screen is the window manager's to give: ask it with _NET_WM_STATE_FULLSCREEN (0: off, 1: on, 2: toggle). It resizes the
  ' window and the new size comes back as a ConfigureNotify event.
  Private Sub SetWmFullScreen(enable As Boolean)
    Dim xev As X11.XClientMessageEvent
    xev.Type = X11.XEventType.ClientMessage
    xev.Window = m_window
    xev.Message_Type = Atom("_NET_WM_STATE")
    xev.Format = 32
    xev.L0 = If(enable, 1, 0)
    xev.L1 = CLng(Atom("_NET_WM_STATE_FULLSCREEN"))
    xev.L2 = 0
    xev.L3 = 1 ' the request comes from an application
    Dim eventSend = Marshal.AllocHGlobal(Marshal.SizeOf(xev))
    Try
      Marshal.StructureToPtr(xev, eventSend, False)
      X11.XSendEvent(m_display, m_windowRoot, False, X11.XEventMask.SubstructureRedirectMask Or X11.XEventMask.SubstructureNotifyMask, eventSend)
    Finally
      Marshal.FreeHGlobal(eventSend)
    End Try
    X11.XFlush(m_display)
  End Sub

  Public Sub ToggleFullScreen() Implements IWindowControl.ToggleFullScreen
    If m_display = IntPtr.Zero Then Return
    m_fullScreen = Not m_fullScreen
    SetWmFullScreen(m_fullScreen)
  End Sub

  ' X has one screen for the whole desktop, whatever the number of monitors, and it starts at the origin
  Public Function GetVirtualScreen() As (X As Integer, Y As Integer, Width As Integer, Height As Integer) Implements IVirtualScreen.GetVirtualScreen
    Dim display = m_display
    Dim opened = False
    If display = IntPtr.Zero Then          ' before the window exists: look with a connection of its own
      X11.XInitThreads()                 ' Xlib wants this before anything else, and the window's own use of Xlib comes later
      display = X11.XOpenDisplay(Nothing)
      If display = IntPtr.Zero Then Return (0, 0, 0, 0)
      opened = True
    End If
    Dim screen = X11.XDefaultScreen(display)
    Dim result = (0, 0, X11.XDisplayWidth(display, screen), X11.XDisplayHeight(display, screen))
    If opened Then X11.XCloseDisplay(display)
    Return result
  End Function

  Public Function GetMonitorSize() As (Width As Integer, Height As Integer) Implements IWindowControl.GetMonitorSize
    If m_display = IntPtr.Zero Then Return (0, 0)
    Dim screen = X11.XDefaultScreen(m_display)
    Return (X11.XDisplayWidth(m_display, screen), X11.XDisplayHeight(m_display, screen))
  End Function

  Public Sub SetWindowClientSize(width As Integer, height As Integer) Implements IWindowControl.SetWindowClientSize
    If m_display = IntPtr.Zero OrElse width < 1 OrElse height < 1 Then Return
    X11.XResizeWindow(m_display, m_window, CUInt(width), CUInt(height))
    X11.XFlush(m_display) ' the new size comes back as a ConfigureNotify event
  End Sub

#End Region

#Region "IWindowPlacement"

  ' Where the top left corner of the window's client area is on the screen (the root window's coordinates)
  Public Function GetWindowPosition() As (X As Integer, Y As Integer) Implements IWindowPlacement.GetWindowPosition
    If m_display = IntPtr.Zero Then Return (0, 0)
    Dim x, y As Integer, child As IntPtr
    If X11.XTranslateCoordinates(m_display, m_window, m_windowRoot, 0, 0, x, y, child) <> 0 Then Return (x, y)
    Return (0, 0)
  End Function

  Public Function SetWindowPlacement(x As Integer, y As Integer, width As Integer, height As Integer) As Boolean Implements IWindowPlacement.SetWindowPlacement
    If m_display = IntPtr.Zero OrElse width < 1 OrElse height < 1 Then Return False
    If m_fullScreen Then ToggleFullScreen()
    ' A window manager reads the position as where its frame goes, so the client area ends up inside the frame, a little further in.
    ' Where the window really landed is measured, and the request moved by the difference, until it is where it was asked to be.
    Dim moveX = x, moveY = y
    For attempt = 0 To 4
      X11.XMoveResizeWindow(m_display, m_window, moveX, moveY, CUInt(width), CUInt(height))
      X11.XSync(m_display, False)
      Threading.Thread.Sleep(40) ' the window manager answers in its own time
      Dim actual = GetWindowPosition()
      If actual.X = x AndAlso actual.Y = y Then Exit For
      moveX += x - actual.X
      moveY += y - actual.Y
    Next
    Return True
  End Function

  ' The frame is the window manager's (not a part of the X window), so it is asked with the Motif hints that most of them follow:
  ' flags 2 (the decorations field is set), decorations 0 (none) or 1 (all). The client area stays where it is.
  Public Function ShowWindowFrame(show As Boolean) As Boolean Implements IWindowPlacement.ShowWindowFrame
    If m_display = IntPtr.Zero Then Return False
    If m_fullScreen Then ToggleFullScreen()
    Dim hints = Atom("_MOTIF_WM_HINTS")
    Dim values = {New UIntPtr(2UL), New UIntPtr(0UL), If(show, New UIntPtr(1UL), New UIntPtr(0UL)), New UIntPtr(0UL), New UIntPtr(0UL)}
    X11.XChangeProperty(m_display, m_window, New UIntPtr(hints), New UIntPtr(hints), 32, 0, values, values.Length)
    X11.XFlush(m_display)
    Return True
  End Function

#End Region

#Region "ILockKeys"

  Public Function TryGetLockKeyState(lockKey As LockKey, ByRef isOn As Boolean) As Boolean Implements ILockKeys.TryGetLockKeyState

    If lockKey <> LockKey.CapsLock OrElse m_display = IntPtr.Zero Then Return False

    ' Ask the X server's keyboard extension first; CapsLock is bit 0 of the indicator state
    Dim statePtr = Marshal.AllocHGlobal(4)
    Try
      If X11.XkbGetIndicatorState(m_display, X11.XkbUseCoreKbd, statePtr) = 1 Then
        isOn = (Marshal.ReadInt32(statePtr) And 1) <> 0
        If isOn Then Return True
      End If
    Catch ex As Exception When TypeOf ex Is DllNotFoundException OrElse TypeOf ex Is EntryPointNotFoundException
      ' Fall through to the LED
    Finally
      Marshal.FreeHGlobal(statePtr)
    End Try

    ' The keyboard LED is the most reliable source on modern Linux
    Dim led As Boolean
    If TryReadCapsLockLed(led) Then
      isOn = led
      Return True
    End If

    Return False

  End Function

  Private Shared Function TryReadCapsLockLed(ByRef isOn As Boolean) As Boolean
    Try
      Const root As String = "/sys/class/leds/"
      If Not System.IO.Directory.Exists(root) Then Return False
      For Each ledDir In System.IO.Directory.GetDirectories(root)
        If ledDir.Contains("capslock", StringComparison.OrdinalIgnoreCase) Then
          Dim brightnessPath = System.IO.Path.Combine(ledDir, "brightness")
          If System.IO.File.Exists(brightnessPath) Then
            isOn = System.IO.File.ReadAllText(brightnessPath).Trim() = "1"
            Return True
          End If
        End If
      Next
    Catch ex As Exception When TypeOf ex Is System.IO.IOException OrElse TypeOf ex Is UnauthorizedAccessException
      ' No LED to read
    End Try
    Return False
  End Function

#End Region

End Class
