Imports VbPixelGameEngine

' The library's own Windows window with the frame drawn by Direct3D 11 (a texture and one triangle, shaders compiled at
' start up). The renderer is in D3d11Renderer.vb, outside the library. Direct3D only exists on Windows; every other system
' keeps the library's default backend.

Friend Module Program

  Sub Main()
    Dim game As New D3d11Demo
    If Not game.Construct(320, 200, 3, 3) Then Return

    If OperatingSystem.IsWindows() Then
      game.Backend = New Backend("Windows + Direct3D 11", Function() New WindowsPlatform, Function() New D3d11Renderer)
    ElseIf Backend.Default Is Nothing Then
      Console.WriteLine("This system has no built-in backend and Direct3D only exists on Windows.")
      Return
    End If
    game.Start()
  End Sub

End Module

Friend Class D3d11Demo
  Inherits PixelGameEngine

  Private m_angle As Single

  Public Sub New()
    AppName = "Direct3D 11"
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

    DrawString(4, 4, "Drawn with Direct3D 11", Presets.White)
    DrawString(4, 16, "Backend: " & If(Backend, VbPixelGameEngine.Backend.Default).Name, Presets.Grey)
    DrawString(4, ScreenHeight - 12, "Esc quits   F11 toggles full screen", Presets.Grey)

    Return Not GetKey(Key.ESCAPE).Pressed

  End Function

End Class
