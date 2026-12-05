Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

' The window system's half of an OpenGL renderer: make a context for the platform's window, look up
' functions, swap buffers. WGL serves Windows and GLX serves X11; a context for another system
' (EGL on a Raspberry Pi, say) would be one more class like these.

''' <summary>Makes and owns an OpenGL context for a platform's window.</summary>
Friend Interface IGlContext

  ''' <summary>Makes a context for the platform's window and makes it current on this thread.</summary>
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

    m_context = wglCreateContext(m_deviceContext) : If m_context = IntPtr.Zero Then Return False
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

    ' GLX wants the description of the visual the window was created with
    Dim template = Marshal.AllocHGlobal(64)
    Dim visualInfo As IntPtr
    Try
      For i = 0 To 63 Step 8 : Marshal.WriteInt64(template, i, 0) : Next
      Marshal.WriteInt64(template, 8, CLng(XVisualIDFromVisual(window.Visual)))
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
      m_context = glXCreateContext(m_display, visualInfo, IntPtr.Zero, 1)
    Finally
      XFree(visualInfo)
    End Try
    If m_context = IntPtr.Zero Then
      Console.WriteLine("OpenGL is not available for the window's visual.")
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
