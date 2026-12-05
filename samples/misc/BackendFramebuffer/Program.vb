Imports VbPixelGameEngine

' The engine on the Linux console, with no window system at all. The backends (ConsolePlatform.vb and what derives from it,
' FramebufferRenderer.vb) are outside the library. This is how a game can run on a device that has no desktop, such as a
' Raspberry Pi in console mode. There are two ways to reach the screen, and the same renderer and input code serve both:
'
'   DrmPlatform          DRM/KMS: the graphics driver's own interface (/dev/dri/card0). Preferred where it exists.
'   FramebufferPlatform  the older framebuffer device (/dev/fb0).
'
' Either is only plugged in on a console: when a desktop session is running (DISPLAY or WAYLAND_DISPLAY is set) the sample
' uses the library's default backend instead, unless "--drm" or "--fbdev" asks for one. Every other system uses its default.

Friend Module Program

  Sub Main(args As String())
    Dim game As New FramebufferDemo
    If Not game.Construct(320, 200, 3, 3) Then Return

    Dim onDesktop = Not String.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) OrElse
                    Not String.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"))
    Dim forced = args.Contains("--drm") OrElse args.Contains("--fbdev")
    Dim testFile = Not String.IsNullOrEmpty(Environment.GetEnvironmentVariable("VBPGE_FB_FILE"))

    If Not onDesktop OrElse forced OrElse testFile Then
      If args.Contains("--drm") OrElse (Not args.Contains("--fbdev") AndAlso Not testFile AndAlso DrmPlatform.IsAvailable()) Then
        game.Backend = New Backend("Linux DRM/KMS", Function() New DrmPlatform, Function() New FramebufferRenderer)
      ElseIf FramebufferPlatform.IsAvailable() Then
        game.Backend = New Backend("Linux framebuffer", Function() New FramebufferPlatform, Function() New FramebufferRenderer)
      End If
    End If

    If game.Backend Is Nothing AndAlso Backend.Default Is Nothing Then
      Console.WriteLine("There is no DRM or framebuffer device here and this system has no built-in backend.")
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

    DrawString(4, 4, "Drawn on the console", Presets.White)
    DrawString(4, 16, "Backend: " & If(Backend, VbPixelGameEngine.Backend.Default).Name, Presets.Grey)
    DrawString(4, ScreenHeight - 12, "Esc quits", Presets.Grey)

    Return Not GetKey(Key.ESCAPE).Pressed

  End Function

End Class
