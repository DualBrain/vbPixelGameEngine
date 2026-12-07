Imports System.Runtime.InteropServices

' An OpenGL 3.3 core profile renderer, written once for every platform. Core profile has no fixed-function pipeline, so
' everything is drawn by a small vertex and fragment shader from a vertex array. Everything that depends on the window
' system (making the context, looking up functions, swapping buffers) sits behind IGlContext, with one implementation for
' Windows (WGL) and one for X11 (GLX). The window comes from the platform through IWin32Window or IX11Window.
'
' It draws the screen as a texture on a quad, and, as an IDecalRenderer, layers and decals on the GPU at the window's resolution.
' The same renderer, written out as a stand alone sample for learning how to make your own, is the BackendGl33 example, in the Examples repository (github.com/DualBrain/Examples).

''' <summary>Draws into the platform's window using an OpenGL 3.3 core context (and layers and decals, at the window's resolution).</summary>
Public NotInheritable Class Gl33Renderer
  Implements IRenderer, IDecalRenderer, IGlHost, IColorClearRenderer, IHardware3DRenderer, IManualRenderer

  Private Const GL_TEXTURE_2D As UInteger = &HDE1
  Private Const GL_TEXTURE_MAG_FILTER As UInteger = &H2800
  Private Const GL_TEXTURE_MIN_FILTER As UInteger = &H2801
  Private Const GL_TEXTURE_WRAP_S As UInteger = &H2802
  Private Const GL_TEXTURE_WRAP_T As UInteger = &H2803
  Private Const GL_NEAREST As Integer = &H2600
  Private Const GL_LINEAR As Integer = &H2601
  Private Const GL_REPEAT As Integer = &H2901
  Private Const GL_CLAMP_TO_EDGE As Integer = &H812F
  Private Const GL_RGBA As UInteger = &H1908
  Private Const GL_RGBA8 As Integer = &H8058
  Private Const GL_UNSIGNED_BYTE As UInteger = &H1401
  Private Const GL_FLOAT As UInteger = &H1406
  Private Const GL_LINES As UInteger = &H1
  Private Const GL_LINE_LOOP As UInteger = &H2
  Private Const GL_LINE_STRIP As UInteger = &H3
  Private Const GL_TRIANGLES As UInteger = &H4
  Private Const GL_TRIANGLE_STRIP As UInteger = &H5
  Private Const GL_TRIANGLE_FAN As UInteger = &H6
  Private Const GL_COLOR_BUFFER_BIT As UInteger = &H4000
  Private Const GL_DEPTH_BUFFER_BIT As UInteger = &H100
  Private Const GL_DEPTH_TEST As UInteger = &HB71
  Private Const GL_CULL_FACE As UInteger = &HB44
  Private Const GL_FRONT As UInteger = &H404
  Private Const GL_BACK As UInteger = &H405
  Private Const GL_BLEND As UInteger = &HBE2
  Private Const GL_ZERO As UInteger = 0
  Private Const GL_ONE As UInteger = 1
  Private Const GL_SRC_ALPHA As UInteger = &H302
  Private Const GL_ONE_MINUS_SRC_ALPHA As UInteger = &H303
  Private Const GL_DST_COLOR As UInteger = &H306
  Private Const GL_FRONT_AND_BACK As UInteger = &H408
  Private Const GL_LINE As UInteger = &H1B01
  Private Const GL_FILL As UInteger = &H1B02
  Private Const GL_ARRAY_BUFFER As UInteger = &H8892
  Private Const GL_STREAM_DRAW As UInteger = &H88E0
  Private Const GL_VERTEX_SHADER As UInteger = &H8B31
  Private Const GL_FRAGMENT_SHADER As UInteger = &H8B30
  Private Const GL_COMPILE_STATUS As UInteger = &H8B81
  Private Const GL_LINK_STATUS As UInteger = &H8B82
  Private Const GL_VERSION As UInteger = &H1F02

  Private Const VertexShader As String =
    "#version 330 core" & vbLf &
    "layout(location = 0) in vec3 position;" & vbLf &
    "layout(location = 1) in vec3 uvq;" & vbLf &
    "layout(location = 2) in vec4 color;" & vbLf &
    "uniform vec2 offset;" & vbLf &
    "uniform int is3D;" & vbLf &
    "uniform mat4 mvp;" & vbLf &
    "out vec3 texCoord;" & vbLf &
    "out vec4 vertexColor;" & vbLf &
    "void main() {" & vbLf &
    "  if (is3D != 0) gl_Position = mvp * vec4(position, 1.0);" & vbLf &
    "  else gl_Position = vec4(position.xy + offset, 0.0, 1.0);" & vbLf &
    "  texCoord = uvq; vertexColor = color;" & vbLf &
    "}" & vbLf

  ' The texture coordinates arrive already multiplied by q (as a warped decal needs), so each pixel divides them
  Private Const FragmentShader As String =
    "#version 330 core" & vbLf &
    "in vec3 texCoord;" & vbLf &
    "in vec4 vertexColor;" & vbLf &
    "uniform sampler2D screen;" & vbLf &
    "uniform int textured;" & vbLf &
    "out vec4 color;" & vbLf &
    "void main() {" & vbLf &
    "  color = vertexColor;" & vbLf &
    "  if (textured != 0) color *= texture(screen, texCoord.xy / texCoord.z);" & vbLf &
    "}" & vbLf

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
  <DllImport("gl")> Private Shared Sub glClearColor(r As Single, g As Single, b As Single, a As Single)
  End Sub
  <DllImport("gl")> Private Shared Sub glEnable(cap As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glDisable(cap As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glCullFace(mode As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glBlendFunc(sfactor As UInteger, dfactor As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glPolygonMode(face As UInteger, mode As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Function glGetString(name As UInteger) As IntPtr
  End Function

  ' Newer functions, loaded through the context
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
  Private Delegate Sub UniformMatrix4fvFn(location As Integer, count As Integer, transpose As Byte, value As Single())
  Private Delegate Sub GenFn(n As Integer, ByRef ids As UInteger)
  Private Delegate Sub BindBufferFn(target As UInteger, buffer As UInteger)
  Private Delegate Sub BufferDataFn(target As UInteger, size As IntPtr, data As IntPtr, usage As UInteger)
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
  Private m_uniformMatrix4fv As UniformMatrix4fvFn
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

  ' One corner as the shader takes it: clip space position, texture coordinates times q, q, and a color
  <StructLayout(LayoutKind.Sequential)>
  Private Structure GlVertex
    Public X, Y, Z, U, V, Q As Single
    Public R, G, B, A As Byte
  End Structure

  Private ReadOnly m_context As IGlContext
  Private m_program As UInteger
  Private m_vertexArray As UInteger
  Private m_vertexBuffer As UInteger
  Private m_offsetLocation As Integer
  Private m_texturedLocation As Integer
  Private m_is3DLocation As Integer
  Private m_mvpLocation As Integer
  Private m_texture As UInteger
  Private m_textureWidth As Integer
  Private m_textureHeight As Integer
  Private m_blendMode As Integer = -1
  Private ReadOnly m_dead As New System.Collections.Concurrent.ConcurrentQueue(Of UInteger)
  Private m_scratch(63) As GlVertex

  Shared Sub New()
    ' One declaration serves every system: "gl" means opengl32 on Windows and libGL on Linux
    NativeLibrary.SetDllImportResolver(GetType(Gl33Renderer).Assembly,
      Function(name, assembly, path) As IntPtr
        If name <> "gl" Then Return IntPtr.Zero
        Return NativeLibrary.Load(If(OperatingSystem.IsWindows(), "opengl32", "libGL.so.1"))
      End Function)
  End Sub

  ''' <summary>A renderer for the operating system's window system: WGL on Windows, GLX on Linux.</summary>
  Public Sub New()
    Me.New(If(OperatingSystem.IsWindows(), CType(New WglContext, IGlContext), New GlxContext))
  End Sub

  ''' <param name="context">The window system's part: <see cref="WglContext"/> or <see cref="GlxContext"/>, or your own.</param>
  Public Sub New(context As IGlContext)
    ArgumentNullException.ThrowIfNull(context)
    m_context = context
  End Sub

  Private Function Load(Of T)(name As String) As T
    Dim address = m_context.GetProcAddress(name)
    If address = IntPtr.Zero Then Throw New EntryPointNotFoundException(name & " is not available")
    Return Marshal.GetDelegateForFunctionPointer(Of T)(address)
  End Function

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice

    If Not m_context.Create(platform) Then Return False

    Try
      LoadFunctions()
    Catch ex As EntryPointNotFoundException
      Console.WriteLine(ex.Message)
      Return False
    End Try

    ' Remove the frame cap unless vsync was asked for
    If Not vsync Then m_context.SetSwapInterval(0)

    If Not BuildProgram() Then Return False
    BuildBuffers()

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

  ''' <summary>The OpenGL version text the driver reports, once the device exists (otherwise an empty string).</summary>
  Public ReadOnly Property VersionText As String
    Get
      If Not m_context.IsCreated Then Return ""
      Return Marshal.PtrToStringAnsi(glGetString(GL_VERSION))
    End Get
  End Property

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
    m_uniformMatrix4fv = Load(Of UniformMatrix4fvFn)("glUniformMatrix4fv")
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
    m_texturedLocation = m_getUniformLocation(m_program, "textured")
    m_is3DLocation = m_getUniformLocation(m_program, "is3D")
    m_mvpLocation = m_getUniformLocation(m_program, "mvp")
    Return True
  End Function

  ' One vertex buffer, filled again for every piece of drawing
  Private Sub BuildBuffers()
    Dim stride = Marshal.SizeOf(GetType(GlVertex))
    m_genVertexArrays(1, m_vertexArray)
    m_bindVertexArray(m_vertexArray)
    m_genBuffers(1, m_vertexBuffer)
    m_bindBuffer(GL_ARRAY_BUFFER, m_vertexBuffer)
    m_vertexAttribPointer(0, 3, GL_FLOAT, 0, stride, IntPtr.Zero)
    m_enableVertexAttribArray(0)
    m_vertexAttribPointer(1, 3, GL_FLOAT, 0, stride, New IntPtr(12))
    m_enableVertexAttribArray(1)
    m_vertexAttribPointer(2, 4, GL_UNSIGNED_BYTE, 1, stride, New IntPtr(24))
    m_enableVertexAttribArray(2)
  End Sub

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
    If Not m_context.IsCreated Then Return
    If m_program <> 0 Then m_deleteProgram(m_program)
    If m_vertexBuffer <> 0 Then m_deleteBuffers(1, m_vertexBuffer)
    If m_vertexArray <> 0 Then m_deleteVertexArrays(1, m_vertexArray)
    If m_texture <> 0 Then glDeleteTextures(1, m_texture)
    m_context.Destroy()
  End Sub

  ' Sends vertices to the buffer and draws them as a shape
  Private Sub Draw(shape As UInteger, count As Integer)
    Dim handle = GCHandle.Alloc(m_scratch, GCHandleType.Pinned)
    Try
      m_bufferData(GL_ARRAY_BUFFER, New IntPtr(count * Marshal.SizeOf(GetType(GlVertex))), handle.AddrOfPinnedObject(), GL_STREAM_DRAW)
    Finally
      handle.Free()
    End Try
    m_drawArrays(shape, 0, count)
  End Sub

  Private Shared Function Corner(x As Single, y As Single, u As Single, v As Single, c As Pixel) As GlVertex
    Return New GlVertex With {.X = x, .Y = y, .U = u, .V = v, .Q = 1.0F, .R = c.R, .G = c.G, .B = c.B, .A = c.A}
  End Function

  ' The picture that fills the view: the corners are bottom left, top left, top right, bottom right (row 0 of the picture is the top)
  Private Sub DrawScreenQuad(view As RenderView, u0 As Single, v0 As Single, u1 As Single, v1 As Single, tint As Pixel)
    m_uniform2f(m_offsetLocation, view.SubPixelOffsetX, view.SubPixelOffsetY)
    m_uniform1i(m_texturedLocation, 1)
    m_scratch(0) = Corner(-1.0F, -1.0F, u0, v1, tint)
    m_scratch(1) = Corner(-1.0F, 1.0F, u0, v0, tint)
    m_scratch(2) = Corner(1.0F, 1.0F, u1, v0, tint)
    m_scratch(3) = Corner(1.0F, -1.0F, u1, v1, tint)
    Draw(GL_TRIANGLE_FAN, 4)
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame

    DeleteDeadTextures()
    glViewport(view.ViewX, view.ViewY, view.ViewWidth, view.ViewHeight)
    glDisable(GL_BLEND)
    glBindTexture(GL_TEXTURE_2D, m_texture)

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

    DrawScreenQuad(view, 0.0F, 0.0F, 1.0F, 1.0F, New Pixel(255, 255, 255, 255))
    m_context.SwapBuffers()

  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    glClear(GL_COLOR_BUFFER_BIT)
    m_context.SwapBuffers()
    glClear(GL_COLOR_BUFFER_BIT)
  End Sub

  Public Sub ClearBuffer(color As Pixel, depth As Boolean) Implements IColorClearRenderer.ClearBuffer
    glClearColor(color.R / 255.0F, color.G / 255.0F, color.B / 255.0F, color.A / 255.0F)
    glClear(If(depth, GL_COLOR_BUFFER_BIT Or GL_DEPTH_BUFFER_BIT, GL_COLOR_BUFFER_BIT))
    glClearColor(0.0F, 0.0F, 0.0F, 1.0F)
  End Sub

