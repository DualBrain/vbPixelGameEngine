' TrueType text for vbPixelGameEngine, as an extension: it turns a .ttf file into a PgeFont at one pixel size.
'
'   Imports VbPixelGameEngine.TrueType
'   ...
'   Font = TrueTypeFont.Load("C:\Windows\Fonts\arial.ttf", 24)       ' in OnUserCreate (or any time)
'   DrawStringProp(10, 10, "Hello, world", Presets.White)             ' the same calls as for any font, also as decals
'
' A glyph is drawn into the font's atlas the first time a character is used, so any character in the font's table (up to 65535) can be
' drawn without making them all first. Outlines only (.ttf): no .otf/CFF, no hinting, no kerning, no combining marks.
' Positions are whole pixels, so measuring and drawing always agree.

Imports System.IO

Namespace Global.VbPixelGameEngine.TrueType

  ''' <summary>Makes a <see cref="PgeFont"/> from a TrueType file; assign it to <see cref="PixelGameEngine.Font"/> to draw with it.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public NotInheritable Class TrueTypeFont

    Private Sub New()
    End Sub

    ''' <summary>Reads a .ttf file and makes a font of it at one size.</summary>
    ''' <param name="path">The .ttf file (TrueType outlines).</param>
    ''' <param name="pixelSize">The em size in pixels, from 4 to 200 (12 is about 9 point on a 96 dpi screen).</param>
    ''' <param name="gamma">Below 1 makes strokes heavier, above 1 lighter; 1 draws the coverage as computed.</param>
    Public Shared Function Load(path As String, pixelSize As Integer, Optional gamma As Double = 0.85) As PgeFont
      Return Create(File.ReadAllBytes(path), pixelSize, gamma, System.IO.Path.GetFileNameWithoutExtension(path))
    End Function

    ''' <summary>Makes a font of the bytes of a .ttf file at one size.</summary>
    ''' <param name="fontData">The bytes of a .ttf file with TrueType outlines.</param>
    ''' <param name="pixelSize">The em size in pixels, from 4 to 200.</param>
    ''' <param name="gamma">Below 1 makes strokes heavier, above 1 lighter; 1 draws the coverage as computed.</param>
    Public Shared Function Load(fontData As Byte(), pixelSize As Integer, Optional gamma As Double = 0.85) As PgeFont
      Return Create(fontData, pixelSize, gamma, "TrueType")
    End Function

    ''' <summary>
    ''' The index of the character whose cell contains the horizontal pixel <paramref name="x"/> (measured from the start of the text) when
    ''' the text is drawn proportionally in <paramref name="font"/>; the text length when x is past the end. Rounds to the nearest edge, as a caret would.
    ''' </summary>
    Public Shared Function IndexAtX(font As PgeFont, text As String, x As Integer) As Integer
      Dim pos = 0
      For i = 0 To text.Length - 1
        Dim glyph As Glyph
        If Not font.TryGetGlyph(font.CodeOf(text(i)), glyph) Then font.TryGetGlyph(32, glyph)
        If x < pos + glyph.PropAdvance \ 2 Then Return i
        pos += glyph.PropAdvance
      Next
      Return text.Length
    End Function

    ''' <summary>The width in pixels of <paramref name="length"/> characters of <paramref name="text"/> from <paramref name="start"/>, drawn proportionally in <paramref name="font"/> (no line breaks).</summary>
    Public Shared Function MeasureWidth(font As PgeFont, text As String, start As Integer, length As Integer) As Integer
      Dim width = 0
      For i = start To start + length - 1
        Dim glyph As Glyph
        If Not font.TryGetGlyph(font.CodeOf(text(i)), glyph) Then font.TryGetGlyph(32, glyph)
        width += glyph.PropAdvance
      Next
      Return width
    End Function

    ''' <summary>Pixels from the top of a line to the baseline in a font made by <see cref="Load(String, Integer, Double)"/>.</summary>
    Public Shared Function Ascent(font As PgeFont) As Integer
      Return Maker(font).Ascent
    End Function

    ''' <summary>Pixels from the baseline to the bottom of a line (without the font's line gap) in a font made by <see cref="Load(String, Integer, Double)"/>.</summary>
    Public Shared Function Descent(font As PgeFont) As Integer
      Return Maker(font).Descent
    End Function

    Private Shared Function Maker(font As PgeFont) As GlyphMaker
      Dim made = TryCast(font.GlyphSource, GlyphMaker)
      If made Is Nothing Then Throw New ArgumentException("The font was not made by TrueTypeFont.Load.", NameOf(font))
      Return made
    End Function

    Private Shared Function Create(fontData As Byte(), pixelSize As Integer, gamma As Double, name As String) As PgeFont
      If pixelSize < 4 OrElse pixelSize > 200 Then Throw New ArgumentOutOfRangeException(NameOf(pixelSize), "The pixel size must be from 4 to 200.")
      Dim source As New GlyphMaker(New TrueTypeFile(fontData), pixelSize, gamma)

      ' room for a few dozen glyphs to start with; the atlas grows when it is full
      Dim side = 128
      Do While side < pixelSize * 8 AndAlso side < 512
        side *= 2
      Loop
      Dim atlas As New Sprite(side, side)
      Dim clear As New Pixel(0, 0, 0, 0)
      For y = 0 To atlas.Height - 1
        For x = 0 To atlas.Width - 1
          atlas.SetPixel(x, y, clear)
        Next
      Next

      ' A fixed cell is as wide as a digit and as high as a line
      Dim result As New PgeFont(name & " " & pixelSize, Math.Max(1, source.DigitWidth), Math.Max(1, source.LineHeight), atlas)
      result.AntiAliased = True
      result.GlyphSource = source
      Return result
    End Function

    ' Draws each character into the font's atlas the first time it is asked for
    Private NotInheritable Class GlyphMaker
      Implements IGlyphSource

      Private ReadOnly m_file As TrueTypeFile
      Private ReadOnly m_scale As Double
      Private ReadOnly m_gamma As Double
      Private ReadOnly m_ascent As Integer

      Friend ReadOnly LineHeight As Integer
      Friend ReadOnly Ascent As Integer
      Friend ReadOnly Descent As Integer
      Friend ReadOnly DigitWidth As Integer

      Friend Sub New(file As TrueTypeFile, pixelSize As Integer, gamma As Double)
        m_file = file
        m_gamma = gamma
        m_scale = pixelSize / CDbl(file.UnitsPerEm)
        m_ascent = CInt(Math.Round(file.Ascender * m_scale))
        Ascent = m_ascent
        Descent = CInt(Math.Round(-file.Descender * m_scale))
        LineHeight = Ascent + Descent + CInt(Math.Round(file.LineGap * m_scale))
        Dim zero = file.GlyphIndex(AscW("0"c))
        DigitWidth = If(zero = 0, pixelSize \ 2, CInt(Math.Round(file.Advance(zero) * m_scale)))
      End Sub

      Public Function TryCreateGlyph(font As PgeFont, code As Integer, ByRef glyph As Glyph) As Boolean Implements IGlyphSource.TryCreateGlyph
        Dim index = m_file.GlyphIndex(code)
        If index = 0 Then Return False
        Dim made As Glyph
        made.PropAdvance = CInt(Math.Round(m_file.Advance(index) * m_scale))
        made.MonoAdvance = font.CellWidth
        Dim bitmap = GlyphRasterizer.Render(m_file.GetOutline(index), m_scale, m_gamma)
        If bitmap.Width > 0 Then
          Dim x As Integer, y As Integer
          If Not font.TryAddBitmap(bitmap.Width, bitmap.Height, bitmap.Alpha, x, y) Then Return False
          made.SourceX = x
          made.SourceY = y
          made.SourceWidth = bitmap.Width
          made.SourceHeight = bitmap.Height
          made.PropWidth = bitmap.Width
          made.OffsetX = bitmap.OffsetX
          made.OffsetY = m_ascent - bitmap.Top        ' the bitmap hangs from the baseline; a line starts m_ascent above it
        End If
        glyph = made
        Return True
      End Function
    End Class

  End Class

End Namespace
