''' <summary>Where one character is in a font's atlas and how it is placed. See docs/FontDesign.md.</summary>
Public Structure Glyph

  ''' <summary>True for a character the font has; the default (empty) glyph is not one.</summary>
  Public Defined As Boolean
  ''' <summary>The glyph's rectangle in the atlas: the whole cell for a bitmap font, the tight bitmap for an outline font.</summary>
  Public SourceX As Integer, SourceY As Integer, SourceWidth As Integer, SourceHeight As Integer
  ''' <summary>Columns of the rectangle left out on the left when text is drawn proportionally.</summary>
  Public Leading As Integer
  ''' <summary>Columns drawn when text is drawn proportionally (after <see cref="Leading"/>).</summary>
  Public PropWidth As Integer
  ''' <summary>How far the pen moves after the character when text is drawn proportionally.</summary>
  Public PropAdvance As Integer
  ''' <summary>How far the pen moves after the character when text is drawn in fixed cells.</summary>
  Public MonoAdvance As Integer
  ''' <summary>Added to the pen position when the glyph is drawn (0, 0 for a bitmap font, the bearing for an outline font).</summary>
  Public OffsetX As Integer, OffsetY As Integer

End Structure

''' <summary>How a character of a string is turned into a slot of a font.</summary>
Public Enum FontEncoding
  ''' <summary>The character code is the slot (characters above 255 have none).</summary>
  Identity
  ''' <summary>The DOS code page 437: the characters from the space to ~ are themselves, and the Unicode characters the DOS font shows (accented letters, box drawing, blocks, the faces and card suits) go to the slots they have there.</summary>
  Cp437
End Enum

''' <summary>Makes the glyphs of a font when text asks for them (an outline font that draws a character into the atlas the first time it is used).</summary>
Public Interface IGlyphSource

  ''' <summary>
  ''' Called by <see cref="PgeFont.TryGetGlyph"/> for a code the font has no glyph for. Put the character's pixels into the atlas with
  ''' <see cref="PgeFont.TryAddBitmap"/> and fill <paramref name="glyph"/>; return False when the character has no glyph (it is asked for only once).
  ''' </summary>
  Function TryCreateGlyph(font As PgeFont, code As Integer, ByRef glyph As Glyph) As Boolean

End Interface

