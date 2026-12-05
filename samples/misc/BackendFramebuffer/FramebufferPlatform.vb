Imports System.IO
Imports System.Runtime.InteropServices
Imports VbPixelGameEngine
Imports Key = VbPixelGameEngine.PixelGameEngine.Key

' A platform with no window system at all: the Linux console. The "window" is the whole screen, which the platform draws
' into through the kernel's framebuffer device (/dev/fb0), and the keyboard and mouse are read straight from the kernel's
' evdev devices (/dev/input/event*). It needs a virtual console (not a desktop session) and permission for those devices,
' which usually means being in the "video" and "input" groups.
'
' The renderer is separate (FramebufferRenderer.vb) and reaches the memory through IFramebuffer, so another renderer could
' draw into the same screen.
'
' For testing without a console, the environment variable VBPGE_FB_FILE can name an ordinary file and a size, as in
' "/tmp/frame.raw:640x400". The screen is then that file (32 bits per pixel, B G R x), which any image tool can open.

''' <summary>The screen's memory, as the framebuffer device describes it.</summary>
Friend Interface IFramebuffer

  ''' <summary>The first byte of the visible screen.</summary>
  ReadOnly Property Memory As IntPtr
  ReadOnly Property Width As Integer
  ReadOnly Property Height As Integer
  ''' <summary>Bytes from the start of one row to the start of the next.</summary>
  ReadOnly Property Stride As Integer
  ''' <summary>16 or 32.</summary>
  ReadOnly Property BitsPerPixel As Integer
  ReadOnly Property RedOffset As Integer
  ReadOnly Property RedLength As Integer
  ReadOnly Property GreenOffset As Integer
  ReadOnly Property GreenLength As Integer
  ReadOnly Property BlueOffset As Integer
  ReadOnly Property BlueLength As Integer

  ''' <summary>Waits for the display's next vertical blank, where the device can do so.</summary>
  Sub WaitForVerticalBlank()

End Interface

Friend NotInheritable Class FramebufferPlatform
  Implements IPlatform, IFramebuffer

  Private Const FBIOGET_VSCREENINFO As ULong = &H4600UL
  Private Const FBIOGET_FSCREENINFO As ULong = &H4602UL
  Private Const FBIO_WAITFORVSYNC As ULong = &H40044620UL
  Private Const KDSETMODE As ULong = &H4B3AUL
  Private Const KDGKBMODE As ULong = &H4B44UL
  Private Const KDSKBMODE As ULong = &H4B45UL
  Private Const KD_TEXT As Integer = 0
  Private Const KD_GRAPHICS As Integer = 1
  Private Const K_OFF As Integer = 4

  Private Const EV_KEY As Integer = 1
  Private Const EV_REL As Integer = 2
  Private Const REL_X As Integer = 0
  Private Const REL_Y As Integer = 1
  Private Const REL_WHEEL As Integer = 8
  Private Const BTN_LEFT As Integer = &H110
  Private Const BTN_RIGHT As Integer = &H111
  Private Const BTN_MIDDLE As Integer = &H112

  Private m_host As IEngineHost
  Private m_fd As Integer = -1
  Private m_memory As IntPtr
  Private m_mappedBase As IntPtr
  Private m_mappedLength As Long
  Private m_width As Integer
  Private m_height As Integer
  Private m_stride As Integer
  Private m_bits As Integer
  Private m_redOffset, m_redLength, m_greenOffset, m_greenLength, m_blueOffset, m_blueLength As Integer
  Private m_realDevice As Boolean

  Private m_console As Integer = -1
  Private m_savedKeyboardMode As Integer
  Private m_inputs As New List(Of Integer)
  Private m_event(23) As Byte ' one struct input_event: 16 bytes of time, type, code, value
  Private m_mouseX As Integer
  Private m_mouseY As Integer
  Private ReadOnly m_keyMap As New Dictionary(Of Integer, Key)

  Public Shared ReadOnly Property DevicePath As String
    Get
      Return If(Environment.GetEnvironmentVariable("FRAMEBUFFER"), "/dev/fb0")
    End Get
  End Property

  ''' <summary>True when the framebuffer device (or the test file) is there to be used.</summary>
  Public Shared Function IsAvailable() As Boolean
    If Not OperatingSystem.IsLinux() Then Return False
    If Not String.IsNullOrEmpty(Environment.GetEnvironmentVariable("VBPGE_FB_FILE")) Then Return True
    Return File.Exists(DevicePath)
  End Function

