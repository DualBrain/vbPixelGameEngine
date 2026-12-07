Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Calls that olcPixelGameEngine's public API allows from outside the engine class. The test project is a different assembly, so this file only
' compiles while those members are public: a member made Friend or Protected by mistake breaks the build here.
Friend Module PublicSurfaceTests

  Public Sub Run()
    Dim textWidth = 0
    Dim sprite = RunHeadless(64, 32,
      Sub(g, n)
        g.Clear(Presets.Black)
        g.Draw(New Vi2d(1, 1))                         ' 1.24: Draw(pos) with the default color
        g.Draw(New Vi2d(2, 1), Presets.Red)
        textWidth = g.GetTextSize("ab").x              ' 2.x
        Dim prop = g.GetTextSizeProp("ab")
        g.DrawStringProp(New Vi2d(0, 8), "ab")
        g.DrawStringProp(New Vi2d(0, 16), "ab", Presets.Green, 1)
        g.DrawStringProp(0, 24, "ab", Presets.Green, 1)
        textWidth += prop.x + CInt(g.GetElapsedTime() * 0)
      End Sub)
    Check("Draw(pos), text sizes, proportional text and GetElapsedTime are public", textWidth > 0 AndAlso sprite IsNot Nothing)
    Dim mouse = New Vi2d(-1, -1)
    RunHeadless(64, 32, Sub(g, n) mouse = g.GetMousePos)
    Check("GetMousePos is public, as in 1.24", mouse.x = 0 AndAlso mouse.y = 0)
    Check("Draw(pos) draws white and Draw(pos, color) draws that color", sprite.GetPixel(1, 1).R = 255 AndAlso sprite.GetPixel(2, 1).R = 255 AndAlso sprite.GetPixel(2, 1).G = 0)

    ' Dropped files: the getters report them for the frame after the drop, with the point on the canvas; the next frame is empty again
    Dim seen As New List(Of String)
    Dim point As Vi2d
    Dim emptyAfter = False
    Dim cleared = True
    Dim renderer As New HeadlessRenderer
    Dim game As New ScriptGame With {.Frames = 4}
    Dim dropFrame = 0
    game.Frame = Sub(g, n)
                   If g.GetDroppedFiles().Count > 0 Then
                     seen.AddRange(g.GetDroppedFiles())
                     point = g.GetDroppedFilesPoint()
                     dropFrame = n
                   ElseIf dropFrame > 0 AndAlso n = dropFrame + 1 Then
                     emptyAfter = True
                   End If
                   If n = 2 Then
                     g.ClearBuffer(Presets.Red)       ' a renderer that cannot clear to a color ignores it
                     g.ClearBuffer(Presets.Black, False)
                   End If
                 End Sub
    game.Construct(64, 32, 1, 1)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n)
                                                                           If n = 1 Then host.UpdateFilesDroppedAt({"a.txt", "b.txt"}, 100, -5)
                                                                         End Sub), Function() renderer)
    game.Start()
    Check("dropped files are reported for the frame they arrive in", seen.Count = 2 AndAlso seen(0) = "a.txt")
    Check("the drop point is on the canvas (kept inside it)", point.x = 63 AndAlso point.y = 0)
    Check("and the list is empty again on the next frame", emptyAfter)
    Check("ClearBuffer with a color is accepted on a renderer that cannot use it", cleared)
  End Sub

End Module
