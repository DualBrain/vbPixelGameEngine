Imports System.IO
Imports Key = VbPixelGameEngine.PixelGameEngine.Key
Imports VbPixelGameEngine

' The keyboard and mouse of a machine with no window system, read straight from the kernel's evdev devices
' (/dev/input/event*). Reading them needs permission, which usually means being in the "input" group.

''' <summary>Reads every keyboard and mouse the kernel offers and reports them to the engine.</summary>
Friend NotInheritable Class EvdevInput

  Private Const EV_KEY As Integer = 1
  Private Const EV_REL As Integer = 2
  Private Const REL_X As Integer = 0
  Private Const REL_Y As Integer = 1
  Private Const REL_WHEEL As Integer = 8
  Private Const BTN_LEFT As Integer = &H110
  Private Const BTN_RIGHT As Integer = &H111
  Private Const BTN_MIDDLE As Integer = &H112

  Private ReadOnly m_host As IEngineHost
  Private ReadOnly m_width As Integer
  Private ReadOnly m_height As Integer
  Private ReadOnly m_inputs As New List(Of Integer)
  Private ReadOnly m_event(23) As Byte ' one struct input_event: 16 bytes of time, type, code, value
  Private ReadOnly m_keyMap As New Dictionary(Of Integer, Key)
  Private m_mouseX As Integer
  Private m_mouseY As Integer

  ''' <param name="width">The screen's size: the mouse is kept inside it.</param>
  Public Sub New(host As IEngineHost, width As Integer, height As Integer)
    m_host = host
    m_width = width
    m_height = height
    m_mouseX = width \ 2
    m_mouseY = height \ 2
    BuildKeyMap()
  End Sub

  ''' <summary>Opens every event device that has keys or relative movement (keyboards, mice, some pointing sticks).</summary>
  Public Sub Open()
    m_host.UpdateKeyFocus(True)
    m_host.UpdateMouseFocus(True)
    m_host.UpdateMouse(m_mouseX, m_mouseY)

    If Not Directory.Exists("/dev/input") Then Return
    Dim capabilities(3) As Byte
    For Each path In Directory.GetFiles("/dev/input", "event*")
      Dim fd = Libc.Open(path, Libc.O_RDONLY Or Libc.O_NONBLOCK)
      If fd < 0 Then Continue For
      ' EVIOCGBIT(0, 4): the types of event the device produces
      Dim request = (2UL << 30) Or (4UL << 16) Or (CULng(AscW("E"c)) << 8) Or &H20UL
      If Libc.Ioctl(fd, request, capabilities) >= 0 AndAlso (capabilities(0) And ((1 << EV_KEY) Or (1 << EV_REL))) <> 0 Then
        m_inputs.Add(fd)
      Else
        Libc.Close(fd)
      End If
    Next
    If m_inputs.Count = 0 Then Console.Error.WriteLine("No input devices could be opened. Are you in the ""input"" group?")
  End Sub

  Public Sub Close()
    For Each fd In m_inputs
      Libc.Close(fd)
    Next
    m_inputs.Clear()
  End Sub

  ''' <summary>Reads what has happened since the last call.</summary>
  Public Sub Poll()
    For Each fd In m_inputs
      ReadEvents(fd)
    Next
  End Sub

  Private Sub ReadEvents(fd As Integer)
    Dim moved As Boolean
    Do
      If CLng(Libc.Read(fd, m_event, New UIntPtr(24UL))) < 24 Then Exit Do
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
End Class