#Region "IFramebuffer"

  Public ReadOnly Property Memory As IntPtr Implements IFramebuffer.Memory
    Get
      Return m_memory
    End Get
  End Property
  Public ReadOnly Property Width As Integer Implements IFramebuffer.Width
    Get
      Return m_width
    End Get
  End Property
  Public ReadOnly Property Height As Integer Implements IFramebuffer.Height
    Get
      Return m_height
    End Get
  End Property
  Public ReadOnly Property Stride As Integer Implements IFramebuffer.Stride
    Get
      Return m_stride
    End Get
  End Property
  Public ReadOnly Property BitsPerPixel As Integer Implements IFramebuffer.BitsPerPixel
    Get
      Return m_bits
    End Get
  End Property
  Public ReadOnly Property RedOffset As Integer Implements IFramebuffer.RedOffset
    Get
      Return m_redOffset
    End Get
  End Property
  Public ReadOnly Property RedLength As Integer Implements IFramebuffer.RedLength
    Get
      Return m_redLength
    End Get
  End Property
  Public ReadOnly Property GreenOffset As Integer Implements IFramebuffer.GreenOffset
    Get
      Return m_greenOffset
    End Get
  End Property
  Public ReadOnly Property GreenLength As Integer Implements IFramebuffer.GreenLength
    Get
      Return m_greenLength
    End Get
  End Property
  Public ReadOnly Property BlueOffset As Integer Implements IFramebuffer.BlueOffset
    Get
      Return m_blueOffset
    End Get
  End Property
  Public ReadOnly Property BlueLength As Integer Implements IFramebuffer.BlueLength
    Get
      Return m_blueLength
    End Get
  End Property

  Public Sub WaitForVerticalBlank() Implements IFramebuffer.WaitForVerticalBlank
    If m_realDevice Then
      Dim zero As Integer
      IoctlRef(m_fd, FBIO_WAITFORVSYNC, zero) ' not every driver supports it; the result does not matter
    End If
  End Sub

#End Region

#Region "IPlatform"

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
    RestoreConsole()
    For Each fd In m_inputs
      Close(fd)
    Next
    m_inputs.Clear()
    If m_mappedBase <> IntPtr.Zero Then
      MUnmap(m_mappedBase, New UIntPtr(CULng(m_mappedLength)))
      m_mappedBase = IntPtr.Zero
    End If
    If m_fd >= 0 Then
      Close(m_fd)
      m_fd = -1
    End If
  End Sub

  ' The window is the whole screen, whatever size was asked for
  Public Function CreateWindowPane(x As Integer, y As Integer, ByRef width As Integer, ByRef height As Integer, fullScreen As Boolean) As Boolean Implements IPlatform.CreateWindowPane

    If Not OpenScreen() Then Return False
    width = m_width
    height = m_height
    m_mouseX = m_width \ 2
    m_mouseY = m_height \ 2

    ' The text console would draw over the game and take the keystrokes, so it is switched off until the game ends
    AddHandler Console.CancelKeyPress, Sub(sender, e) RestoreConsole()
    AddHandler AppDomain.CurrentDomain.ProcessExit, Sub() RestoreConsole()
    SuspendConsole()
    OpenInputDevices()

    m_host.UpdateWindowSize(m_width, m_height)
    m_host.UpdateKeyFocus(True)
    m_host.UpdateMouseFocus(True)
    m_host.UpdateMouse(m_mouseX, m_mouseY)
    Return True

  End Function

  Public Sub SetWindowTitle(title As String) Implements IPlatform.SetWindowTitle
  End Sub

  ' Nothing to run here: events are read from the devices in HandleSystemEvent
  Public Sub StartSystemEventLoop() Implements IPlatform.StartSystemEventLoop
  End Sub

  Public Sub HandleSystemEvent() Implements IPlatform.HandleSystemEvent
    For Each fd In m_inputs
      ReadEvents(fd)
    Next
  End Sub