#Region "For extensions that use OpenGL"

  Public Function GetProcAddress(name As String) As IntPtr Implements IGlHost.GetProcAddress
    Return m_context.GetProcAddress(name)
  End Function

  Public Function GetTexture(decal As Decal) As UInteger Implements IGlHost.GetTexture
    Dim t = BindPicture(decal.RendererData, decal.Sprite, decal.Version, decal.Filter, decal.Clamp, False)
    decal.RendererData = t
    Return t.Id
  End Function

  Public Sub RestoreState() Implements IGlHost.RestoreState
    m_useProgram(m_program)
    m_bindVertexArray(m_vertexArray)
    m_bindBuffer(GL_ARRAY_BUFFER, m_vertexBuffer)
    m_blendMode = -1
  End Sub

#End Region

#Region "Layers and decals"

  ' A texture made for a picture (a decal's, or a layer's). Its finalizer queues the texture for deleting on the render thread.
  Private NotInheritable Class GlTexture
    Public Id As UInteger
    Public Version As Integer = -1
    Public Width, Height As Integer
    Public Source As Sprite
    Public ReadOnly Dead As System.Collections.Concurrent.ConcurrentQueue(Of UInteger)

    Public Sub New(dead As System.Collections.Concurrent.ConcurrentQueue(Of UInteger))
      Me.Dead = dead
    End Sub

    Protected Overrides Sub Finalize()
      If Id <> 0 Then Dead.Enqueue(Id)
    End Sub
  End Class

  Private Sub DeleteDeadTextures()
    Dim id As UInteger
    While m_dead.TryDequeue(id)
      glDeleteTextures(1, id)
    End While
  End Sub

  ' Makes the picture's texture current, creating it, or sending the pixels again, when needed
  Private Function BindPicture(existing As Object, sprite As Sprite, version As Integer, filter As Boolean, clamp As Boolean, refresh As Boolean) As GlTexture
    Dim t = TryCast(existing, GlTexture)
    Dim created = False
    If t Is Nothing OrElse t.Dead IsNot m_dead Then
      t = New GlTexture(m_dead)
      glGenTextures(1, t.Id)
      created = True
    End If
    glBindTexture(GL_TEXTURE_2D, t.Id)

    If created Then
      Dim mag = If(filter, GL_LINEAR, GL_NEAREST)
      glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, mag)
      glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, mag)
      Dim wrap = If(clamp, GL_CLAMP_TO_EDGE, GL_REPEAT)
      glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_S, wrap)
      glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_T, wrap)
    End If

    If created OrElse refresh OrElse t.Version <> version OrElse t.Source IsNot sprite Then
      Dim pixels = GCHandle.Alloc(sprite.GetData, GCHandleType.Pinned)
      Try
        If created OrElse t.Source IsNot sprite OrElse t.Width <> sprite.Width OrElse t.Height <> sprite.Height Then
          glTexImage2D(GL_TEXTURE_2D, 0, GL_RGBA8, sprite.Width, sprite.Height, 0, GL_RGBA, GL_UNSIGNED_BYTE, pixels.AddrOfPinnedObject())
        Else
          glTexSubImage2D(GL_TEXTURE_2D, 0, 0, 0, sprite.Width, sprite.Height, GL_RGBA, GL_UNSIGNED_BYTE, pixels.AddrOfPinnedObject())
        End If
      Finally
        pixels.Free()
      End Try
      t.Source = sprite
      t.Width = sprite.Width
      t.Height = sprite.Height
      t.Version = version
    End If
    Return t
  End Function

  ' The blend functions of the decal modes (the same as DecalRasterizer.Blend works out)
  Private Sub SetBlend(mode As DecalMode)
    If CInt(mode) = m_blendMode Then Return
    m_blendMode = CInt(mode)
    Select Case mode
      Case DecalMode.Additive : glBlendFunc(GL_SRC_ALPHA, GL_ONE)
      Case DecalMode.Multiplicative : glBlendFunc(GL_DST_COLOR, GL_ONE_MINUS_SRC_ALPHA)
      Case DecalMode.Stencil : glBlendFunc(GL_ZERO, GL_SRC_ALPHA)
      Case DecalMode.Illuminate : glBlendFunc(GL_ONE_MINUS_SRC_ALPHA, GL_SRC_ALPHA)
      Case Else : glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA)
    End Select
  End Sub

  Public Sub DisplayLayers(layers As IReadOnlyList(Of LayerDesc), view As RenderView) Implements IDecalRenderer.DisplayLayers

    BeginManualFrame(view)
    glClearColor(0.0F, 0.0F, 0.0F, 1.0F)
    glClear(GL_COLOR_BUFFER_BIT Or GL_DEPTH_BUFFER_BIT)

    For i = layers.Count - 1 To 0 Step -1
      Dim layer = layers(i)
      If i > 0 AndAlso Not layer.Show Then Continue For
      DrawLayer(layer, i = 0 OrElse layer.Update)
      If layer.Hook Is Nothing Then DrawTasks(layer.Tasks)
    Next

    EndManualFrame()
  End Sub