''' <summary>A font: an atlas image and a table saying where each character is and how wide it is. The engine's own font is one.</summary>
Public Class PgeFont

  Private ReadOnly m_glyphs(255) As Glyph
  Private m_wideGlyphs As Dictionary(Of Integer, Glyph)
  Private m_missing As HashSet(Of Integer)
  Private m_decal As Decal
  Private m_atlas As Sprite
  Private m_atlasDirty As Boolean
  Private m_shelfX As Integer, m_shelfY As Integer, m_shelfHeight As Integer
  Private Const MaxAtlasSize As Integer = 4096

  ''' <summary>A font with no glyphs yet, drawn from <paramref name="atlas"/>: white (or any color with alpha) where there is ink.</summary>
  Public Sub New(name As String, cellWidth As Integer, cellHeight As Integer, atlas As Sprite)
    If atlas Is Nothing Then Throw New ArgumentNullException(NameOf(atlas))
    If cellWidth < 1 Then Throw New ArgumentOutOfRangeException(NameOf(cellWidth))
    If cellHeight < 1 Then Throw New ArgumentOutOfRangeException(NameOf(cellHeight))
    Me.Name = name
    Me.CellWidth = cellWidth
    Me.CellHeight = cellHeight
    LineHeight = cellHeight
    m_atlas = atlas
  End Sub

  ''' <summary>How characters of a string find their slot; <see cref="FontEncoding.Identity"/> unless set.</summary>
  Public Property Encoding As FontEncoding = FontEncoding.Identity

  ''' <summary>A name for messages.</summary>
  Public ReadOnly Property Name As String

  ''' <summary>Width of a fixed cell in pixels.</summary>
  Public ReadOnly Property CellWidth As Integer

  ''' <summary>Height of a fixed cell in pixels.</summary>
  Public ReadOnly Property CellHeight As Integer

  ''' <summary>How far the pen drops on a new line, in pixels (the cell's height unless set otherwise).</summary>
  Public Property LineHeight As Integer

  ''' <summary>How many cells a tab moves on.</summary>
  Public Property TabWidth As Integer = 4

  ''' <summary>The image all the glyphs are cut from. A pixel is ink where it is white (red above 0) and not clear (alpha above 0). A font that adds glyphs as they are used may replace it with a larger image.</summary>
  Public ReadOnly Property Atlas As Sprite
    Get
      Return m_atlas
    End Get
  End Property

  ''' <summary>True when the atlas holds coverage in its alpha (white pixels with an alpha between 0 and 255, as an outline font's edges have): text is then blended by it.</summary>
  Public Property AntiAliased As Boolean

  ''' <summary>Makes glyphs the font does not have yet; Nothing for a font whose glyphs are all set.</summary>
  Public Property GlyphSource As IGlyphSource

  ''' <summary>The slot a character is drawn from in this font, or -1 when it has none.</summary>
  Public Function CodeOf(c As Char) As Integer
    If Encoding = FontEncoding.Cp437 Then
      Dim code = AscW(c)
      If code >= 32 AndAlso code <= 126 Then Return code
      Dim slot As Integer
      Return If(s_cp437Slots.TryGetValue(c, slot), slot, -1)
    End If
    Return AscW(c)
  End Function

  ''' <summary>The character that is drawn from a slot (0 to 255) of a code page 437 font: for QB's CHR$(n) in a font that shows the DOS characters.</summary>
  Public Shared Function Cp437Character(slot As Integer) As Char
    If slot < 0 OrElse slot > 255 Then Throw New ArgumentOutOfRangeException(NameOf(slot))
    Return ChrW(s_cp437(slot))
  End Function

  ' What Unicode character each slot of the DOS font shows (the faces and symbols of 0 to 31, the house at 127, then the high half of the code page)
  Private Shared ReadOnly s_cp437 As Integer() = {
    &H0000, &H263A, &H263B, &H2665, &H2666, &H2663, &H2660, &H2022,
    &H25D8, &H25CB, &H25D9, &H2642, &H2640, &H266A, &H266B, &H263C,
    &H25BA, &H25C4, &H2195, &H203C, &H00B6, &H00A7, &H25AC, &H21A8,
    &H2191, &H2193, &H2192, &H2190, &H221F, &H2194, &H25B2, &H25BC,
    &H0020, &H0021, &H0022, &H0023, &H0024, &H0025, &H0026, &H0027,
    &H0028, &H0029, &H002A, &H002B, &H002C, &H002D, &H002E, &H002F,
    &H0030, &H0031, &H0032, &H0033, &H0034, &H0035, &H0036, &H0037,
    &H0038, &H0039, &H003A, &H003B, &H003C, &H003D, &H003E, &H003F,
    &H0040, &H0041, &H0042, &H0043, &H0044, &H0045, &H0046, &H0047,
    &H0048, &H0049, &H004A, &H004B, &H004C, &H004D, &H004E, &H004F,
    &H0050, &H0051, &H0052, &H0053, &H0054, &H0055, &H0056, &H0057,
    &H0058, &H0059, &H005A, &H005B, &H005C, &H005D, &H005E, &H005F,
    &H0060, &H0061, &H0062, &H0063, &H0064, &H0065, &H0066, &H0067,
    &H0068, &H0069, &H006A, &H006B, &H006C, &H006D, &H006E, &H006F,
    &H0070, &H0071, &H0072, &H0073, &H0074, &H0075, &H0076, &H0077,
    &H0078, &H0079, &H007A, &H007B, &H007C, &H007D, &H007E, &H2302,
    &H00C7, &H00FC, &H00E9, &H00E2, &H00E4, &H00E0, &H00E5, &H00E7,
    &H00EA, &H00EB, &H00E8, &H00EF, &H00EE, &H00EC, &H00C4, &H00C5,
    &H00C9, &H00E6, &H00C6, &H00F4, &H00F6, &H00F2, &H00FB, &H00F9,
    &H00FF, &H00D6, &H00DC, &H00A2, &H00A3, &H00A5, &H20A7, &H0192,
    &H00E1, &H00ED, &H00F3, &H00FA, &H00F1, &H00D1, &H00AA, &H00BA,
    &H00BF, &H2310, &H00AC, &H00BD, &H00BC, &H00A1, &H00AB, &H00BB,
    &H2591, &H2592, &H2593, &H2502, &H2524, &H2561, &H2562, &H2556,
    &H2555, &H2563, &H2551, &H2557, &H255D, &H255C, &H255B, &H2510,
    &H2514, &H2534, &H252C, &H251C, &H2500, &H253C, &H255E, &H255F,
    &H255A, &H2554, &H2569, &H2566, &H2560, &H2550, &H256C, &H2567,
    &H2568, &H2564, &H2565, &H2559, &H2558, &H2552, &H2553, &H256B,
    &H256A, &H2518, &H250C, &H2588, &H2584, &H258C, &H2590, &H2580,
    &H03B1, &H00DF, &H0393, &H03C0, &H03A3, &H03C3, &H00B5, &H03C4,
    &H03A6, &H0398, &H03A9, &H03B4, &H221E, &H03C6, &H03B5, &H2229,
    &H2261, &H00B1, &H2265, &H2264, &H2320, &H2321, &H00F7, &H2248,
    &H00B0, &H2219, &H00B7, &H221A, &H207F, &H00B2, &H25A0, &H00A0}

  ' The slot of every character that is not simply itself (the space to ~)
  Private Shared ReadOnly s_cp437Slots As Dictionary(Of Char, Integer) = BuildCp437Slots()

  Private Shared Function BuildCp437Slots() As Dictionary(Of Char, Integer)
    Dim map As New Dictionary(Of Char, Integer)
    For slot = 0 To 255
      If slot < 32 OrElse slot > 126 Then map(ChrW(s_cp437(slot))) = slot
    Next
    Return map
  End Function

  ''' <summary>Sets the glyph for a character code from 0 to 65535 (the engine's own fonts use 0 to 255).</summary>
  ''' <exception cref="ArgumentOutOfRangeException">The code is outside 0 to 65535, the rectangle is not inside the atlas, or a width or advance is negative.</exception>
  Public Sub SetGlyph(code As Integer, glyph As Glyph)
    If code < 0 OrElse code > 65535 Then Throw New ArgumentOutOfRangeException(NameOf(code))
    If glyph.SourceX < 0 OrElse glyph.SourceY < 0 OrElse glyph.SourceWidth < 0 OrElse glyph.SourceHeight < 0 OrElse
       glyph.SourceX + glyph.SourceWidth > Atlas.Width OrElse glyph.SourceY + glyph.SourceHeight > Atlas.Height Then
      Throw New ArgumentOutOfRangeException(NameOf(glyph), "The rectangle of the glyph is not inside the atlas.")
    End If
    ' (columns past the rectangle read the pixels next to it, as the engine's own font does for a few letters: so only a negative count is wrong)
    If glyph.Leading < 0 OrElse glyph.PropWidth < 0 Then Throw New ArgumentOutOfRangeException(NameOf(glyph), "Leading and PropWidth cannot be negative.")
    If glyph.PropAdvance < 0 OrElse glyph.MonoAdvance < 0 Then Throw New ArgumentOutOfRangeException(NameOf(glyph), "An advance cannot be negative.")
    glyph.Defined = True
    If code <= 255 Then
      m_glyphs(code) = glyph
    Else
      If m_wideGlyphs Is Nothing Then m_wideGlyphs = New Dictionary(Of Integer, Glyph)
      m_wideGlyphs(code) = glyph
    End If
  End Sub

  ''' <summary>Sets the glyph for a character code from a rectangle of the atlas.</summary>
  ''' <param name="code">The character code, 0 to 65535.</param>
  ''' <param name="sourceX">Left of the rectangle in the atlas.</param>
  ''' <param name="sourceY">Top of the rectangle in the atlas.</param>
  ''' <param name="width">Width of the rectangle.</param>
  ''' <param name="height">Height of the rectangle.</param>
  ''' <param name="leading">Columns of the rectangle left out on the left in proportional text (0).</param>
  ''' <param name="propWidth">Columns drawn in proportional text; -1 for all of the rectangle after the leading columns.</param>
  ''' <param name="propAdvance">How far proportional text moves on; -1 for the same as <paramref name="propWidth"/>.</param>
  ''' <param name="monoAdvance">How far fixed-width text moves on; -1 for <see cref="CellWidth"/>.</param>
  ''' <param name="offsetX">Added to the pen's x when the glyph is drawn (to hang an icon below the line, say).</param>
  ''' <param name="offsetY">Added to the pen's y when the glyph is drawn.</param>
  Public Sub SetGlyph(code As Integer, sourceX As Integer, sourceY As Integer, width As Integer, height As Integer,
                      Optional leading As Integer = 0, Optional propWidth As Integer = -1, Optional propAdvance As Integer = -1,
                      Optional monoAdvance As Integer = -1, Optional offsetX As Integer = 0, Optional offsetY As Integer = 0)
    Dim g As Glyph
    g.SourceX = sourceX : g.SourceY = sourceY : g.SourceWidth = width : g.SourceHeight = height
    g.Leading = leading
    g.PropWidth = If(propWidth < 0, width - leading, propWidth)
    g.PropAdvance = If(propAdvance < 0, g.PropWidth, propAdvance)
    g.MonoAdvance = If(monoAdvance < 0, CellWidth, monoAdvance)
    g.OffsetX = offsetX : g.OffsetY = offsetY
    SetGlyph(code, g)
  End Sub

  ''' <summary>
  ''' Makes a font from an image of equally sized cells, one character each, from left to right and top to bottom, starting at
  ''' <paramref name="firstCode"/>. Draw the characters white on a clear background (any pixel with red above 0 that is not clear is ink).
  ''' Every character is <paramref name="cellWidth"/> wide in both fixed and proportional text; <see cref="AutoSpace"/> narrows the proportional ones.
  ''' </summary>
  ''' <param name="atlas">The image, such as <c>New Sprite("font.png")</c>.</param>
  ''' <param name="cellWidth">Width of a cell.</param>
  ''' <param name="cellHeight">Height of a cell (and the line height).</param>
  ''' <param name="firstCode">The character code of the first cell (32, the space, by default).</param>
  ''' <param name="name">A name for the font.</param>
  ''' <exception cref="ArgumentException">The image is smaller than one cell.</exception>
  Public Shared Function FromGrid(atlas As Sprite, cellWidth As Integer, cellHeight As Integer, Optional firstCode As Integer = 32, Optional name As String = "Grid font") As PgeFont
    If atlas Is Nothing Then Throw New ArgumentNullException(NameOf(atlas))
    If firstCode < 0 OrElse firstCode > 255 Then Throw New ArgumentOutOfRangeException(NameOf(firstCode))
    Dim font As New PgeFont(name, cellWidth, cellHeight, atlas)
    Dim columns = atlas.Width \ cellWidth
    Dim rows = atlas.Height \ cellHeight
    If columns < 1 OrElse rows < 1 Then Throw New ArgumentException("The image is smaller than one cell.", NameOf(atlas))
    For index = 0 To columns * rows - 1
      Dim code = firstCode + index
      If code > 255 Then Exit For
      font.SetGlyph(code, (index Mod columns) * cellWidth, (index \ columns) * cellHeight, cellWidth, cellHeight)
    Next
    Return font
  End Function

  ''' <summary>
  ''' Sets the proportional width of every glyph from its ink: the blank columns on its left are left out, and the pen moves on by the ink plus
  ''' <paramref name="gap"/>. A glyph with no ink (a space) moves on by <paramref name="spaceWidth"/>. Fixed-width text is not changed.
  ''' </summary>
  ''' <param name="gap">Columns left between letters (1).</param>
  ''' <param name="spaceWidth">How far a glyph with no ink moves on; -1 for half the cell.</param>
  Public Sub AutoSpace(Optional gap As Integer = 1, Optional spaceWidth As Integer = -1)
    If gap < 0 Then Throw New ArgumentOutOfRangeException(NameOf(gap))
    For code = 0 To 255
      Dim g = m_glyphs(code)
      If Not g.Defined Then Continue For
      Dim first = -1, last = -1
      For x = 0 To g.SourceWidth - 1
        For y = 0 To g.SourceHeight - 1
          If IsInk(Atlas.GetPixel(g.SourceX + x, g.SourceY + y)) Then
            If first < 0 Then first = x
            last = x
            Exit For
          End If
        Next
      Next
      If first < 0 Then
        g.Leading = 0
        g.PropAdvance = If(spaceWidth < 0, Math.Max(1, CellWidth \ 2), spaceWidth)
        g.PropWidth = Math.Min(g.PropAdvance, g.SourceWidth)
      Else
        g.Leading = first
        g.PropAdvance = last - first + 1 + gap
        g.PropWidth = Math.Min(g.PropAdvance, g.SourceWidth - first)
      End If
      m_glyphs(code) = g
    Next
  End Sub

  ''' <summary>Finds the glyph for a character code, asking the <see cref="GlyphSource"/> if the font has none yet; False when there is none (a code below 0 or above 65535 never has one).</summary>
  Public Function TryGetGlyph(code As Integer, ByRef glyph As Glyph) As Boolean
    If code >= 0 AndAlso code <= 255 AndAlso m_glyphs(code).Defined Then
      glyph = m_glyphs(code)
      Return True
    End If
    If code > 255 AndAlso code <= 65535 AndAlso m_wideGlyphs IsNot Nothing AndAlso m_wideGlyphs.TryGetValue(code, glyph) Then Return True
    If GlyphSource IsNot Nothing AndAlso code >= 0 AndAlso code <= 65535 Then
      If m_missing Is Nothing OrElse Not m_missing.Contains(code) Then
        Dim made As Glyph
        If GlyphSource.TryCreateGlyph(Me, code, made) Then
          SetGlyph(code, made)
          made.Defined = True
          glyph = made
          Return True
        End If
        If m_missing Is Nothing Then m_missing = New HashSet(Of Integer)
        m_missing.Add(code)
      End If
    End If
    glyph = Nothing
    Return False
  End Function

  ''' <summary>
  ''' Copies a bitmap of coverage (one byte per pixel, row by row) into free room in the atlas as white pixels with that alpha, for a glyph
  ''' made on demand. The atlas is made larger (to 4096 by 4096 at most) when it is full. Returns where the bitmap went; False when there is no room left.
  ''' </summary>
  Public Function TryAddBitmap(width As Integer, height As Integer, coverage As Byte(), ByRef x As Integer, ByRef y As Integer) As Boolean
    If width < 1 OrElse height < 1 Then Throw New ArgumentOutOfRangeException(NameOf(width), "A bitmap needs a width and a height.")
    If coverage Is Nothing OrElse coverage.Length < width * height Then Throw New ArgumentException("The coverage has fewer bytes than the bitmap has pixels.", NameOf(coverage))
    If width + 1 > m_atlas.Width AndAlso Not ResizeAtlas(width + 1, m_atlas.Height) Then Return False
    If m_shelfX + width + 1 > m_atlas.Width Then
      m_shelfY += m_shelfHeight + 1
      m_shelfX = 0
      m_shelfHeight = 0
    End If
    If m_shelfY + height + 1 > m_atlas.Height Then
      Dim newHeight = m_atlas.Height
      Do While m_shelfY + height + 1 > newHeight
        newHeight *= 2
      Loop
      If Not ResizeAtlas(m_atlas.Width, newHeight) Then Return False
    End If
    x = m_shelfX
    y = m_shelfY
    For row = 0 To height - 1
      For column = 0 To width - 1
        m_atlas.SetPixel(x + column, y + row, New Pixel(255, 255, 255, coverage(row * width + column)))
      Next
    Next
    m_shelfX += width + 1
    m_shelfHeight = Math.Max(m_shelfHeight, height)
    m_atlasDirty = True
    Return True
  End Function

  ' A larger atlas with the same pixels in the same places; the decal is made again from it
  Private Function ResizeAtlas(width As Integer, height As Integer) As Boolean
    If width > MaxAtlasSize OrElse height > MaxAtlasSize Then Return False
    Dim larger As New Sprite(width, height)
    Dim clear As New Pixel(0, 0, 0, 0)
    For y = 0 To height - 1
      For x = 0 To width - 1
        larger.SetPixel(x, y, If(x < m_atlas.Width AndAlso y < m_atlas.Height, m_atlas.GetPixel(x, y), clear))
      Next
    Next
    m_atlas = larger
    m_decal = Nothing
    Return True
  End Function

  ' A pixel of the atlas that is part of a character: white (any red above 0, as the built in sheet and GetFontSprite have always said) and not clear
  Friend Shared Function IsInk(p As Pixel) As Boolean
    Return p.R > 0 AndAlso p.A > 0
  End Function

  ' The atlas as a decal: white where there is ink, clear elsewhere; made when first drawn
  Friend Function GetDecal() As Decal
    If AntiAliased Then
      ' the atlas is already white with the coverage as its alpha, so the decal shows it as it is
      If m_decal Is Nothing Then
        m_decal = New Decal(m_atlas)
        m_atlasDirty = False
      ElseIf m_atlasDirty Then
        m_decal.Update()
        m_atlasDirty = False
      End If
      Return m_decal
    End If
    If m_decal Is Nothing Then
      Dim sprite As New Sprite(Atlas.Width, Atlas.Height)
      For y = 0 To sprite.Height - 1
        For x = 0 To sprite.Width - 1
          Dim p = Atlas.GetPixel(x, y)
          sprite.SetPixel(x, y, If(IsInk(p), New Pixel(255, 255, 255, p.A), New Pixel(255, 255, 255, 0)))
        Next
      Next
      m_decal = New Decal(sprite)
    End If
    Return m_decal
  End Function

  ''' <summary>A new copy of the engine's own font (the 8x8 one of olcPixelGameEngine): the characters from the space to ~, in a 128x48 sheet.</summary>
  Public Shared Function Builtin() As PgeFont

    Dim data As String = ""
    data &= "?Q`0001oOch0o01o@F40o0<AGD4090LAGD<090@A7ch0?00O7Q`0600>00000000"
    data &= "O000000nOT0063Qo4d8>?7a14Gno94AA4gno94AaOT0>o3`oO400o7QN00000400"
    data &= "Of80001oOg<7O7moBGT7O7lABET024@aBEd714AiOdl717a_=TH013Q>00000000"
    data &= "720D000V?V5oB3Q_HdUoE7a9@DdDE4A9@DmoE4A;Hg]oM4Aj8S4D84@`00000000"
    data &= "OaPT1000Oa`^13P1@AI[?g`1@A=[OdAoHgljA4Ao?WlBA7l1710007l100000000"
    data &= "ObM6000oOfMV?3QoBDD`O7a0BDDH@5A0BDD<@5A0BGeVO5ao@CQR?5Po00000000"
    data &= "Oc``000?Ogij70PO2D]??0Ph2DUM@7i`2DTg@7lh2GUj?0TO0C1870T?00000000"
    data &= "70<4001o?P<7?1QoHg43O;`h@GT0@:@LB@d0>:@hN@L0@?aoN@<0O7ao0000?000"
    data &= "OcH0001SOglLA7mg24TnK7ln24US>0PL24U140PnOgl0>7QgOcH0K71S0000A000"
    data &= "00H00000@Dm1S007@DUSg00?OdTnH7YhOfTL<7Yh@Cl0700?@Ah0300700000000"
    data &= "<008001QL00ZA41a@6HnI<1i@FHLM81M@@0LG81?O`0nC?Y7?`0ZA7Y300080000"
    data &= "O`082000Oh0827mo6>Hn?Wmo?6HnMb11MP08@C11H`08@FP0@@0004@000000000"
    data &= "00P00001Oab00003OcKP0006@6=PMgl<@440MglH@000000`@000001P00000000"
    data &= "Ob@8@@00Ob@8@Ga13R@8Mga172@8?PAo3R@827QoOb@820@0O`0007`0000007P0"
    data &= "O`000P08Od400g`<3V=P0G`673IP0`@3>1`00P@6O`P00g`<O`000GP800000000"
    data &= "?P9PL020O`<`N3R0@E4HC7b0@ET<ATB0@@l6C4B0O`H3N7b0?P01L3R000000020"

    Dim sheet As New Sprite(128, 48)

    Dim px = 0, py = 0
    For b = 0 To 1023 Step 4

      Dim sym1 = AscW(data(b + 0)) - 48
      Dim sym2 = AscW(data(b + 1)) - 48
      Dim sym3 = AscW(data(b + 2)) - 48
      Dim sym4 = AscW(data(b + 3)) - 48
      Dim r = sym1 << 18 Or sym2 << 12 Or sym3 << 6 Or sym4

      For i = 0 To 23
        Dim k = If((r And (1 << i)) <> 0, 255, 0)
        sheet.SetPixel(px, py, New Pixel(k, k, k, k))
        py += 1
        If py = 48 Then
          px += 1 : py = 0
        End If
      Next

    Next

    ' One byte per character: the columns left out on the left (high nibble) and the columns drawn, which is also how far the pen moves (low nibble)
    Dim spacing As Byte() = {
      &H3, &H25, &H16, &H8, &H7, &H8, &H8, &H4, &H15, &H15, &H8, &H7, &H15, &H7, &H24, &H8,
      &H8, &H17, &H8, &H8, &H8, &H8, &H8, &H8, &H8, &H8, &H24, &H15, &H6, &H7, &H16, &H17,
      &H8, &H8, &H8, &H8, &H8, &H8, &H8, &H8, &H8, &H17, &H8, &H8, &H17, &H8, &H8, &H8,
      &H8, &H8, &H8, &H8, &H17, &H8, &H8, &H8, &H8, &H17, &H8, &H15, &H8, &H15, &H8, &H8,
      &H24, &H18, &H17, &H17, &H17, &H17, &H17, &H17, &H17, &H33, &H17, &H17, &H33, &H18, &H17, &H17,
      &H17, &H17, &H17, &H17, &H7, &H17, &H17, &H18, &H18, &H17, &H17, &H7, &H33, &H7, &H8, &H0}

    Dim font As New PgeFont("Built in 8x8", 8, 8, sheet)
    For index = 0 To 95
      Dim g As Glyph
      g.SourceX = (index Mod 16) * 8
      g.SourceY = (index \ 16) * 8
      g.SourceWidth = 8
      g.SourceHeight = 8
      g.Leading = spacing(index) >> 4
      g.PropWidth = spacing(index) And 15
      g.PropAdvance = g.PropWidth
      g.MonoAdvance = 8
      font.SetGlyph(32 + index, g)
    Next
    Return font

  End Function

  ''' <summary>A new 8x8 font with the IBM CGA characters (code page 437, all 256 slots).</summary>
  Public Shared Function Cga() As PgeFont
    Return CreateDos("CGA 8x8", 8, DosFontData.Cga8x8)
  End Function

  ''' <summary>A new 8x14 font with the IBM EGA characters (code page 437, all 256 slots).</summary>
  Public Shared Function Ega() As PgeFont
    Return CreateDos("EGA 8x14", 14, DosFontData.Ega8x14)
  End Function

  ''' <summary>A new 8x16 font with the IBM VGA characters (code page 437, all 256 slots).</summary>
  Public Shared Function Vga() As PgeFont
    Return CreateDos("VGA 8x16", 16, DosFontData.Vga8x16)
  End Function

  ' A DOS font: 256 cells in a 16 by 16 grid, eight pixels wide, one glyph per cell, all the same width
  Private Shared Function CreateDos(name As String, rows As Integer, data As String()) As PgeFont
    Dim atlas As New Sprite(128, 16 * rows)
    Dim ink As New Pixel(255, 255, 255, 255)
    Dim clear As New Pixel(0, 0, 0, 0)
    Dim font As New PgeFont(name, 8, rows, atlas) With {.Encoding = FontEncoding.Cp437}
    For code = 0 To 255
      Dim cellX = (code Mod 16) * 8
      Dim cellY = (code \ 16) * rows
      For row = 0 To rows - 1
        Dim bits = Convert.ToInt32(data(code).Substring(row * 2, 2), 16)
        For column = 0 To 7
          atlas.SetPixel(cellX + column, cellY + row, If((bits And (&H80 >> column)) <> 0, ink, clear))
        Next
      Next
      Dim g As Glyph
      g.SourceX = cellX
      g.SourceY = cellY
      g.SourceWidth = 8
      g.SourceHeight = rows
      g.PropWidth = 8
      g.PropAdvance = 8
      g.MonoAdvance = 8
      font.SetGlyph(code, g)
    Next
    Return font
  End Function

End Class
