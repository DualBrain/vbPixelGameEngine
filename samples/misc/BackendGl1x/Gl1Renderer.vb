Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

' A fixed-function OpenGL (1.x) renderer, the first renderer olcPixelGameEngine ships, written once for every
' platform: the frame becomes a texture drawn on one quad. Everything that depends on the window system (making
' the context, swapping buffers) sits behind IGlContext, with one implementation for Windows (WGL) and one for
' X11 (GLX). It lives outside the library: the window comes from the platform through IWin32Window or IX11Window.

''' <summary>Draws the screen as a texture on a quad into the platform's window, using fixed-function OpenGL.</summary>
Friend NotInheritable Class Gl1Renderer
  Implements IRenderer

  Private Const GL_TEXTURE_2D As UInteger = &HDE1
  Private Const GL_TEXTURE_MAG_FILTER As UInteger = &H2800
  Private Const GL_TEXTURE_MIN_FILTER As UInteger = &H2801
  Private Const GL_NEAREST As Integer = &H2600
  Private Const GL_TEXTURE_ENV As UInteger = &H2300
  Private Const GL_TEXTURE_ENV_MODE As UInteger = &H2200
  Private Const GL_DECAL As Single = &H2101
  Private Const GL_RGBA As UInteger = &H1908
  Private Const GL_UNSIGNED_BYTE As UInteger = &H1401
  Private Const GL_QUADS As UInteger = &H7
  Private Const GL_COLOR_BUFFER_BIT As UInteger = &H4000

  ' OpenGL 1.x is exported by the OpenGL library itself ("gl" is resolved to the right one below)
  <DllImport("gl")> Private Shared Sub glViewport(x As Integer, y As Integer, width As Integer, height As Integer)
  End Sub
  <DllImport("gl")> Private Shared Sub glEnable(cap As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glGenTextures(n As Integer, ByRef textures As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glDeleteTextures(n As Integer, ByRef textures As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glBindTexture(target As UInteger, texture As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glTexParameteri(target As UInteger, name As UInteger, value As Integer)
  End Sub
  <DllImport("gl")> Private Shared Sub glTexEnvf(target As UInteger, name As UInteger, value As Single)
  End Sub
  <DllImport("gl")> Private Shared Sub glTexImage2D(target As UInteger, level As Integer, internalFormat As Integer, width As Integer, height As Integer, border As Integer, format As UInteger, type As UInteger, data As IntPtr)
  End Sub
  <DllImport("gl")> Private Shared Sub glTexSubImage2D(target As UInteger, level As Integer, x As Integer, y As Integer, width As Integer, height As Integer, format As UInteger, type As UInteger, data As IntPtr)
  End Sub
  <DllImport("gl")> Private Shared Sub glBegin(mode As UInteger)
  End Sub
  <DllImport("gl")> Private Shared Sub glEnd()
  End Sub
  <DllImport("gl")> Private Shared Sub glTexCoord2f(s As Single, t As Single)
  End Sub
  <DllImport("gl")> Private Shared Sub glVertex3f(x As Single, y As Single, z As Single)
  End Sub
  <DllImport("gl")> Private Shared Sub glClear(mask As UInteger)
  End Sub

  Private ReadOnly m_context As IGlContext
  Private m_texture As UInteger
  Private m_textureWidth As Integer
  Private m_textureHeight As Integer

  Shared Sub New()
    ' One declaration serves every system: "gl" means opengl32 on Windows and libGL on Linux
    NativeLibrary.SetDllImportResolver(GetType(Gl1Renderer).Assembly,
      Function(name, assembly, path) As IntPtr
        If name <> "gl" Then Return IntPtr.Zero
        Return NativeLibrary.Load(If(OperatingSystem.IsWindows(), "opengl32", "libGL.so.1"))
      End Function)
  End Sub

  ''' <param name="context">The window system's part: <see cref="WglContext"/> or <see cref="GlxContext"/>.</param>
  Public Sub New(context As IGlContext)
    m_context = context
  End Sub

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice

    If Not m_context.Create(platform) Then Return False

    ' Remove the frame cap unless vsync was asked for
    If Not vsync Then m_context.SetSwapInterval(0)

    ' Create Screen Texture - disable filtering
    glEnable(GL_TEXTURE_2D)
    glGenTextures(1, m_texture)
    glBindTexture(GL_TEXTURE_2D, m_texture)
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_NEAREST)
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_NEAREST)
    glTexEnvf(GL_TEXTURE_ENV, GL_TEXTURE_ENV_MODE, GL_DECAL)
    glTexImage2D(GL_TEXTURE_2D, 0, CInt(GL_RGBA), screenWidth, screenHeight, 0, GL_RGBA, GL_UNSIGNED_BYTE, IntPtr.Zero)
    m_textureWidth = screenWidth
    m_textureHeight = screenHeight

    Return True

  End Function

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
    If Not m_context.IsCreated Then Return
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

    ' Display texture on screen
    glBegin(GL_QUADS)
    glTexCoord2f(0.0F, 1.0F) : glVertex3f(-1.0F + view.SubPixelOffsetX, -1.0F + view.SubPixelOffsetY, 0.0F)
    glTexCoord2f(0.0F, 0.0F) : glVertex3f(-1.0F + view.SubPixelOffsetX, 1.0F + view.SubPixelOffsetY, 0.0F)
    glTexCoord2f(1.0F, 0.0F) : glVertex3f(1.0F + view.SubPixelOffsetX, 1.0F + view.SubPixelOffsetY, 0.0F)
    glTexCoord2f(1.0F, 1.0F) : glVertex3f(1.0F + view.SubPixelOffsetX, -1.0F + view.SubPixelOffsetY, 0.0F)
    glEnd()

    m_context.SwapBuffers()

  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    glClear(GL_COLOR_BUFFER_BIT)
    m_context.SwapBuffers()
    glClear(GL_COLOR_BUFFER_BIT)
  End Sub

End Class
