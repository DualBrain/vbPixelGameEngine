Imports System.Runtime.InteropServices
Imports System.Text

' Port of olcPGEX_Shaders v1.00: draws decals into other decals through a pixel shader on the GPU.
'
' An Effect is a small GLSL program (a vertex shader and a pixel shader). Shade draws one or more decals into a target decal with
' it, entirely on the graphics card: blurs, edge finders, scanlines, color changes, or anything you can write in GLSL. The result
' stays in the target decal, which you then draw like any other (DrawDecal and the rest), or read back into its sprite.
'
' It needs the OpenGL 3.3 backend, because it runs GLSL: Direct3D 11 and the others cannot. The engine picks Direct3D 11 first on
' Windows, so ask for OpenGL before Start (Shade.IsSupported says whether it worked):
'
'   game.Backend = Backend.Find("gl33")          ' or set the VBPGE_BACKEND environment variable to gl33
'
' The original is marked unfinished by its author; this port keeps its interface and makes these changes:
'   - a compile or link failure is detected from the status the driver reports, not from there being any message at all
'     (drivers print warnings for good shaders), and a failed effect is not linked
'   - several source decals each get a texture unit of their own (the original binds every one to unit 0)
'   - every input of an effect receives the same texture coordinates (the original leaves the second and later ones at zero)
'   - Effect.SetUniform sets the "attributes" (uniforms) of an effect; the original declares them with a default and has no way to change them
'   - the box blur starts its sum from zero and the Sobel filter uses texture() instead of texture2D(), which core GLSL 3.30 does not have
'   - the pixel shader's output is not blended with what the target holds: it replaces it, as in the original
'
'   Dim shade As New Shade
'   Dim grey = shade.MakeEffect(Fx.Greyscale)
'   ...
'   shade.SetSourceDecal(picture)
'   shade.SetTargetDecal(result)
'   shade.Start(grey)
'   shade.DrawQuad(New Vf2d(-1, -1), New Vf2d(2, 2))   ' or the simplified calls below, which work in pixels of the target
'   shade.End()
'   DrawDecal(New Vf2d(0, 0), result)

