Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

' An OpenGL renderer for the library's X11 platform, the same pairing olcPixelGameEngine uses on Linux
' (X11 window, fixed-function OpenGL through GLX). It is written outside the library: it asks the platform
' for its window through IX11Window and brings its own declarations for libGL and libX11.
' libGL is already on any Linux desktop that does 3D, so nothing extra has to ship with a game.

''' <summary>Draws the screen as a texture on a quad into an X11 window, using OpenGL through GLX.</summary>
Friend NotInheritable Class GlxRenderer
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
  Private Const GL_TRUE As Integer = 1
  Private Const VisualIDMask As Integer = 1

  <DllImport("libX11.so.6")> Private Shared Function XVisualIDFromVisual(visual As IntPtr) As UIntPtr
  End Function
  <DllImport("libX11.so.6")> Private Shared Function XGetVisualInfo(display As IntPtr, mask As IntPtr, template As IntPtr, ByRef count As Integer) As IntPtr
  End Function
  <DllImport("libX11.so.6")> Private Shared Function XFree(data As IntPtr) As Integer
  End Function

  <DllImport("libGL.so.1")> Private Shared Function glXCreateContext(display As IntPtr, visualInfo As IntPtr, shareList As IntPtr, direct As Integer) As IntPtr
  End Function
  <DllImport("libGL.so.1")> Private Shared Function glXMakeCurrent(display As IntPtr, drawable As IntPtr, context As IntPtr) As Integer
  End Function
  <DllImport("libGL.so.1")> Private Shared Sub glXSwapBuffers(display As IntPtr, drawable As IntPtr)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glXDestroyContext(display As IntPtr, context As IntPtr)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Function glXGetProcAddress(<MarshalAs(UnmanagedType.LPStr)> name As String) As IntPtr
  End Function

  <DllImport("libGL.so.1")> Private Shared Sub glViewport(x As Integer, y As Integer, width As Integer, height As Integer)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glEnable(cap As UInteger)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glGenTextures(n As Integer, ByRef textures As UInteger)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glBindTexture(target As UInteger, texture As UInteger)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glTexParameteri(target As UInteger, name As UInteger, value As Integer)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glTexEnvf(target As UInteger, name As UInteger, value As Single)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glTexImage2D(target As UInteger, level As Integer, internalFormat As Integer, width As Integer, height As Integer, border As Integer, format As UInteger, type As UInteger, data As IntPtr)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glTexSubImage2D(target As UInteger, level As Integer, x As Integer, y As Integer, width As Integer, height As Integer, format As UInteger, type As UInteger, data As IntPtr)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glBegin(mode As UInteger)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glEnd()
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glTexCoord2f(s As Single, t As Single)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glVertex3f(x As Single, y As Single, z As Single)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glClear(mask As UInteger)
  End Sub

  Private Delegate Function SwapInterval(display As IntPtr, drawable As IntPtr, interval As Integer) As Integer

  Private m_display As IntPtr
  Private m_window As IntPtr
  Private m_context As IntPtr
  Private m_texture As UInteger
  Private m_textureWidth As Integer
  Private m_textureHeight As Integer

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice

    Dim x11Window = TryCast(platform, IX11Window)
    If x11Window Is Nothing Then Return False
    m_display = x11Window.Display
    m_window = x11Window.Window

    ' GLX wants the description of the visual the window was created with
    Dim template = Marshal.AllocHGlobal(64)
    Dim visualInfo As IntPtr
    Try
      For i = 0 To 63 Step 8 : Marshal.WriteInt64(template, i, 0) : Next
      Marshal.WriteInt64(template, 8, CLng(XVisualIDFromVisual(x11Window.Visual)))
      Dim count As Integer
      visualInfo = XGetVisualInfo(m_display, New IntPtr(VisualIDMask), template, count)
      If visualInfo = IntPtr.Zero OrElse count < 1 Then
        Console.WriteLine("The window's visual could not be described to GLX.")
        Return False
      End If
    Finally
      Marshal.FreeHGlobal(template)
    End Try

    Try
      m_context = glXCreateContext(m_display, visualInfo, IntPtr.Zero, GL_TRUE)
    Finally
      XFree(visualInfo)
    End Try
    If m_context = IntPtr.Zero Then
      Console.WriteLine("OpenGL is not available for the window's visual.")
      Return False
    End If
    If glXMakeCurrent(m_display, m_window, m_context) = 0 Then Return False

    ' Remove the frame cap unless vsync was asked for
    Dim swap = glXGetProcAddress("glXSwapIntervalEXT")
    If swap <> IntPtr.Zero AndAlso Not vsync Then
      Marshal.GetDelegateForFunctionPointer(Of SwapInterval)(swap)(m_display, m_window, 0)
    End If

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
    If m_context <> IntPtr.Zero Then
      glXMakeCurrent(m_display, IntPtr.Zero, IntPtr.Zero)
      glXDestroyContext(m_display, m_context)
      m_context = IntPtr.Zero
    End If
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

    glXSwapBuffers(m_display, m_window)

  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    glClear(GL_COLOR_BUFFER_BIT)
    glXSwapBuffers(m_display, m_window)
    glClear(GL_COLOR_BUFFER_BIT)
  End Sub

End Class
