Imports System.Runtime.InteropServices
Imports VbPixelGameEngine
Imports Key = VbPixelGameEngine.PixelGameEngine.Key
Imports P = BackendWayland.WaylandProtocol

' A Wayland backend for the engine, written entirely outside the library. Like the SDL2 sample it is one class that is both
' the platform (window and input) and the renderer. The window is an xdg-shell toplevel, the frame is drawn into shared
' memory buffers (wl_shm) by the CPU, and input comes from wl_pointer and wl_keyboard. Only libwayland-client is needed,
' which every Wayland desktop already has. See WaylandProtocol.vb for the native side.
'
' Wayland objects are used from the main thread while the window is made, then from the engine thread, which reads the
' events once per frame in HandleSystemEvent.
'
' Wayland leaves window decorations to the program unless the compositor offers the xdg-decoration protocol (WSLg and GNOME
' do not), so this backend draws its own title bar and border: buttons to minimize, maximize and close, dragging the bar
' moves the window and dragging an edge resizes it. The engine only ever sees the area inside.
'
' Not done: a mouse cursor image (the compositor's own stays), the title text, vsync (frames are not paced by the
' compositor), and keyboard layouts (keys are the physical keys, as the engine's other platforms treat them).

''' <summary>A Wayland window drawn with shared memory. Choose it with <c>game.Backend = BackendWayland.Backend</c>.</summary>
Friend Class BackendWayland
  Implements IPlatform, IRenderer, IWindowControl, IWindowIcon

  ''' <summary>The backend to give to the engine.</summary>
  Public Shared ReadOnly Property Backend As New Backend("Wayland", Function() New BackendWayland, Function() CType(s_current, IRenderer))

  ' The platform and the renderer are the same object, so the second factory hands back the first one's result
  Private Shared s_current As BackendWayland

  Private Const FormatXrgb8888 As Long = 1

  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub Cb2(data As IntPtr, sender As IntPtr)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub Cb3(data As IntPtr, sender As IntPtr, a As UInteger)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub OutputGeometry(data As IntPtr, sender As IntPtr, x As Integer, y As Integer, physicalWidth As Integer, physicalHeight As Integer, subpixel As Integer, make As IntPtr, model As IntPtr, transform As Integer)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub OutputMode(data As IntPtr, sender As IntPtr, flags As UInteger, width As Integer, height As Integer, refresh As Integer)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub RegistryGlobal(data As IntPtr, sender As IntPtr, name As UInteger, [interface] As IntPtr, version As UInteger)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub ToplevelConfigure(data As IntPtr, sender As IntPtr, width As Integer, height As Integer, states As IntPtr)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub PointerEnter(data As IntPtr, sender As IntPtr, serial As UInteger, surface As IntPtr, x As Integer, y As Integer)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub SurfaceEvent(data As IntPtr, sender As IntPtr, serial As UInteger, surface As IntPtr)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub PointerMotion(data As IntPtr, sender As IntPtr, time As UInteger, x As Integer, y As Integer)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub Cb6(data As IntPtr, sender As IntPtr, a As UInteger, b As UInteger, c As UInteger, d As UInteger)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub PointerAxis(data As IntPtr, sender As IntPtr, time As UInteger, axis As UInteger, value As Integer)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub KeyboardKeymap(data As IntPtr, sender As IntPtr, format As UInteger, fd As Integer, size As UInteger)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub KeyboardEnter(data As IntPtr, sender As IntPtr, serial As UInteger, surface As IntPtr, keys As IntPtr)
  <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub KeyboardModifiers(data As IntPtr, sender As IntPtr, serial As UInteger, depressed As UInteger, latched As UInteger, locked As UInteger, group As UInteger)

  <DllImport("libc.so.6")> Private Shared Function memcpy(destination As IntPtr, source As IntPtr, count As UIntPtr) As IntPtr
  End Function

  Private ReadOnly m_keep As New List(Of [Delegate]) ' native code holds these; they must not be collected
  Private ReadOnly m_keyMap As New Dictionary(Of Integer, Key)

  Private m_host As IEngineHost

  Private m_display, m_registry, m_compositor, m_shm, m_wmBase, m_seat, m_output As IntPtr
  Private m_outputWidth, m_outputHeight As Integer ' the current mode of the first output (monitor) the compositor offers; 0 until it says
  Private m_surface, m_xdgSurface, m_toplevel, m_pointer, m_keyboard As IntPtr
  Private m_configured As Boolean
  Private m_pendingWidth, m_pendingHeight As Integer
  Private m_fullScreen As Boolean
  Private m_windowWidth, m_windowHeight As Integer ' the area the engine draws in, inside the decorations
  Private m_active As Boolean
  Private m_pointerX, m_pointerY As Integer
  Private m_pointerSerial As UInteger
  Private m_contentPressed As Boolean
  Private m_maximized As Boolean
  Private m_enterSerial As UInteger
  Private m_cursorSurface As IntPtr
  Private ReadOnly m_cursorBuffers(4) As IntPtr
  Private ReadOnly m_cursorHotspots(4) As (X As Integer, Y As Integer)
  Private ReadOnly m_cursorSizes(4) As (Width As Integer, Height As Integer)
  Private m_cursorShape As Integer = -1
  Private m_titleMask As Boolean(,)
  Private m_icon As UInteger() = ToArgb(EngineIcon.RenderFor(Nothing, IconSize)) ' the engine's own, until the application sets one
  Private m_floatWidth, m_floatHeight As Integer ' the size of the whole window when it is neither maximized nor full screen

  ' The window's decorations, drawn here (see the notes at the top)
  Private Const BorderSize As Integer = 6
  Private Const TitleSize As Integer = 28
  Private Const ButtonSize As Integer = 28
  Private Const IconSize As Integer = 16
  Private Const TitleGap As Integer = 8
  Private Const EdgeTop As Integer = 1, EdgeBottom As Integer = 2, EdgeLeft As Integer = 4, EdgeRight As Integer = 8

  ' Two buffers in one shared memory block, so one can be drawn while the compositor still shows the other
  Private ReadOnly m_buffers(1) As IntPtr
  Private ReadOnly m_busy(1) As Boolean
  Private m_memory As IntPtr
  Private m_memorySize As Long
  Private m_bufferWidth, m_bufferHeight As Integer
  Private m_pixels As UInteger()
  Private m_columns As Integer()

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
    Return m_display <> IntPtr.Zero
  End Function

  Public Sub ThreadCleanUp() Implements IPlatform.ThreadCleanUp
    If m_display = IntPtr.Zero Then Return
    FreeBuffers()
    If m_toplevel <> IntPtr.Zero Then P.DestroyingRequest(m_toplevel, 0)
    If m_xdgSurface <> IntPtr.Zero Then P.DestroyingRequest(m_xdgSurface, 0)
    If m_surface <> IntPtr.Zero Then P.DestroyingRequest(m_surface, 0)
    P.wl_display_roundtrip(m_display)
    P.wl_display_disconnect(m_display)
    m_display = IntPtr.Zero
  End Sub

  Public Function CreateWindowPane(x As Integer, y As Integer, ByRef width As Integer, ByRef height As Integer, fullScreen As Boolean) As Boolean Implements IPlatform.CreateWindowPane

    P.BuildXdgInterfaces()
    m_display = P.wl_display_connect(IntPtr.Zero)
    If m_display = IntPtr.Zero Then
      Console.WriteLine("Could not connect to a Wayland compositor.")
      Return False
    End If

    ' Find out what the compositor offers and bind what is needed
    m_registry = P.Request(m_display, 1, P.CoreInterface("wl_registry"), 1, 0) ' wl_display.get_registry
    P.wl_proxy_add_listener(m_registry, Listener(New RegistryGlobal(AddressOf OnGlobal), New Cb3(AddressOf OnGlobalRemove)), IntPtr.Zero)
    P.wl_display_roundtrip(m_display)
    If m_compositor = IntPtr.Zero OrElse m_shm = IntPtr.Zero OrElse m_wmBase = IntPtr.Zero Then
      Console.WriteLine("The compositor lacks wl_compositor, wl_shm or xdg_wm_base.")
      Return False
    End If
    P.wl_proxy_add_listener(m_wmBase, Listener(New Cb3(AddressOf OnPing)), IntPtr.Zero)
    P.wl_display_roundtrip(m_display) ' the seat reports its devices

    ' A window is a surface with the xdg_surface and xdg_toplevel roles
    m_surface = P.Request(m_compositor, 0, P.CoreInterface("wl_surface"), 1, 0)
    m_xdgSurface = P.Request(m_wmBase, 2, P.XdgSurface, 1, 0, m_surface.ToInt64())
    P.wl_proxy_add_listener(m_xdgSurface, Listener(New Cb3(AddressOf OnSurfaceConfigure)), IntPtr.Zero)
    m_toplevel = P.Request(m_xdgSurface, 1, P.XdgToplevel, 1, 0)
    P.wl_proxy_add_listener(m_toplevel, Listener(New ToplevelConfigure(AddressOf OnToplevelConfigure), New Cb2(AddressOf OnToplevelClose)), IntPtr.Zero)
    SetString(m_toplevel, 3, "vbPixelGameEngine") ' set_app_id
    SetString(m_toplevel, 2, "")                   ' set_title
    If fullScreen Then P.Request(m_toplevel, 11, IntPtr.Zero, 0, 0)
    P.Request(m_surface, 6, IntPtr.Zero, 0) ' commit, so the compositor answers with a configure

    ' Wait for the first configure, which says the window may be drawn
    Dim tries = 0
    While Not m_configured AndAlso tries < 50
      P.wl_display_roundtrip(m_display)
      tries += 1
    End While
    If Not m_configured Then Return False

    If m_pendingWidth > 0 AndAlso m_pendingHeight > 0 Then
      width = Math.Max(1, m_pendingWidth - 2 * BorderX())
      height = Math.Max(1, m_pendingHeight - TitleY() - BorderY())
    End If
    m_windowWidth = width
    m_windowHeight = height
    If Not fullScreen Then
      m_floatWidth = width + 2 * BorderSize
      m_floatHeight = height + TitleSize + BorderSize
    End If

    ' Show something at once; the engine draws the first real frame soon after
    AllocateBuffers(width + 2 * BorderX(), height + TitleY() + BorderY())
    ClearBuffer()
    Return True

  End Function

  Public Sub SetWindowTitle(title As String) Implements IPlatform.SetWindowTitle
    SetString(m_toplevel, 2, title)
    P.wl_display_flush(m_display)
    RenderTitle(title)
  End Sub

  ''' <summary>
  ''' Makes the caption for the title bar, using the engine's own font: the text is drawn into a sprite of its own through
  ''' <c>SetDrawTarget</c> (this runs on the engine thread between frames, so the game is not drawing at the time).
  ''' </summary>
  Private Sub RenderTitle(title As String)

    Dim pge = Singleton.Pge
    If pge Is Nothing OrElse String.IsNullOrEmpty(title) Then m_titleMask = Nothing : Return

    Const Scale As Integer = 2
    Dim characters = Math.Min(title.Length, 200) ' the title bar clips what does not fit
    If characters = 0 Then m_titleMask = Nothing : Return

    Dim text = New Sprite(characters * 8 * Scale, 8 * Scale)
    Dim previousTarget = pge.GetDrawTarget
    Dim previousMode = pge.GetPixelMode
    pge.SetDrawTarget(text)
    pge.SetPixelMode(Pixel.Mode.Normal)
    pge.Clear(New Pixel(0, 0, 0, 0))
    pge.DrawString(0, 0, title.Substring(0, characters), Presets.White, Scale)
    pge.SetPixelMode(previousMode)
    pge.SetDrawTarget(previousTarget)

    Dim mask(text.Width - 1, text.Height - 1) As Boolean
    For y = 0 To text.Height - 1
      For x = 0 To text.Width - 1
        mask(x, y) = text.GetPixel(x, y).A > 0
      Next
    Next
    m_titleMask = mask

  End Sub

  Public Sub StartSystemEventLoop() Implements IPlatform.StartSystemEventLoop
    ' Events are read on the engine thread, in HandleSystemEvent
  End Sub

  Public Sub HandleSystemEvent() Implements IPlatform.HandleSystemEvent
    Pump()
  End Sub