''' <summary>The source of an effect: the body of a vertex and a pixel shader, how many pictures it reads and writes, and its settings.</summary>
''' <remarks>
''' The pieces the extension adds in front are: <c>#version 330 core</c>; for the vertex shader <c>inPos</c> (x, y and w), <c>inCol</c>, <c>inUV1</c> to
''' <c>inUVn</c> and the outputs <c>xUV1</c> to <c>xUVn</c> and <c>xCol</c>; for the pixel shader those as inputs, <c>sampler2D tex1</c> to <c>texn</c>,
''' one uniform for each setting, and <c>out vec4 pix_out</c>.
''' </remarks>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public NotInheritable Class EffectConfig

  ''' <param name="vertexSource">The vertex shader after the declarations: <c>void main() { ... }</c>.</param>
  ''' <param name="pixelSource">The pixel shader after the declarations: <c>void main() { ... }</c>.</param>
  ''' <param name="inputs">How many pictures it reads.</param>
  ''' <param name="outputs">How many target pictures it writes.</param>
  ''' <param name="attributes">Settings as (name, GLSL type, default value) such as <c>("threshold", "float", "0.5")</c>.</param>
  Public Sub New(vertexSource As String, pixelSource As String, inputs As Integer, outputs As Integer, ParamArray attributes As (Name As String, GlslType As String, DefaultValue As String)())
    Me.VertexSource = vertexSource
    Me.PixelSource = pixelSource
    Me.Inputs = inputs
    Me.Outputs = outputs
    Me.Attributes = attributes
  End Sub

  Public ReadOnly Property VertexSource As String
  Public ReadOnly Property PixelSource As String
  Public ReadOnly Property Inputs As Integer
  Public ReadOnly Property Outputs As Integer
  Public ReadOnly Property Attributes As (Name As String, GlslType As String, DefaultValue As String)()

End Class

''' <summary>The effects that come with the extension (the original's <c>olc::fx</c>).</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public NotInheritable Class Fx

  Private Sub New()
  End Sub

  Private Const DefaultVertex As String =
    "void main()" & vbLf &
    "{" & vbLf &
    "  float p = 1.0 / inPos.z;" & vbLf &
    "  gl_Position = p * vec4(inPos.x, inPos.y, 0.0, 1.0);" & vbLf &
    "  xUV1 = p * inUV1;" & vbLf &
    "  xCol = inCol;" & vbLf &
    "}" & vbLf

  ''' <summary>The picture, as it is (times the vertex colors).</summary>
  Public Shared ReadOnly Property Normal As New EffectConfig(DefaultVertex,
    "void main() { pix_out = texture(tex1, xUV1) * xCol; }" & vbLf, 1, 1)

  Public Shared ReadOnly Property Greyscale As New EffectConfig(DefaultVertex,
    "void main()" & vbLf &
    "{" & vbLf &
    "  vec4 o = texture(tex1, xUV1) * xCol;" & vbLf &
    "  float lum = o.r * 0.2126 + o.g * 0.7152 + o.b * 0.0722;" & vbLf &
    "  pix_out = vec4(lum, lum, lum, o.a);" & vbLf &
    "}" & vbLf, 1, 1)

  ''' <summary>A box blur; the setting <c>box_width</c> (an Integer, 4 to start with) is how many pixels each way it reaches.</summary>
  Public Shared ReadOnly Property BoxBlur As New EffectConfig(DefaultVertex,
    "void main()" & vbLf &
    "{" & vbLf &
    "  vec2 texelSize = 1.0 / vec2(textureSize(tex1, 0));" & vbLf &
    "  vec4 result = vec4(0.0);" & vbLf &
    "  for (int x = -box_width; x < +box_width; ++x)" & vbLf &
    "  {" & vbLf &
    "    for (int y = -box_width; y < +box_width; ++y)" & vbLf &
    "    {" & vbLf &
    "      vec2 offset = vec2(float(x), float(y)) * texelSize;" & vbLf &
    "      result += texture(tex1, xUV1 + offset);" & vbLf &
    "    }" & vbLf &
    "  }" & vbLf &
    "  pix_out = (result / (4.0 * float(box_width * box_width))) * xCol;" & vbLf &
    "}" & vbLf, 1, 1, ("box_width", "int", "4"))

  ''' <summary>Black and white by brightness; the setting <c>threshold</c> (a Single, 0.5 to start with) is where the change is.</summary>
  Public Shared ReadOnly Property Threshold As New EffectConfig(DefaultVertex,
    "void main()" & vbLf &
    "{" & vbLf &
    "  vec4 o = texture(tex1, xUV1) * xCol;" & vbLf &
    "  float lum = o.r * 0.2126 + o.g * 0.7152 + o.b * 0.0722;" & vbLf &
    "  pix_out = (lum > threshold) ? vec4(1, 1, 1, 1) : vec4(0, 0, 0, 1);" & vbLf &
    "}" & vbLf, 1, 1, ("threshold", "float", "0.5"))

  ''' <summary>Scanlines; the settings are <c>frequency</c> (400), <c>intensity</c> (0.4) and <c>phase</c> (0), all Singles.</summary>
  Public Shared ReadOnly Property Scanline As New EffectConfig(DefaultVertex,
    "void main()" & vbLf &
    "{" & vbLf &
    "  float scanline = sin(xUV1.y * frequency + phase) * intensity;" & vbLf &
    "  pix_out = (texture(tex1, xUV1) + vec4(scanline, scanline, scanline, 0.0)) * xCol;" & vbLf &
    "}" & vbLf, 1, 1, ("frequency", "float", "400.0"), ("intensity", "float", "0.4"), ("phase", "float", "0.0"))

  ''' <summary>Edges, dark on white.</summary>
  Public Shared ReadOnly Property Sobel As New EffectConfig(DefaultVertex,
    "void make_kernel(inout vec4 n[9], sampler2D tex, vec2 coord)" & vbLf &
    "{" & vbLf &
    "  vec2 texel = 1.0 / vec2(textureSize(tex, 0));" & vbLf &
    "  n[0] = texture(tex, coord + vec2(-texel.x, -texel.y));" & vbLf &
    "  n[1] = texture(tex, coord + vec2(0.0, -texel.y));" & vbLf &
    "  n[2] = texture(tex, coord + vec2(texel.x, -texel.y));" & vbLf &
    "  n[3] = texture(tex, coord + vec2(-texel.x, 0.0));" & vbLf &
    "  n[4] = texture(tex, coord);" & vbLf &
    "  n[5] = texture(tex, coord + vec2(texel.x, 0.0));" & vbLf &
    "  n[6] = texture(tex, coord + vec2(-texel.x, texel.y));" & vbLf &
    "  n[7] = texture(tex, coord + vec2(0.0, texel.y));" & vbLf &
    "  n[8] = texture(tex, coord + vec2(texel.x, texel.y));" & vbLf &
    "}" & vbLf &
    "void main(void)" & vbLf &
    "{" & vbLf &
    "  vec4 n[9];" & vbLf &
    "  make_kernel(n, tex1, xUV1);" & vbLf &
    "  vec4 sobel_edge_h = n[2] + (2.0 * n[5]) + n[8] - (n[0] + (2.0 * n[3]) + n[6]);" & vbLf &
    "  vec4 sobel_edge_v = n[0] + (2.0 * n[1]) + n[2] - (n[6] + (2.0 * n[7]) + n[8]);" & vbLf &
    "  vec4 sobel = sqrt((sobel_edge_h * sobel_edge_h) + (sobel_edge_v * sobel_edge_v));" & vbLf &
    "  pix_out = vec4(1.0 - sobel.rgb, 1.0);" & vbLf &
    "}" & vbLf, 1, 1)

End Class

''' <summary>A compiled effect, made by <see cref="Shade.MakeEffect"/>. Check <see cref="IsOK"/> before using it: <see cref="GetStatus"/> holds what the compiler said.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public NotInheritable Class Effect
  Implements IDisposable

  Friend ProgramId As UInteger
  Friend VertexId As UInteger
  Friend PixelId As UInteger
  Friend InputSlots As Integer
  Friend Owner As Shade
  Friend Generation As Integer
  Friend TargetSlots As Integer
  Friend ReadOnly Uniforms As New Dictionary(Of String, Object)
  Private ReadOnly m_status As New StringBuilder

  Friend Sub New()
  End Sub

  Public Function IsOK() As Boolean
    Return m_status.Length = 0
  End Function

  ''' <summary>The compiler's and linker's messages when the effect failed; empty when it is fine.</summary>
  Public Function GetStatus() As String
    Return m_status.ToString()
  End Function

  Public Function GetTargetSlots() As Integer
    Return TargetSlots
  End Function

  Public Function GetInputSlots() As Integer
    Return InputSlots
  End Function

  Friend Sub AppendStatus(message As String)
    m_status.Append(message)
  End Sub

  ''' <summary>Changes a setting of the effect (a uniform the config declared); it takes hold at the next <see cref="Shade.Start"/>.</summary>
  Public Sub SetUniform(name As String, value As Single)
    Uniforms(name) = value
  End Sub

  Public Sub SetUniform(name As String, value As Integer)
    Uniforms(name) = value
  End Sub

  Public Sub SetUniform(name As String, value As Vf2d)
    Uniforms(name) = value
  End Sub

  ''' <summary>Frees the effect's program on the graphics card. Call it on the thread that runs the game (<c>OnUserCreate</c> and <c>OnUserUpdate</c>), or let it go when the game ends, which frees everything.</summary>
  Public Sub Dispose() Implements IDisposable.Dispose
    Owner?.Release(Me)
  End Sub

End Class

''' <summary>Draws decals into decals through an <see cref="Effect"/>, on the GPU. Needs the OpenGL 3.3 backend; see the notes at the top of this file.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public Class Shade
  Inherits PgeExtension
  Implements IDisposable

  Private Const GL_TEXTURE_2D As UInteger = &HDE1
  Private Const GL_TEXTURE0 As UInteger = &H84C0
  Private Const GL_FLOAT As UInteger = &H1406
  Private Const GL_UNSIGNED_BYTE As UInteger = &H1401
  Private Const GL_RGBA As UInteger = &H1908
  Private Const GL_TRIANGLES As UInteger = &H4
  Private Const GL_TRIANGLE_STRIP As UInteger = &H5
  Private Const GL_TRIANGLE_FAN As UInteger = &H6
  Private Const GL_COLOR_BUFFER_BIT As UInteger = &H4000
  Private Const GL_BLEND As UInteger = &HBE2
  Private Const GL_ARRAY_BUFFER As UInteger = &H8892
  Private Const GL_STREAM_DRAW As UInteger = &H88E0
  Private Const GL_VERTEX_SHADER As UInteger = &H8B31
  Private Const GL_FRAGMENT_SHADER As UInteger = &H8B30
  Private Const GL_COMPILE_STATUS As UInteger = &H8B81
  Private Const GL_LINK_STATUS As UInteger = &H8B82
  Private Const GL_FRAMEBUFFER As UInteger = &H8D40
  Private Const GL_COLOR_ATTACHMENT0 As UInteger = &H8CE0
  Private Const GL_FRAMEBUFFER_COMPLETE As UInteger = &H8CD5

  Private Const FloatsPerVertex As Integer = 20 ' x, y, w, color (as four bytes), then eight texture coordinate pairs
  Private Const MaxSlots As Integer = 8

  <DllImport("gl")> Private Shared Sub glViewport(x As Integer, y As Integer, width As Integer, height As Integer)
  End Sub
  <DllImport("gl")> Private Shared Sub glBindTexture(target As UInteger, texture As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glDrawArrays(mode As UInteger, first As Integer, count As Integer)
  End Sub
  <DllImport("gl")> Private Shared Sub glClear(mask As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glClearColor(r As Single, g As Single, b As Single, a As Single)
  End Sub
  <DllImport("gl")> Private Shared Sub glDisable(cap As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glGetTexImage(target As UInteger, level As Integer, format As UInteger, type As UInteger, pixels As IntPtr)
  End Sub

  Private Delegate Function CreateShaderFn(type As UInteger) As UInteger
  Private Delegate Sub ShaderSourceFn(shader As UInteger, count As Integer, ByRef source As IntPtr, length As IntPtr)
  Private Delegate Sub ObjectFn(handle As UInteger)
  Private Delegate Sub GetIvFn(handle As UInteger, name As UInteger, ByRef value As Integer)
  Private Delegate Sub GetInfoLogFn(handle As UInteger, max As Integer, ByRef length As Integer, buffer As IntPtr)
  Private Delegate Function CreateProgramFn() As UInteger
  Private Delegate Sub AttachFn(program As UInteger, shader As UInteger)
  Private Delegate Function UniformLocationFn(program As UInteger, <MarshalAs(UnmanagedType.LPStr)> name As String) As Integer
  Private Delegate Sub Uniform1iFn(location As Integer, v As Integer)
  Private Delegate Sub Uniform1fFn(location As Integer, v As Single)
  Private Delegate Sub Uniform2fFn(location As Integer, x As Single, y As Single)
  Private Delegate Sub GenFn(n As Integer, ByRef ids As UInteger)
  Private Delegate Sub BindBufferFn(target As UInteger, buffer As UInteger)
  Private Delegate Sub BufferDataFn(target As UInteger, size As IntPtr, data As IntPtr, usage As UInteger)
  Private Delegate Sub AttribPointerFn(index As UInteger, size As Integer, type As UInteger, normalized As Byte, stride As Integer, offset As IntPtr)
  Private Delegate Sub EnableAttribFn(index As UInteger)
  Private Delegate Sub BindFramebufferFn(target As UInteger, framebuffer As UInteger)
  Private Delegate Function CheckFramebufferFn(target As UInteger) As UInteger
  Private Delegate Sub FramebufferTextureFn(target As UInteger, attachment As UInteger, textureTarget As UInteger, texture As UInteger, level As Integer)
  Private Delegate Sub DrawBuffersFn(n As Integer, buffers As UInteger())
  Private Delegate Sub ActiveTextureFn(texture As UInteger)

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
  Private m_getUniformLocation As UniformLocationFn
  Private m_uniform1i As Uniform1iFn
  Private m_uniform1f As Uniform1fFn
  Private m_uniform2f As Uniform2fFn
  Private m_genVertexArrays As GenFn
  Private m_bindVertexArray As ObjectFn
  Private m_genBuffers As GenFn
  Private m_bindBuffer As BindBufferFn
  Private m_bufferData As BufferDataFn
  Private m_vertexAttribPointer As AttribPointerFn
  Private m_enableVertexAttribArray As EnableAttribFn
  Private m_genFramebuffers As GenFn
  Private m_bindFramebuffer As BindFramebufferFn
  Private m_checkFramebufferStatus As CheckFramebufferFn
  Private m_framebufferTexture2D As FramebufferTextureFn
  Private m_drawBuffers As DrawBuffersFn
  Private m_activeTexture As ActiveTextureFn
  Private m_deleteProgram As ObjectFn
  Private m_deleteShader As ObjectFn
  Private m_deleteBuffers As GenFn
  Private m_deleteVertexArrays As GenFn
  Private m_deleteFramebuffers As GenFn

  Private Structure Slot
    Public InUse As Boolean
    Public Decal As Decal
    Public TextureId As UInteger
    Public Size As Vf2d
    Public InvSize As Vf2d
    Public SourcePos As Vf2d
    Public SourceSize As Vf2d
  End Structure

  Private ReadOnly m_targets(MaxSlots - 1) As Slot
  Private ReadOnly m_sources(MaxSlots - 1) As Slot
  Private m_host As IGlHost
  Private m_ready As Boolean
  Private m_vertexBuffer As UInteger
  Private m_vertexArray As UInteger
  Private m_framebuffer As UInteger
  Private m_vertices(FloatsPerVertex * 256 - 1) As Single
  Private m_dummy As Decal
  Private m_active As Boolean
  Private m_thread As Integer
  Private m_generation As Integer

  ''' <summary>True when the game is running on a backend that can run shaders (the OpenGL 3.3 one). Only meaningful once <c>Start</c> has chosen it.</summary>
  Public Shared ReadOnly Property IsSupported As Boolean
    Get
      Return Pge IsNot Nothing AndAlso TypeOf Pge.ActiveRenderer Is IGlHost
    End Get
  End Property

#Region "Setting up"

  ' The OpenGL objects belong to the context of the thread that runs the game, and to the engine run that made it
  Private Sub EnsureReady()
    Dim renderer = If(Pge Is Nothing, Nothing, Pge.ActiveRenderer)
    If renderer Is Nothing Then
      Throw New InvalidOperationException("Shade can be used once the game is running: from OnUserCreate on.")
    End If
    If m_ready Then
      If Not ReferenceEquals(renderer, m_host) Then
        ' A new run of the engine (or another backend): the old objects died with their context, and effects made then are no use
        m_ready = False
        m_active = False
        m_generation += 1
        Array.Clear(m_targets, 0, m_targets.Length)
        Array.Clear(m_sources, 0, m_sources.Length)
      Else
        If Environment.CurrentManagedThreadId <> m_thread Then
          Throw New InvalidOperationException("Shade must be used on the thread that runs the game (OnUserCreate and OnUserUpdate): OpenGL belongs to that thread.")
        End If
        Return
      End If
    End If
    m_host = TryCast(renderer, IGlHost)
    If m_host Is Nothing Then
      Throw New InvalidOperationException("Shade needs the OpenGL 3.3 backend, which is not the one running. Set PixelGameEngine.Backend = Backend.Find(""gl33"") before Start, or set the VBPGE_BACKEND environment variable to gl33.")
    End If
    m_thread = Environment.CurrentManagedThreadId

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
    m_getUniformLocation = Load(Of UniformLocationFn)("glGetUniformLocation")
    m_uniform1i = Load(Of Uniform1iFn)("glUniform1i")
    m_uniform1f = Load(Of Uniform1fFn)("glUniform1f")
    m_uniform2f = Load(Of Uniform2fFn)("glUniform2f")
    m_genVertexArrays = Load(Of GenFn)("glGenVertexArrays")
    m_bindVertexArray = Load(Of ObjectFn)("glBindVertexArray")
    m_genBuffers = Load(Of GenFn)("glGenBuffers")
    m_bindBuffer = Load(Of BindBufferFn)("glBindBuffer")
    m_bufferData = Load(Of BufferDataFn)("glBufferData")
    m_vertexAttribPointer = Load(Of AttribPointerFn)("glVertexAttribPointer")
    m_enableVertexAttribArray = Load(Of EnableAttribFn)("glEnableVertexAttribArray")
    m_genFramebuffers = Load(Of GenFn)("glGenFramebuffers")
    m_bindFramebuffer = Load(Of BindFramebufferFn)("glBindFramebuffer")
    m_checkFramebufferStatus = Load(Of CheckFramebufferFn)("glCheckFramebufferStatus")
    m_framebufferTexture2D = Load(Of FramebufferTextureFn)("glFramebufferTexture2D")
    m_drawBuffers = Load(Of DrawBuffersFn)("glDrawBuffers")
    m_activeTexture = Load(Of ActiveTextureFn)("glActiveTexture")
    m_deleteProgram = Load(Of ObjectFn)("glDeleteProgram")
    m_deleteShader = Load(Of ObjectFn)("glDeleteShader")
    m_deleteBuffers = Load(Of GenFn)("glDeleteBuffers")
    m_deleteVertexArrays = Load(Of GenFn)("glDeleteVertexArrays")
    m_deleteFramebuffers = Load(Of GenFn)("glDeleteFramebuffers")

    ' The frame buffer that stands for "the target decals", and the vertex stream shared by every shape
    m_genFramebuffers(1, m_framebuffer)
    m_genBuffers(1, m_vertexBuffer)
    m_genVertexArrays(1, m_vertexArray)
    m_bindVertexArray(m_vertexArray)
    m_bindBuffer(GL_ARRAY_BUFFER, m_vertexBuffer)
    Dim stride = FloatsPerVertex * 4
    m_vertexAttribPointer(0, 3, GL_FLOAT, 0, stride, IntPtr.Zero)
    m_vertexAttribPointer(1, 4, GL_UNSIGNED_BYTE, 1, stride, New IntPtr(12))
    For t = 0 To MaxSlots - 1
      m_vertexAttribPointer(CUInt(2 + t), 2, GL_FLOAT, 0, stride, New IntPtr(16 + t * 8))
    Next
    For i = 0 To 9
      m_enableVertexAttribArray(CUInt(i))
    Next
    m_bindBuffer(GL_ARRAY_BUFFER, 0)
    m_bindVertexArray(0)
    m_host.RestoreState()

    ' What a source slot reads when it has no decal: a white pixel
    Dim white As New Sprite(1, 1)
    white.SetPixel(0, 0, Presets.White)
    m_dummy = New Decal(white)

    m_ready = True
  End Sub

  Private Function Load(Of T)(name As String) As T
    Dim address = m_host.GetProcAddress(name)
    If address = IntPtr.Zero Then Throw New EntryPointNotFoundException(name & " is not available")
    Return Marshal.GetDelegateForFunctionPointer(Of T)(address)
  End Function

  ''' <summary>Compiles an effect. Look at <see cref="Effect.IsOK"/> and <see cref="Effect.GetStatus"/> for the result.</summary>
  Public Function MakeEffect(config As EffectConfig) As Effect
    EnsureReady()

    Dim vertex As New StringBuilder("#version 330 core" & vbLf)
    vertex.Append("layout(location = 0) in vec3 inPos;" & vbLf)
    vertex.Append("layout(location = 1) in vec4 inCol;" & vbLf)
    For i = 0 To config.Inputs - 1
      vertex.Append($"layout(location = {2 + i}) in vec2 inUV{1 + i};" & vbLf)
    Next
    For i = 0 To config.Inputs - 1
      vertex.Append($"out vec2 xUV{1 + i};" & vbLf)
    Next
    vertex.Append("out vec4 xCol;" & vbLf)
    vertex.Append(config.VertexSource)

    Dim pixel As New StringBuilder("#version 330 core" & vbLf)
    pixel.Append("in vec4 xCol;" & vbLf)
    For i = 0 To config.Inputs - 1
      pixel.Append($"in vec2 xUV{1 + i};" & vbLf)
    Next
    For i = 0 To config.Inputs - 1
      pixel.Append($"uniform sampler2D tex{1 + i};" & vbLf)
    Next
    For Each a In config.Attributes
      pixel.Append($"uniform {a.GlslType} {a.Name} = {a.DefaultValue};" & vbLf)
    Next
    pixel.Append("out vec4 pix_out;" & vbLf)
    pixel.Append(config.PixelSource)

    Dim effect = ConstructShader(vertex.ToString(), pixel.ToString())
    effect.Owner = Me
    effect.Generation = m_generation
    effect.InputSlots = config.Inputs
    effect.TargetSlots = config.Outputs
    Return effect
  End Function

  Private Function ConstructShader(vertexSource As String, pixelSource As String) As Effect
    Dim effect As New Effect
    Dim vs = CompileShader(GL_VERTEX_SHADER, vertexSource, effect)
    Dim ps = CompileShader(GL_FRAGMENT_SHADER, pixelSource, effect)
    effect.VertexId = vs
    effect.PixelId = ps
    If Not effect.IsOK() Then Return effect

    Dim program = m_createProgram()
    m_attachShader(program, ps)
    m_attachShader(program, vs)
    m_linkProgram(program)
    Dim ok As Integer
    m_getProgramiv(program, GL_LINK_STATUS, ok)
    If ok = 0 Then effect.AppendStatus(InfoLog(program, m_getProgramInfoLog))
    effect.ProgramId = program
    Return effect
  End Function

  Private Function CompileShader(type As UInteger, source As String, effect As Effect) As UInteger
    Dim id = m_createShader(type)
    Dim text = Marshal.StringToHGlobalAnsi(source)
    Try
      m_shaderSource(id, 1, text, IntPtr.Zero)
    Finally
      Marshal.FreeHGlobal(text)
    End Try
    m_compileShader(id)
    Dim ok As Integer
    m_getShaderiv(id, GL_COMPILE_STATUS, ok)
    If ok = 0 Then effect.AppendStatus(If(type = GL_VERTEX_SHADER, "Vertex shader: ", "Pixel shader: ") & InfoLog(id, m_getShaderInfoLog))
    Return id
  End Function

  Private Shared Function InfoLog(handle As UInteger, getLog As GetInfoLogFn) As String
    Dim buffer = Marshal.AllocHGlobal(2048)
    Try
      Dim length As Integer
      getLog(handle, 2048, length, buffer)
      Dim text = If(length > 0, Marshal.PtrToStringAnsi(buffer, Math.Min(length, 2047)), "")
      Return If(text.Length = 0, "(the driver gave no message)", text)
    Finally
      Marshal.FreeHGlobal(buffer)
    End Try
  End Function

#End Region

#Region "Sources, targets and the pass"

  ''' <summary>Chooses the decal an effect reads for an input (<c>tex1</c> is slot 0). Nothing gives it a white pixel.</summary>
  ''' <returns>0 when it worked.</returns>
  Public Function SetSourceDecal(decal As Decal, Optional slot As Integer = 0, Optional sourcePos As Vf2d = Nothing, Optional sourceSize As Vf2d = Nothing) As Integer
    EnsureReady()
    If slot < 0 OrElse slot >= MaxSlots Then Return -1
    Dim used = If(decal, m_dummy)
    m_sources(slot) = New Slot With {.InUse = decal IsNot Nothing, .Decal = used, .TextureId = m_host.GetTexture(used),
                                     .SourcePos = sourcePos, .SourceSize = If(sourceSize.x = 0 AndAlso sourceSize.y = 0, New Vf2d(1, 1), sourceSize)}
    BindSource(slot)
    Return 0
  End Function

  Private Sub BindSource(slot As Integer)
    m_activeTexture(GL_TEXTURE0 + CUInt(slot))
    glBindTexture(GL_TEXTURE_2D, m_sources(slot).TextureId)
  End Sub

  ''' <summary>Chooses the decal an effect draws into for an output (slot 0 is the first). The decal's pixels on the GPU change; see <see cref="ReadBack"/> for its sprite.</summary>
  ''' <returns>0 when it worked.</returns>
  Public Function SetTargetDecal(decal As Decal, Optional slot As Integer = 0) As Integer
    EnsureReady()
    If decal Is Nothing OrElse slot < 0 OrElse slot >= MaxSlots Then Return -1
    Dim size As New Vf2d(decal.Width, decal.Height)
    m_targets(slot) = New Slot With {.InUse = True, .Decal = decal, .TextureId = m_host.GetTexture(decal), .Size = size,
                                     .InvSize = New Vf2d(1.0F / size.x, 1.0F / size.y)}
    Return 0
  End Function

  ''' <summary>Begins drawing with an effect into the target decals. Everything drawn until <c>End</c> goes through it.</summary>
  ''' <returns>0 when it worked; otherwise the effect is not usable, or no target decal is set, or the card cannot draw into the targets.</returns>
  Public Function Start(effect As Effect) As Integer
    EnsureReady()
    If effect Is Nothing OrElse Not effect.IsOK() OrElse effect.ProgramId = 0 Then Return -1
    If effect.Generation <> m_generation Then Return -4 ' made for an earlier run of the engine
    If effect.TargetSlots < 1 OrElse effect.TargetSlots > MaxSlots Then Return -1
    For i = 0 To effect.TargetSlots - 1
      If Not m_targets(i).InUse Then Return -2
    Next

    m_bindFramebuffer(GL_FRAMEBUFFER, m_framebuffer)
    Dim attachments(MaxSlots - 1) As UInteger
    For i = 0 To MaxSlots - 1
      attachments(i) = GL_COLOR_ATTACHMENT0 + CUInt(i)
      m_framebufferTexture2D(GL_FRAMEBUFFER, attachments(i), GL_TEXTURE_2D, 0, 0)
    Next
    For i = 0 To effect.TargetSlots - 1
      m_framebufferTexture2D(GL_FRAMEBUFFER, attachments(i), GL_TEXTURE_2D, m_targets(i).TextureId, 0)
    Next
    m_drawBuffers(effect.TargetSlots, attachments)
    If m_checkFramebufferStatus(GL_FRAMEBUFFER) <> GL_FRAMEBUFFER_COMPLETE Then
      m_bindFramebuffer(GL_FRAMEBUFFER, 0)
      Return -3
    End If

    m_useProgram(effect.ProgramId)
    For i = 0 To effect.InputSlots - 1
      m_uniform1i(m_getUniformLocation(effect.ProgramId, "tex" & (i + 1)), i)
      If m_sources(i).Decal IsNot Nothing Then BindSource(i)
    Next
    For Each setting In effect.Uniforms
      Dim location = m_getUniformLocation(effect.ProgramId, setting.Key)
      If location < 0 Then Continue For
      Select Case True
        Case TypeOf setting.Value Is Single : m_uniform1f(location, CSng(setting.Value))
        Case TypeOf setting.Value Is Integer : m_uniform1i(location, CInt(setting.Value))
        Case TypeOf setting.Value Is Vf2d
          Dim v = CType(setting.Value, Vf2d)
          m_uniform2f(location, v.x, v.y)
      End Select
    Next

    m_bindVertexArray(m_vertexArray)
    glDisable(GL_BLEND)
    glViewport(0, 0, CInt(m_targets(0).Size.x), CInt(m_targets(0).Size.y))
    m_active = True
    Return 0
  End Function

  ''' <summary>Ends the pass and gives OpenGL back to the engine.</summary>
  Public Function [End]() As Integer
    If Not m_ready Then Return 0
    m_active = False
    m_bindBuffer(GL_ARRAY_BUFFER, 0)
    m_bindVertexArray(0)
    m_useProgram(0)
    m_bindFramebuffer(GL_FRAMEBUFFER, 0)
    m_activeTexture(GL_TEXTURE0)
    m_host.RestoreState()
    Return 0
  End Function

  ''' <summary>Copies the pixels of a decal from the graphics card back into its sprite, so the program can read them. Call it outside a pass.</summary>
  ''' <remarks>Do not call <c>Update</c> on a decal you have drawn into without reading it back first: that sends its sprite to the card again and overwrites the result.</remarks>
  Public Sub ReadBack(decal As Decal)
    EnsureReady()
    Dim id = m_host.GetTexture(decal)
    glBindTexture(GL_TEXTURE_2D, id)
    Dim pixels = GCHandle.Alloc(decal.Sprite.GetData, GCHandleType.Pinned)
    Try
      glGetTexImage(GL_TEXTURE_2D, 0, GL_RGBA, GL_UNSIGNED_BYTE, pixels.AddrOfPinnedObject())
    Finally
      pixels.Free()
    End Try
    m_host.RestoreState()
  End Sub

#End Region

#Region "Freeing"

  ' Only while the context they belong to is alive; after that the graphics card has already freed them
  Private Function ContextIsAlive() As Boolean
    Return m_ready AndAlso Singleton.AtomActive AndAlso Pge IsNot Nothing AndAlso ReferenceEquals(Pge.ActiveRenderer, m_host) AndAlso Environment.CurrentManagedThreadId = m_thread
  End Function

  Friend Sub Release(effect As Effect)
    If effect.ProgramId = 0 AndAlso effect.VertexId = 0 AndAlso effect.PixelId = 0 Then Return
    If effect.Generation = m_generation AndAlso ContextIsAlive() Then
      If effect.ProgramId <> 0 Then m_deleteProgram(effect.ProgramId)
      If effect.VertexId <> 0 Then m_deleteShader(effect.VertexId)
      If effect.PixelId <> 0 Then m_deleteShader(effect.PixelId)
    End If
    effect.ProgramId = 0
    effect.VertexId = 0
    effect.PixelId = 0
  End Sub

  ''' <summary>Frees what the extension made on the graphics card (not the effects, which are freed one by one with <see cref="Effect.Dispose"/>).</summary>
  Public Sub Dispose() Implements IDisposable.Dispose
    If ContextIsAlive() Then
      m_deleteFramebuffers(1, m_framebuffer)
      m_deleteBuffers(1, m_vertexBuffer)
      m_deleteVertexArrays(1, m_vertexArray)
    End If
    m_ready = False
  End Sub

#End Region

#Region "Drawing"

  ''' <summary>Fills the target with a color (transparent by default). Call it between <c>Start</c> and <c>End</c>.</summary>
  Public Sub Clear(Optional p As Pixel = Nothing)
    glClearColor(p.R / 255.0F, p.G / 255.0F, p.B / 255.0F, p.A / 255.0F)
    glClear(GL_COLOR_BUFFER_BIT)
  End Sub

  ' A pixel position in the target as a position in clip space (the original floors it, so a decal sits on whole pixels)
  Private Function ToClip(pos As Vf2d) As Vf2d
    Return New Vf2d(MathF.Floor(pos.x) * m_targets(0).InvSize.x * 2.0F - 1.0F, MathF.Floor(pos.y) * m_targets(0).InvSize.y * 2.0F - 1.0F)
  End Function

  ''' <summary>Draws a decal into the target at a pixel position, through the effect (the overloads with a scale draw it that many times its size).</summary>
  Public Sub DrawDecal(pos As Vf2d, decal As Decal)
    DrawDecal(pos, decal, New Vf2d(1, 1), Presets.White)
  End Sub

  Public Sub DrawDecal(pos As Vf2d, decal As Decal, scale As Vf2d)
    DrawDecal(pos, decal, scale, Presets.White)
  End Sub

  Public Sub DrawDecal(pos As Vf2d, decal As Decal, scale As Vf2d, tint As Pixel)
    Dim tl = ToClip(pos)
    Dim br As New Vf2d(tl.x + 2.0F * decal.Width * m_targets(0).InvSize.x * scale.x, tl.y + 2.0F * decal.Height * m_targets(0).InvSize.y * scale.y)
    SetSourceDecal(decal, 0)
    Quad(tl, br, New Vf2d(0, 0), New Vf2d(1, 1), tint)
  End Sub

  Public Sub DrawPartialDecal(pos As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d)
    DrawPartialDecal(pos, decal, sourcePos, sourceSize, New Vf2d(1, 1), Presets.White)
  End Sub

  Public Sub DrawPartialDecal(pos As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d, scale As Vf2d)
    DrawPartialDecal(pos, decal, sourcePos, sourceSize, scale, Presets.White)
  End Sub

  Public Sub DrawPartialDecal(pos As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d, scale As Vf2d, tint As Pixel)
    Dim tl = ToClip(pos)
    Dim br As New Vf2d(tl.x + 2.0F * sourceSize.x * m_targets(0).InvSize.x * scale.x, tl.y + 2.0F * sourceSize.y * m_targets(0).InvSize.y * scale.y)
    SetSourceDecal(decal, 0)
    Dim uvtl = sourcePos * decal.UVScale
    Quad(tl, br, uvtl, uvtl + sourceSize * decal.UVScale, tint)
  End Sub

  ''' <summary>As above, with the size on the target given outright instead of a scale.</summary>
  Public Sub DrawPartialDecal(pos As Vf2d, size As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d)
    DrawPartialDecal(pos, size, decal, sourcePos, sourceSize, Presets.White)
  End Sub

  Public Sub DrawPartialDecal(pos As Vf2d, size As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d, tint As Pixel)
    Dim tl = ToClip(pos)
    ' The original sizes this one by the source rectangle and ignores size; here size is honored
    Dim br As New Vf2d(tl.x + 2.0F * size.x * m_targets(0).InvSize.x, tl.y + 2.0F * size.y * m_targets(0).InvSize.y)
    SetSourceDecal(decal, 0)
    Dim uvtl = sourcePos * decal.UVScale
    Quad(tl, br, uvtl, uvtl + sourceSize * decal.UVScale, tint)
  End Sub

  ''' <summary>Draws a shape with a picture on it. The points are in clip space (-1 to 1 across the target) and each has a color; the shape is a fan.</summary>
  Public Sub DrawPolygonDecal(decal As Decal, pos As IList(Of Vf2d), uv As IList(Of Vf2d), colours As IList(Of Pixel))
    SetSourceDecal(decal, 0)
    EnsureVertices(pos.Count)
    For i = 0 To pos.Count - 1
      PutVertex(i, pos(i).x, pos(i).y, 1.0F, uv(i), colours(i))
    Next
    Submit(pos.Count, GL_TRIANGLE_FAN)
  End Sub

  ''' <summary>Draws a rectangle of the target (in clip space) with the first source decal's whole picture on it: the advanced interface.</summary>
  Public Function DrawQuad(pos As Vf2d, size As Vf2d) As Integer
    Quad(pos, pos + size, New Vf2d(0, 0), New Vf2d(1, 1), Presets.White)
    Return 0
  End Function

  ' Four corners in the order top left, bottom left, bottom right, top right of the target picture, with the picture's corners to match
  Private Sub Quad(tl As Vf2d, br As Vf2d, uvtl As Vf2d, uvbr As Vf2d, tint As Pixel)
    EnsureVertices(4)
    PutVertex(0, tl.x, tl.y, 1.0F, New Vf2d(uvtl.x, uvtl.y), tint)
    PutVertex(1, tl.x, br.y, 1.0F, New Vf2d(uvtl.x, uvbr.y), tint)
    PutVertex(2, br.x, br.y, 1.0F, New Vf2d(uvbr.x, uvbr.y), tint)
    PutVertex(3, br.x, tl.y, 1.0F, New Vf2d(uvbr.x, uvtl.y), tint)
    Submit(4, GL_TRIANGLE_FAN)
  End Sub

  Private Sub EnsureVertices(count As Integer)
    If count * FloatsPerVertex > m_vertices.Length Then ReDim m_vertices(count * FloatsPerVertex - 1)
  End Sub

  ' Every input of the effect gets the same texture coordinates
  Private Sub PutVertex(index As Integer, x As Single, y As Single, w As Single, uv As Vf2d, c As Pixel)
    Dim o = index * FloatsPerVertex
    m_vertices(o) = x
    m_vertices(o + 1) = y
    m_vertices(o + 2) = w
    m_vertices(o + 3) = BitConverter.UInt32BitsToSingle(c.N)
    For t = 0 To MaxSlots - 1
      m_vertices(o + 4 + t * 2) = uv.x
      m_vertices(o + 5 + t * 2) = uv.y
    Next
  End Sub

  Private Sub Submit(count As Integer, shape As UInteger)
    m_bindBuffer(GL_ARRAY_BUFFER, m_vertexBuffer)
    Dim handle = GCHandle.Alloc(m_vertices, GCHandleType.Pinned)
    Try
      m_bufferData(GL_ARRAY_BUFFER, New IntPtr(count * FloatsPerVertex * 4), handle.AddrOfPinnedObject(), GL_STREAM_DRAW)
    Finally
      handle.Free()
    End Try
    glDrawArrays(shape, 0, count)
  End Sub

#End Region

End Class
