Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

' An OpenGL ES 2.0 renderer: the frame becomes a texture drawn on one quad by a small vertex and fragment shader.
' ES 2 is the smallest modern OpenGL, and the one every Raspberry Pi and phone has. The functions are all part of the
' ES 2 library itself, so they are declared directly ("gles" is resolved to the right file in NativeLibraries.vb).
' The window system's part (context, buffer swap) sits behind IGlContext. It lives outside the library.

''' <summary>Draws the screen as a texture on a quad into the current OpenGL ES 2 context.</summary>
Friend NotInheritable Class Gles2Renderer
  Implements IRenderer

  Private Const GL_TEXTURE_2D As UInteger = &HDE1
  Private Const GL_TEXTURE_MAG_FILTER As UInteger = &H2800
  Private Const GL_TEXTURE_MIN_FILTER As UInteger = &H2801
  Private Const GL_TEXTURE_WRAP_S As UInteger = &H2802
  Private Const GL_TEXTURE_WRAP_T As UInteger = &H2803
  Private Const GL_NEAREST As Integer = &H2600
  Private Const GL_CLAMP_TO_EDGE As Integer = &H812F
  Private Const GL_RGBA As UInteger = &H1908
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
    "attribute vec2 position;" & vbLf &
    "attribute vec2 uv;" & vbLf &
    "uniform vec2 offset;" & vbLf &
    "varying vec2 texCoord;" & vbLf &
    "void main() { gl_Position = vec4(position + offset, 0.0, 1.0); texCoord = uv; }" & vbLf

  Private Const FragmentShader As String =
    "precision mediump float;" & vbLf &
    "varying vec2 texCoord;" & vbLf &
    "uniform sampler2D screen;" & vbLf &
    "void main() { gl_FragColor = texture2D(screen, texCoord); }" & vbLf

  <DllImport("gles")> Private Shared Sub glViewport(x As Integer, y As Integer, width As Integer, height As Integer)
  End Sub
  <DllImport("gles")> Private Shared Sub glGenTextures(n As Integer, ByRef textures As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glDeleteTextures(n As Integer, ByRef textures As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glBindTexture(target As UInteger, texture As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glTexParameteri(target As UInteger, name As UInteger, value As Integer)
  End Sub
  <DllImport("gles")> Private Shared Sub glTexImage2D(target As UInteger, level As Integer, internalFormat As Integer, width As Integer, height As Integer, border As Integer, format As UInteger, type As UInteger, data As IntPtr)
  End Sub
  <DllImport("gles")> Private Shared Sub glTexSubImage2D(target As UInteger, level As Integer, x As Integer, y As Integer, width As Integer, height As Integer, format As UInteger, type As UInteger, data As IntPtr)
  End Sub
  <DllImport("gles")> Private Shared Sub glClear(mask As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Function glGetString(name As UInteger) As IntPtr
  End Function
  <DllImport("gles")> Private Shared Function glCreateShader(type As UInteger) As UInteger
  End Function
  <DllImport("gles")> Private Shared Sub glShaderSource(shader As UInteger, count As Integer, ByRef source As IntPtr, length As IntPtr)
  End Sub
  <DllImport("gles")> Private Shared Sub glCompileShader(shader As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glGetShaderiv(shader As UInteger, name As UInteger, ByRef value As Integer)
  End Sub
  <DllImport("gles")> Private Shared Sub glGetShaderInfoLog(shader As UInteger, max As Integer, ByRef length As Integer, buffer As IntPtr)
  End Sub
  <DllImport("gles")> Private Shared Function glCreateProgram() As UInteger
  End Function
  <DllImport("gles")> Private Shared Sub glAttachShader(program As UInteger, shader As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glBindAttribLocation(program As UInteger, index As UInteger, <MarshalAs(UnmanagedType.LPStr)> name As String)
  End Sub
  <DllImport("gles")> Private Shared Sub glLinkProgram(program As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glGetProgramiv(program As UInteger, name As UInteger, ByRef value As Integer)
  End Sub
  <DllImport("gles")> Private Shared Sub glGetProgramInfoLog(program As UInteger, max As Integer, ByRef length As Integer, buffer As IntPtr)
  End Sub
  <DllImport("gles")> Private Shared Sub glUseProgram(program As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glDeleteShader(shader As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glDeleteProgram(program As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Function glGetUniformLocation(program As UInteger, <MarshalAs(UnmanagedType.LPStr)> name As String) As Integer
  End Function
  <DllImport("gles")> Private Shared Sub glUniform1i(location As Integer, v As Integer)
  End Sub
  <DllImport("gles")> Private Shared Sub glUniform2f(location As Integer, x As Single, y As Single)
  End Sub
  <DllImport("gles")> Private Shared Sub glGenBuffers(n As Integer, ByRef buffers As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glDeleteBuffers(n As Integer, ByRef buffers As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glBindBuffer(target As UInteger, buffer As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glBufferData(target As UInteger, size As IntPtr, data As Single(), usage As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glVertexAttribPointer(index As UInteger, size As Integer, type As UInteger, normalized As Byte, stride As Integer, offset As IntPtr)
  End Sub
  <DllImport("gles")> Private Shared Sub glEnableVertexAttribArray(index As UInteger)
  End Sub
  <DllImport("gles")> Private Shared Sub glDrawArrays(mode As UInteger, first As Integer, count As Integer)
  End Sub

  Private ReadOnly m_context As IGlContext
  Private m_program As UInteger
  Private m_vertexBuffer As UInteger
  Private m_offsetLocation As Integer
  Private m_texture As UInteger
  Private m_textureWidth As Integer
  Private m_textureHeight As Integer

  ''' <param name="context">The window system's part, <see cref="EglContext"/>.</param>
  Public Sub New(context As IGlContext)
    m_context = context
  End Sub

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice

    If Not m_context.Create(platform) Then Return False
    Console.WriteLine("OpenGL ES " & Marshal.PtrToStringAnsi(glGetString(GL_VERSION)))

    ' Remove the frame cap unless vsync was asked for
    If Not vsync Then m_context.SetSwapInterval(0)

    If Not BuildProgram() Then Return False
    BuildQuad()

    ' Create Screen Texture - disable filtering. ES 2 only allows textures of any size with clamped edges.
    glGenTextures(1, m_texture)
    glBindTexture(GL_TEXTURE_2D, m_texture)
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_NEAREST)
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_NEAREST)
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_S, GL_CLAMP_TO_EDGE)
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_T, GL_CLAMP_TO_EDGE)
    glTexImage2D(GL_TEXTURE_2D, 0, CInt(GL_RGBA), screenWidth, screenHeight, 0, GL_RGBA, GL_UNSIGNED_BYTE, IntPtr.Zero)
    m_textureWidth = screenWidth
    m_textureHeight = screenHeight

    Return True

  End Function

  Private Shared Function Compile(type As UInteger, source As String) As UInteger
    Dim shader = glCreateShader(type)
    Dim text = Marshal.StringToHGlobalAnsi(source)
    Try
      glShaderSource(shader, 1, text, IntPtr.Zero)
    Finally
      Marshal.FreeHGlobal(text)
    End Try
    glCompileShader(shader)
    Dim ok As Integer
    glGetShaderiv(shader, GL_COMPILE_STATUS, ok)
    If ok = 0 Then
      Console.WriteLine("Shader error: " & InfoLog(shader, False))
      Return 0
    End If
    Return shader
  End Function

  Private Shared Function InfoLog(handle As UInteger, isProgram As Boolean) As String
    Dim buffer = Marshal.AllocHGlobal(1024)
    Try
      Dim length As Integer
      If isProgram Then glGetProgramInfoLog(handle, 1024, length, buffer) Else glGetShaderInfoLog(handle, 1024, length, buffer)
      Return Marshal.PtrToStringAnsi(buffer, Math.Min(length, 1023))
    Finally
      Marshal.FreeHGlobal(buffer)
    End Try
  End Function

  Private Function BuildProgram() As Boolean
    Dim vs = Compile(GL_VERTEX_SHADER, VertexShader)
    Dim fs = Compile(GL_FRAGMENT_SHADER, FragmentShader)
    If vs = 0 OrElse fs = 0 Then Return False
    m_program = glCreateProgram()
    glAttachShader(m_program, vs)
    glAttachShader(m_program, fs)
    glBindAttribLocation(m_program, 0, "position")
    glBindAttribLocation(m_program, 1, "uv")
    glLinkProgram(m_program)
    glDeleteShader(vs)
    glDeleteShader(fs)
    Dim ok As Integer
    glGetProgramiv(m_program, GL_LINK_STATUS, ok)
    If ok = 0 Then
      Console.WriteLine("Link error: " & InfoLog(m_program, True))
      Return False
    End If
    glUseProgram(m_program)
    glUniform1i(glGetUniformLocation(m_program, "screen"), 0)
    m_offsetLocation = glGetUniformLocation(m_program, "offset")
    Return True
  End Function

  Private Sub BuildQuad()
    ' x, y, u, v for each corner: bottom left, top left, top right, bottom right (row 0 of the frame is the top)
    Dim vertices As Single() = {
      -1.0F, -1.0F, 0.0F, 1.0F,
      -1.0F, 1.0F, 0.0F, 0.0F,
      1.0F, 1.0F, 1.0F, 0.0F,
      1.0F, -1.0F, 1.0F, 1.0F}
    glGenBuffers(1, m_vertexBuffer)
    glBindBuffer(GL_ARRAY_BUFFER, m_vertexBuffer)
    glBufferData(GL_ARRAY_BUFFER, New IntPtr(vertices.Length * 4), vertices, GL_STATIC_DRAW)
    glVertexAttribPointer(0, 2, GL_FLOAT, 0, 16, IntPtr.Zero)
    glEnableVertexAttribArray(0)
    glVertexAttribPointer(1, 2, GL_FLOAT, 0, 16, New IntPtr(8))
    glEnableVertexAttribArray(1)
  End Sub

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
    If Not m_context.IsCreated Then Return
    If m_program <> 0 Then glDeleteProgram(m_program)
    If m_vertexBuffer <> 0 Then glDeleteBuffers(1, m_vertexBuffer)
    If m_texture <> 0 Then glDeleteTextures(1, m_texture)
    m_context.Destroy()
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame

    glViewport(view.ViewX, view.ViewY, view.ViewWidth, view.ViewHeight)

    Dim pixels = GCHandle.Alloc(frame.GetData, GCHandleType.Pinned)
    Try
      If frame.Width <> m_textureWidth OrElse frame.Height <> m_textureHeight Then
        glTexImage2D(GL_TEXTURE_2D, 0, CInt(GL_RGBA), frame.Width, frame.Height, 0, GL_RGBA, GL_UNSIGNED_BYTE, pixels.AddrOfPinnedObject())
        m_textureWidth = frame.Width
        m_textureHeight = frame.Height
      Else
        glTexSubImage2D(GL_TEXTURE_2D, 0, 0, 0, frame.Width, frame.Height, GL_RGBA, GL_UNSIGNED_BYTE, pixels.AddrOfPinnedObject())
      End If
    Finally
      pixels.Free()
    End Try

    glUniform2f(m_offsetLocation, view.SubPixelOffsetX, view.SubPixelOffsetY)
    glDrawArrays(GL_TRIANGLE_FAN, 0, 4)

    m_context.SwapBuffers()

  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    glClear(GL_COLOR_BUFFER_BIT)
    m_context.SwapBuffers()
    glClear(GL_COLOR_BUFFER_BIT)
  End Sub

End Class