#End Region

#Region "IWindowControl"

  Public ReadOnly Property IsFullScreen As Boolean Implements IWindowControl.IsFullScreen
    Get
      Return m_fullScreen
    End Get
  End Property

  Public Sub ToggleFullScreen() Implements IWindowControl.ToggleFullScreen
    If m_fullScreen Then
      P.Request(m_toplevel, 12, IntPtr.Zero, 0) ' unset_fullscreen
    Else
      P.Request(m_toplevel, 11, IntPtr.Zero, 0, 0) ' set_fullscreen, on the output the compositor chooses
    End If
    P.wl_display_flush(m_display)
  End Sub

  ' Wayland does not tell a program where its monitor is or let it size its own window; the compositor decides
  ' A Wayland client is not told where its window is, but the compositor does say what its monitors are (wl_output)
  Public Function GetMonitorSize() As (Width As Integer, Height As Integer) Implements IWindowControl.GetMonitorSize
    Return (m_outputWidth, m_outputHeight)
  End Function

  Public Sub SetWindowClientSize(width As Integer, height As Integer) Implements IWindowControl.SetWindowClientSize
  End Sub

#End Region

#Region "IRenderer"

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice
    Return ReferenceEquals(platform, Me)
  End Function

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame
    Compose(frame, view)
  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    Compose(Nothing, Nothing)
  End Sub

  ''' <summary>Draws the frame (or black) with the decorations around it into a free buffer and shows it.</summary>
  Private Sub Compose(frame As Sprite, view As RenderView)

    ' Wait for a buffer first: reading events can change the window's size (full screen, resizing), so the sizes are
    ' taken afterwards and kept in locals for the whole frame
    Dim index = FreeBuffer()
    If index < 0 Then
      Pump() ' the compositor may have released one by now
      index = FreeBuffer()
      If index < 0 Then Threading.Thread.Sleep(1) : Return
    End If

    Dim ox = BorderX(), oy = TitleY()
    Dim innerWidth = m_windowWidth, innerHeight = m_windowHeight
    Dim width = innerWidth + 2 * ox, height = innerHeight + oy + BorderY()
    If width <> m_bufferWidth OrElse height <> m_bufferHeight Then
      AllocateBuffers(width, height)
      index = FreeBuffer() ' the new buffers are all free
    End If

    ' The frame goes into the area inside the decorations, nearest neighbor, with black around it. The engine's pixels
    ' are R,G,B,A bytes; the buffer holds 0x00RRGGBB values.
    Const Black As UInteger = &HFF000000UI
    Array.Fill(m_pixels, Black)
    If frame IsNot Nothing Then
      For x = 0 To innerWidth - 1
        m_columns(x) = If(x >= view.ViewX AndAlso x < view.ViewX + view.ViewWidth, (x - view.ViewX) * frame.Width \ view.ViewWidth, -1)
      Next
      Dim data = frame.GetData
      For y = Math.Max(0, view.ViewY) To Math.Min(innerHeight, view.ViewY + view.ViewHeight) - 1
        Dim source = ((y - view.ViewY) * frame.Height \ view.ViewHeight) * frame.Width
        Dim row = (y + oy) * width + ox
        For x = 0 To innerWidth - 1
          Dim column = m_columns(x)
          If column >= 0 Then
            Dim n = data(source + column).N
            m_pixels(row + x) = Black Or (n And &HFF00FF00UI) Or ((n And &HFFUI) << 16) Or ((n >> 16) And &HFFUI)
          End If
        Next
      Next
    End If
    DrawDecorations(width, height)

    Present(index)

  End Sub

#End Region

#Region "Decorations"

  Private Function BorderX() As Integer
    Return If(m_fullScreen, 0, BorderSize)
  End Function

  Private Function BorderY() As Integer
    Return If(m_fullScreen, 0, BorderSize)
  End Function

  Private Function TitleY() As Integer
    Return If(m_fullScreen, 0, TitleSize)
  End Function

  Private Enum Part
    Content
    Title
    Minimize
    Maximize
    Close
    Edge
  End Enum

  ''' <summary>What is at a point of the surface; for an edge, <paramref name="edges"/> says which.</summary>
  Private Function HitTest(x As Integer, y As Integer, ByRef edges As Integer) As Part
    edges = 0
    If m_fullScreen Then Return Part.Content
    Dim width = m_windowWidth + 2 * BorderSize, height = m_windowHeight + TitleSize + BorderSize
    Const Corner As Integer = 16 ' near a corner both edges count, so it is easy to grab
    Dim nearLeft = x < BorderSize, nearRight = x >= width - BorderSize, nearTop = y < BorderSize, nearBottom = y >= height - BorderSize
    If nearLeft OrElse (x < Corner AndAlso (nearTop OrElse nearBottom)) Then edges = edges Or EdgeLeft
    If nearRight OrElse (x >= width - Corner AndAlso (nearTop OrElse nearBottom)) Then edges = edges Or EdgeRight
    If nearTop OrElse (y < Corner AndAlso (nearLeft OrElse nearRight)) Then edges = edges Or EdgeTop
    If nearBottom OrElse (y >= height - Corner AndAlso (nearLeft OrElse nearRight)) Then edges = edges Or EdgeBottom
    If edges <> 0 Then Return Part.Edge
    If y >= TitleSize Then Return Part.Content
    Dim fromRight = width - BorderSize - x
    If fromRight > 0 AndAlso fromRight <= ButtonSize Then Return Part.Close
    If fromRight > ButtonSize AndAlso fromRight <= 2 * ButtonSize Then Return Part.Maximize
    If fromRight > 2 * ButtonSize AndAlso fromRight <= 3 * ButtonSize Then Return Part.Minimize
    Return Part.Title
  End Function

  Private Sub FillRectangle(width As Integer, x As Integer, y As Integer, w As Integer, h As Integer, color As UInteger)
    For yy = y To y + h - 1
      Array.Fill(m_pixels, color, yy * width + x, w)
    Next
  End Sub

  ''' <summary>
  ''' The icon at the left of the title bar. Wayland has no request for an application icon (a desktop shell takes one from the
  ''' .desktop file that matches the app id), but this backend draws the title bar itself, so the application's icon (or, when
  ''' it set none, the engine's, through EngineIcon.RenderFor) goes there. The bar picks it up in the next frame.
  ''' </summary>
  Public Sub SetWindowIcon(icon As Sprite) Implements IWindowIcon.SetWindowIcon
    m_icon = ToArgb(EngineIcon.RenderFor(icon, IconSize))
  End Sub

  ' RGBA bytes to one ARGB value each
  Private Shared Function ToArgb(rgba As Byte()) As UInteger()
    Dim pixels(rgba.Length \ 4 - 1) As UInteger
    For i = 0 To pixels.Length - 1
      pixels(i) = (CUInt(rgba(i * 4 + 3)) << 24) Or (CUInt(rgba(i * 4)) << 16) Or (CUInt(rgba(i * 4 + 1)) << 8) Or rgba(i * 4 + 2)
    Next
    Return pixels
  End Function

  ' One pixel of the icon over the title bar's color
  Private Shared Function Over(icon As UInteger, background As UInteger) As UInteger
    Dim a = CInt(icon >> 24)
    If a = 255 Then Return icon
    Dim mixed As UInteger = &HFF000000UI
    For shift = 0 To 16 Step 8
      Dim f = CInt((icon >> shift) And &HFFUI), b = CInt((background >> shift) And &HFFUI)
      mixed = mixed Or (CUInt((f * a + b * (255 - a)) \ 255) << shift)
    Next
    Return mixed
  End Function

  Private Sub DrawDecorations(width As Integer, height As Integer)

    If m_fullScreen Then Return
    Dim edge As Integer
    Dim hover = HitTest(m_pointerX, m_pointerY, edge)
    Dim bar = If(m_active, &HFF3C4A5AUI, &HFF2A2F36UI)
    Dim sides = If(hover = Part.Edge, &HFF7A90A8UI, bar) ' the border lights up where it can be dragged
    Dim ink = If(m_active, &HFFFFFFFFUI, &HFF9AA0A6UI)

    FillRectangle(width, 0, 0, width, TitleSize, bar)                             ' title bar
    FillRectangle(width, 0, TitleSize, BorderSize, height - TitleSize, sides)     ' left
    FillRectangle(width, width - BorderSize, TitleSize, BorderSize, height - TitleSize, sides) ' right
    FillRectangle(width, 0, height - BorderSize, width, BorderSize, sides)        ' bottom

    ' Buttons, from the right: close, maximize, minimize
    Dim left = width - BorderSize - ButtonSize
    If hover = Part.Close Then FillRectangle(width, left, 0, ButtonSize, TitleSize, &HFFC42B1CUI)
    If hover = Part.Maximize Then FillRectangle(width, left - ButtonSize, 0, ButtonSize, TitleSize, &HFF55657AUI)
    If hover = Part.Minimize Then FillRectangle(width, left - 2 * ButtonSize, 0, ButtonSize, TitleSize, &HFF55657AUI)
    ' The icon and the caption, at the left of the bar
    Dim iconY = (TitleSize - IconSize) \ 2
    For y = 0 To IconSize - 1
      For x = 0 To IconSize - 1
        m_pixels((iconY + y) * width + BorderSize + TitleGap + x) = Over(m_icon(y * IconSize + x), bar)
      Next
    Next
    Dim mask = m_titleMask
    If mask IsNot Nothing Then
      Dim textX = BorderSize + TitleGap + IconSize + TitleGap
      Dim textY = (TitleSize - mask.GetLength(1)) \ 2
      For y = 0 To mask.GetLength(1) - 1
        For x = 0 To mask.GetLength(0) - 1
          If mask(x, y) AndAlso textX + x < left - 2 * ButtonSize Then m_pixels((textY + y) * width + textX + x) = ink
        Next
      Next
    End If

    Dim cy = TitleSize \ 2
    For i = -5 To 5 ' the cross
      Dim cx = left + ButtonSize \ 2
      m_pixels((cy + i) * width + cx + i) = ink
      m_pixels((cy + i) * width + cx - i) = ink
    Next
    Dim mx = left - ButtonSize + ButtonSize \ 2 ' the square
    For i = -5 To 5
      m_pixels((cy - 5) * width + mx + i) = ink : m_pixels((cy + 5) * width + mx + i) = ink
      m_pixels((cy + i) * width + mx - 5) = ink : m_pixels((cy + i) * width + mx + 5) = ink
    Next
    Dim nx = left - 2 * ButtonSize + ButtonSize \ 2 ' the bar
    For i = -5 To 5
      m_pixels((cy + 5) * width + nx + i) = ink
    Next

  End Sub

#End Region

#Region "Buffers"

  Private Function FreeBuffer() As Integer
    For i = 0 To 1
      If Not m_busy(i) Then Return i
    Next
    Return -1
  End Function

  ''' <summary>Copies the pixel array into a buffer and shows it.</summary>
  Private Sub Present(index As Integer)
    Dim size = CLng(m_bufferWidth) * m_bufferHeight * 4
    Dim pinned = GCHandle.Alloc(m_pixels, GCHandleType.Pinned)
    Try
      memcpy(m_memory + CInt(index * size), pinned.AddrOfPinnedObject(), New UIntPtr(CULng(size)))
    Finally
      pinned.Free()
    End Try
    m_busy(index) = True
    P.Request(m_surface, 1, IntPtr.Zero, 0, m_buffers(index).ToInt64(), 0, 0)                  ' attach
    P.Request(m_surface, 2, IntPtr.Zero, 0, 0, 0, m_bufferWidth, m_bufferHeight)               ' damage
    P.Request(m_surface, 6, IntPtr.Zero, 0)                                                    ' commit
    P.wl_display_flush(m_display)
  End Sub

  Private Sub AllocateBuffers(width As Integer, height As Integer)

    FreeBuffers()
    m_bufferWidth = Math.Max(1, width)
    m_bufferHeight = Math.Max(1, height)
    Dim stride = m_bufferWidth * 4
    Dim one = CLng(stride) * m_bufferHeight
    m_memorySize = one * 2

    ' Shared memory is a file the compositor maps too; an anonymous one is enough
    Dim fd = P.memfd_create("vbpge", 0)
    P.ftruncate(fd, New IntPtr(m_memorySize))
    m_memory = P.mmap(IntPtr.Zero, New IntPtr(m_memorySize), 3, 1, fd, IntPtr.Zero) ' read and write, shared
    Dim pool = P.Request(m_shm, 0, P.CoreInterface("wl_shm_pool"), 1, 0, fd, m_memorySize)
    Dim bufferInterface = P.CoreInterface("wl_buffer")
    For i = 0 To 1
      m_buffers(i) = P.Request(pool, 0, bufferInterface, 1, 0, i * one, m_bufferWidth, m_bufferHeight, stride, FormatXrgb8888)
      m_busy(i) = False
      P.wl_proxy_add_listener(m_buffers(i), Listener(New Cb2(AddressOf OnBufferRelease)), New IntPtr(i + 1))
    Next
    P.DestroyingRequest(pool, 1) ' the buffers stay valid
    P.close(fd)

    m_pixels = New UInteger(m_bufferWidth * m_bufferHeight - 1) {}
    m_columns = New Integer(m_bufferWidth - 1) {}

  End Sub

  Private Sub FreeBuffers()
    For i = 0 To 1
      If m_buffers(i) <> IntPtr.Zero Then
        P.DestroyingRequest(m_buffers(i), 0)
        m_buffers(i) = IntPtr.Zero
      End If
    Next
    If m_memory <> IntPtr.Zero Then
      P.munmap(m_memory, New IntPtr(m_memorySize))
      m_memory = IntPtr.Zero
    End If
  End Sub

  Private Sub OnBufferRelease(data As IntPtr, sender As IntPtr)
    Dim index = data.ToInt32() - 1
    If index >= 0 AndAlso index <= 1 Then m_busy(index) = False
  End Sub

#End Region

#Region "Events"

  ''' <summary>Reads whatever the compositor has sent, without waiting, and runs the listeners.</summary>
  Private Sub Pump()
    While P.wl_display_prepare_read(m_display) <> 0
      P.wl_display_dispatch_pending(m_display)
    End While
    P.wl_display_flush(m_display)
    Dim fds As New P.PollFd With {.Fd = P.wl_display_get_fd(m_display), .Events = 1} ' POLLIN
    If P.poll(fds, New UIntPtr(1UL), 0) > 0 Then
      P.wl_display_read_events(m_display)
    Else
      P.wl_display_cancel_read(m_display)
    End If
    P.wl_display_dispatch_pending(m_display)
  End Sub

  ''' <summary>Builds the table of function pointers libwayland calls for an object's events, in the protocol's order.</summary>
  Private Function Listener(ParamArray callbacks As [Delegate]()) As IntPtr
    Dim table = Marshal.AllocHGlobal(callbacks.Length * IntPtr.Size)
    For i = 0 To callbacks.Length - 1
      m_keep.Add(callbacks(i))
      Marshal.WriteIntPtr(table, i * IntPtr.Size, Marshal.GetFunctionPointerForDelegate(callbacks(i)))
    Next
    Return table
  End Function

  Private Shared Sub SetString(proxy As IntPtr, opcode As Integer, text As String)
    Dim utf8 = Marshal.StringToCoTaskMemUTF8(text)
    Try
      P.Request(proxy, opcode, IntPtr.Zero, 0, utf8.ToInt64())
    Finally
      Marshal.FreeCoTaskMem(utf8)
    End Try
  End Sub

  Private Sub OnGlobal(data As IntPtr, sender As IntPtr, name As UInteger, [interface] As IntPtr, version As UInteger)
    Dim wanted = Marshal.PtrToStringAnsi([interface])
    Select Case wanted
      Case "wl_compositor" : m_compositor = Bind(name, wanted, [interface])
      Case "wl_shm" : m_shm = Bind(name, wanted, [interface])
      Case "xdg_wm_base" : m_wmBase = Bind(name, wanted, [interface])
      Case "wl_output"
        ' The monitor's size comes as the "mode" event right after the bind; the first output is the one that is used
        If m_output = IntPtr.Zero Then
          m_output = Bind(name, wanted, [interface])
          P.wl_proxy_add_listener(m_output, Listener(New OutputGeometry(AddressOf OnOutputGeometry), New OutputMode(AddressOf OnOutputMode)), IntPtr.Zero)
        End If
      Case "wl_seat"
        If m_seat = IntPtr.Zero Then
          m_seat = Bind(name, wanted, [interface])
          P.wl_proxy_add_listener(m_seat, Listener(New Cb3(AddressOf OnSeatCapabilities)), IntPtr.Zero)
        End If
    End Select
  End Sub

  Private Sub OnOutputGeometry(data As IntPtr, sender As IntPtr, x As Integer, y As Integer, physicalWidth As Integer, physicalHeight As Integer, subpixel As Integer, make As IntPtr, model As IntPtr, transform As Integer)
  End Sub

  Private Sub OnOutputMode(data As IntPtr, sender As IntPtr, flags As UInteger, width As Integer, height As Integer, refresh As Integer)
    If (flags And 1UI) <> 0 Then ' the current mode (the others are modes the monitor could be set to)
      m_outputWidth = width
      m_outputHeight = height
    End If
  End Sub

  ''' <summary>wl_registry.bind: the protocol sends the interface's name and version along with the new object.</summary>
  Private Function Bind(name As UInteger, interfaceName As String, nameText As IntPtr) As IntPtr
    Dim description = If(interfaceName.StartsWith("xdg_"), P.XdgWmBase, P.CoreInterface(interfaceName))
    Return P.Request(m_registry, 0, description, 1, name, nameText.ToInt64(), 1, 0)
  End Function

  Private Sub OnGlobalRemove(data As IntPtr, sender As IntPtr, name As UInteger)
  End Sub

  Private Sub OnPing(data As IntPtr, sender As IntPtr, serial As UInteger)
    P.Request(m_wmBase, 3, IntPtr.Zero, 0, serial) ' pong
    P.wl_display_flush(m_display)
  End Sub

  Private Sub OnSurfaceConfigure(data As IntPtr, sender As IntPtr, serial As UInteger)
    P.Request(m_xdgSurface, 4, IntPtr.Zero, 0, serial) ' ack_configure
    m_configured = True
  End Sub

  Private Sub OnToplevelConfigure(data As IntPtr, sender As IntPtr, width As Integer, height As Integer, states As IntPtr)

    ' The states are an array of 32 bit values; 2 means full screen
    m_fullScreen = False
    Dim count = CInt(Marshal.ReadInt64(states, 0)) \ 4
    Dim list = Marshal.ReadIntPtr(states, 16)
    For i = 0 To count - 1
      If Marshal.ReadInt32(list, i * 4) = 2 Then m_fullScreen = True
    Next

    ' A size of 0 means "your choice": a window that is neither maximized nor full screen goes back to the size it had
    ' (the compositor does not remember it for us). The compositor speaks of the whole window, the engine only of the inside.
    m_maximized = False
    For i = 0 To count - 1
      If Marshal.ReadInt32(list, i * 4) = 1 Then m_maximized = True
    Next
    Dim floating = Not m_fullScreen AndAlso Not m_maximized
    If width > 0 AndAlso height > 0 Then
      If floating Then m_floatWidth = width : m_floatHeight = height
    ElseIf floating AndAlso m_floatWidth > 0 Then
      width = m_floatWidth
      height = m_floatHeight
    End If
    If width > 0 AndAlso height > 0 Then
      m_pendingWidth = width
      m_pendingHeight = height
      Dim inner = Math.Max(1, width - 2 * BorderX())
      Dim innerHeight = Math.Max(1, height - TitleY() - BorderY())
      If m_host IsNot Nothing AndAlso m_configured AndAlso (inner <> m_windowWidth OrElse innerHeight <> m_windowHeight) Then
        m_windowWidth = inner
        m_windowHeight = innerHeight
        m_host.UpdateWindowSize(inner, innerHeight)
      End If
    End If

  End Sub

  Private Sub OnToplevelClose(data As IntPtr, sender As IntPtr)
    m_host.Terminate()
  End Sub

  Private Sub OnSeatCapabilities(data As IntPtr, sender As IntPtr, capabilities As UInteger)
    If (capabilities And 1UI) <> 0 AndAlso m_pointer = IntPtr.Zero Then
      m_pointer = P.Request(m_seat, 0, P.CoreInterface("wl_pointer"), 1, 0)
      P.wl_proxy_add_listener(m_pointer, Listener(New PointerEnter(AddressOf OnPointerEnter), New SurfaceEvent(AddressOf OnPointerLeave),
                                                  New PointerMotion(AddressOf OnPointerMotion), New Cb6(AddressOf OnPointerButton), New PointerAxis(AddressOf OnPointerAxis)), IntPtr.Zero)
    End If
    If (capabilities And 2UI) <> 0 AndAlso m_keyboard = IntPtr.Zero Then
      m_keyboard = P.Request(m_seat, 1, P.CoreInterface("wl_keyboard"), 1, 0)
      P.wl_proxy_add_listener(m_keyboard, Listener(New KeyboardKeymap(AddressOf OnKeymap), New KeyboardEnter(AddressOf OnKeyboardEnter), New SurfaceEvent(AddressOf OnKeyboardLeave),
                                                   New Cb6(AddressOf OnKey), New KeyboardModifiers(AddressOf OnModifiers)), IntPtr.Zero)
    End If
  End Sub

  ''' <summary>Shows the cursor that suits what the pointer is over: a resize arrow on the border, the arrow elsewhere.</summary>
  Private Sub UpdateCursor()

    Dim edges As Integer
    Dim shape As CursorShape
    If HitTest(m_pointerX, m_pointerY, edges) = Part.Edge Then
      Select Case edges
        Case EdgeLeft, EdgeRight : shape = CursorShape.ResizeHorizontal
        Case EdgeTop, EdgeBottom : shape = CursorShape.ResizeVertical
        Case EdgeLeft Or EdgeTop, EdgeRight Or EdgeBottom : shape = CursorShape.ResizeDiagonalDown
        Case Else : shape = CursorShape.ResizeDiagonalUp
      End Select
    End If
    If CInt(shape) = m_cursorShape OrElse m_pointer = IntPtr.Zero Then Return
    m_cursorShape = CInt(shape)

    If m_cursorSurface = IntPtr.Zero Then MakeCursors()
    Dim size = m_cursorSizes(CInt(shape))
    Dim hotspot = m_cursorHotspots(CInt(shape))
    P.Request(m_cursorSurface, 1, IntPtr.Zero, 0, m_cursorBuffers(CInt(shape)).ToInt64(), 0, 0) ' attach
    P.Request(m_cursorSurface, 2, IntPtr.Zero, 0, 0, 0, size.Width, size.Height)                ' damage
    P.Request(m_cursorSurface, 6, IntPtr.Zero, 0)                                              ' commit
    P.Request(m_pointer, 0, IntPtr.Zero, 0, m_enterSerial, m_cursorSurface.ToInt64(), hotspot.X, hotspot.Y) ' wl_pointer.set_cursor
    P.wl_display_flush(m_display)

  End Sub

  ''' <summary>Puts every cursor picture into one shared memory block and makes a buffer for each.</summary>
  Private Sub MakeCursors()

    Dim images(4) As CursorImage
    Dim total = 0
    For i = 0 To 4
      images(i) = CursorImages.Create(CType(i, CursorShape))
      total += images(i).Width * images(i).Height * 4
    Next

    Dim fd = P.memfd_create("vbpge-cursors", 0)
    P.ftruncate(fd, New IntPtr(total))
    Dim memory = P.mmap(IntPtr.Zero, New IntPtr(total), 3, 1, fd, IntPtr.Zero)
    Dim pool = P.Request(m_shm, 0, P.CoreInterface("wl_shm_pool"), 1, 0, fd, total)
    Dim bufferInterface = P.CoreInterface("wl_buffer")
    Dim offset = 0
    For i = 0 To 4
      Dim image = images(i)
      Dim bytes = image.Width * image.Height * 4
      Dim pinned = GCHandle.Alloc(image.Pixels, GCHandleType.Pinned)
      Try
        memcpy(memory + offset, pinned.AddrOfPinnedObject(), New UIntPtr(CUInt(bytes)))
      Finally
        pinned.Free()
      End Try
      m_cursorBuffers(i) = P.Request(pool, 0, bufferInterface, 1, 0, offset, image.Width, image.Height, image.Width * 4, 0) ' ARGB8888
      m_cursorHotspots(i) = (image.HotspotX, image.HotspotY)
      m_cursorSizes(i) = (image.Width, image.Height)
      offset += bytes
    Next
    P.DestroyingRequest(pool, 1)
    P.close(fd)
    P.munmap(memory, New IntPtr(total))
    m_cursorSurface = P.Request(m_compositor, 0, P.CoreInterface("wl_surface"), 1, 0)

  End Sub

  ' Wayland sends positions as 24.8 fixed point, relative to the whole window
  Private Sub OnPointerEnter(data As IntPtr, sender As IntPtr, serial As UInteger, surface As IntPtr, x As Integer, y As Integer)
    m_pointerSerial = serial
    m_enterSerial = serial
    m_pointerX = x >> 8 : m_pointerY = y >> 8
    m_cursorShape = -1 ' the compositor forgets the cursor whenever the pointer enters
    UpdateCursor()
    m_host.UpdateMouseFocus(True)
    m_host.UpdateMouse(m_pointerX - BorderX(), m_pointerY - TitleY())
  End Sub

  Private Sub OnPointerLeave(data As IntPtr, sender As IntPtr, serial As UInteger, surface As IntPtr)
    m_pointerX = -1 : m_pointerY = -1
    m_host.UpdateMouseFocus(False)
  End Sub

  Private Sub OnPointerMotion(data As IntPtr, sender As IntPtr, time As UInteger, x As Integer, y As Integer)
    m_pointerX = x >> 8 : m_pointerY = y >> 8
    UpdateCursor()
    m_host.UpdateMouse(m_pointerX - BorderX(), m_pointerY - TitleY())
  End Sub

  Private Sub OnPointerButton(data As IntPtr, sender As IntPtr, serial As UInteger, time As UInteger, button As UInteger, state As UInteger)

    Dim pressed = (state = 1UI)
    Dim edges As Integer
    Dim target = HitTest(m_pointerX, m_pointerY, edges)

    ' A press on the decorations belongs to the window, not the game
    If pressed AndAlso button = &H110UI AndAlso target <> Part.Content Then
      Select Case target
        Case Part.Close : m_host.Terminate()
        Case Part.Maximize : P.Request(m_toplevel, If(m_maximized, 10, 9), IntPtr.Zero, 0) ' unset_maximized, set_maximized
        Case Part.Minimize : P.Request(m_toplevel, 13, IntPtr.Zero, 0)                    ' set_minimized
        Case Part.Title : P.Request(m_toplevel, 5, IntPtr.Zero, 0, m_seat.ToInt64(), serial) ' move
        Case Part.Edge : P.Request(m_toplevel, 6, IntPtr.Zero, 0, m_seat.ToInt64(), serial, edges) ' resize
      End Select
      P.wl_display_flush(m_display)
      Return
    End If

    ' Inside, the game sees the buttons (and the release of one it saw pressed, wherever the pointer went)
    If pressed Then
      If target <> Part.Content Then Return
      m_contentPressed = True
    ElseIf Not m_contentPressed Then
      Return
    End If
    Select Case button
      Case &H110UI : m_host.UpdateMouseButton(0, pressed) ' BTN_LEFT
      Case &H111UI : m_host.UpdateMouseButton(1, pressed) ' BTN_RIGHT
      Case &H112UI : m_host.UpdateMouseButton(2, pressed) ' BTN_MIDDLE
    End Select

  End Sub

  Private Sub OnPointerAxis(data As IntPtr, sender As IntPtr, time As UInteger, axis As UInteger, value As Integer)
    ' Axis 0 is the vertical wheel; a negative value is away from the user, which the engine counts as forward
    If axis = 0UI AndAlso value <> 0 Then m_host.UpdateMouseWheel(If(value < 0, 120, -120))
  End Sub

  Private Sub OnKeymap(data As IntPtr, sender As IntPtr, format As UInteger, fd As Integer, size As UInteger)
    P.close(fd) ' the layout is not needed: keys are used as the physical keys they are
  End Sub

  Private Sub OnKeyboardEnter(data As IntPtr, sender As IntPtr, serial As UInteger, surface As IntPtr, keys As IntPtr)
    m_active = True
    m_host.UpdateKeyFocus(True)
  End Sub

  Private Sub OnKeyboardLeave(data As IntPtr, sender As IntPtr, serial As UInteger, surface As IntPtr)
    m_active = False
    m_host.UpdateKeyFocus(False)
  End Sub

  Private Sub OnKey(data As IntPtr, sender As IntPtr, serial As UInteger, time As UInteger, code As UInteger, state As UInteger)
    Dim key As Key
    If m_keyMap.TryGetValue(CInt(code), key) Then m_host.UpdateKey(key, state = 1UI)
  End Sub

  Private Sub OnModifiers(data As IntPtr, sender As IntPtr, serial As UInteger, depressed As UInteger, latched As UInteger, locked As UInteger, group As UInteger)
  End Sub

  ' Linux input event codes (linux/input-event-codes.h), which Wayland sends for keys
  Private Sub BuildKeyMap()
    Dim letters = {30, 48, 46, 32, 18, 33, 34, 35, 23, 36, 37, 38, 50, 49, 24, 25, 16, 19, 31, 20, 22, 47, 17, 45, 21, 44} ' A to Z
    For i = 0 To 25 : m_keyMap(letters(i)) = CType(Key.A + i, Key) : Next
    For i = 0 To 8 : m_keyMap(2 + i) = CType(Key.K1 + i, Key) : Next
    m_keyMap(11) = Key.K0
    For i = 0 To 9 : m_keyMap(59 + i) = CType(Key.F1 + i, Key) : Next
    m_keyMap(87) = Key.F11 : m_keyMap(88) = Key.F12
    m_keyMap(1) = Key.ESCAPE : m_keyMap(14) = Key.BACK : m_keyMap(15) = Key.TAB : m_keyMap(28) = Key.ENTER : m_keyMap(96) = Key.ENTER
    m_keyMap(57) = Key.SPACE : m_keyMap(58) = Key.CAPS_LOCK : m_keyMap(119) = Key.PAUSE : m_keyMap(70) = Key.SCROLL
    m_keyMap(42) = Key.SHIFT : m_keyMap(54) = Key.SHIFT : m_keyMap(29) = Key.CTRL : m_keyMap(97) = Key.CTRL
    m_keyMap(56) = Key.ALT : m_keyMap(100) = Key.ALT
    m_keyMap(103) = Key.UP : m_keyMap(108) = Key.DOWN : m_keyMap(105) = Key.LEFT : m_keyMap(106) = Key.RIGHT
    m_keyMap(102) = Key.HOME : m_keyMap(107) = Key.[END] : m_keyMap(104) = Key.PGUP : m_keyMap(109) = Key.PGDN
    m_keyMap(110) = Key.INS : m_keyMap(111) = Key.DEL
    m_keyMap(82) = Key.NP0 : m_keyMap(79) = Key.NP1 : m_keyMap(80) = Key.NP2 : m_keyMap(81) = Key.NP3 : m_keyMap(75) = Key.NP4
    m_keyMap(76) = Key.NP5 : m_keyMap(77) = Key.NP6 : m_keyMap(71) = Key.NP7 : m_keyMap(72) = Key.NP8 : m_keyMap(73) = Key.NP9
    m_keyMap(55) = Key.NP_MUL : m_keyMap(98) = Key.NP_DIV : m_keyMap(78) = Key.NP_ADD : m_keyMap(74) = Key.NP_SUB : m_keyMap(83) = Key.NP_DECIMAL
    m_keyMap(12) = Key.MINUS : m_keyMap(13) = Key.EQUALS : m_keyMap(51) = Key.COMMA : m_keyMap(52) = Key.PERIOD
    m_keyMap(39) = Key.OEM_1 : m_keyMap(53) = Key.OEM_2 : m_keyMap(41) = Key.OEM_3 : m_keyMap(26) = Key.OEM_4
    m_keyMap(43) = Key.OEM_5 : m_keyMap(27) = Key.OEM_6 : m_keyMap(40) = Key.OEM_7
  End Sub

#End Region

End Class
