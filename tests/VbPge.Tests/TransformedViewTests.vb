Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

Friend Module TransformedViewTests

  Private Function Col(g As PixelGameEngine, x As Integer, y As Integer) As Pixel
    Return g.GetDrawTarget().GetPixel(x, y)
  End Function

  Public Sub Run()
    CanvasChecks()
    DecalChecks()
  End Sub

  ' The transform, the pan and zoom, and the drawing on the canvas, read straight off the canvas
  Private Sub CanvasChecks()
    RunHeadless(160, 120,
      Sub(g, n)
        If n <> 1 Then Return
        g.Clear(Presets.Black)
        Dim tv As New TransformedView
        tv.Initialise(New Vi2d(160, 120))
        Check("identity", Near(tv.WorldToScreen(New Vf2d(5, 7)), 5, 7))
        tv.SetWorldOffset(New Vf2d(10, 20))
        tv.SetWorldScale(New Vf2d(2, 2))
        Check("world to screen", Near(tv.WorldToScreen(New Vf2d(15, 25)), 10, 10))
        Check("screen to world", Near(tv.ScreenToWorld(New Vf2d(10, 10)), 15, 25))
        Check("top left and bottom right", Near(tv.GetWorldTL(), 10, 20) AndAlso Near(tv.GetWorldBR(), 90, 80) AndAlso Near(tv.GetWorldVisibleArea(), 80, 60))
        Check("scale conversions", Near(tv.ScaleToWorld(New Vf2d(10, 10)), 5, 5) AndAlso Near(tv.ScaleToScreen(New Vf2d(5, 5)), 10, 10))
        Check("point visibility", tv.IsPointVisible(New Vf2d(20, 30)) AndAlso Not tv.IsPointVisible(New Vf2d(0, 0)))
        Check("rectangle visibility", tv.IsRectVisible(New Vf2d(0, 0), New Vf2d(20, 30)) AndAlso Not tv.IsRectVisible(New Vf2d(0, 0), New Vf2d(5, 5)))

        Dim before = tv.ScreenToWorld(New Vf2d(40, 30))
        tv.ZoomAtScreenPos(2.0F, New Vi2d(40, 30))
        Check("zoom keeps the point under the cursor", Near(tv.ScreenToWorld(New Vf2d(40, 30)), before.x, before.y) AndAlso Near(tv.GetWorldScale(), 4, 4))
        tv.EnableScaleClamp(True)
        tv.SetScaleExtents(New Vf2d(1, 1), New Vf2d(5, 5))
        tv.ZoomAtScreenPos(10.0F, New Vi2d(0, 0))
        Check("scale clamps at the top", Near(tv.GetWorldScale(), 5, 5))
        tv.SetZoom(0.1F, New Vf2d(0, 0))
        Check("scale clamps at the bottom", Near(tv.GetWorldScale(), 1, 1))
        tv.EnableScaleClamp(False)

        tv.SetWorldOffset(New Vf2d(0, 0))
        tv.SetWorldScale(New Vf2d(2, 2))
        tv.StartPan(New Vi2d(50, 50))
        tv.UpdatePan(New Vi2d(30, 40))
        tv.EndPan(New Vi2d(30, 40))
        Check("panning", Near(tv.GetWorldOffset(), 10, 5))
        tv.UpdatePan(New Vi2d(0, 0))
        Check("no panning after it ended", Near(tv.GetWorldOffset(), 10, 5))

        tv.SetWorldOffset(New Vf2d(0, 0))
        tv.SetWorldScale(New Vf2d(4, 4))
        tv.FillRect(New Vf2d(2, 2), New Vf2d(3, 2), Presets.Red)
        Check("FillRect covers its rectangle", Col(g, 8, 8).R = 255 AndAlso Col(g, 19, 15).R = 255)
        Check("FillRect covers nothing else", Not Lit(Col(g, 7, 8)) AndAlso Not Lit(Col(g, 20, 8)) AndAlso Not Lit(Col(g, 8, 16)))
        tv.Draw(New Vf2d(20, 20), Presets.Green)
        Check("Draw", Col(g, 80, 80).G = 255)
        tv.FillCircle(New Vf2d(30, 10), 2.0F, Presets.Blue)
        Check("FillCircle", Col(g, 120, 40).B = 255 AndAlso Col(g, 127, 40).B = 255 AndAlso Not Lit(Col(g, 130, 40)))
        tv.DrawLine(New Vf2d(0, 25), New Vf2d(10, 25), Presets.Yellow)
        Check("DrawLine", Col(g, 20, 100).R = 255 AndAlso Col(g, 20, 100).G = 255)
        tv.DrawString(New Vf2d(20, 0.5F), "Hi", Presets.Cyan, New Vf2d(1, 1))
        Dim anyText = False
        For y = 2 To 40
          For x = 80 To 140
            If Col(g, x, y).G = 255 AndAlso Col(g, x, y).B = 255 Then anyText = True
          Next
        Next
        Check("DrawString", anyText)

        Dim spr As New Sprite(2, 2)
        spr.SetPixel(0, 0, Presets.Red) : spr.SetPixel(1, 0, Presets.Green)
        spr.SetPixel(0, 1, Presets.Blue) : spr.SetPixel(1, 1, Presets.White)
        g.Clear(Presets.Black)
        tv.DrawSprite(New Vf2d(10, 10), spr, New Vf2d(1, 1))
        Check("DrawSprite corners", Col(g, 40, 40).R = 255 AndAlso Col(g, 40, 40).G = 0 AndAlso Col(g, 47, 40).G = 255 AndAlso Col(g, 47, 40).R = 0 AndAlso Col(g, 40, 47).B = 255 AndAlso Col(g, 47, 47).R = 255)
        Check("DrawSprite size", Not Lit(Col(g, 48, 40)) AndAlso Not Lit(Col(g, 39, 40)))
        g.Clear(Presets.Black)
        tv.DrawSprite(New Vf2d(-100, -100), spr, New Vf2d(1, 1))
        tv.DrawSprite(New Vf2d(10, 10), spr, New Vf2d(1, 1), Sprite.Flip.Horizontal)
        Check("DrawSprite flip", Col(g, 40, 40).G = 255 AndAlso Col(g, 47, 40).R = 255)
        g.Clear(Presets.Black)
        tv.DrawPartialSprite(New Vf2d(10, 10), spr, New Vi2d(1, 0), New Vi2d(1, 1), New Vf2d(1, 1))
        Check("DrawPartialSprite", Col(g, 40, 40).G = 255 AndAlso Col(g, 41, 41).G = 255)

        Dim tt As New TileTransformedView(New Vi2d(160, 120), New Vi2d(16, 16))
        Check("tile view scale", Near(tt.GetWorldScale(), 16, 16))
        Check("tiles shown", tt.GetTopLeftTile() = New Vi2d(0, 0) AndAlso tt.GetBottomRightTile() = New Vi2d(10, 8) AndAlso tt.GetVisibleTiles() = New Vi2d(10, 8))
        tt.SetWorldOffset(New Vf2d(2.5F, 1.25F))
        Check("tile offset", tt.GetTopLeftTile() = New Vi2d(2, 1) AndAlso tt.GetTileOffset() = New Vi2d(8, 4) AndAlso tt.GetBottomRightTile() = New Vi2d(13, 9))
        Check("tile under a position", tt.GetTileUnderScreenPos(New Vi2d(0, 0)) = New Vi2d(2, 1) AndAlso tt.GetTileUnderScreenPos(New Vi2d(40, 0)) = New Vi2d(5, 1))

        g.Clear(Presets.Black)
        tv.SetWorldScale(New Vf2d(4, 4))
        tv.FillRect(New Vf2d(1, 1), New Vf2d(1, 1))
        Check("a color left out is white", Col(g, 5, 5).R = 255 AndAlso Col(g, 5, 5).B = 255)
        tv.FillRect(New Vf2d(3, 1), New Vf2d(1, 1), New Pixel(0, 0, 0, 0))
        Check("a transparent black color is passed through", Col(g, 13, 5).R = 0)

        Dim called = 0
        g.SetPixelMode(Function(x As Integer, y As Integer, a As Pixel, b As Pixel) As Pixel
                         called += 1
                         Return a
                       End Function)
        tv.DrawString(New Vf2d(10, 10), "A", Presets.White, New Vf2d(1, 1))
        called = 0
        g.Draw(1, 1, Presets.White)
        Check("DrawString puts a custom pixel mode back", g.GetPixelMode = Pixel.Mode.Custom AndAlso called = 1)
        g.SetPixelMode(Pixel.Mode.Normal)

        tv.SetWorldScale(New Vf2d(2, 2))
        Dim wire As Wireframe.IWireRenderer = tv
        Check("works as a wireframe renderer", Near(wire.ScaleToWorld(New Vf2d(4, 4)), 2, 2))
      End Sub)
  End Sub

  ''' <summary>One of each decal call through a view, in places the checks (and the GPU comparison) know. The view is 4 screen pixels per world unit.</summary>
  Friend Sub DrawDecalScene(g As PixelGameEngine, decal As Decal, white As Decal)
    g.Clear(Presets.Black)
    Dim tv As New TransformedView
    tv.Initialise(New Vi2d(160, 120))
    tv.SetWorldScale(New Vf2d(4, 4))
    tv.FillRectDecal(New Vf2d(2, 2), New Vf2d(3, 2), Presets.Red)                                  ' screen 8,8 to 20,16
    tv.DrawDecal(New Vf2d(10, 2), decal)                                                           ' 40,8 to 48,16
    tv.DrawPartialDecal(New Vf2d(15, 2), decal, New Vf2d(1, 0), New Vf2d(1, 1))                    ' 60,8 to 64,12: the green pixel
    tv.DrawStringDecal(New Vf2d(20, 2), "H", Presets.Cyan)                                         ' 80,8, the letter 4 times as big
    tv.DrawLineDecal(New Vf2d(0, 15), New Vf2d(10, 15), Presets.Yellow)                            ' screen y 60, x 0 to 40
    tv.DrawRotatedDecal(New Vf2d(10, 12), decal, 0.5F, New Vf2d(1, 1))                             ' around 40,48
    tv.GradientFillRectDecal(New Vf2d(30, 12), New Vf2d(5, 5), Presets.Red, Presets.Green, Presets.Blue, Presets.White) ' 120,48 to 140,68
    tv.DrawPolygonDecal(white, {New Vf2d(30, 2), New Vf2d(35, 2), New Vf2d(32.5F, 7)}, {New Vf2d(0, 0), New Vf2d(1, 0), New Vf2d(0.5F, 1)}, Presets.White) ' 120,8 to 140,28
  End Sub

  ' The decal drawing, which only appears once the engine puts the frame together
  Private Sub DecalChecks()
    Dim picture As New Sprite(2, 2)
    picture.SetPixel(0, 0, Presets.Red) : picture.SetPixel(1, 0, Presets.Green)
    picture.SetPixel(0, 1, Presets.Blue) : picture.SetPixel(1, 1, Presets.White)
    Dim decal As New Decal(picture)
    Dim whiteSprite As New Sprite(1, 1)
    whiteSprite.SetPixel(0, 0, Presets.White)
    Dim white As New Decal(whiteSprite)

    Dim frame = RunHeadless(160, 120, Sub(g, n) DrawDecalScene(g, decal, white))

    Check("decal frame was shown", frame IsNot Nothing)
    If frame Is Nothing Then Return

    Dim covered = 0
    For y = 7 To 17
      For x = 7 To 21
        If frame.GetPixel(x, y).R > 200 AndAlso frame.GetPixel(x, y).G < 50 Then covered += 1
      Next
    Next
    Check("FillRectDecal covers its rectangle", frame.GetPixel(10, 10).R = 255 AndAlso frame.GetPixel(18, 14).R = 255)
    Check("FillRectDecal covers nothing else", Not Lit(frame.GetPixel(5, 10)) AndAlso Not Lit(frame.GetPixel(24, 10)) AndAlso Not Lit(frame.GetPixel(10, 20)))
    Check("FillRectDecal area (about 12 x 8)", covered >= 88 AndAlso covered <= 112)

    Check("DrawDecal puts each corner of the picture where it belongs",
          Near(frame.GetPixel(42, 10), 255, 0, 0, 255, 2) AndAlso Near(frame.GetPixel(46, 10), 0, 255, 0, 255, 2) AndAlso
          Near(frame.GetPixel(42, 14), 0, 0, 255, 255, 2) AndAlso Near(frame.GetPixel(46, 14), 255, 255, 255, 255, 2))
    Check("DrawDecal stays in its rectangle", Not Lit(frame.GetPixel(38, 10)) AndAlso Not Lit(frame.GetPixel(50, 10)) AndAlso Not Lit(frame.GetPixel(42, 18)))
    Check("DrawPartialDecal draws the part chosen", Near(frame.GetPixel(61, 9), 0, 255, 0, 255, 2) AndAlso Near(frame.GetPixel(63, 11), 0, 255, 0, 255, 2) AndAlso Not Lit(frame.GetPixel(67, 9)))

    Dim text = 0
    For y = 8 To 40
      For x = 80 To 112
        If frame.GetPixel(x, y).G > 200 AndAlso frame.GetPixel(x, y).B > 200 Then text += 1
      Next
    Next
    Check("DrawStringDecal draws a letter four times its size", text > 150 AndAlso text < 700)

    Dim line = False
    For y = 58 To 62
      If frame.GetPixel(20, y).R > 200 AndAlso frame.GetPixel(20, y).G > 200 AndAlso frame.GetPixel(20, y).B < 60 Then line = True
    Next
    Check("DrawLineDecal", line AndAlso Not Lit(frame.GetPixel(60, 60)))

    Dim rotated = 0
    For y = 36 To 60
      For x = 28 To 52
        If Lit(frame.GetPixel(x, y)) Then rotated += 1
      Next
    Next
    Check("DrawRotatedDecal draws around its center", rotated > 30 AndAlso rotated < 400)

    Dim tl = frame.GetPixel(121, 49)
    Dim bl = frame.GetPixel(121, 66)
    Dim br = frame.GetPixel(138, 66)
    Dim tr = frame.GetPixel(138, 49)
    Check("GradientFillRectDecal corners take their colors (top left red, bottom left green, bottom right blue, top right white)",
          tl.R > 200 AndAlso tl.G < 80 AndAlso bl.G > 200 AndAlso bl.R < 80 AndAlso br.B > 200 AndAlso br.R < 80 AndAlso tr.R > 200 AndAlso tr.G > 200 AndAlso tr.B > 200)

    Check("DrawPolygonDecal", frame.GetPixel(130, 14).R = 255 AndAlso Not Lit(frame.GetPixel(123, 25)))

    ' Tiles at a size that is not a whole number of pixels leave no gaps between them
    Dim tiles = RunHeadless(160, 120,
      Sub(g, n)
        g.Clear(Presets.Black)
        Dim tv As New TileTransformedView(New Vi2d(160, 120), New Vi2d(10, 10))
        tv.SetWorldScale(New Vf2d(10.4F, 10.4F))
        For i = 0 To 4
          tv.FillRectDecal(New Vf2d(i, 0), New Vf2d(1, 1), Presets.White)
        Next
      End Sub)
    Dim gaps = 0
    For x = 0 To 51
      If Not Lit(tiles.GetPixel(x, 5)) Then gaps += 1
    Next
    Check("tiles of 10.4 pixels leave no gaps", gaps = 0)
  End Sub

End Module
