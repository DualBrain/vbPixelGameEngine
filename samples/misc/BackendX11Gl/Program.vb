Imports VbPixelGameEngine

' The library's own X11 window, drawn with OpenGL (GLX) instead of XRender.
' The renderer is in GlxRenderer.vb, outside the library. Linux with X11 (or WSLg) only.

Friend Module Program

  Sub Main()
    If Not OperatingSystem.IsLinux() Then
      Console.WriteLine("This sample needs Linux with X11.")
      Return
    End If
    Dim game As New X11GlDemo
    If game.Construct(320, 200, 3, 3) Then
      game.Backend = New Backend("X11 + OpenGL (GLX)", Function() New X11Platform, Function() New GlxRenderer)
      game.Start()
    End If
  End Sub

End Module

Friend Class X11GlDemo
  Inherits PixelGameEngine

  Private m_angle As Single

  Public Sub New()
    AppName = "X11 + OpenGL"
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

    DrawString(4, 4, "X11 window, drawn with OpenGL (GLX)", Presets.White)
    DrawString(4, ScreenHeight - 12, "Esc quits   F11 does nothing on X11 yet", Presets.Grey)

    Return Not GetKey(Key.ESCAPE).Pressed

  End Function

End Class
