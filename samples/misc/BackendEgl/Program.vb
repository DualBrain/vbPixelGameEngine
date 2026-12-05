Imports VbPixelGameEngine

' OpenGL ES 2 through EGL: the context API of the Raspberry Pi, Android and embedded Linux. The library's own window is
' used (X11 on Linux, Win32 on Windows). Desktop Linux has EGL through Mesa; Windows needs ANGLE (libEGL.dll and
' libGLESv2.dll) next to the program. Where EGL is not found the library's default backend runs instead.

Friend Module Program

  Sub Main()
    NativeLibraries.Register()
    Dim game As New EglDemo
    If Not game.Construct(320, 200, 3, 3) Then Return

    If NativeLibraries.HasEgl() AndAlso OperatingSystem.IsLinux() Then
      game.Backend = New Backend("X11 + OpenGL ES 2 (EGL)", Function() New X11Platform, Function() New Gles2Renderer(New EglContext))
    ElseIf NativeLibraries.HasEgl() AndAlso OperatingSystem.IsWindows() Then
      game.Backend = New Backend("Windows + OpenGL ES 2 (EGL/ANGLE)", Function() New WindowsPlatform, Function() New Gles2Renderer(New EglContext))
    ElseIf Backend.Default Is Nothing Then
      Console.WriteLine("EGL was not found and this system has no built-in backend.")
      Return
    End If
    game.Start()
  End Sub

End Module

Friend Class EglDemo
  Inherits PixelGameEngine

  Private m_angle As Single

  Public Sub New()
    AppName = "OpenGL ES"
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

    DrawString(4, 4, "Drawn with OpenGL ES 2", Presets.White)
    DrawString(4, 16, "Backend: " & If(Backend, VbPixelGameEngine.Backend.Default).Name, Presets.Grey)
    DrawString(4, 16, "Backend: " & If(Backend, VbPixelGameEngine.Backend.Default).Name, Presets.Grey)
    DrawString(4, ScreenHeight - 12, "Esc quits", Presets.Grey)

    Return Not GetKey(Key.ESCAPE).Pressed

  End Function

End Class
