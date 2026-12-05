Imports VbPixelGameEngine

' The library's own Windows window with the frame copied to it by GDI: no OpenGL, no graphics library of any kind.
' The renderer is in GdiRenderer.vb, outside the library. GDI only exists on Windows; every other system keeps the
' library's default backend (on Linux that is X11 with XRender, the same idea without OpenGL).

Friend Module Program

  Sub Main()
    Dim game As New GdiDemo
    If Not game.Construct(320, 200, 3, 3) Then Return

    If OperatingSystem.IsWindows() Then
      game.Backend = New Backend("Windows + GDI", Function() New WindowsPlatform, Function() New GdiRenderer)
    ElseIf Backend.Default Is Nothing Then
      Console.WriteLine("This system has no built-in backend and GDI only exists on Windows.")
      Return
    End If
    game.Start()
  End Sub

End Module

Friend Class GdiDemo
  Inherits PixelGameEngine

  Private m_angle As Single

  Public Sub New()
    AppName = "GDI"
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

    DrawString(4, 4, "Drawn with GDI", Presets.White)
    DrawString(4, 16, "Backend: " & If(Backend, VbPixelGameEngine.Backend.Default).Name, Presets.Grey)
    DrawString(4, ScreenHeight - 12, "Esc quits   F11 toggles full screen", Presets.Grey)

    Return Not GetKey(Key.ESCAPE).Pressed

  End Function

End Class
