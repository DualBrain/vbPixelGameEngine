Imports System.Security.Cryptography
Imports System.Text
Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' The built in font drawn through every text call, on a corpus (every character 0 to 255, tabs, line feeds, scales, alpha),
' checked against hashes taken before the font became a PgeFont object: text must not change by a pixel.
Friend Module FontGoldenTests

  Private Function HashOf(s As Sprite) As String
    Dim bytes(s.Width * s.Height * 4 - 1) As Byte
    Dim n = 0
    For y = 0 To s.Height - 1
      For x = 0 To s.Width - 1
        Dim p = s.GetPixel(x, y)
        bytes(n) = CByte(p.R) : bytes(n + 1) = CByte(p.G) : bytes(n + 2) = CByte(p.B) : bytes(n + 3) = CByte(p.A)
        n += 4
      Next
    Next
    Return Convert.ToHexString(SHA256.HashData(bytes)).Substring(0, 16)
  End Function

  Private Function Corpus() As String
    Dim sb As New StringBuilder
    For code = 0 To 255
      sb.Append(ChrW(code))
      If code Mod 32 = 31 Then sb.Append(vbLf)
    Next
    sb.Append(ChrW(300)).Append(ChrW(&HFFFF)).Append("end")
    Return sb.ToString()
  End Function

  Private Function Frame(draw As Action(Of PixelGameEngine)) As String
    Dim s = RunHeadless(640, 480, Sub(g, n)
                                    g.Clear(Presets.Black)         ' every frame: decals only show in the frame they were queued in
                                    draw(g)
                                  End Sub)
    Return HashOf(s)
  End Function

  Private Function Sizes(g As PixelGameEngine) As String
    Dim sb As New StringBuilder
    For Each t In {"", "a", "Hello, World!", "iiiWWW", "a" & vbTab & "b", "one" & vbLf & "two three" & vbLf & "x", Corpus(), ChrW(300) & ChrW(&HFFFF) & "A"}
      Dim a = g.GetTextSize(t)
      Dim b = g.GetTextSizeProp(t)
      sb.Append(a.x).Append(","c).Append(a.y).Append(","c).Append(b.x).Append(","c).Append(b.y).Append(";"c)
    Next
    Return sb.ToString()
  End Function

  Private Sub FontTypeChecks()
    Dim atlas As New Sprite(16, 16)
    Dim font As New PgeFont("Test", 8, 10, atlas)
    Check("font: a new font has the cell, a line the height of the cell and a tab of 4", font.CellWidth = 8 AndAlso font.CellHeight = 10 AndAlso font.LineHeight = 10 AndAlso font.TabWidth = 4 AndAlso font.Name = "Test")
    Dim glyph As Glyph
    Check("font: a new font has no glyphs", Not font.TryGetGlyph(65, glyph))
    Dim a As Glyph
    a.SourceX = 8 : a.SourceWidth = 8 : a.SourceHeight = 10 : a.PropWidth = 6 : a.PropAdvance = 7 : a.MonoAdvance = 8
    font.SetGlyph(65, a)
    Check("font: a glyph that was set is found and marked defined", font.TryGetGlyph(65, glyph) AndAlso glyph.Defined AndAlso glyph.SourceX = 8 AndAlso glyph.PropAdvance = 7)
    Check("font: codes below 0 and above 255 never have a glyph and never throw", Not font.TryGetGlyph(-1, glyph) AndAlso Not font.TryGetGlyph(256, glyph) AndAlso Not font.TryGetGlyph(65535, glyph) AndAlso Not glyph.Defined)
    Dim threw = False
    Try
      font.SetGlyph(65536, a)
    Catch ex As ArgumentOutOfRangeException
      threw = True
    End Try
    Check("font: SetGlyph refuses a code above 65535", threw)
    font.SetGlyph(300, a)
    Check("font: a code above 255 is kept too", font.TryGetGlyph(300, glyph) AndAlso glyph.PropAdvance = 7 AndAlso Not font.TryGetGlyph(301, glyph))
    threw = False
    Try
      Dim bad As New PgeFont("Bad", 0, 8, atlas)
    Catch ex As ArgumentOutOfRangeException
      threw = True
    End Try
    Check("font: a cell of no width is refused", threw)
  End Sub

  Private Function Throws(action As Action) As Boolean
    Try
      action()
    Catch ex As ArgumentException
      Return True      ' (ArgumentOutOfRangeException and ArgumentNullException are ArgumentExceptions)
    End Try
    Return False
  End Function

  Private Sub CustomFontChecks()
    ' A 16x8 image of eight 4x4 cells: A (a 2x2 block in the middle), B (a full column on the left edge), C (nothing)
    Dim atlas As New Sprite(16, 8)
    Dim ink As New Pixel(255, 255, 255, 255)
    For y = 1 To 2
      For x = 1 To 2
        atlas.SetPixel(x, y, ink)
      Next
    Next
    For y = 0 To 3
      atlas.SetPixel(4, y, ink)
    Next
    Dim gf = PgeFont.FromGrid(atlas, 4, 4, 65, "Test grid")
    Dim a As Glyph, b As Glyph, h As Glyph, i As Glyph
    Check("grid font: cells from the first code, left to right and top to bottom", gf.TryGetGlyph(65, a) AndAlso gf.TryGetGlyph(66, b) AndAlso gf.TryGetGlyph(69, h) AndAlso b.SourceX = 4 AndAlso b.SourceY = 0 AndAlso h.SourceX = 0 AndAlso h.SourceY = 4 AndAlso gf.TryGetGlyph(72, i) AndAlso i.SourceX = 12 AndAlso i.SourceY = 4)
    Check("grid font: no glyph before the first code or after the last cell", Not gf.TryGetGlyph(64, a) AndAlso Not gf.TryGetGlyph(73, a))
    Check("grid font: a cell is the width of the font in fixed and proportional text", gf.TryGetGlyph(65, a) AndAlso a.MonoAdvance = 4 AndAlso a.PropAdvance = 4 AndAlso a.PropWidth = 4 AndAlso a.Leading = 0 AndAlso gf.CellHeight = 4 AndAlso gf.Name = "Test grid")
    Check("grid font: bad arguments are refused", Throws(Sub() PgeFont.FromGrid(Nothing, 4, 4)) AndAlso Throws(Sub() PgeFont.FromGrid(atlas, 0, 4)) AndAlso Throws(Sub() PgeFont.FromGrid(atlas, 32, 4)) AndAlso Throws(Sub() PgeFont.FromGrid(atlas, 4, 4, 256)) AndAlso Throws(Sub() PgeFont.FromGrid(atlas, 4, 9)))
    Dim many = PgeFont.FromGrid(New Sprite(64, 64), 4, 4, 250)
    Check("grid font: codes stop at 255", many.TryGetGlyph(255, a) AndAlso Not many.TryGetGlyph(256, a))

    ' A rectangle that is not in the atlas, or widths below 0, are refused
    Check("SetGlyph: a rectangle outside the atlas is refused", Throws(Sub() gf.SetGlyph(70, 14, 0, 4, 4)) AndAlso Throws(Sub() gf.SetGlyph(70, 0, 0, 4, 9)) AndAlso Throws(Sub() gf.SetGlyph(70, -1, 0, 2, 2)) AndAlso Throws(Sub() gf.SetGlyph(70, 0, 0, 2, 2, propWidth:=-2, monoAdvance:=3, leading:=-1)))
    gf.SetGlyph(80, 8, 4, 4, 4, 1, , , 9, 2, -1)
    Dim icon As Glyph
    gf.TryGetGlyph(80, icon)
    Check("SetGlyph: the defaults are the rest of the rectangle, the same advance and the width of the cell", icon.PropWidth = 3 AndAlso icon.PropAdvance = 3 AndAlso icon.MonoAdvance = 9 AndAlso icon.OffsetX = 2 AndAlso icon.OffsetY = -1 AndAlso icon.Leading = 1)
    gf.SetGlyph(81, 0, 0, 2, 2)
    gf.TryGetGlyph(81, icon)
    Check("SetGlyph: a glyph the size of 2 by 2 advances by the cell in fixed text", icon.SourceWidth = 2 AndAlso icon.PropWidth = 2 AndAlso icon.MonoAdvance = 4)

    ' AutoSpace: A has its ink in columns 1 and 2, B in column 0, C none
    gf.AutoSpace()
    gf.TryGetGlyph(65, a) : gf.TryGetGlyph(66, b)
    Dim blank As Glyph
    gf.TryGetGlyph(67, blank)
    Check("AutoSpace: the blank columns on the left are left out and the ink gets a gap", a.Leading = 1 AndAlso a.PropAdvance = 3 AndAlso a.PropWidth = 3 AndAlso b.Leading = 0 AndAlso b.PropAdvance = 2 AndAlso b.PropWidth = 2)
    Check("AutoSpace: a glyph with no ink moves on by half the cell and fixed text is not touched", blank.PropAdvance = 2 AndAlso blank.PropWidth = 2 AndAlso a.MonoAdvance = 4 AndAlso b.MonoAdvance = 4)
    gf.AutoSpace(0, 3)
    gf.TryGetGlyph(65, a) : gf.TryGetGlyph(67, blank)
    Check("AutoSpace: the gap and the width of a space can be chosen", a.PropAdvance = 2 AndAlso blank.PropAdvance = 3)
    Check("AutoSpace: a gap below 0 is refused", Throws(Sub() gf.AutoSpace(-1)))
    gf.AutoSpace()

    ' Drawn through the engine: canvas, proportional, scaled, text size
    Dim shown = RunHeadless(64, 32, Sub(g, n)
                                      g.Clear(Presets.Black)
                                      g.Font = gf
                                      g.DrawString(0, 0, "AA", Presets.White)           ' fixed: ink at 1,1 and 5,1 (2 wide, 2 high)
                                      g.DrawStringProp(0, 8, "AA", Presets.White)       ' proportional: leading 1 left out, the pen moves 3: ink at 0,9 and 3,9
                                      g.DrawString(0, 16, "A", Presets.White, 2)        ' scaled by 2: ink 2..5
                                    End Sub)
    Check("custom font: fixed text puts each character in its own cell", Lit(shown.GetPixel(1, 1)) AndAlso Lit(shown.GetPixel(2, 2)) AndAlso Not Lit(shown.GetPixel(0, 1)) AndAlso Lit(shown.GetPixel(5, 1)) AndAlso Lit(shown.GetPixel(6, 2)) AndAlso Not Lit(shown.GetPixel(3, 1)))
    Check("custom font: proportional text leaves out the leading columns and moves on by the advance", Lit(shown.GetPixel(0, 9)) AndAlso Lit(shown.GetPixel(1, 10)) AndAlso Not Lit(shown.GetPixel(2, 9)) AndAlso Lit(shown.GetPixel(3, 9)) AndAlso Lit(shown.GetPixel(4, 10)) AndAlso Not Lit(shown.GetPixel(5, 9)))
    Check("custom font: scaled text draws each pixel as a block", Lit(shown.GetPixel(2, 18)) AndAlso Lit(shown.GetPixel(5, 21)) AndAlso Not Lit(shown.GetPixel(1, 18)) AndAlso Not Lit(shown.GetPixel(6, 18)))

    Dim sizes = ""
    RunHeadless(64, 32, Sub(g, n)
                          g.Font = gf
                          sizes = g.GetTextSize("AA").x & "x" & g.GetTextSize("AA").y & " " & g.GetTextSizeProp("AA").x & "x" & g.GetTextSizeProp("AA" & vbLf & "B").y & " " & g.GetTextSize("A" & vbTab & "A").x & " " & g.TextColumns & "x" & g.TextRows
                        End Sub)
    Check("custom font: text sizes use the cell, the advances, the line height and the tab", sizes = "8x4 6x8 24 16x8")

    ' An offset moves the glyph, in canvas and decal text
    Dim lowered As New Sprite(8, 4)
    lowered.SetPixel(0, 0, ink)
    Dim hung = PgeFont.FromGrid(lowered, 4, 4, 65)
    hung.SetGlyph(65, 0, 0, 4, 4, offsetX:=3, offsetY:=5)
    Dim moved = RunHeadless(32, 32, Sub(g, n)
                                      g.Clear(Presets.Black)
                                      g.Font = hung
                                      g.DrawString(2, 2, "A", Presets.White)
                                      g.DrawStringDecal(New Vf2d(16, 2), "A", Presets.White, New Vf2d(1, 1))
                                    End Sub)
    Check("custom font: an offset moves the glyph on the canvas", Lit(moved.GetPixel(2 + 3, 2 + 5)) AndAlso Not Lit(moved.GetPixel(2, 2)))
    Check("custom font: an offset moves the glyph as a decal", Lit(moved.GetPixel(16 + 3, 2 + 5)) AndAlso Not Lit(moved.GetPixel(16, 2)))
  End Sub

  Private Function InkRows(font As PgeFont, code As Integer) As String
    Dim glyph As Glyph
    font.TryGetGlyph(code, glyph)
    Dim sb As New StringBuilder
    For row = 0 To glyph.SourceHeight - 1
      Dim bits = 0
      For column = 0 To 7
        If font.Atlas.GetPixel(glyph.SourceX + column, glyph.SourceY + row).A > 0 Then bits = bits Or (1 << column)
      Next
      sb.Append(bits.ToString("X2"))
    Next
    Return sb.ToString()
  End Function

  Private Sub DosFontChecks()
    Dim cga = PgeFont.Cga()
    Dim ega = PgeFont.Ega()
    Dim vga = PgeFont.Vga()
    Check("dos fonts: the cell sizes are 8x8, 8x14 and 8x16", cga.CellHeight = 8 AndAlso ega.CellHeight = 14 AndAlso vga.CellHeight = 16 AndAlso cga.CellWidth = 8 AndAlso vga.CellWidth = 8)
    Check("dos fonts: the atlases are 16 by 16 cells", cga.Atlas.Height = 128 AndAlso ega.Atlas.Height = 224 AndAlso vga.Atlas.Height = 256 AndAlso vga.Atlas.Width = 128)
    Dim all = True
    For Each f In {cga, ega, vga}
      Dim glyph As Glyph
      For code = 0 To 255
        If Not f.TryGetGlyph(code, glyph) Then all = False
      Next
    Next
    Check("dos fonts: every one of the 256 slots has a glyph", all)
    Check("dos fonts: they use the code page 437 encoding", cga.Encoding = FontEncoding.Cp437 AndAlso PgeFont.Builtin().Encoding = FontEncoding.Identity)
    Check("dos fonts: the 8x8 A is the IBM one", InkRows(cga, 65) = "0C1E33333F333300")
    Check("dos fonts: the 8x16 A is the IBM one", InkRows(vga, 65) = "0000081C3663637F6363636300000000")
    Check("dos fonts: the full block is solid and the space is empty", InkRows(vga, &HDB) = New String("F"c, 32) AndAlso InkRows(vga, 32) = New String("0"c, 32) AndAlso InkRows(ega, &HDB) = New String("F"c, 28))
    Check("dos fonts: the bullet and the circle are drawn", InkRows(cga, 7) = "0000183C3C180000" AndAlso InkRows(cga, 9) = "003C664242663C00")
    Check("dos fonts: no glyph other than null, space and nbsp is empty", NoBlanks(vga))
    Check("dos fonts: each call makes a font of its own", Not Object.ReferenceEquals(PgeFont.Vga(), PgeFont.Vga()) AndAlso Not Object.ReferenceEquals(PgeFont.Vga().Atlas, PgeFont.Vga().Atlas))

    ' code page 437
    Check("cp437: the space to ~ are themselves", vga.CodeOf("A"c) = 65 AndAlso vga.CodeOf(" "c) = 32 AndAlso vga.CodeOf("~"c) = 126)
    Check("cp437: accented letters and box drawing go to their slots", vga.CodeOf(ChrW(&HE9)) = &H82 AndAlso vga.CodeOf(ChrW(&H2591)) = &HB0 AndAlso vga.CodeOf(ChrW(&H2588)) = &HDB AndAlso vga.CodeOf(ChrW(&H2554)) = &HC9 AndAlso vga.CodeOf(ChrW(&H3A9)) = &HEA)
    Check("cp437: the faces and symbols have the slots 1 to 31", vga.CodeOf(ChrW(&H263A)) = 1 AndAlso vga.CodeOf(ChrW(&H25BC)) = &H1F AndAlso vga.CodeOf(ChrW(&H2302)) = 127 AndAlso vga.CodeOf(ChrW(&HA0)) = 255)
    Check("cp437: line ends, tabs and characters it has no slot for have none", vga.CodeOf(ChrW(13)) = -1 AndAlso vga.CodeOf(ChrW(10)) = -1 AndAlso vga.CodeOf(ChrW(9)) = -1 AndAlso vga.CodeOf(ChrW(300)) = -1 AndAlso vga.CodeOf(ChrW(&HFFFF)) = -1 AndAlso vga.CodeOf(ChrW(127)) = -1)
    Dim seen As New HashSet(Of Char)
    Dim roundTrip = True
    For slot = 0 To 255
      Dim c = PgeFont.Cp437Character(slot)
      seen.Add(c)
      If slot <> 0 AndAlso vga.CodeOf(c) <> slot Then roundTrip = False
    Next
    Check("cp437: the 256 slots have 256 different characters and each finds its way back", seen.Count = 256 AndAlso roundTrip AndAlso vga.CodeOf(PgeFont.Cp437Character(0)) = 0)
    Dim threw = False
    Try
      PgeFont.Cp437Character(256)
    Catch ex As ArgumentOutOfRangeException
      threw = True
    End Try
    Check("cp437: a slot above 255 is refused", threw)
    Dim plain = PgeFont.Builtin()
    Check("encoding: the built in font maps a character to its own code", plain.CodeOf("A"c) = 65 AndAlso plain.CodeOf(ChrW(300)) = 300 AndAlso plain.CodeOf(ChrW(&HE9)) = &HE9)

    ' the engine's font
    Dim sizes As String = ""
    Dim cols = 0, rows = 0
    Dim defaultOk = False
    Dim nullThrew = False
    Dim withE As Sprite = Nothing, withoutE As Sprite = Nothing
    Dim tvLastRow = -1
    RunHeadless(640, 400, Sub(g, n)
                            If n = 1 Then
                              defaultOk = g.Font.CellHeight = 8 AndAlso g.TextColumns = 80 AndAlso g.TextRows = 50
                              g.Font = PgeFont.Vga()
                              sizes = g.GetTextSize("ab").x & "x" & g.GetTextSize("ab").y & " " & g.GetTextSizeProp("ab" & vbLf & "c").x & "x" & g.GetTextSizeProp("ab" & vbLf & "c").y
                              cols = g.TextColumns : rows = g.TextRows
                              Try
                                g.Font = Nothing
                              Catch ex As ArgumentNullException
                                nullThrew = True
                              End Try
                            End If
                          End Sub)
    Check("engine font: it starts as the built in 8x8 and the text grid follows the font", defaultOk)
    Check("engine font: with the VGA font text sizes follow it", sizes = "16x16 16x32")
    Check("engine font: the VGA font on 640x400 is an 80 by 25 text screen", cols = 80 AndAlso rows = 25)
    Check("engine font: a font of Nothing is refused", nullThrew)

    Dim shown = RunHeadless(160, 120, Sub(g, n)
                                        g.Clear(Presets.Black)
                                        g.Font = PgeFont.Vga()
                                        g.DrawString(0, 0, ChrW(&H2588) & "A" & ChrW(&HE9), Presets.White)
                                        g.DrawStringProp(0, 20, ChrW(&H2588), Presets.White)
                                        g.DrawStringDecal(New Vf2d(0, 40), ChrW(&H2588), Presets.White, New Vf2d(1, 1))
                                      End Sub)
    Check("engine font: the VGA full block fills 8 by 16 pixels, canvas and decal", Lit(shown.GetPixel(0, 0)) AndAlso Lit(shown.GetPixel(7, 15)) AndAlso Not Lit(shown.GetPixel(0, 16)) AndAlso Lit(shown.GetPixel(0, 35)) AndAlso Lit(shown.GetPixel(7, 51)) AndAlso Not Lit(shown.GetPixel(0, 56)) AndAlso Lit(shown.GetPixel(2, 41)))
    Check("engine font: the characters after the block are drawn in the next cells", Lit(shown.GetPixel(10, 4)) AndAlso Lit(shown.GetPixel(9, 8)) AndAlso Lit(shown.GetPixel(8, 8)) AndAlso Not Lit(shown.GetPixel(15, 8)) AndAlso LitIn(shown, 16, 0, 24, 16) AndAlso Not LitIn(shown, 24, 0, 32, 16))

    ' The glyphs are the right way round, not mirrored: the tables hold the left pixel in bit 0 (checked by eye in a window, which the row-for-row golden checks above could not do)
    Dim facing = RunHeadless(160, 120, Sub(g, n)
                                         g.Clear(Presets.Black)
                                         g.Font = PgeFont.Vga()
                                         g.DrawString(0, 0, "AL", Presets.White)
                                         g.Font = PgeFont.Cga()
                                         g.DrawString(0, 40, "AL", Presets.White)
                                       End Sub)
    Check("engine font: the VGA A has its point in the middle column and its legs apart", Lit(facing.GetPixel(3, 2)) AndAlso Not Lit(facing.GetPixel(4, 2)) AndAlso Not Lit(facing.GetPixel(2, 2)) AndAlso Lit(facing.GetPixel(0, 8)) AndAlso Lit(facing.GetPixel(6, 8)))
    Check("engine font: the VGA L has its stem on the left and its foot to the right", Lit(facing.GetPixel(9, 3)) AndAlso Not Lit(facing.GetPixel(14, 3)) AndAlso Lit(facing.GetPixel(12, 11)))
    Check("engine font: the CGA A is centered too, and its L has the stem on the left", Lit(facing.GetPixel(3, 41)) AndAlso Not Lit(facing.GetPixel(5, 40)) AndAlso Lit(facing.GetPixel(9, 41)) AndAlso Not Lit(facing.GetPixel(14, 41)))

    Dim viewed = RunHeadless(160, 120, Sub(g, n)
                                         g.Clear(Presets.Black)
                                         g.Font = PgeFont.Vga()
                                         Dim tv As New TransformedView
                                         tv.Initialise(New Vi2d(160, 120))
                                         tv.DrawString(New Vf2d(0, 0), ChrW(&H2588), Presets.White, New Vf2d(1, 1))
                                       End Sub)
    Check("engine font: TransformedView text follows the font too", Lit(viewed.GetPixel(0, 0)) AndAlso Lit(viewed.GetPixel(7, 15)) AndAlso Not Lit(viewed.GetPixel(0, 16)))
  End Sub

  Private Function LitIn(s As Sprite, x0 As Integer, y0 As Integer, x1 As Integer, y1 As Integer) As Boolean
    For y = y0 To y1 - 1
      For x = x0 To x1 - 1
        If Lit(s.GetPixel(x, y)) Then Return True
      Next
    Next
    Return False
  End Function

  Private Function NoBlanks(font As PgeFont) As Boolean
    For code = 1 To 254
      If code <> 32 AndAlso InkRows(font, code).Trim("0"c).Length = 0 Then Return False
    Next
    Return True
  End Function

  Public Sub Run()
    FontTypeChecks()
    DosFontChecks()
    CustomFontChecks()
    Dim text = Corpus()
    Dim hello = "Hello, World!" & vbTab & "x" & vbLf & "second line, iiWW"
    Dim alpha As New Pixel(255, 128, 0, 128)
    Dim cyan As New Pixel(0, 255, 255, 255)
    Dim one As New Vf2d(1, 1)

    Dim cases As New List(Of Tuple(Of String, String))
    Dim add = Sub(name As String, hash As String) cases.Add(Tuple.Create(name, hash))

    add("mono scale 1", Frame(Sub(g) g.DrawString(0, 0, text, Presets.White, 1)))
    add("mono scale 2", Frame(Sub(g) g.DrawString(3, 5, text, Presets.White, 2)))
    add("mono alpha scale 3", Frame(Sub(g) g.DrawString(5, 7, hello, alpha, 3)))
    add("mono doubles", Frame(Sub(g) g.DrawString(4.9, 6.2, hello, cyan, 1)))
    add("prop scale 1", Frame(Sub(g) g.DrawStringProp(0, 0, text, Presets.White, 1)))
    add("prop scale 2", Frame(Sub(g) g.DrawStringProp(3, 5, text, Presets.White, 2)))
    add("prop alpha scale 3", Frame(Sub(g) g.DrawStringProp(5, 7, hello, alpha, 3)))
    add("decal mono", Frame(Sub(g) g.DrawStringDecal(New Vf2d(3.5F, 4.25F), text, Presets.White, one)))
    add("decal mono scaled", Frame(Sub(g) g.DrawStringDecal(New Vf2d(3.5F, 4.25F), hello, cyan, New Vf2d(2.5F, 1.5F))))
    add("decal mono small", Frame(Sub(g) g.DrawStringDecal(New Vf2d(10, 10), hello, alpha, New Vf2d(0.5F, 0.5F))))
    add("decal prop", Frame(Sub(g) g.DrawStringPropDecal(New Vf2d(3.5F, 4.25F), text, Presets.White, one)))
    add("decal prop scaled", Frame(Sub(g) g.DrawStringPropDecal(New Vf2d(3.5F, 4.25F), hello, cyan, New Vf2d(2.5F, 1.5F))))
    add("decal prop small", Frame(Sub(g) g.DrawStringPropDecal(New Vf2d(10, 10), hello, alpha, New Vf2d(0.5F, 0.5F))))
    add("decal rotated", Frame(Sub(g) g.DrawRotatedStringDecal(New Vf2d(300, 200), hello, 0.7F, New Vf2d(0, 0), cyan, New Vf2d(1.5F, 1.5F))))
    add("decal rotated centered", Frame(Sub(g) g.DrawRotatedStringDecal(New Vf2d(300, 200), "Rotated" & vbLf & "text", 2.1F, New Vf2d(20, 8), Presets.White, one)))
    add("decal rotated prop", Frame(Sub(g) g.DrawRotatedStringPropDecal(New Vf2d(300, 200), hello, 0.7F, New Vf2d(0, 0), cyan, New Vf2d(1.5F, 1.5F))))
    add("decal rotated prop centered", Frame(Sub(g) g.DrawRotatedStringPropDecal(New Vf2d(300, 200), "Rotated" & vbLf & "text", 2.1F, New Vf2d(20, 8), Presets.White, one)))

    Dim sizeText = ""
    RunHeadless(64, 48, Sub(g, n)
                          If n = 1 Then sizeText = Sizes(g)
                        End Sub)
    add("text sizes", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sizeText))).Substring(0, 16))

    Dim expected As New Dictionary(Of String, String) From {
      {"mono scale 1", "4E8BD8EBA01E0998"},
      {"mono scale 2", "89B46E2FC19C49CE"},
      {"mono alpha scale 3", "44BFC21247849D29"},
      {"mono doubles", "D9351AAD38EC8479"},
      {"prop scale 1", "976B5560217AE2FB"},
      {"prop scale 2", "3DD9192CA9E95D45"},
      {"prop alpha scale 3", "8BB0AB16AEA025E4"},
      {"decal mono", "FFFBE5DFDA4CD1D7"},
      {"decal mono scaled", "7B6F79738EF84B23"},
      {"decal mono small", "8C4EB9650A67F13A"},
      {"decal prop", "328EC931A2A0D778"},
      {"decal prop scaled", "9626E4439051EA74"},
      {"decal prop small", "924AF05F6423D8B1"},
      {"decal rotated", "D58C12AFE4D416EB"},
      {"decal rotated centered", "001C021A4D248CF6"},
      {"decal rotated prop", "2F8C63D6E5719813"},
      {"decal rotated prop centered", "6E1702FB2BA9DA67"},
      {"text sizes", "61B56C92BA15E49E"}
    }

    For Each c In cases
      Dim want As String = Nothing
      If expected.TryGetValue(c.Item1, want) Then
        Check("font golden: " & c.Item1, want = c.Item2)
      Else
        Console.WriteLine("      {""" & c.Item1 & """, """ & c.Item2 & """},")
        Check("font golden: " & c.Item1 & " (no expected value yet)", False)
      End If
    Next
  End Sub

End Module
