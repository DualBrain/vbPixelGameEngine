Imports VbPixelGameEngine

' What a platform for the Linux console has in common whichever way it reaches the screen (the framebuffer device or DRM):
' the screen is the window, the keyboard and mouse come from evdev, and the text console is switched off while the game
' runs. A derived class opens the screen and says where its memory is.

''' <summary>The screen's memory, as the kernel describes it.</summary>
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

Friend MustInherit Class ConsolePlatform
  Implements IPlatform, IFramebuffer, IWindowControl

  Protected m_host As IEngineHost
  Protected m_memory As IntPtr
  Protected m_width As Integer
  Protected m_height As Integer
  Protected m_stride As Integer
  Protected m_bits As Integer
  Protected m_redOffset, m_redLength, m_greenOffset, m_greenLength, m_blueOffset, m_blueLength As Integer

  Private m_input As EvdevInput
  Private ReadOnly m_console As New ConsoleMode

  ''' <summary>Opens the screen and fills in the fields above. Called on the main thread.</summary>
  Protected MustOverride Function OpenScreen() As Boolean

  ''' <summary>Releases the screen. Called on the engine thread when the game ends.</summary>
  Protected MustOverride Sub CloseScreen()

  ''' <summary>True when the screen is a real display, so the text console has to be switched off.</summary>
  Protected MustOverride ReadOnly Property IsRealDisplay As Boolean

  Public MustOverride Sub WaitForVerticalBlank() Implements IFramebuffer.WaitForVerticalBlank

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

#End Region

#Region "IPlatform"

  Public Function ApplicationStartUp(host As IEngineHost) As Boolean Implements IPlatform.ApplicationStartUp
    m_host = host
    Return True
  End Function

  Public Sub ApplicationCleanUp() Implements IPlatform.ApplicationCleanUp
  End Sub

  Public Function ThreadStartUp() As Boolean Implements IPlatform.ThreadStartUp
    Return True
  End Function

  Public Sub ThreadCleanUp() Implements IPlatform.ThreadCleanUp
    m_console.Resume()
    m_input?.Close()
    CloseScreen()
  End Sub

  ' The window is the whole screen, whatever size was asked for
  Public Function CreateWindowPane(x As Integer, y As Integer, ByRef width As Integer, ByRef height As Integer, fullScreen As Boolean) As Boolean Implements IPlatform.CreateWindowPane

    If Not OpenScreen() Then Return False
    width = m_width
    height = m_height

    ' The text console would draw over the game and take the keystrokes, so it is switched off until the game ends
    If IsRealDisplay Then m_console.Suspend()
    m_host.UpdateWindowSize(m_width, m_height) ' before the mouse is placed, which is mapped using the window's size
    m_input = New EvdevInput(m_host, m_width, m_height)
    m_input.Open()
    Return True

  End Function

  Public Sub SetWindowTitle(title As String) Implements IPlatform.SetWindowTitle
  End Sub

  ' Nothing to run here: events are read from the devices in HandleSystemEvent
  Public Sub StartSystemEventLoop() Implements IPlatform.StartSystemEventLoop
  End Sub

  Public Sub HandleSystemEvent() Implements IPlatform.HandleSystemEvent
    m_input?.Poll()
  End Sub

#End Region

#Region "IWindowControl"

  ' The "window" is the whole screen and is always full screen: nothing can be toggled or resized, but the screen's size is known

  Public ReadOnly Property IsFullScreen As Boolean Implements IWindowControl.IsFullScreen
    Get
      Return True
    End Get
  End Property

  Public Sub ToggleFullScreen() Implements IWindowControl.ToggleFullScreen
  End Sub

  Public Function GetMonitorSize() As (Width As Integer, Height As Integer) Implements IWindowControl.GetMonitorSize
    Return (m_width, m_height)
  End Function

  ' The engine's request is answered with what the window really is
  Public Sub SetWindowClientSize(width As Integer, height As Integer) Implements IWindowControl.SetWindowClientSize
    m_host?.UpdateWindowSize(m_width, m_height)
  End Sub

#End Region

End Class
