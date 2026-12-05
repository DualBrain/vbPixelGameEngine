Imports VbPixelGameEngine

' The engine in a native Wayland window, drawn with shared memory: no X11, no OpenGL, only libwayland-client.
' The backend is in BackendWayland.vb, outside the library. Wayland is a Linux window system, so every other system
' (and a Linux desktop that is not running Wayland) keeps the library's default backend.

Friend Module Program

  Sub Main()
    Dim game As New WaylandDemo
    If Not game.Construct(320, 200, 3, 3) Then Return

    If OperatingSystem.IsLinux() AndAlso Not String.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")) AndAlso
       Runtime.InteropServices.NativeLibrary.TryLoad(WaylandProtocol.Library, Nothing) Then
      game.Backend = BackendWayland.Backend
    ElseIf Backend.Default Is Nothing Then
      Console.WriteLine("Wayland was not found and this system has no built-in backend.")
      Return
    End If
    game.Start()
  End Sub

End Module

Friend Class WaylandDemo
  Inherits PixelGameEngine

  Private m_angle As Single

  Public Sub New()
    AppName = "Wayland"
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

    DrawString(4, 4, "Drawn into a Wayland window", Presets.White)
    DrawString(4, 16, "Backend: " & If(Backend, VbPixelGameEngine.Backend.Default).Name, Presets.Grey)
    DrawString(4, ScreenHeight - 12, "Esc quits", Presets.Grey)

    Return Not GetKey(Key.ESCAPE).Pressed

  End Function

End Class
