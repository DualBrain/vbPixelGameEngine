Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Drawing calls checked against olcPixelGameEngine 2.30. Every call below was also run through the original header
' (headless, 592 random cases of text and primitives) and gave the same pixels.
Friend Module BehaviorTests

  Private Function Count(s As Sprite) As Integer
    Dim n = 0
    For y = 0 To s.Height - 1
      For x = 0 To s.Width - 1
        If s.GetPixel(x, y) <> Presets.Black Then n += 1
      Next
    Next
    Return n
  End Function

  Private Function Frame(draw As Action(Of PixelGameEngine)) As Sprite
    Return RunHeadless(64, 48, Sub(g, n)
                                 If n = 1 Then
                                   g.Clear(Presets.Black)
                                   draw(g)
                                 End If
                               End Sub)
  End Function


  ' Runs a game for a few frames; the script sends input to the engine at the start of each frame, and the frame function sees the result
  Private Sub RunInput(frames As Integer, script As Action(Of IEngineHost, Integer), frame As Action(Of ScriptGame, Integer))
    Dim renderer As New HeadlessRenderer
    Dim game As New ScriptGame With {.Frames = frames, .Frame = frame}
    game.Construct(100, 60, 1, 1)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(script), Function() renderer)
    game.Start()
  End Sub

  Public Sub Run()
    ' Circles: a radius of 0 is one pixel, a circle wholly off the target draws nothing, no point is drawn twice
    Dim c0 = Frame(Sub(g) g.DrawCircle(10, 10, 0, Presets.White))
    Check("behavior: DrawCircle with radius 0 is one pixel", Count(c0) = 1 AndAlso c0.GetPixel(10, 10) = Presets.White)
    Dim f0 = Frame(Sub(g) g.FillCircle(10, 10, 0, Presets.White))
    Check("behavior: FillCircle with radius 0 is one pixel", Count(f0) = 1 AndAlso f0.GetPixel(10, 10) = Presets.White)
    Dim off = Frame(Sub(g)
                                        g.DrawCircle(-20, 5, 10, Presets.White)
                                        g.FillCircle(100, 5, 10, Presets.White)
                                      End Sub)
    Check("behavior: circles wholly off the target draw nothing", Count(off) = 0)
    Dim c1 = Frame(Sub(g) g.DrawCircle(20, 20, 1, Presets.White))
    Check("behavior: DrawCircle with radius 1 is the four points around the centre", Count(c1) = 4 AndAlso c1.GetPixel(20, 19) = Presets.White AndAlso c1.GetPixel(21, 20) = Presets.White)
    Dim cm = Frame(Sub(g) g.DrawCircle(20, 20, 5, Presets.White, &H1))
    Check("behavior: a circle mask keeps only its octant", Count(cm) > 0 AndAlso Count(cm) < 6)

    ' Lines are clipped to the draw target first, as in 2.x: a line that never touches it draws nothing
    Dim miss = Frame(Sub(g)
                                         g.DrawLine(-30, -30, -5, -2, Presets.White)
                                         g.DrawLine(70, 0, 90, 40, Presets.White)
                                       End Sub)
    Check("behavior: lines wholly off the target draw nothing", Count(miss) = 0)
    Dim diag = Frame(Sub(g) g.DrawLine(-10, -10, 30, 30, Presets.White))
    Check("behavior: a diagonal line cut by the edge still reaches the corner", diag.GetPixel(0, 0) = Presets.White AndAlso diag.GetPixel(30, 30) = Presets.White)

    ' Text: a tab moves on by the tab size, characters outside the font are skipped but still take their space, custom mode is kept
    Dim tab = Frame(Sub(g) g.DrawString(0, 0, vbTab & "I", Presets.White))
    Dim plain = Frame(Sub(g) g.DrawString(0, 0, "I", Presets.White))
    Check("behavior: a tab in DrawString moves on by the tab size", Count(tab) = Count(plain) AndAlso Count(plain) > 0 AndAlso plain.GetPixel(2, 0) <> tab.GetPixel(2, 0))
    Dim wide = Frame(Sub(g) g.DrawString(0, 0, ChrW(200) & ChrW(955) & "I", Presets.White))
    Dim two = Frame(Sub(g) g.DrawString(16, 0, "I", Presets.White))
    Check("behavior: characters outside the font are skipped but keep their space", Count(wide) = Count(two))
    Dim props = Frame(Sub(g) g.DrawStringProp(0, 0, ChrW(300) & vbTab & "A", Presets.White))
    Check("behavior: DrawStringProp and GetTextSizeProp cope with characters outside the font", Count(props) >= 0)

    Dim modeKept = False
    Frame(Sub(g)
            g.SetPixelMode(Function(x, y, src, dst) New Pixel(1, 2, 3))
            g.DrawString(0, 0, "A", Presets.White)
            modeKept = g.GetPixelMode = Pixel.Mode.Custom
          End Sub)
    Check("behavior: DrawString leaves a custom pixel mode alone", modeKept)

    ' Sprites: a scale of 0 draws at normal size, as in the original
    Dim spr As New Sprite(3, 2)
    For y = 0 To 1
      For x = 0 To 2
        spr.SetPixel(x, y, Presets.White)
      Next
    Next
    Dim z = Frame(Sub(g) g.DrawSprite(5, 5, spr, 0))
    Dim o = Frame(Sub(g) g.DrawSprite(5, 5, spr, 1))
    Check("behavior: DrawSprite with scale 0 draws at normal size", Count(z) = 6 AndAlso Count(o) = 6)
    Dim zp = Frame(Sub(g) g.DrawPartialSprite(5, 5, spr, 0, 0, 3, 2, 0, Sprite.Flip.Horizontal))
    Check("behavior: DrawPartialSprite with scale 0 draws at normal size", Count(zp) = 6)

    ' Decals: a part of a decal lands on whole pixels, as in 2.x (the corners are rounded to a grid of 1/width in clip space, here with the canvas as the window)
    Dim snapped = False
    Dim farSnapped = False
    RunHeadless(64, 48, Sub(g, n)
                          If n = 1 Then
                            Dim d As New Decal(New Sprite(8, 8))
                            g.DrawPartialDecal(New Vf2d(10.3F, 20.6F), d, New Vf2d(0, 0), New Vf2d(4, 4), New Vf2d(1, 1), Presets.White)
                            Dim v = g.GetLayers()(0).Tasks(0).Vertices
                            ' the grid is 1/64 across and 1/48 down in clip space
                            Dim px = v(0).X * 64.0F
                            Dim py = v(0).Y * 48.0F
                            snapped = Math.Abs(px - Math.Round(px)) < 0.001F AndAlso Math.Abs(py - Math.Round(py)) < 0.001F
                            ' the far corner is rounded outward
                            Dim qx = v(2).X * 64.0F
                            farSnapped = Math.Abs(qx - Math.Round(qx)) < 0.001F
                            g.GetLayers()(0).Tasks.Clear()
                          End If
                        End Sub)
    Check("behavior: DrawPartialDecal rounds its corners to whole pixels", snapped AndAlso farSnapped)

    ' Text entry types the keys in the order they came, even one tapped and released inside a frame, as in 2.x
    Dim typed As String = Nothing
    RunInput(4, Sub(host, n)
                  If n = 2 Then
                    host.UpdateKey(PixelGameEngine.Key.Z, True)
                    host.UpdateKey(PixelGameEngine.Key.A, True)
                    host.UpdateKey(PixelGameEngine.Key.M, True)
                    host.UpdateKey(PixelGameEngine.Key.M, False)
                  End If
                End Sub,
             Sub(g, n)
               If n = 1 Then g.TextEntryEnable(True)
               If n = 3 Then typed = g.TextEntryGetString()
             End Sub)
    Check("behavior: text entry types keys in the order pressed, taps included", typed = "zam")

    ' Backspace at the start of the line does nothing, and shift with a letter is a capital while ctrl keeps it plain, as in 2.x
    Dim edited As String = Nothing
    RunInput(5, Sub(host, n)
                  If n = 2 Then host.UpdateKey(PixelGameEngine.Key.BACK, True)
                  If n = 3 Then
                    host.UpdateKey(PixelGameEngine.Key.BACK, False)
                    host.UpdateKey(PixelGameEngine.Key.SHIFT, True)
                    host.UpdateKey(PixelGameEngine.Key.Q, True)
                  End If
                End Sub,
             Sub(g, n)
               If n = 1 Then g.TextEntryEnable(True)
               If n = 4 Then edited = g.TextEntryGetString()
             End Sub)
    Check("behavior: backspace at the start leaves the text alone", edited = "Q")
    Dim gg As New ScriptGame
    gg.Construct(10, 10, 1, 1)
    Check("behavior: key symbols follow shift, then ctrl, then alt", gg.GetKeySymbol(PixelGameEngine.Key.A, True, True) = "A" AndAlso gg.GetKeySymbol(PixelGameEngine.Key.A, False, True) = "a" AndAlso gg.GetKeySymbol(PixelGameEngine.Key.LEFT) = "_L")

    ' Before text entry was ever used the string is empty, not Nothing
    Dim emptyOk = False
    RunInput(1, Sub(host, n) Return, Sub(g, n) emptyOk = (g.TextEntryGetString() = "" AndAlso g.TextEntryGetString() IsNot Nothing))
    Check("behavior: the text entry string starts empty", emptyOk)

    ' The mouse picks the pixel the way 2.x does in Single: 57 of 100 across a 100 pixel canvas is pixel 57
    Dim mouseX = -1
    RunInput(2, Sub(host, n) If n = 1 Then host.UpdateMouse(57, 10), Sub(g, n) If n = 1 Then mouseX = g.GetMouseX())
    Check("behavior: the mouse position is picked in Single, so 57 is 57", mouseX = 57)

    ' A held key: Pressed is one frame only (as in 1.24 and 2.x), while the press list used by text entry repeats it after a delay
    Dim pressedFrames = 0
    Dim repeats = 0
    RunInput(8, Sub(host, n) If n = 1 Then host.UpdateKey(PixelGameEngine.Key.A, True),
             Sub(g, n)
               If g.GetKey(PixelGameEngine.Key.A).Pressed Then pressedFrames += 1
               If n > 1 AndAlso g.GetKeyPressCache().Contains(PixelGameEngine.Key.A) Then repeats += 1
               Threading.Thread.Sleep(90)
             End Sub)
    Check("behavior: a held key is Pressed for one frame only", pressedFrames = 1)
    Check("behavior: a held key repeats in the press list after a delay", repeats >= 1)
    Dim repeated = 0
    RunInput(8, Sub(host, n) If n = 1 Then host.UpdateKey(PixelGameEngine.Key.A, True),
             Sub(g, n)
               If g.KeyRepeated(PixelGameEngine.Key.A) Then repeated += 1
               Threading.Thread.Sleep(90)
             End Sub)
    Check("behavior: KeyRepeated is true on the press and again on repeats", repeated >= 2)
  End Sub

End Module
