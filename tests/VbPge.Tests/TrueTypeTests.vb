Imports System.IO
Imports VbPixelGameEngine
Imports VbPixelGameEngine.TrueType
Imports VbPge.Tests.Harness

' The TrueType extension: a .ttf file turned into a PgeFont that draws its glyphs into the atlas as they are used.
' Needs a TrueType font on the machine (any one will do); without one the checks are skipped.
Friend Module TrueTypeTests

  ' A font to test with: a well known one if it is there, else the first one the catalog finds
  Private Function FindFont() As String
    For Each folder In FontCatalog.FontFolders()
      For Each name In {"arial.ttf", "segoeui.ttf", "DejaVuSans.ttf", "LiberationSans-Regular.ttf", "Arial.ttf"}
        Dim found = Directory.EnumerateFiles(folder, name, SearchOption.AllDirectories).FirstOrDefault()
        If found IsNot Nothing Then Return found
      Next
    Next
    Dim faces = FontCatalog.Scan()
    Return If(faces.Count > 0, faces(0).Path, Nothing)
  End Function

  Private Function Lit(s As Sprite) As Integer
    Dim n = 0
    For y = 0 To s.Height - 1
      For x = 0 To s.Width - 1
        If s.GetPixel(x, y).R > 0 Then n += 1
      Next
    Next
    Return n
  End Function

  ' The box around the lit pixels: left, top, right, bottom (-1 when there are none)
  Private Function Bounds(s As Sprite) As Integer()
    Dim l = Integer.MaxValue, t = Integer.MaxValue, r = -1, b = -1
    For y = 0 To s.Height - 1
      For x = 0 To s.Width - 1
        If s.GetPixel(x, y).R > 20 Then
          l = Math.Min(l, x) : t = Math.Min(t, y) : r = Math.Max(r, x) : b = Math.Max(b, y)
        End If
      Next
    Next
    Return If(r < 0, {-1, -1, -1, -1}, {l, t, r, b})
  End Function

  Public Sub Run()
    Dim path = FindFont()
    If path Is Nothing Then
      Skip("TrueType font", "no TrueType font is installed")
      Return
    End If
    Console.WriteLine("     (testing with " & System.IO.Path.GetFileName(path) & ")")

    Dim ttf = TrueTypeFont.Load(path, 24)
    Dim a As Glyph, space As Glyph
    Check("truetype: the font has a name with its size, a line height and the anti-aliasing flag", ttf.Name.EndsWith(" 24") AndAlso ttf.LineHeight >= 20 AndAlso ttf.CellWidth > 4 AndAlso ttf.AntiAliased AndAlso ttf.GlyphSource IsNot Nothing)
    Check("truetype: a glyph is made when it is asked for, from the atlas", ttf.TryGetGlyph(65, a) AndAlso a.SourceWidth > 5 AndAlso a.SourceHeight > 10 AndAlso a.PropAdvance > 8 AndAlso a.PropWidth = a.SourceWidth AndAlso a.MonoAdvance = ttf.CellWidth)
    Dim soft = False, solid = False
    For y = 0 To a.SourceHeight - 1
      For x = 0 To a.SourceWidth - 1
        Dim al = ttf.Atlas.GetPixel(a.SourceX + x, a.SourceY + y).A
        If al > 0 AndAlso al < 255 Then soft = True
        If al = 255 Then solid = True
      Next
    Next
    Check("truetype: the edges of a glyph are partly covered", soft AndAlso solid)
    Check("truetype: a letter sits on the baseline, below the top of the line", a.OffsetY >= 0 AndAlso a.OffsetY + a.SourceHeight <= ttf.LineHeight)
    Check("truetype: the space has an advance and nothing to draw", ttf.TryGetGlyph(32, space) AndAlso space.SourceWidth = 0 AndAlso space.PropAdvance > 2)
    Check("truetype: characters above 255 are found, and ones the font lacks are not (and are not asked for twice)", ttf.TryGetGlyph(&H3A9, a) AndAlso Not ttf.TryGetGlyph(&H4E2D, a) AndAlso Not ttf.TryGetGlyph(&H4E2D, a) AndAlso Not ttf.TryGetGlyph(70000, a) AndAlso Not ttf.TryGetGlyph(-5, a))

    ' drawn: canvas, scaled, decal
    Dim canvas = RunHeadless(200, 60, Sub(g, n)
                                        g.Clear(Presets.Black)
                                        g.Font = ttf
                                        g.DrawStringProp(10, 10, "Hello", Presets.White)
                                      End Sub)
    Dim ink = Lit(canvas)
    Dim grey = False
    For y = 0 To canvas.Height - 1
      For x = 0 To canvas.Width - 1
        Dim p = canvas.GetPixel(x, y)
        If p.R > 30 AndAlso p.R < 225 AndAlso p.R = p.G AndAlso p.G = p.B Then grey = True
      Next
    Next
    Check("truetype: text is drawn on the canvas, with smooth edges", ink > 150 AndAlso grey)

    Dim decal = RunHeadless(200, 60, Sub(g, n)
                                       g.Clear(Presets.Black)
                                       g.Font = ttf
                                       g.DrawStringPropDecal(New Vf2d(10, 10), "Hello", Presets.White, New Vf2d(1, 1))
                                     End Sub)
    Dim cb = Bounds(canvas), db = Bounds(decal)
    Check("truetype: the same text as decals lands in the same place", cb(0) >= 10 AndAlso Math.Abs(cb(0) - db(0)) <= 1 AndAlso Math.Abs(cb(1) - db(1)) <= 1 AndAlso Math.Abs(cb(2) - db(2)) <= 1 AndAlso Math.Abs(cb(3) - db(3)) <= 1)

    Dim tinted = RunHeadless(200, 60, Sub(g, n)
                                        g.Clear(Presets.Black)
                                        g.Font = ttf
                                        g.DrawStringProp(10, 10, "Hello", New Pixel(255, 0, 0, 128))
                                      End Sub)
    Dim reddest = 0
    For y = 0 To tinted.Height - 1
      For x = 0 To tinted.Width - 1
        reddest = Math.Max(reddest, CInt(tinted.GetPixel(x, y).R))
        If tinted.GetPixel(x, y).G > 0 OrElse tinted.GetPixel(x, y).B > 0 Then reddest = 999
      Next
    Next
    Check("truetype: a color with alpha is blended and keeps its hue", reddest >= 100 AndAlso reddest <= 140)

    ' sizes follow the advances
    Dim size As Vi2d = Nothing, expected = 0
    For Each c In "Hello"
      Dim g As Glyph
      ttf.TryGetGlyph(AscW(c), g)
      expected += g.PropAdvance
    Next
    RunHeadless(64, 32, Sub(g, n)
                          g.Font = ttf
                          size = g.GetTextSizeProp("Hello")
                        End Sub)
    Check("truetype: the size of proportional text is the sum of the advances and one line", size.x = expected AndAlso size.y = ttf.LineHeight)
    Check("truetype: IndexAtX finds the character under a pixel", TrueTypeFont.IndexAtX(ttf, "Hello", 0) = 0 AndAlso TrueTypeFont.IndexAtX(ttf, "Hello", 1000) = 5 AndAlso TrueTypeFont.IndexAtX(ttf, "Hello", expected \ 2) >= 2)

    ' measuring, the baseline and clipping, as a toolkit that lays out its own text needs them
    Dim w = TrueTypeFont.MeasureWidth(ttf, "Hello", 0, 5)
    Check("truetype: MeasureWidth of a stretch of text is the sum of the advances", w = expected AndAlso TrueTypeFont.MeasureWidth(ttf, "Hello", 1, 2) < w AndAlso TrueTypeFont.MeasureWidth(ttf, "Hello", 2, 0) = 0)
    Check("truetype: Ascent and Descent split the line", TrueTypeFont.Ascent(ttf) > 10 AndAlso TrueTypeFont.Descent(ttf) > 2 AndAlso TrueTypeFont.Ascent(ttf) + TrueTypeFont.Descent(ttf) <= ttf.LineHeight)
    Dim notMade = False
    Try
      TrueTypeFont.Ascent(PgeFont.Vga())
    Catch ex As ArgumentException
      notMade = True
    End Try
    Check("truetype: Ascent of a font that is not a TrueType font is refused", notMade)
    Dim whole = RunHeadless(120, 40, Sub(g, n)
                                       g.Clear(Presets.Black)
                                       g.Font = ttf
                                       g.DrawStringProp(5, 5, "Hello Hello", Presets.White, 1)
                                     End Sub)
    Dim cut = RunHeadless(120, 40, Sub(g, n)
                                     g.Clear(Presets.Black)
                                     g.Font = ttf
                                     g.DrawStringProp(5, 5, "Hello Hello", Presets.White, 1, 20, 12, 60, 24)
                                   End Sub)
    Dim insideSame = True, outsideDark = True, anyInside = False
    For y = 0 To 39
      For x = 0 To 119
        Dim inside = x >= 20 AndAlso x < 60 AndAlso y >= 12 AndAlso y < 24
        If inside Then
          If whole.GetPixel(x, y).R <> cut.GetPixel(x, y).R Then insideSame = False
          If cut.GetPixel(x, y).R > 0 Then anyInside = True
        ElseIf cut.GetPixel(x, y).R > 0 Then
          outsideDark = False
        End If
      Next
    Next
    Check("truetype: a clip rectangle keeps the text inside it, pixel for pixel as it would have been", insideSame AndAlso outsideDark AndAlso anyInside)
    Dim builtinCut = RunHeadless(64, 32, Sub(g, n)
                                           g.Clear(Presets.Black)
                                           g.DrawString(0, 0, "WWWW", Presets.White, 2, 6, 3, 20, 9)
                                           g.DrawString(0, 16, "WWWW", Presets.White, 1)
                                         End Sub)
    Dim keepsRect = True, anyShown = False
    For y = 0 To 15
      For x = 0 To 63
        Dim inside = x >= 6 AndAlso x < 20 AndAlso y >= 3 AndAlso y < 9
        If builtinCut.GetPixel(x, y).R > 0 Then
          If inside Then anyShown = True Else keepsRect = False
        End If
      Next
    Next
    Dim afterwards = 0
    For x = 0 To 63
      For y = 16 To 31
        If builtinCut.GetPixel(x, y).R > 0 Then afterwards += 1
      Next
    Next
    Check("clip: DrawString with a clip rectangle shows only what is inside it, and the next call is not clipped", keepsRect AndAlso anyShown AndAlso afterwards > 20)

    ' a big size fills the atlas and makes it larger; what was drawn before is still there
    Dim big = TrueTypeFont.Load(path, 160)
    Dim first As Glyph
    big.TryGetGlyph(65, first)
    Dim before = big.Atlas.Height
    Dim solidX = -1, solidY = -1
    For y = 0 To first.SourceHeight - 1
      For x = 0 To first.SourceWidth - 1
        If solidX < 0 AndAlso big.Atlas.GetPixel(first.SourceX + x, first.SourceY + y).A = 255 Then solidX = first.SourceX + x : solidY = first.SourceY + y
      Next
    Next
    Dim many = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789"
    Dim madeAll = True
    For Each c In many
      Dim g As Glyph
      If Not big.TryGetGlyph(AscW(c), g) Then madeAll = False
    Next
    Dim again As Glyph
    big.TryGetGlyph(65, again)
    Check("truetype: the atlas grows when it is full and keeps the glyphs", madeAll AndAlso big.Atlas.Height > before AndAlso again.SourceX = first.SourceX AndAlso again.SourceY = first.SourceY AndAlso
          solidX >= 0 AndAlso big.Atlas.GetPixel(solidX, solidY).A = 255)
    Dim grown = RunHeadless(400, 140, Sub(g, n)
                                        g.Clear(Presets.Black)
                                        g.Font = big
                                        g.DrawStringPropDecal(New Vf2d(0, 0), "Qz9", Presets.White, New Vf2d(1, 1))
                                      End Sub)
    Check("truetype: decals follow an atlas that grew", Lit(grown) > 800)

    ' bad input
    Dim threwSize = False, threwData = False
    Try
      TrueTypeFont.Load(path, 3)
    Catch ex As ArgumentOutOfRangeException
      threwSize = True
    End Try
    Try
      TrueTypeFont.Load(New Byte() {1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16}, 12)
    Catch ex As InvalidDataException
      threwData = True
    End Try
    Check("truetype: a size out of range and a file that is no font are refused", threwSize AndAlso threwData)
  End Sub

End Module
