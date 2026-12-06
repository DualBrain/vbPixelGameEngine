''' <summary>
''' A named pairing of a platform (window and input) and a renderer (drawing surface). The built-in choices are listed in
''' <see cref="Available"/>, best first; to plug in another, make your own with
''' <c>New Backend(name, Function() New MyPlatform, Function() New MyRenderer)</c>.
''' </summary>
''' <remarks>
''' <para>Which one runs: <see cref="PixelGameEngine.Backend"/> forces one (nothing else is tried, and a clear error is reported if it
''' cannot start); <see cref="PixelGameEngine.BackendPreference"/> is a list to try in order; the <c>VBPGE_BACKEND</c> environment
''' variable (a key, or several separated by commas) does the same without changing the program; and with none of those the engine
''' tries <see cref="Available"/> in order until one starts, so a machine without Direct3D 11 still runs on OpenGL, and so on down
''' the list.</para>
''' <para>Built-in backends are limited to what the operating system already provides, so they add nothing to ship with a game.
''' Anything that needs a library of its own (SDL2, for one) belongs in the game's own project, built on <see cref="IPlatform"/>
''' and <see cref="IRenderer"/>.</para>
''' </remarks>
Public NotInheritable Class Backend

  Private ReadOnly m_platformFactory As Func(Of IPlatform)
  Private ReadOnly m_rendererFactory As Func(Of IRenderer)

  ''' <param name="name">A name for messages and for choosing from a list.</param>
  ''' <param name="platformFactory">Creates the platform; called once each time an engine starts.</param>
  ''' <param name="rendererFactory">Creates the renderer; called once each time an engine starts.</param>
  Public Sub New(name As String, platformFactory As Func(Of IPlatform), rendererFactory As Func(Of IRenderer))
    Me.New(name, name, platformFactory, rendererFactory)
  End Sub

  ''' <param name="key">A short name for choosing from a list or from <c>VBPGE_BACKEND</c> (compared without regard to case).</param>
  ''' <param name="name">A name for messages.</param>
  ''' <param name="platformFactory">Creates the platform; called once each time an engine starts.</param>
  ''' <param name="rendererFactory">Creates the renderer; called once each time an engine starts.</param>
  Public Sub New(key As String, name As String, platformFactory As Func(Of IPlatform), rendererFactory As Func(Of IRenderer))
    ArgumentNullException.ThrowIfNull(key)
    ArgumentNullException.ThrowIfNull(name)
    ArgumentNullException.ThrowIfNull(platformFactory)
    ArgumentNullException.ThrowIfNull(rendererFactory)
    Me.Key = key
    Me.Name = name
    m_platformFactory = platformFactory
    m_rendererFactory = rendererFactory
  End Sub

  ''' <summary>The short name used to choose it, such as <c>d3d11</c>.</summary>
  Public ReadOnly Property Key As String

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

  ''' <summary>Windows: a Win32 window drawn with Direct3D 11, with layers and decals on the GPU. Needs nothing beyond Windows itself.</summary>
  Public Shared ReadOnly Property WindowsDirect3D11 As New Backend("d3d11", "Windows: Win32 + Direct3D 11", Function() New WindowsPlatform, Function() New D3d11Renderer)

  ''' <summary>Windows: a Win32 window drawn with OpenGL 3.3 (shaders), with layers and decals on the GPU.</summary>
  Public Shared ReadOnly Property WindowsOpenGL33 As New Backend("gl33", "Windows: Win32 + OpenGL 3.3", Function() New WindowsPlatform, Function() New Gl33Renderer(New WglContext))

  ''' <summary>Windows: a Win32 window drawn with OpenGL (fixed-function), with layers and decals on the GPU. Needs nothing beyond Windows itself.</summary>
  Public Shared ReadOnly Property WindowsOpenGL As New Backend("wgl", "Windows: Win32 + OpenGL", Function() New WindowsPlatform, Function() New WglRenderer)

  ''' <summary>Windows: a Win32 window drawn with GDI. Works everywhere, including with no graphics driver; decals are done in software.</summary>
  Public Shared ReadOnly Property WindowsGdi As New Backend("gdi", "Windows: Win32 + GDI", Function() New WindowsPlatform, Function() New GdiRenderer)

  ''' <summary>Linux: an X11 window drawn with OpenGL 3.3 through GLX, with layers and decals on the GPU. Needs libX11 and libGL.</summary>
  Public Shared ReadOnly Property LinuxOpenGL33 As New Backend("gl33", "Linux: X11 + OpenGL 3.3", Function() New X11Platform, Function() New Gl33Renderer(New GlxContext))

  ''' <summary>Linux: an X11 window drawn with XRender. Needs libX11 and libXrender, and no OpenGL.</summary>
  Public Shared ReadOnly Property LinuxXRender As New Backend("xrender", "Linux: X11 + XRender", Function() New X11Platform, Function() New XRenderRenderer)

  ''' <summary>A web page: the window is a canvas, drawn with the 2D canvas API. Needs <c>wwwroot/pge.js</c> in the page (see docs/Backends.md).</summary>
  Public Shared ReadOnly Property WebBrowser As New Backend("browser", "Browser: canvas", Function() New BrowserPlatform, Function() New BrowserRenderer)

  ''' <summary>The built-in backends that can run on this operating system, in the order they are tried when none is chosen.</summary>
  Public Shared ReadOnly Property Available As IReadOnlyList(Of Backend)
    Get
      If OperatingSystem.IsWindows() Then Return {WindowsDirect3D11, WindowsOpenGL33, WindowsOpenGL, WindowsGdi}
      If OperatingSystem.IsLinux() Then Return {LinuxOpenGL33, LinuxXRender}
      If OperatingSystem.IsBrowser() Then Return {WebBrowser}
      Return Array.Empty(Of Backend)()
    End Get
  End Property

  ''' <summary>The built-in backend with this key (<c>d3d11</c>, <c>gl33</c>, <c>wgl</c>, <c>gdi</c>, <c>xrender</c>) that runs on this operating system, or Nothing.</summary>
  Public Shared Function Find(name As String) As Backend
    If name Is Nothing Then Return Nothing
    name = name.Trim()
    For Each b In Available
      If String.Equals(b.Key, name, StringComparison.OrdinalIgnoreCase) Then Return b
    Next
    Return Nothing
  End Function

  ''' <summary>
  ''' A list of backends from keys, for <see cref="PixelGameEngine.BackendPreference"/>. Keys this system has no backend for
  ''' are left out, so one list can serve every operating system.
  ''' </summary>
  Public Shared Function Choose(ParamArray names As String()) As IReadOnlyList(Of Backend)
    Dim list As New List(Of Backend)
    For Each n In names
      Dim b = Find(n)
      If b IsNot Nothing AndAlso Not list.Contains(b) Then list.Add(b)
    Next
    Return list
  End Function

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
