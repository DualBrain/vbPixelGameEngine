Imports VbPixelGameEngine

' GLUT makes the OpenGL context together with its window, so this "context" only swaps buffers.

''' <summary>The window system's half of an OpenGL renderer.</summary>
Friend Interface IGlContext

  Function Create(platform As IPlatform) As Boolean

  ReadOnly Property IsCreated As Boolean

  Sub SetSwapInterval(interval As Integer)

  Sub SwapBuffers()

  Sub Destroy()

End Interface

''' <summary>OpenGL inside a window made by <see cref="GlutPlatform"/>.</summary>
Friend NotInheritable Class GlutContext
  Implements IGlContext

  <System.Runtime.InteropServices.DllImport("glut")> Private Shared Sub glutSwapBuffers()
  End Sub

  Private m_created As Boolean

  Public ReadOnly Property IsCreated As Boolean Implements IGlContext.IsCreated
    Get
      Return m_created
    End Get
  End Property

  Public Function Create(platform As IPlatform) As Boolean Implements IGlContext.Create
    m_created = TypeOf platform Is GlutPlatform
    Return m_created
  End Function

  ' GLUT has no portable way to set the swap interval
  Public Sub SetSwapInterval(interval As Integer) Implements IGlContext.SetSwapInterval
  End Sub

  Public Sub SwapBuffers() Implements IGlContext.SwapBuffers
    glutSwapBuffers()
  End Sub

  Public Sub Destroy() Implements IGlContext.Destroy
    m_created = False
  End Sub

End Class
