Imports VbPixelGameEngine

' One sample for every system: the library's own window (Win32 or X11) drawn with an OpenGL 3.3 core profile, which the
' built-in backends do not offer. The renderer (Gl33Renderer.vb) is written once; GlContext.vb holds the small part that
' differs per window system. Other systems fall back to the library's default backend, if it has one.

Friend Module Program

  Sub Main()
    Dim game As New Gl33Demo
    If Not game.Construct(320, 200, 3, 3) Then Return

    If OperatingSystem.IsWindows() Then
      game.Backend = New Backend("Windows + OpenGL 3.3 (WGL)", Function() New WindowsPlatform, Function() New Gl33Renderer(New WglContext))
    ElseIf OperatingSystem.IsLinux() Then
      game.Backend = New Backend("X11 + OpenGL 3.3 (GLX)", Function() New X11Platform, Function() New Gl33Renderer(New GlxContext))
    ElseIf Backend.Default Is Nothing Then
      Console.WriteLine("This system has no built-in backend and this sample has no OpenGL context for it.")
      Return
    End If
    game.Start()
  End Sub

End Module

Friend Class Gl33Demo
  Inherits PixelGameEngine

  Private m_angle As Single

  Public Sub New()
    AppName = "OpenGL 3.3"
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

    DrawString(4, 4, "Drawn with OpenGL 3.3 core", Presets.White)
    DrawString(4, 16, "Backend: " & If(Backend, VbPixelGameEngine.Backend.Default).Name, Presets.Grey)
    DrawString(4, ScreenHeight - 12, "Esc quits", Presets.Grey)

    Return Not GetKey(Key.ESCAPE).Pressed

  End Function

End Class
