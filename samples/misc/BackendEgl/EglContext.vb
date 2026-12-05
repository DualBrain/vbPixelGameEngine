Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

' The window system's half of an OpenGL ES renderer, through EGL: make a context for the platform's window and swap
' buffers. EGL is what a Raspberry Pi, Android and most embedded Linux use; desktop Linux has it through Mesa, and
' Windows can have it through ANGLE (libEGL.dll and libGLESv2.dll placed next to the program).

''' <summary>Makes and owns an OpenGL ES context for a platform's window.</summary>
Friend Interface IGlContext

  ''' <summary>Makes a context for the platform's window and makes it current on this thread.</summary>
  Function Create(platform As IPlatform) As Boolean

  ReadOnly Property IsCreated As Boolean

  Sub SetSwapInterval(interval As Integer)

  Sub SwapBuffers()

  Sub Destroy()

End Interface

''' <summary>OpenGL ES 2 through EGL, for a platform that implements <see cref="IX11Window"/> or <see cref="IWin32Window"/>.</summary>
Friend NotInheritable Class EglContext
  Implements IGlContext

  Private Const EGL_OPENGL_ES_API As UInteger = &H30A0
  Private Const EGL_SURFACE_TYPE As Integer = &H3033
  Private Const EGL_WINDOW_BIT As Integer = 4
  Private Const EGL_RENDERABLE_TYPE As Integer = &H3040
  Private Const EGL_OPENGL_ES2_BIT As Integer = 4
  Private Const EGL_RED_SIZE As Integer = &H3024
  Private Const EGL_GREEN_SIZE As Integer = &H3023
  Private Const EGL_BLUE_SIZE As Integer = &H3022
  Private Const EGL_NATIVE_VISUAL_ID As Integer = &H302E
  Private Const EGL_CONTEXT_CLIENT_VERSION As Integer = &H3098
  Private Const EGL_NONE As Integer = &H3038

  <DllImport("egl")> Private Shared Function eglGetDisplay(nativeDisplay As IntPtr) As IntPtr
  End Function
  <DllImport("egl")> Private Shared Function eglInitialize(display As IntPtr, ByRef major As Integer, ByRef minor As Integer) As UInteger
  End Function
  <DllImport("egl")> Private Shared Function eglTerminate(display As IntPtr) As UInteger
  End Function
  <DllImport("egl")> Private Shared Function eglBindAPI(api As UInteger) As UInteger
  End Function
  <DllImport("egl")> Private Shared Function eglChooseConfig(display As IntPtr, attribs As Integer(), configs As IntPtr(), size As Integer, ByRef count As Integer) As UInteger
  End Function
  <DllImport("egl")> Private Shared Function eglGetConfigAttrib(display As IntPtr, config As IntPtr, attribute As Integer, ByRef value As Integer) As UInteger
  End Function
  <DllImport("egl")> Private Shared Function eglCreateWindowSurface(display As IntPtr, config As IntPtr, window As IntPtr, attribs As IntPtr) As IntPtr
  End Function
  <DllImport("egl")> Private Shared Function eglCreateContext(display As IntPtr, config As IntPtr, share As IntPtr, attribs As Integer()) As IntPtr
  End Function
  <DllImport("egl")> Private Shared Function eglMakeCurrent(display As IntPtr, draw As IntPtr, read As IntPtr, context As IntPtr) As UInteger
  End Function
  <DllImport("egl")> Private Shared Function eglSwapBuffers(display As IntPtr, surface As IntPtr) As UInteger
  End Function
  <DllImport("egl")> Private Shared Function eglSwapInterval(display As IntPtr, interval As Integer) As UInteger
  End Function
  <DllImport("egl")> Private Shared Function eglDestroySurface(display As IntPtr, surface As IntPtr) As UInteger
  End Function
  <DllImport("egl")> Private Shared Function eglDestroyContext(display As IntPtr, context As IntPtr) As UInteger
  End Function

  <DllImport("libX11.so.6")> Private Shared Function XVisualIDFromVisual(visual As IntPtr) As UIntPtr
  End Function
  <DllImport("user32")> Private Shared Function GetDC(hWnd As IntPtr) As IntPtr
  End Function
  <DllImport("user32")> Private Shared Function ReleaseDC(hWnd As IntPtr, hdc As IntPtr) As Integer
  End Function

  Private m_display As IntPtr
  Private m_surface As IntPtr
  Private m_context As IntPtr
  Private m_window As IntPtr
  Private m_deviceContext As IntPtr

  Public ReadOnly Property IsCreated As Boolean Implements IGlContext.IsCreated
    Get
      Return m_context <> IntPtr.Zero
    End Get
  End Property

  Public Function Create(platform As IPlatform) As Boolean Implements IGlContext.Create

    ' EGL wants the platform's native display and window; X11 also says which visual the window has
    Dim nativeDisplay As IntPtr
    Dim nativeWindow As IntPtr
    Dim wantedVisual = -1
    Dim x11Window = TryCast(platform, IX11Window)
    Dim win32Window = TryCast(platform, IWin32Window)
    If x11Window IsNot Nothing Then
      nativeDisplay = x11Window.Display
      nativeWindow = x11Window.Window
      wantedVisual = CInt(XVisualIDFromVisual(x11Window.Visual))
    ElseIf win32Window IsNot Nothing AndAlso win32Window.WindowHandle <> IntPtr.Zero Then
      m_window = win32Window.WindowHandle
      m_deviceContext = GetDC(m_window)
      nativeDisplay = m_deviceContext
      nativeWindow = m_window
    Else
      Return False
    End If

    m_display = eglGetDisplay(nativeDisplay)
    Dim major, minor As Integer
    If m_display = IntPtr.Zero OrElse eglInitialize(m_display, major, minor) = 0 Then
      Console.WriteLine("EGL could not be initialized.")
      Return False
    End If
    If eglBindAPI(EGL_OPENGL_ES_API) = 0 Then Return False

    Dim attribs = {EGL_SURFACE_TYPE, EGL_WINDOW_BIT, EGL_RENDERABLE_TYPE, EGL_OPENGL_ES2_BIT,
                   EGL_RED_SIZE, 8, EGL_GREEN_SIZE, 8, EGL_BLUE_SIZE, 8, EGL_NONE}
    Dim configs(63) As IntPtr
    Dim count As Integer
    If eglChooseConfig(m_display, attribs, configs, configs.Length, count) = 0 OrElse count < 1 Then
      Console.WriteLine("EGL has no OpenGL ES 2 configuration.")
      Return False
    End If

    ' On X11 the configuration has to match the visual the window was made with
    Dim config = IntPtr.Zero
    For i = 0 To count - 1
      If wantedVisual < 0 Then config = configs(i) : Exit For
      Dim visualId As Integer
      If eglGetConfigAttrib(m_display, configs(i), EGL_NATIVE_VISUAL_ID, visualId) <> 0 AndAlso visualId = wantedVisual Then
        config = configs(i)
        Exit For
      End If
    Next
    If config = IntPtr.Zero Then
      Console.WriteLine("No EGL configuration matches the window's visual.")
      Return False
    End If

    m_surface = eglCreateWindowSurface(m_display, config, nativeWindow, IntPtr.Zero)
    If m_surface = IntPtr.Zero Then
      Console.WriteLine("EGL could not make a surface for the window.")
      Return False
    End If
    m_context = eglCreateContext(m_display, config, IntPtr.Zero, {EGL_CONTEXT_CLIENT_VERSION, 2, EGL_NONE})
    If m_context = IntPtr.Zero Then
      Console.WriteLine("OpenGL ES 2 is not available.")
      Return False
    End If
    Return eglMakeCurrent(m_display, m_surface, m_surface, m_context) <> 0

  End Function

  Public Sub SetSwapInterval(interval As Integer) Implements IGlContext.SetSwapInterval
    eglSwapInterval(m_display, interval)
  End Sub

  Public Sub SwapBuffers() Implements IGlContext.SwapBuffers
    eglSwapBuffers(m_display, m_surface)
  End Sub

  Public Sub Destroy() Implements IGlContext.Destroy
    eglMakeCurrent(m_display, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero)
    eglDestroyContext(m_display, m_context)
    eglDestroySurface(m_display, m_surface)
    eglTerminate(m_display)
    m_context = IntPtr.Zero
    If m_deviceContext <> IntPtr.Zero Then ReleaseDC(m_window, m_deviceContext)
  End Sub

End Class
