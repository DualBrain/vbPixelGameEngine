Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

' An OpenGL 3.3 core profile renderer, the second renderer olcPixelGameEngine ships, written once for every
' platform. Core profile has no fixed-function pipeline, so the frame is drawn by a small vertex and fragment
' shader from a vertex array. Everything that depends on the window system (making the context, looking up
' functions, swapping buffers) sits behind IGlContext, with one implementation for Windows (WGL) and one for
' X11 (GLX). It lives outside the library: the window comes from the platform through IWin32Window or IX11Window.

''' <summary>Draws the screen as a texture on a quad into the platform's window, using an OpenGL 3.3 core context.</summary>
Friend NotInheritable Class Gl33Renderer
  Implements IRenderer

  Private Const GL_TEXTURE_2D As UInteger = &HDE1
  Private Const GL_TEXTURE_MAG_FILTER As UInteger = &H2800
  Private Const GL_TEXTURE_MIN_FILTER As UInteger = &H2801
  Private Const GL_NEAREST As Integer = &H2600
  Private Const GL_RGBA As UInteger = &H1908
  Private Const GL_RGBA8 As Integer = &H8058
  Private Const GL_UNSIGNED_BYTE As UInteger = &H1401
  Private Const GL_FLOAT As UInteger = &H1406
  Private Const GL_TRIANGLE_FAN As UInteger = &H6
  Private Const GL_COLOR_BUFFER_BIT As UInteger = &H4000
  Private Const GL_ARRAY_BUFFER As UInteger = &H8892
  Private Const GL_STATIC_DRAW As UInteger = &H88E4
  Private Const GL_VERTEX_SHADER As UInteger = &H8B31
  Private Const GL_FRAGMENT_SHADER As UInteger = &H8B30
  Private Const GL_COMPILE_STATUS As UInteger = &H8B81
  Private Const GL_LINK_STATUS As UInteger = &H8B82
  Private Const GL_VERSION As UInteger = &H1F02

  Private Const VertexShader As String =
    "#version 330 core" & vbLf &
    "layout(location = 0) in vec2 position;" & vbLf &
    "layout(location = 1) in vec2 uv;" & vbLf &
    "uniform vec2 offset;" & vbLf &
    "out vec2 texCoord;" & vbLf &
    "void main() { gl_Position = vec4(position + offset, 0.0, 1.0); texCoord = uv; }" & vbLf

  Private Const FragmentShader As String =
    "#version 330 core" & vbLf &
    "in vec2 texCoord;" & vbLf &
    "uniform sampler2D screen;" & vbLf &
    "out vec4 color;" & vbLf &
    "void main() { color = texture(screen, texCoord); }" & vbLf

  ' OpenGL 1.1 functions are exported by the OpenGL library itself ("gl" is resolved to the right one below)
  <DllImport("gl")> Private Shared Sub glViewport(x As Integer, y As Integer, width As Integer, height As Integer)
  End Sub
  <DllImport("gl")> Private Shared Sub glGenTextures(n As Integer, ByRef textures As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glDeleteTextures(n As Integer, ByRef textures As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glBindTexture(target As UInteger, texture As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glTexParameteri(target As UInteger, name As UInteger, value As Integer)
  End Sub
  <DllImport("gl")> Private Shared Sub glTexImage2D(target As UInteger, level As Integer, internalFormat As Integer, width As Integer, height As Integer, border As Integer, format As UInteger, type As UInteger, data As IntPtr)
  End Sub
  <DllImport("gl")> Private Shared Sub glTexSubImage2D(target As UInteger, level As Integer, x As Integer, y As Integer, width As Integer, height As Integer, format As UInteger, type As UInteger, data As IntPtr)
  End Sub
  <DllImport("gl")> Private Shared Sub glClear(mask As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Function glGetString(name As UInteger) As IntPtr
  End Function

  ' Newer functions, loaded through wglGetProcAddress
  Private Delegate Function CreateShaderFn(type As UInteger) As UInteger
  Private Delegate Sub ShaderSourceFn(shader As UInteger, count As Integer, ByRef source As IntPtr, length As IntPtr)
  Private Delegate Sub ObjectFn(handle As UInteger)
  Private Delegate Sub GetIvFn(handle As UInteger, name As UInteger, ByRef value As Integer)
  Private Delegate Sub GetInfoLogFn(handle As UInteger, max As Integer, ByRef length As Integer, buffer As IntPtr)
  Private Delegate Function CreateProgramFn() As UInteger
  Private Delegate Sub AttachFn(program As UInteger, shader As UInteger)
  Private Delegate Function UniformLocationFn(program As UInteger, <MarshalAs(UnmanagedType.LPStr)> name As String) As Integer
  Private Delegate Sub Uniform1iFn(location As Integer, v As Integer)
  Private Delegate Sub Uniform2fFn(location As Integer, x As Single, y As Single)
  Private Delegate Sub GenFn(n As Integer, ByRef ids As UInteger)
  Private Delegate Sub BindBufferFn(target As UInteger, buffer As UInteger)
  Private Delegate Sub BufferDataFn(target As UInteger, size As IntPtr, data As Single(), usage As UInteger)
  Private Delegate Sub AttribPointerFn(index As UInteger, size As Integer, type As UInteger, normalized As Byte, stride As Integer, offset As IntPtr)
  Private Delegate Sub EnableAttribFn(index As UInteger)
  Private Delegate Sub DrawArraysFn(mode As UInteger, first As Integer, count As Integer)

  Private m_createShader As CreateShaderFn
  Private m_shaderSource As ShaderSourceFn
  Private m_compileShader As ObjectFn
  Private m_getShaderiv As GetIvFn
  Private m_getShaderInfoLog As GetInfoLogFn
  Private m_createProgram As CreateProgramFn
  Private m_attachShader As AttachFn
  Private m_linkProgram As ObjectFn
  Private m_getProgramiv As GetIvFn
  Private m_getProgramInfoLog As GetInfoLogFn
  Private m_useProgram As ObjectFn
  Private m_deleteShader As ObjectFn
  Private m_deleteProgram As ObjectFn
  Private m_getUniformLocation As UniformLocationFn
  Private m_uniform1i As Uniform1iFn
  Private m_uniform2f As Uniform2fFn
  Private m_genVertexArrays As GenFn
  Private m_bindVertexArray As ObjectFn
  Private m_deleteVertexArrays As GenFn
  Private m_genBuffers As GenFn
  Private m_deleteBuffers As GenFn
  Private m_bindBuffer As BindBufferFn
  Private m_bufferData As BufferDataFn
  Private m_vertexAttribPointer As AttribPointerFn
  Private m_enableVertexAttribArray As EnableAttribFn
  Private m_drawArrays As DrawArraysFn

  Private ReadOnly m_context As IGlContext
  Private m_program As UInteger
  Private m_vertexArray As UInteger
  Private m_vertexBuffer As UInteger
  Private m_offsetLocation As Integer
  Private m_texture As UInteger
  Private m_textureWidth As Integer
  Private m_textureHeight As Integer

  Shared Sub New()
    ' One declaration serves every system: "gl" means opengl32 on Windows and libGL on Linux
    NativeLibrary.SetDllImportResolver(GetType(Gl33Renderer).Assembly,
      Function(name, assembly, path) As IntPtr
        If name <> "gl" Then Return IntPtr.Zero
        Return NativeLibrary.Load(If(OperatingSystem.IsWindows(), "opengl32", "libGL.so.1"))
      End Function)
  End Sub

  ''' <param name="context">The window system's part: <see cref="WglContext"/> or <see cref="GlxContext"/>.</param>
  Public Sub New(context As IGlContext)
    m_context = context
  End Sub

  Private Function Load(Of T)(name As String) As T
    Dim address = m_context.GetProcAddress(name)
    If address = IntPtr.Zero Then Throw New EntryPointNotFoundException(name & " is not available")
    Return Marshal.GetDelegateForFunctionPointer(Of T)(address)
  End Function

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice

    If Not m_context.Create(platform) Then Return False
    Console.WriteLine("OpenGL " & Marshal.PtrToStringAnsi(glGetString(GL_VERSION)))

    Try
      LoadFunctions()
    Catch ex As EntryPointNotFoundException
      Console.WriteLine(ex.Message)
      Return False
    End Try

    ' Remove the frame cap unless vsync was asked for
    If Not vsync Then m_context.SetSwapInterval(0)

    If Not BuildProgram() Then Return False
    BuildQuad()

    ' Create Screen Texture - disable filtering
    glGenTextures(1, m_texture)
    glBindTexture(GL_TEXTURE_2D, m_texture)
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_NEAREST)
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_NEAREST)
    glTexImage2D(GL_TEXTURE_2D, 0, GL_RGBA8, screenWidth, screenHeight, 0, GL_RGBA, GL_UNSIGNED_BYTE, IntPtr.Zero)
    m_textureWidth = screenWidth
    m_textureHeight = screenHeight

    Return True

  End Function

  Private Sub LoadFunctions()
    m_createShader = Load(Of CreateShaderFn)("glCreateShader")
    m_shaderSource = Load(Of ShaderSourceFn)("glShaderSource")
    m_compileShader = Load(Of ObjectFn)("glCompileShader")
    m_getShaderiv = Load(Of GetIvFn)("glGetShaderiv")
    m_getShaderInfoLog = Load(Of GetInfoLogFn)("glGetShaderInfoLog")
    m_createProgram = Load(Of CreateProgramFn)("glCreateProgram")
    m_attachShader = Load(Of AttachFn)("glAttachShader")
    m_linkProgram = Load(Of ObjectFn)("glLinkProgram")
    m_getProgramiv = Load(Of GetIvFn)("glGetProgramiv")
    m_getProgramInfoLog = Load(Of GetInfoLogFn)("glGetProgramInfoLog")
    m_useProgram = Load(Of ObjectFn)("glUseProgram")
    m_deleteShader = Load(Of ObjectFn)("glDeleteShader")
    m_deleteProgram = Load(Of ObjectFn)("glDeleteProgram")
    m_getUniformLocation = Load(Of UniformLocationFn)("glGetUniformLocation")
    m_uniform1i = Load(Of Uniform1iFn)("glUniform1i")
    m_uniform2f = Load(Of Uniform2fFn)("glUniform2f")
    m_genVertexArrays = Load(Of GenFn)("glGenVertexArrays")
    m_bindVertexArray = Load(Of ObjectFn)("glBindVertexArray")
    m_deleteVertexArrays = Load(Of GenFn)("glDeleteVertexArrays")
    m_genBuffers = Load(Of GenFn)("glGenBuffers")
    m_deleteBuffers = Load(Of GenFn)("glDeleteBuffers")
    m_bindBuffer = Load(Of BindBufferFn)("glBindBuffer")
    m_bufferData = Load(Of BufferDataFn)("glBufferData")
    m_vertexAttribPointer = Load(Of AttribPointerFn)("glVertexAttribPointer")
    m_enableVertexAttribArray = Load(Of EnableAttribFn)("glEnableVertexAttribArray")
    m_drawArrays = Load(Of DrawArraysFn)("glDrawArrays")
  End Sub

  Private Function Compile(type As UInteger, source As String) As UInteger
    Dim shader = m_createShader(type)
    Dim text = Marshal.StringToHGlobalAnsi(source)
    Try
      m_shaderSource(shader, 1, text, IntPtr.Zero)
    Finally
      Marshal.FreeHGlobal(text)
    End Try
    m_compileShader(shader)
    Dim ok As Integer
    m_getShaderiv(shader, GL_COMPILE_STATUS, ok)
    If ok = 0 Then
      Console.WriteLine("Shader error: " & InfoLog(shader, m_getShaderInfoLog))
      Return 0
    End If
    Return shader
  End Function

  Private Shared Function InfoLog(handle As UInteger, getLog As GetInfoLogFn) As String
    Dim buffer = Marshal.AllocHGlobal(1024)
    Try
      Dim length As Integer
      getLog(handle, 1024, length, buffer)
      Return Marshal.PtrToStringAnsi(buffer, Math.Min(length, 1023))
    Finally
      Marshal.FreeHGlobal(buffer)
    End Try
  End Function

  Private Function BuildProgram() As Boolean
    Dim vs = Compile(GL_VERTEX_SHADER, VertexShader)
    Dim fs = Compile(GL_FRAGMENT_SHADER, FragmentShader)
    If vs = 0 OrElse fs = 0 Then Return False
    m_program = m_createProgram()
    m_attachShader(m_program, vs)
    m_attachShader(m_program, fs)
    m_linkProgram(m_program)
    m_deleteShader(vs)
    m_deleteShader(fs)
    Dim ok As Integer
    m_getProgramiv(m_program, GL_LINK_STATUS, ok)
    If ok = 0 Then
      Console.WriteLine("Link error: " & InfoLog(m_program, m_getProgramInfoLog))
      Return False
    End If
    m_useProgram(m_program)
    m_uniform1i(m_getUniformLocation(m_program, "screen"), 0)
    m_offsetLocation = m_getUniformLocation(m_program, "offset")
    Return True
  End Function

  Private Sub BuildQuad()
    ' x, y, u, v for each corner: bottom left, top left, top right, bottom right (row 0 of the frame is the top)
    Dim vertices As Single() = {
      -1.0F, -1.0F, 0.0F, 1.0F,
      -1.0F, 1.0F, 0.0F, 0.0F,
      1.0F, 1.0F, 1.0F, 0.0F,
      1.0F, -1.0F, 1.0F, 1.0F}
    m_genVertexArrays(1, m_vertexArray)
    m_bindVertexArray(m_vertexArray)
    m_genBuffers(1, m_vertexBuffer)
    m_bindBuffer(GL_ARRAY_BUFFER, m_vertexBuffer)
    m_bufferData(GL_ARRAY_BUFFER, New IntPtr(vertices.Length * 4), vertices, GL_STATIC_DRAW)
    m_vertexAttribPointer(0, 2, GL_FLOAT, 0, 16, IntPtr.Zero)
    m_enableVertexAttribArray(0)
    m_vertexAttribPointer(1, 2, GL_FLOAT, 0, 16, New IntPtr(8))
    m_enableVertexAttribArray(1)
  End Sub

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
    If Not m_context.IsCreated Then Return
    If m_program <> 0 Then m_deleteProgram(m_program)
    If m_vertexBuffer <> 0 Then m_deleteBuffers(1, m_vertexBuffer)
    If m_vertexArray <> 0 Then m_deleteVertexArrays(1, m_vertexArray)
    If m_texture <> 0 Then glDeleteTextures(1, m_texture)
    m_context.Destroy()
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame

    glViewport(view.ViewX, view.ViewY, view.ViewWidth, view.ViewHeight)

    Dim pixels = GCHandle.Alloc(frame.GetData, GCHandleType.Pinned)
    Try
      If frame.Width <> m_textureWidth OrElse frame.Height <> m_textureHeight Then
        glTexImage2D(GL_TEXTURE_2D, 0, GL_RGBA8, frame.Width, frame.Height, 0, GL_RGBA, GL_UNSIGNED_BYTE, pixels.AddrOfPinnedObject())
        m_textureWidth = frame.Width
        m_textureHeight = frame.Height
      Else
        glTexSubImage2D(GL_TEXTURE_2D, 0, 0, 0, frame.Width, frame.Height, GL_RGBA, GL_UNSIGNED_BYTE, pixels.AddrOfPinnedObject())
      End If
    Finally
      pixels.Free()
    End Try

    m_uniform2f(m_offsetLocation, view.SubPixelOffsetX, view.SubPixelOffsetY)
    m_drawArrays(GL_TRIANGLE_FAN, 0, 4)

    m_context.SwapBuffers()

  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    glClear(GL_COLOR_BUFFER_BIT)
    m_context.SwapBuffers()
    glClear(GL_COLOR_BUFFER_BIT)
  End Sub

End Class
