Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

' The window system's half of an OpenGL renderer: make a context for the platform's window, look up
' functions, swap buffers. GLX serves X11 here, and Windows needs no context because the library's own
' backend already draws with OpenGL 1.x; a context for another system (EGL on a Raspberry Pi, say) would be one more class like this.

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
