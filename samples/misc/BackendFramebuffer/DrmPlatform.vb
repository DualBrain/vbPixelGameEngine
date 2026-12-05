Imports System.IO
Imports System.Runtime.InteropServices

' Drawing on the Linux console the way the kernel intends today: DRM/KMS ("kernel mode setting"). The platform asks the
' graphics driver (/dev/dri/card0) which display is connected, picks its preferred mode, creates a "dumb buffer" (plain
' memory the CPU can write, which every driver supports), maps it and shows it on the display. The previous mode is put back
' when the game ends. No Mesa, no libdrm and no GPU acceleration are involved, only ioctls.
'
' It needs a virtual console with nothing else (no desktop session) holding the display, and permission for the device,
' which usually means being in the "video" group. Machines whose driver only offers /dev/fb0 can use FramebufferPlatform.

''' <summary>A DRM/KMS display, drawn to through a dumb buffer.</summary>
Friend NotInheritable Class DrmPlatform
  Inherits ConsolePlatform

  ' DRM_IOWR('d', nr, size): the ioctl numbers of linux/drm.h and linux/drm_mode.h
  Private Const NR_GETRESOURCES As Integer = &HA0
  Private Const NR_GETCRTC As Integer = &HA1
  Private Const NR_SETCRTC As Integer = &HA2
  Private Const NR_GETENCODER As Integer = &HA6
  Private Const NR_GETCONNECTOR As Integer = &HA7
  Private Const NR_ADDFB As Integer = &HAE
  Private Const NR_RMFB As Integer = &HAF
  Private Const NR_CREATE_DUMB As Integer = &HB2
  Private Const NR_MAP_DUMB As Integer = &HB3
  Private Const NR_DESTROY_DUMB As Integer = &HB4
  Private Const NR_WAIT_VBLANK As Integer = &H3A
  Private Const DRM_IOCTL_SET_MASTER As ULong = &H641EUL
  Private Const DRM_IOCTL_DROP_MASTER As ULong = &H641FUL

  Private Const DRM_MODE_CONNECTED As UInteger = 1UI
  Private Const DRM_MODE_TYPE_PREFERRED As UInteger = 8UI
  Private Const ModeInfoSize As Integer = 68

  Private m_card As Integer = -1
  Private m_connectorId As UInteger
  Private m_crtcId As UInteger
  Private m_crtcIndex As Integer
  Private m_mode As Byte()
  Private m_handle As UInteger
  Private m_framebufferId As UInteger
  Private m_mappedBase As IntPtr
  Private m_mappedLength As Long
  Private m_savedCrtc As Byte()

  ''' <summary>The device to use: DRM_DEVICE, or the first /dev/dri/card* there is.</summary>
  Public Shared Function DevicePath() As String
    Dim named = Environment.GetEnvironmentVariable("DRM_DEVICE")
    If Not String.IsNullOrEmpty(named) Then Return named
    For i = 0 To 7
      Dim path = "/dev/dri/card" & i
      If File.Exists(path) Then Return path
    Next
    Return Nothing
  End Function

  Public Shared Function IsAvailable() As Boolean
    Return OperatingSystem.IsLinux() AndAlso DevicePath() IsNot Nothing
  End Function

  Protected Overrides ReadOnly Property IsRealDisplay As Boolean
    Get
      Return True
    End Get
  End Property

  Private Function Control(nr As Integer, buffer As Byte()) As Integer
    Dim request = (3UL << 30) Or (CULng(buffer.Length) << 16) Or (CULng(AscW("d"c)) << 8) Or CULng(nr)
    Return Ioctl(m_card, request, buffer)
  End Function

  Public Overrides Sub WaitForVerticalBlank()
    ' union drm_wait_vblank: type, sequence, signal. Relative to now, one blank ahead; the display's index goes in the type
    Dim request(23) As Byte
    Dim type = If(m_crtcIndex = 0, 0UI, If(m_crtcIndex = 1, 1UI << 29, CUInt(m_crtcIndex << 1) And &H3EUI))
    BitConverter.GetBytes(type).CopyTo(request, 0)
    BitConverter.GetBytes(1UI).CopyTo(request, 4)
    Control(NR_WAIT_VBLANK, request)
  End Sub

  Protected Overrides Function OpenScreen() As Boolean

    Dim path = DevicePath()
    If path Is Nothing Then
      Console.Error.WriteLine("There is no /dev/dri/card* device here.")
      Return False
    End If
    m_card = Open(path, O_RDWR)
    If m_card < 0 Then
      Console.Error.WriteLine("Cannot open " & path & " (errno " & Marshal.GetLastWin32Error() & "). Are you in the ""video"" group?")
      Return False
    End If
    ' Whoever is first on a virtual console becomes the master; this makes sure of it where the console has not
    IoctlInt(m_card, DRM_IOCTL_SET_MASTER, 0)

    If Not FindDisplay() Then
      Console.Error.WriteLine("No connected display was found on " & path & ".")
      Return False
    End If
    If Not CreateBuffer() Then Return False

    ' Remember what the display was showing, then show ours
    m_savedCrtc = New Byte(103) {}
    BitConverter.GetBytes(m_crtcId).CopyTo(m_savedCrtc, 8)
    If Control(NR_GETCRTC, m_savedCrtc) < 0 Then m_savedCrtc = Nothing
    If Not SetCrtc(m_framebufferId, m_mode) Then
      Console.Error.WriteLine("The display refused the mode. Is something else (a desktop session) using it?")
      Return False
    End If
    Return True

  End Function

  ' Finds a connected connector and the CRTC that can drive it, and picks the connector's preferred mode
  Private Function FindDisplay() As Boolean

    ' struct drm_mode_card_res: four pointers, then the counts of framebuffers, CRTCs, connectors and encoders
    Dim resources(63) As Byte
    If Control(NR_GETRESOURCES, resources) < 0 Then Return False
    Dim crtcCount = BitConverter.ToInt32(resources, 36)
    Dim connectorCount = BitConverter.ToInt32(resources, 40)
    Dim encoderCount = BitConverter.ToInt32(resources, 44)
    Dim crtcs(Math.Max(crtcCount, 1) - 1) As UInteger
    Dim connectors(Math.Max(connectorCount, 1) - 1) As UInteger
    Dim encoders(Math.Max(encoderCount, 1) - 1) As UInteger

    Dim crtcPin = GCHandle.Alloc(crtcs, GCHandleType.Pinned)
    Dim connectorPin = GCHandle.Alloc(connectors, GCHandleType.Pinned)
    Dim encoderPin = GCHandle.Alloc(encoders, GCHandleType.Pinned)
    Try
      BitConverter.GetBytes(CLng(crtcPin.AddrOfPinnedObject)).CopyTo(resources, 8)
      BitConverter.GetBytes(CLng(connectorPin.AddrOfPinnedObject)).CopyTo(resources, 16)
      BitConverter.GetBytes(CLng(encoderPin.AddrOfPinnedObject)).CopyTo(resources, 24)
      BitConverter.GetBytes(0).CopyTo(resources, 32) ' no framebuffers wanted
      If Control(NR_GETRESOURCES, resources) < 0 Then Return False
    Finally
      crtcPin.Free()
      connectorPin.Free()
      encoderPin.Free()
    End Try

    For c = 0 To connectorCount - 1
      If TryConnector(connectors(c), crtcs, crtcCount) Then Return True
    Next
    Return False

  End Function

  Private Function TryConnector(connectorId As UInteger, crtcs As UInteger(), crtcCount As Integer) As Boolean

    ' struct drm_mode_get_connector. The first call only counts the modes and encoders, the second fetches them
    Dim info(79) As Byte
    BitConverter.GetBytes(connectorId).CopyTo(info, 48)
    If Control(NR_GETCONNECTOR, info) < 0 Then Return False
    If BitConverter.ToUInt32(info, 60) <> DRM_MODE_CONNECTED Then Return False
    Dim modeCount = BitConverter.ToInt32(info, 32)
    Dim encoderCount = BitConverter.ToInt32(info, 40)
    If modeCount = 0 Then Return False

    Dim modes(modeCount * ModeInfoSize - 1) As Byte
    Dim encoders(Math.Max(encoderCount, 1) - 1) As UInteger
    Dim modePin = GCHandle.Alloc(modes, GCHandleType.Pinned)
    Dim encoderPin = GCHandle.Alloc(encoders, GCHandleType.Pinned)
    Try
      BitConverter.GetBytes(CLng(encoderPin.AddrOfPinnedObject)).CopyTo(info, 0)
      BitConverter.GetBytes(CLng(modePin.AddrOfPinnedObject)).CopyTo(info, 8)
      BitConverter.GetBytes(0).CopyTo(info, 36) ' no properties wanted
      If Control(NR_GETCONNECTOR, info) < 0 Then Return False
    Finally
      modePin.Free()
      encoderPin.Free()
    End Try
    modeCount = Math.Min(modeCount, BitConverter.ToInt32(info, 32))
    If modeCount = 0 Then Return False

    ' The preferred mode, or failing that the first (the kernel lists the best first)
    Dim chosen = 0
    For m = 0 To modeCount - 1
      If (BitConverter.ToUInt32(modes, m * ModeInfoSize + 32) And DRM_MODE_TYPE_PREFERRED) <> 0 Then
        chosen = m
        Exit For
      End If
    Next
    m_mode = New Byte(ModeInfoSize - 1) {}
    Array.Copy(modes, chosen * ModeInfoSize, m_mode, 0, ModeInfoSize)

    ' The CRTC the connector's encoder is already using, or the first one one of its encoders can use
    Dim crtcId = EncoderCrtc(BitConverter.ToUInt32(info, 44))
    If crtcId = 0 Then
      For e = 0 To Math.Min(encoderCount, encoders.Length) - 1
        Dim possible = EncoderPossibleCrtcs(encoders(e))
        For i = 0 To crtcCount - 1
          If (possible And (1UI << i)) <> 0 Then
            crtcId = crtcs(i)
            Exit For
          End If
        Next
        If crtcId <> 0 Then Exit For
      Next
    End If
    If crtcId = 0 Then Return False

    m_connectorId = connectorId
    m_crtcId = crtcId
    m_crtcIndex = Array.IndexOf(crtcs, crtcId)
    Return True

  End Function

  ' struct drm_mode_get_encoder: id, type, crtc id, possible crtcs, possible clones
  Private Function EncoderCrtc(encoderId As UInteger) As UInteger
    If encoderId = 0 Then Return 0
    Dim info(19) As Byte
    BitConverter.GetBytes(encoderId).CopyTo(info, 0)
    Return If(Control(NR_GETENCODER, info) < 0, 0UI, BitConverter.ToUInt32(info, 8))
  End Function

  Private Function EncoderPossibleCrtcs(encoderId As UInteger) As UInteger
    Dim info(19) As Byte
    BitConverter.GetBytes(encoderId).CopyTo(info, 0)
    Return If(Control(NR_GETENCODER, info) < 0, 0UI, BitConverter.ToUInt32(info, 12))
  End Function

  ' A dumb buffer the size of the mode, 32 bits per pixel, mapped into this process and registered as a framebuffer
  Private Function CreateBuffer() As Boolean

    m_width = BitConverter.ToUInt16(m_mode, 4) ' hdisplay
    m_height = BitConverter.ToUInt16(m_mode, 14) ' vdisplay

    ' struct drm_mode_create_dumb: height, width, bpp, flags, handle, pitch, size
    Dim create(31) As Byte
    BitConverter.GetBytes(CUInt(m_height)).CopyTo(create, 0)
    BitConverter.GetBytes(CUInt(m_width)).CopyTo(create, 4)
    BitConverter.GetBytes(32UI).CopyTo(create, 8)
    If Control(NR_CREATE_DUMB, create) < 0 Then Return False
    m_handle = BitConverter.ToUInt32(create, 16)
    m_stride = BitConverter.ToInt32(create, 20)
    m_mappedLength = BitConverter.ToInt64(create, 24)

    ' struct drm_mode_fb_cmd: id, width, height, pitch, bpp, depth, handle (24 bit colour in 32 bits: X R G B)
    Dim add(27) As Byte
    BitConverter.GetBytes(CUInt(m_width)).CopyTo(add, 4)
    BitConverter.GetBytes(CUInt(m_height)).CopyTo(add, 8)
    BitConverter.GetBytes(CUInt(m_stride)).CopyTo(add, 12)
    BitConverter.GetBytes(32UI).CopyTo(add, 16)
    BitConverter.GetBytes(24UI).CopyTo(add, 20)
    BitConverter.GetBytes(m_handle).CopyTo(add, 24)
    If Control(NR_ADDFB, add) < 0 Then Return False
    m_framebufferId = BitConverter.ToUInt32(add, 0)

    ' struct drm_mode_map_dumb: handle, pad, the offset to give mmap
    Dim map(15) As Byte
    BitConverter.GetBytes(m_handle).CopyTo(map, 0)
    If Control(NR_MAP_DUMB, map) < 0 Then Return False
    m_mappedBase = MMap(IntPtr.Zero, New UIntPtr(CULng(m_mappedLength)), PROT_READ_WRITE, MAP_SHARED, m_card, BitConverter.ToInt64(map, 8))
    If m_mappedBase = New IntPtr(-1) Then
      m_mappedBase = IntPtr.Zero
      Return False
    End If

    m_memory = m_mappedBase
    m_bits = 32
    m_redOffset = 16 : m_redLength = 8 : m_greenOffset = 8 : m_greenLength = 8 : m_blueOffset = 0 : m_blueLength = 8
    Return True

  End Function

  ' struct drm_mode_crtc: connectors pointer and count, crtc id, framebuffer id, x, y, gamma size, mode valid, mode
  Private Function SetCrtc(framebufferId As UInteger, mode As Byte()) As Boolean
    Dim connector = New UInteger() {m_connectorId}
    Dim pin = GCHandle.Alloc(connector, GCHandleType.Pinned)
    Try
      Dim crtc(103) As Byte
      BitConverter.GetBytes(CLng(pin.AddrOfPinnedObject)).CopyTo(crtc, 0)
      BitConverter.GetBytes(1UI).CopyTo(crtc, 8)
      BitConverter.GetBytes(m_crtcId).CopyTo(crtc, 12)
      BitConverter.GetBytes(framebufferId).CopyTo(crtc, 16)
      BitConverter.GetBytes(1UI).CopyTo(crtc, 32)
      mode.CopyTo(crtc, 36)
      Return Control(NR_SETCRTC, crtc) >= 0
    Finally
      pin.Free()
    End Try
  End Function

  Protected Overrides Sub CloseScreen()
    If m_card < 0 Then Return

    ' Give the display back as it was found
    If m_savedCrtc IsNot Nothing AndAlso BitConverter.ToUInt32(m_savedCrtc, 32) <> 0 Then
      Dim savedMode(ModeInfoSize - 1) As Byte
      Array.Copy(m_savedCrtc, 36, savedMode, 0, ModeInfoSize)
      SetCrtc(BitConverter.ToUInt32(m_savedCrtc, 16), savedMode)
    End If
    If m_mappedBase <> IntPtr.Zero Then
      MUnmap(m_mappedBase, New UIntPtr(CULng(m_mappedLength)))
      m_mappedBase = IntPtr.Zero
    End If
    If m_framebufferId <> 0 Then
      Control(NR_RMFB, BitConverter.GetBytes(m_framebufferId))
      m_framebufferId = 0
    End If
    If m_handle <> 0 Then
      Control(NR_DESTROY_DUMB, BitConverter.GetBytes(m_handle))
      m_handle = 0
    End If
    IoctlInt(m_card, DRM_IOCTL_DROP_MASTER, 0)
    Close(m_card)
    m_card = -1
  End Sub

End Class
