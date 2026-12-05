Imports VbPixelGameEngine

' GLUT owns the window, the input and the main loop (the platform olcPixelGameEngine uses on macOS), so the whole game
' runs on the main thread: GlutPlatform implements IFrameDriver. GLUT is used on Linux (freeglut) and macOS
' (GLUT.framework); on Windows it is used only when freeglut.dll sits next to the program, otherwise the library's own
' backend runs instead.

Friend Module Program

  Sub Main()
    NativeLibraries.Register()
    Dim game As New GlutDemo
    If Not game.Construct(320, 200, 3, 3) Then Return

    Dim haveGlut = OperatingSystem.IsLinux() OrElse OperatingSystem.IsMacOS() OrElse
                   IO.File.Exists(IO.Path.Combine(AppContext.BaseDirectory, "freeglut.dll"))
    If haveGlut Then
      game.Backend = New Backend("GLUT + OpenGL 1.x", Function() New GlutPlatform, Function() New Gl1Renderer(New GlutContext))
    ElseIf Backend.Default Is Nothing Then
      Console.WriteLine("This system has no built-in backend and GLUT was not found.")
      Return
    End If
    game.Start()
  End Sub

End Module

Friend Class GlutDemo
  Inherits PixelGameEngine

  Private m_angle As Single

  Public Sub New()
    AppName = "GLUT"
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

    DrawString(4, 4, "GLUT window, one thread", Presets.White)
    DrawString(4, 16, "Backend: " & If(Backend, VbPixelGameEngine.Backend.Default).Name, Presets.Grey)
    DrawString(4, ScreenHeight - 12, "Esc quits", Presets.Grey)

    Return Not GetKey(Key.ESCAPE).Pressed

  End Function

End Class
