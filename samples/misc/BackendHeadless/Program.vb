Imports VbPixelGameEngine

' Runs a tiny game with no window, feeding it scripted key presses, then prints what it drew.
' The engine is the same engine; only the Backend differs. No window system is needed, so this also
' runs on a server or in a test.

Friend Module Program

  Function Main() As Integer

    Dim renderer As New HeadlessRenderer

    ' Hold Space from frame 10 to frame 39, then stop the engine at frame 60
    Dim script As Action(Of IEngineHost, Integer) =
      Sub(host, number)
        If number = 10 Then host.UpdateKey(PixelGameEngine.Key.SPACE, True)
        If number = 40 Then host.UpdateKey(PixelGameEngine.Key.SPACE, False)
        If number = 60 Then host.Terminate()
      End Sub

    Dim game As New Mover
    If Not game.Construct(64, 16) Then Return 1
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(script), Function() renderer)
    If game.Start() <> PixelGameEngine.RCode.Ok Then Return 1

    Console.WriteLine($"The engine showed {renderer.FrameCount} frames. The last one:")
    Dim frame = renderer.LastFrame
    For y = 0 To frame.Height - 1
      Dim line(frame.Width - 1) As Char
      For x = 0 To frame.Width - 1
        line(x) = If(frame.GetPixel(x, y).R > 128, "#"c, "."c)
      Next
      Console.WriteLine(New String(line))
    Next

    ' Space was held for 30 frames at 2 pixels a frame
    Console.WriteLine($"The square is at x = {game.X}; expected 60.")
    Return If(game.X = 60, 0, 1)

  End Function

End Module

Friend Class Mover
  Inherits PixelGameEngine

  Public X As Integer

  Protected Overrides Function OnUserCreate() As Boolean
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    If GetKey(Key.SPACE).Held Then X += 2
    Clear(Presets.Black)
    FillRect(X, 4, 4, 8, Presets.White)
    Return True
  End Function

End Class