#End Region

#Region "The screen"

  Private Function OpenScreen() As Boolean

    Dim fake = Environment.GetEnvironmentVariable("VBPGE_FB_FILE")
    If Not String.IsNullOrEmpty(fake) Then Return OpenTestFile(fake)

    m_fd = Open(DevicePath, O_RDWR)
    If m_fd < 0 Then
      Console.Error.WriteLine("Cannot open " & DevicePath & " (errno " & Marshal.GetLastWin32Error() & "). Are you in the ""video"" group, and on a virtual console?")
      Return False
    End If

    Dim variable(159) As Byte
    Dim fixedInfo(127) As Byte
    If Ioctl(m_fd, FBIOGET_VSCREENINFO, variable) < 0 OrElse Ioctl(m_fd, FBIOGET_FSCREENINFO, fixedInfo) < 0 Then
      Console.Error.WriteLine(DevicePath & " is not a framebuffer device.")
      Return False
    End If

    ' struct fb_var_screeninfo and struct fb_fix_screeninfo (64 bit layouts)
    m_width = BitConverter.ToInt32(variable, 0)
    m_height = BitConverter.ToInt32(variable, 4)
    Dim yOffset = BitConverter.ToInt32(variable, 20)
    m_bits = BitConverter.ToInt32(variable, 24)
    m_redOffset = BitConverter.ToInt32(variable, 32) : m_redLength = BitConverter.ToInt32(variable, 36)
    m_greenOffset = BitConverter.ToInt32(variable, 44) : m_greenLength = BitConverter.ToInt32(variable, 48)
    m_blueOffset = BitConverter.ToInt32(variable, 56) : m_blueLength = BitConverter.ToInt32(variable, 60)
    Dim memoryLength = BitConverter.ToUInt32(fixedInfo, 24)
    m_stride = BitConverter.ToInt32(fixedInfo, 48)

    If m_bits <> 32 AndAlso m_bits <> 16 Then
      Console.Error.WriteLine("The framebuffer is " & m_bits & " bits per pixel; only 32 and 16 are supported.")
      Return False
    End If

    m_mappedLength = memoryLength
    m_mappedBase = MMap(IntPtr.Zero, New UIntPtr(CULng(memoryLength)), PROT_READ_WRITE, MAP_SHARED, m_fd, 0)
    If m_mappedBase = New IntPtr(-1) Then
      m_mappedBase = IntPtr.Zero
      Console.Error.WriteLine("Cannot map the framebuffer's memory.")
      Return False
    End If
    m_memory = m_mappedBase + yOffset * m_stride
    m_realDevice = True
    Return True

  End Function

  ' "path:WIDTHxHEIGHT"
  Private Function OpenTestFile(spec As String) As Boolean
    Dim colon = spec.LastIndexOf(":"c)
    Dim sizes = If(colon > 0, spec.Substring(colon + 1).Split("x"c), Array.Empty(Of String)())
    If sizes.Length <> 2 OrElse Not Integer.TryParse(sizes(0), m_width) OrElse Not Integer.TryParse(sizes(1), m_height) Then
      Console.Error.WriteLine("VBPGE_FB_FILE should look like /tmp/frame.raw:640x400")
      Return False
    End If
    m_bits = 32 : m_stride = m_width * 4
    m_redOffset = 16 : m_redLength = 8 : m_greenOffset = 8 : m_greenLength = 8 : m_blueOffset = 0 : m_blueLength = 8

    m_mappedLength = CLng(m_stride) * m_height
    m_fd = Open(spec.Substring(0, colon), O_RDWR Or &H40, &H1A4UI) ' O_CREAT, mode 0644
    If m_fd < 0 Then Return False
    FTruncate(m_fd, m_mappedLength)
    m_mappedBase = MMap(IntPtr.Zero, New UIntPtr(CULng(m_mappedLength)), PROT_READ_WRITE, MAP_SHARED, m_fd, 0)
    If m_mappedBase = New IntPtr(-1) Then
      m_mappedBase = IntPtr.Zero
      Return False
    End If
    m_memory = m_mappedBase
    Return True
  End Function

