Imports VbPixelGameEngine

' The engine on the Linux console, with no window system at all: it draws through the kernel's framebuffer (/dev/fb0) and
' reads the keyboard and mouse from the kernel's input devices. The backend (FramebufferPlatform.vb and
' FramebufferRenderer.vb) is outside the library. This is how a game can run on a device that has no desktop, such as a
' Raspberry Pi in console mode.
'
' It is only plugged in on a Linux console: when a desktop session is running (DISPLAY or WAYLAND_DISPLAY is set) the
' sample uses the library's default backend instead, unless "--fb" is given. Every other system uses its default backend.

Friend Module Program

  Sub Main(args As String())
    Dim game As New FramebufferDemo
    If Not game.Construct(320, 200, 3, 3) Then Return

    Dim onDesktop = Not String.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) OrElse
                    Not String.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"))
    If FramebufferPlatform.IsAvailable() AndAlso (Not onDesktop OrElse args.Contains("--fb")) Then
      game.Backend = New Backend("Linux framebuffer", Function() New FramebufferPlatform, Function() New FramebufferRenderer)
    ElseIf Backend.Default Is Nothing Then
      Console.WriteLine("There is no framebuffer here and this system has no built-in backend.")
      Return
    End If
    game.Start()
  End Sub

End Module

Friend Class FramebufferDemo
  Inherits PixelGameEngine

  Private m_angle As Single

  Public Sub New()
    AppName = "Framebuffer"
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

    ' Red, green and blue bars show the channel order is right
    FillRect(ScreenWidth - 36, 4, 10, 10, Presets.Red)
    FillRect(ScreenWidth - 24, 4, 10, 10, Presets.Green)
    FillRect(ScreenWidth - 12, 4, 10, 10, Presets.Blue)

    DrawString(4, 4, "Drawn to the framebuffer", Presets.White)
    DrawString(4, 16, "Backend: " & If(Backend, VbPixelGameEngine.Backend.Default).Name, Presets.Grey)
    DrawString(4, ScreenHeight - 12, "Esc quits", Presets.Grey)

    Return Not GetKey(Key.ESCAPE).Pressed

  End Function

End Class
