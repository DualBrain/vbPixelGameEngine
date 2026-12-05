Imports System.Runtime.InteropServices

''' <summary>
''' The built-in OpenGL renderer for Windows (WGL, fixed-function). It draws the screen as a texture on a quad
''' into the window of a platform that implements <see cref="IWin32Window"/>, such as <see cref="WindowsPlatform"/>.
''' </summary>
Public Class WglRenderer
  Implements IRenderer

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

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    Win32.glClear(GL_COLOR_BUFFER_BIT)
    Win32.SwapBuffers(m_deviceContext)
    Win32.glClear(GL_COLOR_BUFFER_BIT)
  End Sub

End Class
