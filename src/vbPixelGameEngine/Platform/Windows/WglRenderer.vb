Imports System.Runtime.InteropServices

''' <summary>
''' The built-in OpenGL renderer for Windows (WGL, fixed-function). It draws the screen as a texture on a quad
''' into the window of a platform that implements <see cref="IWin32Window"/>, such as <see cref="WindowsPlatform"/>.
''' It also draws layers and decals on the GPU (<see cref="IDecalRenderer"/>), at the window's resolution.
''' </summary>
Public Class WglRenderer
  Implements IRenderer, IDecalRenderer, IColorClearRenderer, IHardware3DRenderer, IManualRenderer

  Private Delegate Function wglSwapInterval_t(interval As Integer) As Integer

  Private m_deviceContext As IntPtr
  Private m_renderContext As IntPtr
  Private m_texture As UInteger
  Private m_textureWidth As Integer
  Private m_textureHeight As Integer

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice

    Dim window = TryCast(platform, IWin32Window)
    If window Is Nothing OrElse window.WindowHandle = IntPtr.Zero Then Return False

    ' Create Device Context
    m_deviceContext = Win32.GetDC(window.WindowHandle)
    Dim pfd As New Win32.PIXELFORMATDESCRIPTOR With {.nSize = CUShort(Marshal.SizeOf(GetType(Win32.PIXELFORMATDESCRIPTOR))),
                                                     .nVersion = 1,
                                                     .dwFlags = PFD_DRAW_TO_WINDOW Or PFD_SUPPORT_OPENGL Or PFD_DOUBLEBUFFER,
                                                     .iPixelType = PFD_TYPE_RGBA,
                                                     .cColorBits = 32,
                                                     .cDepthBits = 24,
                                                     .cStencilBits = 8,
                                                     .iLayerType = PFD_MAIN_PLANE}

    Dim pf = Win32.ChoosePixelFormat(m_deviceContext, pfd) : If pf = 0 Then Return False
    Dim unused = Win32.SetPixelFormat(m_deviceContext, pf, pfd)

    m_renderContext = Win32.wglCreateContext(m_deviceContext) : If m_renderContext = IntPtr.Zero Then Return False
    Dim unused2 = Win32.wglMakeCurrent(m_deviceContext, m_renderContext)

    ' Remove Frame cap
    Dim swapInterval = Win32.wglGetProcAddress("wglSwapIntervalEXT")
    If swapInterval <> IntPtr.Zero AndAlso Not vsync Then
      Dim wglSwapInterval = CType(Marshal.GetDelegateForFunctionPointer(swapInterval, GetType(wglSwapInterval_t)), wglSwapInterval_t)
      wglSwapInterval(0)
    End If

    ' Create Screen Texture - disable filtering
    Win32.glEnable(GL_TEXTURE_2D)
    Win32.glGenTextures(1, m_texture)
    Win32.glBindTexture(GL_TEXTURE_2D, m_texture)
    Win32.glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_NEAREST)
    Win32.glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_NEAREST)
    Win32.glTexEnvf(GL_TEXTURE_ENV, GL_TEXTURE_ENV_MODE, GL_DECAL)
    Win32.glTexImage2D(GL_TEXTURE_2D, 0, GL_RGBA, screenWidth, screenHeight, 0, GL_RGBA, GL_UNSIGNED_BYTE, IntPtr.Zero)
    m_textureWidth = screenWidth
    m_textureHeight = screenHeight

    Return True

  End Function

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
    If m_renderContext <> IntPtr.Zero Then
      Win32.wglDeleteContext(m_renderContext)
      m_renderContext = IntPtr.Zero
    End If
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame

    Win32.glViewport(view.ViewX, view.ViewY, view.ViewWidth, view.ViewHeight)

    Dim pixels = GCHandle.Alloc(frame.GetData, GCHandleType.Pinned)
    Try
      If frame.Width <> m_textureWidth OrElse frame.Height <> m_textureHeight Then
        ' The screen size changed: replace the texture's storage
        Win32.glTexImage2D(GL_TEXTURE_2D, 0, GL_RGBA, frame.Width, frame.Height, 0, GL_RGBA, GL_UNSIGNED_BYTE, pixels.AddrOfPinnedObject())
        m_textureWidth = frame.Width
        m_textureHeight = frame.Height
      Else
        Win32.glTexSubImage2D(GL_TEXTURE_2D, 0, 0, 0, frame.Width, frame.Height, GL_RGBA, GL_UNSIGNED_BYTE, pixels.AddrOfPinnedObject())
      End If
    Finally
      pixels.Free()
    End Try

    ' Display texture on screen
    Win32.glBegin(GL_QUADS)
    Win32.glTexCoord2f(0.0, 1.0) : Win32.glVertex3f(-1.0F + view.SubPixelOffsetX, -1.0F + view.SubPixelOffsetY, 0.0F)
    Win32.glTexCoord2f(0.0, 0.0) : Win32.glVertex3f(-1.0F + view.SubPixelOffsetX, 1.0F + view.SubPixelOffsetY, 0.0F)
    Win32.glTexCoord2f(1.0, 0.0) : Win32.glVertex3f(1.0F + view.SubPixelOffsetX, 1.0F + view.SubPixelOffsetY, 0.0F)
    Win32.glTexCoord2f(1.0, 1.0) : Win32.glVertex3f(1.0F + view.SubPixelOffsetX, -1.0F + view.SubPixelOffsetY, 0.0F)
    Win32.glEnd()

    ' Present Graphics to screen
    Win32.SwapBuffers(m_deviceContext)

  End Sub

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

  Private ReadOnly m_dead As New System.Collections.Concurrent.ConcurrentQueue(Of UInteger)
  Private m_blendMode As Integer = -1

  Private Sub DeleteDeadTextures()
    Dim id As UInteger
    While m_dead.TryDequeue(id)
      Win32.glDeleteTextures(1, id)
    End While
  End Sub

  ' Makes the picture's texture current, creating it, or sending the pixels again, when needed
  Private Function BindTexture(existing As Object, sprite As Sprite, version As Integer, filter As Boolean, clamp As Boolean, refresh As Boolean) As GlTexture
    Dim t = TryCast(existing, GlTexture)
    Dim created = False
    If t Is Nothing OrElse t.Dead IsNot m_dead Then
      t = New GlTexture(m_dead)
      Win32.glGenTextures(1, t.Id)
      created = True
    End If
    Win32.glBindTexture(GL_TEXTURE_2D, t.Id)

    If created Then
      Dim mag = If(filter, GL_LINEAR, GL_NEAREST)
      Win32.glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, CInt(mag))
      Win32.glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, CInt(mag))
      Dim wrap = If(clamp, GL_CLAMP_TO_EDGE, GL_REPEAT)
      Win32.glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_S, CInt(wrap))
      Win32.glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_T, CInt(wrap))
    End If

    If created OrElse refresh OrElse t.Version <> version OrElse t.Source IsNot sprite Then
      Dim pixels = GCHandle.Alloc(sprite.GetData, GCHandleType.Pinned)
      Try
        If created OrElse t.Source IsNot sprite OrElse t.Width <> sprite.Width OrElse t.Height <> sprite.Height Then
          Win32.glTexImage2D(GL_TEXTURE_2D, 0, GL_RGBA, sprite.Width, sprite.Height, 0, GL_RGBA, GL_UNSIGNED_BYTE, pixels.AddrOfPinnedObject())
        Else
          Win32.glTexSubImage2D(GL_TEXTURE_2D, 0, 0, 0, sprite.Width, sprite.Height, GL_RGBA, GL_UNSIGNED_BYTE, pixels.AddrOfPinnedObject())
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

  ' The blend functions of the decal modes (the same as olcPixelGameEngine's, and as DecalRasterizer.Blend works out)
  Private Sub SetBlend(mode As DecalMode)
    If CInt(mode) = m_blendMode Then Return
    m_blendMode = CInt(mode)
    Select Case mode
      Case DecalMode.Additive : Win32.glBlendFunc(GL_SRC_ALPHA, GL_ONE)
      Case DecalMode.Multiplicative : Win32.glBlendFunc(GL_DST_COLOR, GL_ONE_MINUS_SRC_ALPHA)
      Case DecalMode.Stencil : Win32.glBlendFunc(GL_ZERO, GL_SRC_ALPHA)
      Case DecalMode.Illuminate : Win32.glBlendFunc(GL_ONE_MINUS_SRC_ALPHA, GL_SRC_ALPHA)
      Case Else : Win32.glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA)
    End Select
  End Sub

  Public Sub DisplayLayers(layers As IReadOnlyList(Of LayerDesc), view As RenderView) Implements IDecalRenderer.DisplayLayers

    BeginManualFrame(view)
    Win32.glClearColor(0.0F, 0.0F, 0.0F, 1.0F)
    Win32.glClear(GL_COLOR_BUFFER_BIT Or GL_DEPTH_BUFFER_BIT)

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
    Win32.glViewport(view.ViewX, view.ViewY, view.ViewWidth, view.ViewHeight)
    Win32.glEnable(GL_BLEND)
    Win32.glEnable(GL_TEXTURE_2D)
    Win32.glTexEnvf(GL_TEXTURE_ENV, GL_TEXTURE_ENV_MODE, GL_MODULATE)
    m_blendMode = -1
  End Sub

  ' OpenGL counts rows from the bottom of the window, the engine from the top
  Public Sub SetViewport(x As Integer, y As Integer, width As Integer, height As Integer, clear As Boolean) Implements IManualRenderer.SetViewport
    Win32.glViewport(x, m_manualView.WindowHeight - (y + height), width, height)
    If clear Then
      Win32.glClearColor(0.0F, 0.0F, 0.0F, 1.0F)
      Win32.glClear(GL_COLOR_BUFFER_BIT Or GL_DEPTH_BUFFER_BIT)
    End If
  End Sub

  Public Sub DrawLayer(layer As LayerDesc, refresh As Boolean) Implements IManualRenderer.DrawLayer
    If layer.Hook IsNot Nothing Then
      layer.Hook()
      m_blendMode = -1
      Return
    End If

    ' The layer's picture, over the whole viewport
    Dim view = m_manualView
    Dim sprite = layer.DrawTarget.Sprite()
    Dim tex = BindTexture(layer.RendererData, sprite, 0, False, True, refresh)
    layer.RendererData = tex
    Win32.glEnable(GL_TEXTURE_2D)
    SetBlend(DecalMode.Normal)
    Dim tint = layer.Tint
    Win32.glColor4ub(tint.R, tint.G, tint.B, tint.A)
    Dim u0 = layer.Offset.x, v0 = layer.Offset.y, u1 = layer.Scale.x + layer.Offset.x, v1 = layer.Scale.y + layer.Offset.y
    Win32.glBegin(GL_QUADS)
    Win32.glTexCoord2f(u0, v1) : Win32.glVertex3f(-1.0F + view.SubPixelOffsetX, -1.0F + view.SubPixelOffsetY, 0.0F)
    Win32.glTexCoord2f(u0, v0) : Win32.glVertex3f(-1.0F + view.SubPixelOffsetX, 1.0F + view.SubPixelOffsetY, 0.0F)
    Win32.glTexCoord2f(u1, v0) : Win32.glVertex3f(1.0F + view.SubPixelOffsetX, 1.0F + view.SubPixelOffsetY, 0.0F)
    Win32.glTexCoord2f(u1, v1) : Win32.glVertex3f(1.0F + view.SubPixelOffsetX, -1.0F + view.SubPixelOffsetY, 0.0F)
    Win32.glEnd()
  End Sub

  Public Sub DrawTasks(tasks As IReadOnlyList(Of GPUTask)) Implements IManualRenderer.DrawTasks
    For Each task In tasks
      DrawTask(task)
    Next
  End Sub

  Public Sub EndManualFrame() Implements IManualRenderer.EndManualFrame
    Win32.glColor4ub(255, 255, 255, 255)
    Win32.SwapBuffers(m_deviceContext)
  End Sub

#End Region

  Private Sub DrawTask(task As GPUTask)
    If task.Vertices.Count = 0 Then Return
    SetBlend(task.Mode)

    If task.Decal Is Nothing Then
      Win32.glDisable(GL_TEXTURE_2D)
    Else
      Dim d = task.Decal
      d.RendererData = BindTexture(d.RendererData, d.Sprite, d.Version, d.Filter, d.Clamp, False)
      Win32.glEnable(GL_TEXTURE_2D)
    End If

    Dim wire = task.Mode = DecalMode.Wireframe
    Dim shape As UInteger
    If wire Then
      Select Case task.Layout
        Case DecalStructure.Fan : shape = GL_LINE_LOOP
        Case DecalStructure.Line : shape = GL_LINES
        Case DecalStructure.Strip : shape = GL_TRIANGLE_STRIP
        Case Else : shape = GL_TRIANGLES
      End Select
      If shape = GL_TRIANGLE_STRIP OrElse shape = GL_TRIANGLES Then Win32.glPolygonMode(GL_FRONT_AND_BACK, GL_LINE)
    Else
      Select Case task.Layout
        Case DecalStructure.Line : shape = GL_LINE_STRIP
        Case DecalStructure.Strip : shape = GL_TRIANGLE_STRIP
        Case DecalStructure.List : shape = GL_TRIANGLES
        Case Else : shape = GL_TRIANGLE_FAN
      End Select
    End If

    Dim tint = task.Tint
    Dim tinted = tint.N <> New Pixel(255, 255, 255, 255).N
    If task.Is3D Then Begin3D(task)
    Win32.glBegin(shape)
    For Each v In task.Vertices
      Dim c = If(tinted, v.Color * tint, v.Color)
      Win32.glColor4ub(c.R, c.G, c.B, c.A)
      Win32.glTexCoord4f(v.U, v.V, 0.0F, v.W)
      Win32.glVertex3f(v.X, v.Y, v.Z)
    Next
    Win32.glEnd()
    If task.Is3D Then End3D()

    If wire Then Win32.glPolygonMode(GL_FRONT_AND_BACK, GL_FILL)
  End Sub

  ' A 3D task: the matrices (column by column, as GL takes them), the depth test and which faces to leave out
  Private Sub Begin3D(task As GPUTask)
    Win32.glMatrixMode(GL_PROJECTION)
    If task.Projection IsNot Nothing Then Win32.glLoadMatrixf(task.Projection)
    Win32.glMatrixMode(GL_MODELVIEW)
    Win32.glLoadMatrixf(task.ModelView)
    If task.Cull <> CullMode.None Then
      ' Front faces run counterclockwise: CW keeps the clockwise ones, so it leaves out the front
      Win32.glCullFace(If(task.Cull = CullMode.CW, GL_FRONT, GL_BACK))
      Win32.glEnable(GL_CULL_FACE)
    End If
    If task.Depth Then Win32.glEnable(GL_DEPTH_TEST)
  End Sub

  Private Sub End3D()
    Win32.glDisable(GL_DEPTH_TEST)
    Win32.glDisable(GL_CULL_FACE)
    Win32.glMatrixMode(GL_PROJECTION)
    Win32.glLoadIdentity()
    Win32.glMatrixMode(GL_MODELVIEW)
    Win32.glLoadIdentity()
  End Sub

#End Region

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    Win32.glClear(GL_COLOR_BUFFER_BIT)
    Win32.SwapBuffers(m_deviceContext)
    Win32.glClear(GL_COLOR_BUFFER_BIT)
  End Sub

  Public Sub ClearBuffer(color As Pixel, depth As Boolean) Implements IColorClearRenderer.ClearBuffer
    Win32.glClearColor(color.R / 255.0F, color.G / 255.0F, color.B / 255.0F, color.A / 255.0F)
    Win32.glClear(If(depth, GL_COLOR_BUFFER_BIT Or GL_DEPTH_BUFFER_BIT, GL_COLOR_BUFFER_BIT))
    Win32.glClearColor(0.0F, 0.0F, 0.0F, 1.0F)
  End Sub

End Class
