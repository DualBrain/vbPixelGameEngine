Imports VbPixelGameEngine

' The engine running in a web page, on .NET's WebAssembly runtime (not Emscripten: this is the C# and Visual Basic route to
' the browser). The browser backend is part of the library (src/vbPixelGameEngine/Platform/Browser: the platform, the canvas
' renderer, the JavaScript interop, a PNG decoder and the sound engines); this project is only the page around it
' (wwwroot, whose pge.js is a copy of the library's) and a game that knows nothing about browsers. This project only runs
' in a browser, so unlike the other samples there is no desktop fallback: "dotnet run" starts a small web server and opens
' the page.

Friend Module Program

  Sub Main()
    Dim game As New BrowserDemo
    If Not game.Construct(320, 200, 3, 3) Then Return

    ' Start returns at once: from here the browser calls the game back for every frame (main.js keeps the runtime alive
    ' after Main has returned)
    game.Start()
  End Sub

End Module

Friend Class BrowserDemo
  Inherits PixelGameEngine

  Private m_angle As Single

  Public Sub New()
    AppName = "Browser"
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

    ' Red, green and blue squares show the channel order is right
    FillRect(ScreenWidth - 36, 4, 10, 10, Presets.Red)
    FillRect(ScreenWidth - 24, 4, 10, 10, Presets.Green)
    FillRect(ScreenWidth - 12, 4, 10, 10, Presets.Blue)

    DrawString(4, 4, "Running in a browser", Presets.White)
    DrawString(4, 16, "Backend: " & If(Backend, VbPixelGameEngine.Backend.Default).Name, Presets.Grey)
    ' The three sizes: the engine's own screen, the canvas as the page shows it (the window), and the page's visible area (the display)
    Dim screenSize = GetScreenSize(), windowSize = GetWindowSize(), displaySize = GetDisplaySize(), windowMouse = GetWindowMouse()
    DrawString(4, 30, $"Screen  {screenSize.x}x{screenSize.y}", Presets.Grey)
    DrawString(4, 42, $"Window  {windowSize.x}x{windowSize.y}", Presets.Grey)
    DrawString(4, 54, $"Display {displaySize.x}x{displaySize.y}", Presets.Grey)
    DrawString(4, 66, $"Mouse {GetMouseX()},{GetMouseY()}  in window {windowMouse.x},{windowMouse.y}", Presets.Grey)
    DrawString(4, ScreenHeight - 12, "Esc stops", Presets.Grey)

    Return Not GetKey(Key.ESCAPE).Pressed

  End Function

End Class
