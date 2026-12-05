Imports VbPixelGameEngine

' One sample for every system: the library's own window (Win32 or X11) drawn with an fixed-function OpenGL.
' The renderer (Gl1Renderer.vb) is written once; GlContext.vb holds the small part that differs per window system.

Friend Module Program

  Sub Main()
    Dim game As New Gl1Demo
    If Not game.Construct(320, 200, 3, 3) Then Return

    If OperatingSystem.IsWindows() Then
      game.Backend = New Backend("Windows + OpenGL 1.x (WGL)", Function() New WindowsPlatform, Function() New Gl1Renderer(New WglContext))
    ElseIf OperatingSystem.IsLinux() Then
      game.Backend = New Backend("X11 + OpenGL 1.x (GLX)", Function() New X11Platform, Function() New Gl1Renderer(New GlxContext))
    Else
      Console.WriteLine("This sample has an OpenGL context for Windows and for Linux with X11.")
      Return
    End If
    game.Start()
  End Sub

End Module

Friend Class Gl1Demo
  Inherits PixelGameEngine

  Private m_angle As Single

  Public Sub New()
    AppName = "OpenGL 1.x"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean

    m_angle += elapsedTime
    Clear(Presets.VeryDarkBlue)

    Dim cx = ScreenWidth \ 2, cy = ScreenHeight \ 2
    For i = 0 To 5
      Dim a = m_angle + i * MathF.PI / 3
      DrawLine(cx, cy, cx + CInt(60 * MathF.Cos(a)), cy + CInt(60 * MathF.Sin(a)), Presets.Cyan)
    Next
    DrawCircle(cx, cy, 60, Presets.Cyan)
    FillCircle(GetMouseX(), GetMouseY(), 4, Presets.Yellow)

    DrawString(4, 4, "Drawn with fixed-function OpenGL", Presets.White)
    DrawString(4, ScreenHeight - 12, "Esc quits", Presets.Grey)

    Return Not GetKey(Key.ESCAPE).Pressed

  End Function

End Class
