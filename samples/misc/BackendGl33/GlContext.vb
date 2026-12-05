Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

' The window system's half of an OpenGL renderer: make a context for the platform's window, look up
' functions, swap buffers. WGL serves Windows and GLX serves X11; a context for another system
' (EGL on a Raspberry Pi, say) would be one more class like these.

''' <summary>Makes and owns an OpenGL 3.3 core context for a platform's window.</summary>
Friend Interface IGlContext

  ''' <summary>Makes a core profile 3.3 context for the platform's window and makes it current on this thread.</summary>
  Function Create(platform As IPlatform) As Boolean

  ReadOnly Property IsCreated As Boolean

  Function GetProcAddress(name As String) As IntPtr

  Sub SetSwapInterval(interval As Integer)

  Sub SwapBuffers()

  Sub Destroy()

End Interface

''' <summary>OpenGL through WGL, for a platform that implements <see cref="IWin32Window"/>.</summary>
Friend NotInheritable Class WglContext
  Implements IGlContext

  Private Const WGL_CONTEXT_MAJOR_VERSION_ARB As Integer = &H2091
  Private Const WGL_CONTEXT_MINOR_VERSION_ARB As Integer = &H2092
  Private Const WGL_CONTEXT_PROFILE_MASK_ARB As Integer = &H9126
  Private Const WGL_CONTEXT_CORE_PROFILE_BIT_ARB As Integer = 1

  Private Const PFD_DOUBLEBUFFER As UInteger = 1
  Private Const PFD_DRAW_TO_WINDOW As UInteger = 4
  Private Const PFD_SUPPORT_OPENGL As UInteger = &H20

  <StructLayout(LayoutKind.Sequential)>
  Private Structure PIXELFORMATDESCRIPTOR
    Public nSize As UShort
    Public nVersion As UShort
    Public dwFlags As UInteger
    Public iPixelType As Byte
    Public cColorBits As Byte
    Public cRedBits As Byte
    Public cRedShift As Byte
    Public cGreenBits As Byte
    Public cGreenShift As Byte
    Public cBlueBits As Byte
    Public cBlueShift As Byte
    Public cAlphaBits As Byte
    Public cAlphaShift As Byte
    Public cAccumBits As Byte
    Public cAccumRedBits As Byte
    Public cAccumGreenBits As Byte
    Public cAccumBlueBits As Byte
    Public cAccumAlphaBits As Byte
    Public cDepthBits As Byte
    Public cStencilBits As Byte
    Public cAuxBuffers As Byte
    Public iLayerType As Byte
    Public bReserved As Byte
    Public dwLayerMask As UInteger
    Public dwVisibleMask As UInteger
    Public dwDamageMask As UInteger
  End Structure

  <DllImport("user32")> Private Shared Function GetDC(hWnd As IntPtr) As IntPtr
  End Function
  <DllImport("user32")> Private Shared Function ReleaseDC(hWnd As IntPtr, hdc As IntPtr) As Integer
  End Function
  <DllImport("gdi32")> Private Shared Function ChoosePixelFormat(hdc As IntPtr, ByRef pfd As PIXELFORMATDESCRIPTOR) As Integer
  End Function
  <DllImport("gdi32")> Private Shared Function SetPixelFormat(hdc As IntPtr, format As Integer, ByRef pfd As PIXELFORMATDESCRIPTOR) As Integer
  End Function
  <DllImport("gdi32", EntryPoint:="SwapBuffers")> Private Shared Function GdiSwapBuffers(hdc As IntPtr) As Integer
  End Function
  <DllImport("opengl32")> Private Shared Function wglCreateContext(hdc As IntPtr) As IntPtr
  End Function
  <DllImport("opengl32")> Private Shared Function wglMakeCurrent(hdc As IntPtr, context As IntPtr) As Integer
  End Function
  <DllImport("opengl32")> Private Shared Function wglDeleteContext(context As IntPtr) As Integer
  End Function
  <DllImport("opengl32")> Private Shared Function wglGetProcAddress(<MarshalAs(UnmanagedType.LPStr)> name As String) As IntPtr
  End Function

  Private Delegate Function CreateContextAttribs(hdc As IntPtr, share As IntPtr, attribs As Integer()) As IntPtr
  Private Delegate Function SwapInterval(interval As Integer) As Integer

  Private m_window As IntPtr
  Private m_deviceContext As IntPtr
  Private m_context As IntPtr

  Public ReadOnly Property IsCreated As Boolean Implements IGlContext.IsCreated
    Get
      Return m_context <> IntPtr.Zero
    End Get
  End Property

  Public Function Create(platform As IPlatform) As Boolean Implements IGlContext.Create

    Dim window = TryCast(platform, IWin32Window)
    If window Is Nothing OrElse window.WindowHandle = IntPtr.Zero Then Return False
    m_window = window.WindowHandle
    m_deviceContext = GetDC(m_window)

    Dim pfd As New PIXELFORMATDESCRIPTOR With {.nSize = CUShort(Marshal.SizeOf(GetType(PIXELFORMATDESCRIPTOR))),
                                               .nVersion = 1,
                                               .dwFlags = PFD_DRAW_TO_WINDOW Or PFD_SUPPORT_OPENGL Or PFD_DOUBLEBUFFER,
                                               .iPixelType = 0,
                                               .cColorBits = 32,
                                               .cDepthBits = 24,
                                               .cStencilBits = 8}
    Dim pf = ChoosePixelFormat(m_deviceContext, pfd) : If pf = 0 Then Return False
    If SetPixelFormat(m_deviceContext, pf, pfd) = 0 Then Return False

    ' A core profile context is made through an extension, which can only be reached with a context current:
    ' make a plain one first, ask it for the real one, then throw it away
    Dim legacy = wglCreateContext(m_deviceContext) : If legacy = IntPtr.Zero Then Return False
    wglMakeCurrent(m_deviceContext, legacy)
    Try
      Dim address = wglGetProcAddress("wglCreateContextAttribsARB")
      If address = IntPtr.Zero Then
        Console.WriteLine("This OpenGL driver cannot make a core profile context.")
      Else
        Dim makeContext = Marshal.GetDelegateForFunctionPointer(Of CreateContextAttribs)(address)
        m_context = makeContext(m_deviceContext, IntPtr.Zero,
          {WGL_CONTEXT_MAJOR_VERSION_ARB, 3, WGL_CONTEXT_MINOR_VERSION_ARB, 3, WGL_CONTEXT_PROFILE_MASK_ARB, WGL_CONTEXT_CORE_PROFILE_BIT_ARB, 0})
      End If
    Finally
      wglMakeCurrent(IntPtr.Zero, IntPtr.Zero)
      wglDeleteContext(legacy)
    End Try
    If m_context = IntPtr.Zero Then
      Console.WriteLine("OpenGL 3.3 is not available.")
      Return False
    End If
    Return wglMakeCurrent(m_deviceContext, m_context) <> 0

  End Function

  Public Function GetProcAddress(name As String) As IntPtr Implements IGlContext.GetProcAddress
    Return wglGetProcAddress(name)
  End Function

  Public Sub SetSwapInterval(interval As Integer) Implements IGlContext.SetSwapInterval
    Dim address = wglGetProcAddress("wglSwapIntervalEXT")
    If address <> IntPtr.Zero Then Marshal.GetDelegateForFunctionPointer(Of SwapInterval)(address)(interval)
  End Sub

  Public Sub SwapBuffers() Implements IGlContext.SwapBuffers
    GdiSwapBuffers(m_deviceContext)
  End Sub

  Public Sub Destroy() Implements IGlContext.Destroy
    wglMakeCurrent(IntPtr.Zero, IntPtr.Zero)
    wglDeleteContext(m_context)
    m_context = IntPtr.Zero
    ReleaseDC(m_window, m_deviceContext)
  End Sub

End Class

''' <summary>OpenGL through GLX, for a platform that implements <see cref="IX11Window"/>.</summary>
Friend NotInheritable Class GlxContext
  Implements IGlContext

  Private Const GLX_VISUAL_ID As Integer = &H800B
  Private Const GLX_CONTEXT_MAJOR_VERSION_ARB As Integer = &H2091
  Private Const GLX_CONTEXT_MINOR_VERSION_ARB As Integer = &H2092
  Private Const GLX_CONTEXT_PROFILE_MASK_ARB As Integer = &H9126
  Private Const GLX_CONTEXT_CORE_PROFILE_BIT_ARB As Integer = 1

  <DllImport("libX11.so.6")> Private Shared Function XVisualIDFromVisual(visual As IntPtr) As UIntPtr
  End Function
  <DllImport("libX11.so.6")> Private Shared Function XDefaultScreen(display As IntPtr) As Integer
  End Function
  <DllImport("libX11.so.6")> Private Shared Function XFree(data As IntPtr) As Integer
  End Function

  <DllImport("libGL.so.1")> Private Shared Function glXChooseFBConfig(display As IntPtr, screen As Integer, attribs As IntPtr, ByRef count As Integer) As IntPtr
  End Function
  <DllImport("libGL.so.1")> Private Shared Function glXGetFBConfigAttrib(display As IntPtr, config As IntPtr, attribute As Integer, ByRef value As Integer) As Integer
  End Function
  <DllImport("libGL.so.1")> Private Shared Function glXMakeCurrent(display As IntPtr, drawable As IntPtr, context As IntPtr) As Integer
  End Function
  <DllImport("libGL.so.1")> Private Shared Sub glXSwapBuffers(display As IntPtr, drawable As IntPtr)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Sub glXDestroyContext(display As IntPtr, context As IntPtr)
  End Sub
  <DllImport("libGL.so.1")> Private Shared Function glXGetProcAddress(<MarshalAs(UnmanagedType.LPStr)> name As String) As IntPtr
  End Function

  Private Delegate Function CreateContextAttribs(display As IntPtr, config As IntPtr, share As IntPtr, direct As Integer, attribs As Integer()) As IntPtr
  Private Delegate Function SwapInterval(display As IntPtr, drawable As IntPtr, interval As Integer) As Integer

  Private m_display As IntPtr
  Private m_window As IntPtr
  Private m_context As IntPtr

  Public ReadOnly Property IsCreated As Boolean Implements IGlContext.IsCreated
    Get
      Return m_context <> IntPtr.Zero
    End Get
  End Property

  Public Function Create(platform As IPlatform) As Boolean Implements IGlContext.Create

    Dim window = TryCast(platform, IX11Window)
    If window Is Nothing Then Return False
    m_display = window.Display
    m_window = window.Window

    ' A core profile context is made from a framebuffer configuration; pick the one matching the window's visual
    Dim wanted = CInt(XVisualIDFromVisual(window.Visual))
    Dim count As Integer
    Dim configs = glXChooseFBConfig(m_display, XDefaultScreen(m_display), IntPtr.Zero, count)
    If configs = IntPtr.Zero OrElse count < 1 Then
      Console.WriteLine("GLX has no framebuffer configurations.")
      Return False
    End If
    Dim config = IntPtr.Zero
    Try
      For i = 0 To count - 1
        Dim candidate = Marshal.ReadIntPtr(configs, i * IntPtr.Size)
        Dim visualId As Integer
        If glXGetFBConfigAttrib(m_display, candidate, GLX_VISUAL_ID, visualId) = 0 AndAlso visualId = wanted Then
          config = candidate
          Exit For
        End If
      Next
    Finally
      XFree(configs)
    End Try
    If config = IntPtr.Zero Then
      Console.WriteLine("No OpenGL configuration matches the window's visual.")
      Return False
    End If

    Dim address = glXGetProcAddress("glXCreateContextAttribsARB")
    If address = IntPtr.Zero Then
      Console.WriteLine("This OpenGL driver cannot make a core profile context.")
      Return False
    End If
    Dim makeContext = Marshal.GetDelegateForFunctionPointer(Of CreateContextAttribs)(address)
    m_context = makeContext(m_display, config, IntPtr.Zero, 1,
      {GLX_CONTEXT_MAJOR_VERSION_ARB, 3, GLX_CONTEXT_MINOR_VERSION_ARB, 3, GLX_CONTEXT_PROFILE_MASK_ARB, GLX_CONTEXT_CORE_PROFILE_BIT_ARB, 0})
    If m_context = IntPtr.Zero Then
      Console.WriteLine("OpenGL 3.3 is not available.")
      Return False
    End If
    Return glXMakeCurrent(m_display, m_window, m_context) <> 0

  End Function

  Public Function GetProcAddress(name As String) As IntPtr Implements IGlContext.GetProcAddress
    Return glXGetProcAddress(name)
  End Function

  Public Sub SetSwapInterval(interval As Integer) Implements IGlContext.SetSwapInterval
    Dim address = glXGetProcAddress("glXSwapIntervalEXT")
    If address <> IntPtr.Zero Then Marshal.GetDelegateForFunctionPointer(Of SwapInterval)(address)(m_display, m_window, interval)
  End Sub

  Public Sub SwapBuffers() Implements IGlContext.SwapBuffers
    glXSwapBuffers(m_display, m_window)
  End Sub

  Public Sub Destroy() Implements IGlContext.Destroy
    glXMakeCurrent(m_display, IntPtr.Zero, IntPtr.Zero)
    glXDestroyContext(m_display, m_context)
    m_context = IntPtr.Zero
  End Sub

End Class