#Region "Manual rendering"

  Private m_manualView As RenderView

  Public Sub BeginManualFrame(view As RenderView) Implements IManualRenderer.BeginManualFrame
    DeleteDeadTextures()
    m_manualView = view
    glViewport(view.ViewX, view.ViewY, view.ViewWidth, view.ViewHeight)
    glEnable(GL_BLEND)
    m_blendMode = -1
  End Sub

  ' OpenGL counts rows from the bottom of the window, the engine from the top
  Public Sub SetViewport(x As Integer, y As Integer, width As Integer, height As Integer, clear As Boolean) Implements IManualRenderer.SetViewport
    glViewport(x, m_manualView.WindowHeight - (y + height), width, height)
    If clear Then
      glClearColor(0.0F, 0.0F, 0.0F, 1.0F)
      glClear(GL_COLOR_BUFFER_BIT Or GL_DEPTH_BUFFER_BIT)
    End If
  End Sub

  Public Sub DrawLayer(layer As LayerDesc, refresh As Boolean) Implements IManualRenderer.DrawLayer
    If layer.Hook IsNot Nothing Then
      layer.Hook()
      m_blendMode = -1
      Return
    End If

    ' The layer's picture, over the whole viewport
    layer.RendererData = BindPicture(layer.RendererData, layer.DrawTarget.Sprite(), 0, False, True, refresh)
    SetBlend(DecalMode.Normal)
    DrawScreenQuad(m_manualView, layer.Offset.x, layer.Offset.y, layer.Scale.x + layer.Offset.x, layer.Scale.y + layer.Offset.y, layer.Tint)
    m_uniform2f(m_offsetLocation, 0.0F, 0.0F)
  End Sub

  Public Sub DrawTasks(tasks As IReadOnlyList(Of GPUTask)) Implements IManualRenderer.DrawTasks
    m_uniform2f(m_offsetLocation, 0.0F, 0.0F)
    For Each task In tasks
      DrawTask(task)
    Next
  End Sub

  Public Sub EndManualFrame() Implements IManualRenderer.EndManualFrame
    m_context.SwapBuffers()
  End Sub