#End Region

#Region "The text console"

  ' Stops the console from drawing text and from turning key presses into input for the shell
  Private Sub SuspendConsole()
    If m_realDevice = False Then Return
    m_console = Open("/dev/tty", O_RDWR)
    If m_console < 0 Then Return
    If IoctlRef(m_console, KDGKBMODE, m_savedKeyboardMode) < 0 Then
      ' Not a virtual console (a terminal inside a desktop, or ssh): leave it alone
      Close(m_console)
      m_console = -1
      Return
    End If
    IoctlInt(m_console, KDSKBMODE, K_OFF)
    IoctlInt(m_console, KDSETMODE, KD_GRAPHICS)
  End Sub

  Private Sub RestoreConsole()
    If m_console >= 0 Then
      IoctlInt(m_console, KDSETMODE, KD_TEXT)
      IoctlInt(m_console, KDSKBMODE, m_savedKeyboardMode)
      Close(m_console)
      m_console = -1
    End If
  End Sub

#End Region

#Region "Input"

  ' Opens every event device that has keys or relative movement (keyboards, mice, some pointing sticks)
  Private Sub OpenInputDevices()
    If Not Directory.Exists("/dev/input") Then Return
    Dim capabilities(3) As Byte
    For Each path In Directory.GetFiles("/dev/input", "event*")
      Dim fd = Open(path, O_RDONLY Or O_NONBLOCK)
      If fd < 0 Then Continue For
      ' EVIOCGBIT(0, 4): the types of event the device produces
      Dim request = (2UL << 30) Or (4UL << 16) Or (CULng(AscW("E"c)) << 8) Or &H20UL
      If Ioctl(fd, request, capabilities) >= 0 AndAlso (capabilities(0) And ((1 << EV_KEY) Or (1 << EV_REL))) <> 0 Then
        m_inputs.Add(fd)
      Else
        Close(fd)
      End If
    Next
    If m_inputs.Count = 0 Then Console.Error.WriteLine("No input devices could be opened. Are you in the ""input"" group?")
  End Sub

  Private Sub ReadEvents(fd As Integer)
    Dim moved As Boolean
    Do
      If CLng(Read(fd, m_event, New UIntPtr(24UL))) < 24 Then Exit Do
      Dim type = BitConverter.ToUInt16(m_event, 16)
      Dim code = BitConverter.ToUInt16(m_event, 18)
      Dim value = BitConverter.ToInt32(m_event, 20)

      If type = EV_KEY Then
        If value <> 2 Then ' the engine makes its own key repeats
          Select Case code
            Case BTN_LEFT : m_host.UpdateMouseButton(0, value = 1)
            Case BTN_RIGHT : m_host.UpdateMouseButton(1, value = 1)
            Case BTN_MIDDLE : m_host.UpdateMouseButton(2, value = 1)
            Case Else
              Dim key As Key
              If m_keyMap.TryGetValue(code, key) Then m_host.UpdateKey(key, value = 1)
          End Select
        End If
      ElseIf type = EV_REL Then
        Select Case code
          Case REL_X : m_mouseX = Math.Clamp(m_mouseX + value, 0, m_width - 1) : moved = True
          Case REL_Y : m_mouseY = Math.Clamp(m_mouseY + value, 0, m_height - 1) : moved = True
          Case REL_WHEEL : m_host.UpdateMouseWheel(value * 120)
        End Select
      End If
    Loop
    If moved Then m_host.UpdateMouse(m_mouseX, m_mouseY)
  End Sub

  ' Linux input event codes (linux/input-event-codes.h)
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
