''' <summary>
''' A named pairing of a platform (window and input) and a renderer (drawing surface). Choose one for an engine
''' with <see cref="PixelGameEngine.Backend"/> before calling <see cref="PixelGameEngine.Start"/>; when none is chosen the engine
''' uses <see cref="[Default]"/>. The built-in choices are listed in <see cref="Available"/>; to plug in another,
''' make your own with <c>New Backend(name, Function() New MyPlatform, Function() New MyRenderer)</c>.
''' </summary>
''' <remarks>
''' Built-in backends are limited to what the operating system already provides, so they add nothing to ship with a game.
''' Anything that needs a library of its own (SDL2, for one) belongs in the game's own project, built on <see cref="IPlatform"/>
''' and <see cref="IRenderer"/>.
''' </remarks>
Public NotInheritable Class Backend

  Private ReadOnly m_platformFactory As Func(Of IPlatform)
  Private ReadOnly m_rendererFactory As Func(Of IRenderer)

  ''' <param name="name">A name for messages and for choosing from a list.</param>
  ''' <param name="platformFactory">Creates the platform; called once each time an engine starts.</param>
  ''' <param name="rendererFactory">Creates the renderer; called once each time an engine starts.</param>
  Public Sub New(name As String, platformFactory As Func(Of IPlatform), rendererFactory As Func(Of IRenderer))
    ArgumentNullException.ThrowIfNull(name)
    ArgumentNullException.ThrowIfNull(platformFactory)
    ArgumentNullException.ThrowIfNull(rendererFactory)
    Me.Name = name
    m_platformFactory = platformFactory
    m_rendererFactory = rendererFactory
  End Sub

  Public ReadOnly Property Name As String

  Public Function CreatePlatform() As IPlatform
    Return m_platformFactory()
  End Function

  Public Function CreateRenderer() As IRenderer
    Return m_rendererFactory()
  End Function

  Public Overrides Function ToString() As String
    Return Name
  End Function

  ''' <summary>Windows: a Win32 window drawn with OpenGL (fixed-function). Needs nothing beyond Windows itself.</summary>
  Public Shared ReadOnly Property WindowsOpenGL As New Backend("Windows: Win32 + OpenGL", Function() New WindowsPlatform, Function() New WglRenderer)

  ''' <summary>Linux: an X11 window drawn with XRender. Needs libX11 and libXrender, and no OpenGL.</summary>
  Public Shared ReadOnly Property LinuxXRender As New Backend("Linux: X11 + XRender", Function() New X11Platform, Function() New XRenderRenderer)

  ''' <summary>The built-in backends that can run on this operating system, best first.</summary>
  Public Shared ReadOnly Property Available As IReadOnlyList(Of Backend)
    Get
      If OperatingSystem.IsWindows() Then Return {WindowsOpenGL}
      If OperatingSystem.IsLinux() Then Return {LinuxXRender}
      Return Array.Empty(Of Backend)()
    End Get
  End Property

  ''' <summary>
  ''' The backend a program gets when it does not choose one on a system with no built-in backend (a web browser, for one):
  ''' set it once at start up and a game written without any thought for backends runs unchanged. Nothing by default.
  ''' </summary>
  Public Shared Property Fallback As Backend

  ''' <summary>The backend used when none is chosen: the first of <see cref="Available"/>, otherwise <see cref="Fallback"/> (Nothing unless set).</summary>
  Public Shared ReadOnly Property [Default] As Backend
    Get
      Dim list = Available
      Return If(list.Count > 0, list(0), Fallback)
    End Get
  End Property

End Class