#End Region

  Private Sub DrawTask(task As GPUTask)
    Dim count = task.Vertices.Count
    If count = 0 Then Return
    SetBlend(task.Mode)

    If task.Decal Is Nothing Then
      m_uniform1i(m_texturedLocation, 0)
    Else
      Dim d = task.Decal
      d.RendererData = BindPicture(d.RendererData, d.Sprite, d.Version, d.Filter, d.Clamp, False)
      m_uniform1i(m_texturedLocation, 1)
    End If

    If count > m_scratch.Length Then ReDim m_scratch(count - 1)
    Dim tint = task.Tint
    Dim tinted = tint.N <> New Pixel(255, 255, 255, 255).N
    For i = 0 To count - 1
      Dim v = task.Vertices(i)
      Dim c = If(tinted, v.Color * tint, v.Color)
      m_scratch(i) = New GlVertex With {.X = v.X, .Y = v.Y, .Z = v.Z, .U = v.U, .V = v.V, .Q = v.W, .R = c.R, .G = c.G, .B = c.B, .A = c.A}
    Next

    Dim wire = task.Mode = DecalMode.Wireframe
    Dim shape As UInteger
    If wire Then
      Select Case task.Layout
        Case DecalStructure.Fan : shape = GL_LINE_LOOP
        Case DecalStructure.Line : shape = GL_LINES
        Case DecalStructure.Strip : shape = GL_TRIANGLE_STRIP
        Case Else : shape = GL_TRIANGLES
      End Select
      If shape = GL_TRIANGLE_STRIP OrElse shape = GL_TRIANGLES Then glPolygonMode(GL_FRONT_AND_BACK, GL_LINE)
    Else
      Select Case task.Layout
        Case DecalStructure.Line : shape = GL_LINE_STRIP
        Case DecalStructure.Strip : shape = GL_TRIANGLE_STRIP
        Case DecalStructure.List : shape = GL_TRIANGLES
        Case Else : shape = GL_TRIANGLE_FAN
      End Select
    End If

    If task.Is3D Then Begin3D(task)
    Draw(shape, count)
    If task.Is3D Then End3D()
    If wire Then glPolygonMode(GL_FRONT_AND_BACK, GL_FILL)
  End Sub

  ' A 3D task: the matrix, the depth test and which faces to leave out. Matrices are column by column, as GL takes them.
  Private Sub Begin3D(task As GPUTask)
    Dim m = If(task.Projection Is Nothing, task.ModelView, Rasterizer3D.Multiply(task.Projection, task.ModelView))
    m_uniform1i(m_is3DLocation, 1)
    m_uniformMatrix4fv(m_mvpLocation, 1, 0, m)
    If task.Cull <> CullMode.None Then
      ' Front faces run counterclockwise: CW keeps the clockwise ones, so it leaves out the front
      glCullFace(If(task.Cull = CullMode.CW, GL_FRONT, GL_BACK))
      glEnable(GL_CULL_FACE)
    End If
    If task.Depth Then glEnable(GL_DEPTH_TEST)
  End Sub

  Private Sub End3D()
    glDisable(GL_DEPTH_TEST)
    glDisable(GL_CULL_FACE)
    m_uniform1i(m_is3DLocation, 0)
  End Sub

#End Region

End Class
