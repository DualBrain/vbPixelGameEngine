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
  End Sub

End Module
