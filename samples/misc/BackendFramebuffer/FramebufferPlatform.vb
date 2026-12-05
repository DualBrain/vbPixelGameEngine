Imports System.IO
Imports System.Runtime.InteropServices

' The oldest way to draw on the Linux console: the kernel's framebuffer device (/dev/fb0), memory mapped and written
' directly. It needs a virtual console and permission for the device, which usually means being in the "video" group.
' Modern kernels still offer it, emulated on top of DRM; DrmPlatform talks to DRM itself.
'
' For testing without a console, the environment variable VBPGE_FB_FILE can name an ordinary file and a size, as in
' "/tmp/frame.raw:640x400". The screen is then that file (32 bits per pixel, B G R x), which any image tool can open.

''' <summary>The Linux framebuffer device as a platform.</summary>
Friend NotInheritable Class FramebufferPlatform
  Inherits ConsolePlatform

  Private Const FBIOGET_VSCREENINFO As ULong = &H4600UL
  Private Const FBIOGET_FSCREENINFO As ULong = &H4602UL
  Private Const FBIO_WAITFORVSYNC As ULong = &H40044620UL

  Private m_fd As Integer = -1
  Private m_mappedBase As IntPtr
  Private m_mappedLength As Long
  Private m_realDevice As Boolean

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

  Protected Overrides ReadOnly Property IsRealDisplay As Boolean
    Get
      Return m_realDevice
    End Get
  End Property

  Public Overrides Sub WaitForVerticalBlank()
    If m_realDevice Then
      Dim zero As Integer
      IoctlRef(m_fd, FBIO_WAITFORVSYNC, zero) ' not every driver supports it; the result does not matter
    End If
  End Sub

  Protected Overrides Function OpenScreen() As Boolean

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

  Protected Overrides Sub CloseScreen()
    If m_mappedBase <> IntPtr.Zero Then
      MUnmap(m_mappedBase, New UIntPtr(CULng(m_mappedLength)))
      m_mappedBase = IntPtr.Zero
    End If
    If m_fd >= 0 Then
      Close(m_fd)
      m_fd = -1
    End If
  End Sub

End Class
