Imports System
Imports System.Globalization

' SpecBAS's PRINT: text at a cursor, in an 8 by 8 font, on the current surface (the screen, a window or a picture).
'
' Each surface keeps its own cursor (in pixels). Text wraps at the right edge and scrolls the surface up when it passes the bottom, as SpecBAS does;
' CLS puts the cursor back at the top left. A PRINT statement is one call with a list of items: values (numbers print as STR$ does), separators
' (COMMA is the next tab stop, NL a new line, NOCR means the line is not ended) and attributes (PAT, PMOVE, PTAB, PCENTRE, PINK, PPAPER, POVER, PINVERSE,
' PSCALE, PBOLD, PITALIC, PTRANSPARENT) that last until the end of the statement, except the position ones. This follows the PRINT of SpecBas.Compatibility.
Partial Public Class SpecBAS

  ''' <summary>A separator or an attribute in a PRINT list.</summary>
  Public NotInheritable Class PrintOp
    Friend ReadOnly Name As String
    Friend ReadOnly A As Double
    Friend ReadOnly B As Double
    Friend Sub New(name As String, Optional a As Double = 0, Optional b As Double = 0)
      Me.Name = name : Me.A = a : Me.B = b
    End Sub
  End Class

  ''' <summary>The comma in a PRINT list: on to the next tab stop.</summary>
  Public Shared ReadOnly COMMA As New PrintOp("COMMA")
  ''' <summary>The apostrophe in a PRINT list: a new line.</summary>
  Public Shared ReadOnly NL As New PrintOp("NL")
  ''' <summary>A PRINT list that ends with ; or , does not start a new line.</summary>
  Public Shared ReadOnly NOCR As New PrintOp("NOCR")

  Public Shared Function PINK(n As Double) As PrintOp
    Return New PrintOp("INK", n)
  End Function

  Public Shared Function PPAPER(n As Double) As PrintOp
    Return New PrintOp("PAPER", n)
  End Function

  Public Shared Function POVER(n As Double) As PrintOp
    Return New PrintOp("OVER", n)
  End Function

  Public Shared Function PINVERSE(n As Double) As PrintOp
    Return New PrintOp("INVERSE", n)
  End Function

  Public Shared Function PBOLD(n As Double) As PrintOp
    Return New PrintOp("BOLD", n)
  End Function

  Public Shared Function PITALIC(n As Double) As PrintOp
    Return New PrintOp("ITALIC", n)
  End Function

  Public Shared Function PTRANSPARENT(n As Double) As PrintOp
    Return New PrintOp("TRANSPARENT", n)
  End Function

  ''' <summary>AT row, column: the cursor in character cells.</summary>
  Public Shared Function PAT(row As Double, col As Double) As PrintOp
    Return New PrintOp("AT", row, col)
  End Function

  ''' <summary>MOVE x, y: the cursor at a pixel position (in the coordinates of the current ORIGIN).</summary>
  Public Shared Function PMOVE(x As Double, y As Double) As PrintOp
    Return New PrintOp("MOVE", x, y)
  End Function

  Public Shared Function PTAB(col As Double) As PrintOp
    Return New PrintOp("TAB", col)
  End Function

  ''' <summary>CENTRE row: the next text is centered on that row.</summary>
  Public Shared Function PCENTRE(row As Double) As PrintOp
    Return New PrintOp("CENTRE", row)
  End Function

  Public Shared Function PSCALE(sx As Double, Optional sy As Double = 0) As PrintOp
    Return New PrintOp("SCALE", sx, If(sy = 0, sx, sy))
  End Function

  Private Shared m_printX As Integer
  Private Shared m_printY As Integer
  Private Shared m_textScaleX As Double = 1
  Private Shared m_textScaleY As Double = 1

  Private Shared Property CursorX As Integer
    Get
      Return If(m_current IsNot Nothing, m_current.PrintX, m_printX)
    End Get
    Set(value As Integer)
      If m_current IsNot Nothing Then m_current.PrintX = value Else m_printX = value
    End Set
  End Property

  Private Shared Property CursorY As Integer
    Get
      Return If(m_current IsNot Nothing, m_current.PrintY, m_printY)
    End Get
    Set(value As Integer)
      If m_current IsNot Nothing Then m_current.PrintY = value Else m_printY = value
    End Set
  End Property

  ''' <summary>The cursor goes back to the top left (CLS does this).</summary>
  Private Shared Sub HomeCursor()
    CursorX = 0 : CursorY = 0
  End Sub

  ''' <summary>SCALE sx, sy: the scale of the text that PRINT draws from now on.</summary>
  Public Shared Sub TEXTSCALE(sx As Double, Optional sy As Double = 0)
    m_textScaleX = Math.Max(0.25, sx)
    m_textScaleY = Math.Max(0.25, If(sy = 0, sx, sy))
  End Sub

  ''' <summary>The number of character columns across the current surface.</summary>
  Public Shared Function TXTW() As Double
    Return Math.Round(CurW() / (m_font.W * m_textScaleX))
  End Function

  Public Shared Function TXTH() As Double
    Return Math.Round(CurH() / (m_font.H * m_textScaleY))
  End Function

  Private NotInheritable Class PrintState
    Friend Ink As Pixel = InkColor
    Friend Paper As Pixel = PaperColor
    Friend Over As Integer = m_over
    Friend Inverse As Integer = m_inverse
    Friend ScaleX As Double = m_textScaleX
    Friend ScaleY As Double = m_textScaleY
    Friend Face As FontFace = m_font
    Friend Bold As Boolean
    Friend Italic As Boolean
    Friend Transparent As Boolean
    Friend CentreNext As Boolean
  End Class

  Private Shared Function CellW(t As PrintState) As Integer
    Return Math.Max(1, CInt(Math.Round(t.Face.W * t.ScaleX)))
  End Function

  Private Shared Function CellH(t As PrintState) As Integer
    Return Math.Max(1, CInt(Math.Round(t.Face.H * t.ScaleY)))
  End Function

  ''' <summary>PRINT: the items are values, separators and attributes (see PINK, PAT, COMMA, NL...).</summary>
  Public Shared Sub PRINT(ParamArray items() As Object)
    Dim t As New PrintState
    If PrintCore(items, t) Then PrintNewLine(t)
  End Sub

  ''' <summary>Prints the items; returns whether the line should now be ended (it should unless the list ended with NOCR).</summary>
  Private Shared Function PrintCore(items() As Object, t As PrintState) As Boolean
    Dim savedOver = m_over
    Dim endLine = True
    Try
      For Each it In items
        If it Is Nothing Then Continue For
        Dim op = TryCast(it, PrintOp)
        If op IsNot Nothing Then
          Select Case op.Name
            Case "INK" : t.Ink = ColorOf(CLng(Fix(op.A)))
            Case "PAPER" : t.Paper = ColorOf(CLng(Fix(op.A)))
            Case "OVER"
              t.Over = CInt(op.A)
              m_over = t.Over : ApplyMode()
            Case "INVERSE" : t.Inverse = CInt(op.A)
            Case "BOLD" : t.Bold = op.A <> 0
            Case "ITALIC" : t.Italic = op.A <> 0
            Case "TRANSPARENT" : t.Transparent = op.A <> 0
            Case "AT"
              CursorY = CInt(op.A) * CellH(t) : CursorX = CInt(op.B) * CellW(t)
            Case "TAB" : CursorX = CInt(op.A) * CellW(t)
            Case "MOVE"
              CursorX = CInt(Math.Round(TX(op.A))) : CursorY = CInt(Math.Round(TY(op.B)))
            Case "SCALE" : t.ScaleX = Math.Max(0.25, op.A) : t.ScaleY = Math.Max(0.25, op.B)
            Case "CENTRE"
              CursorY = CInt(op.A) * CellH(t)
              t.CentreNext = True
            Case "COMMA"
              Dim cw = CellW(t)
              Dim tabStop = (CursorX \ (8 * cw) + 1) * 8 * cw
              Do While CursorX < tabStop : PutChar(" "c, t) : Loop
            Case "NL" : PrintNewLine(t)
            Case "NOCR" : endLine = False
          End Select
          If op.Name <> "NOCR" Then endLine = True
          Continue For
        End If
        Dim str As String
        If TypeOf it Is String Then
          str = CStr(it)
        ElseIf TypeOf it Is Double Then
          str = PrintNumber(CDbl(it))
        Else
          str = Convert.ToString(it, CultureInfo.InvariantCulture)
        End If
        If t.CentreNext Then
          t.CentreNext = False
          CursorX = Math.Max(0, (CurW() - str.Length * CellW(t)) \ 2)
        End If
        Dim ci = 0
        Do While ci < str.Length
          Dim code = AscW(str(ci)) And 255
          If code >= 16 AndAlso code <= 20 AndAlso ci + 4 < str.Length Then
            ' a control code with a four byte value (low byte first) in the text: 16 INK, 17 PAPER, 18 OVER, 19 TRANSPARENT, 20 INVERSE
            Dim v = (AscW(str(ci + 1)) And 255) Or ((AscW(str(ci + 2)) And 255) << 8) Or ((AscW(str(ci + 3)) And 255) << 16) Or ((AscW(str(ci + 4)) And 255) << 24)
            Select Case code
              Case 16 : t.Ink = ColorOf(v And 255)
              Case 17 : t.Paper = ColorOf(v And 255)
              Case 18 : t.Over = v
              Case 19 : If v <> 8 Then t.Transparent = v > 0
              Case 20 : If v <> 8 Then t.Inverse = If(v <> 0, 1, 0)
            End Select
            ci += 5
          Else
            PutChar(str(ci), t)
            ci += 1
          End If
        Loop
        endLine = True
      Next
    Finally
      If m_over <> savedOver Then
        m_over = savedOver : ApplyMode()
      End If
    End Try
    Return endLine
  End Function

  ' ---------------------------------------------------------------- INPUT: the prompt is printed, the line being typed is echoed each frame
  ' (the engine's text entry collects the keys), and when it is done the text stays where it was typed and the cursor goes to the next line.

  Private Shared m_inState As PrintState
  Private Shared m_inX As Integer
  Private Shared m_inY As Integer
  Private Shared m_inPrev As Integer

  ''' <summary>INPUT: prints the items (the prompt and its attributes, as PRINT does, without ending the line) and notes where the typed text goes.</summary>
  Public Shared Sub INPUTBEGIN(ParamArray items() As Object)
    Dim t As New PrintState
    m_inMask = Nothing
    Dim shown As New List(Of Object)
    For Each it In items
      Dim mk = TryCast(it, InputMask)
      If mk IsNot Nothing Then m_inMask = mk.Text Else shown.Add(it)
    Next
    PrintCore(shown.ToArray(), t)
    m_inState = t
    m_inX = CursorX : m_inY = CursorY : m_inPrev = 0
  End Sub

  Private Shared m_inMask As String

  Friend Class InputMask
    Friend Text As String
  End Class

  ''' <summary>FORMAT mask in an INPUT: the line is typed into a template, where each # takes one digit and the other characters are fixed (FORMAT "##/##/####").</summary>
  Public Shared Function PFORMAT(mask As String) As Object
    Return New InputMask With {.Text = mask}
  End Function

  ''' <summary>The digits of the typed text laid into the template: (what is shown, what the variable gets, where the cursor goes).</summary>
  Private Shared Function FillMask(text As String) As (Shown As String, Result As String, Cursor As Integer)
    Dim digits As New System.Text.StringBuilder
    For Each ch In text
      If ch >= "0"c AndAlso ch <= "9"c Then digits.Append(ch)
    Next
    Dim shown As New System.Text.StringBuilder
    Dim di = 0, cursor = -1
    For Each m In m_inMask
      If m = "#"c Then
        If di < digits.Length Then
          shown.Append(digits(di)) : di += 1
        Else
          If cursor < 0 Then cursor = shown.Length
          shown.Append("_"c)
        End If
      Else
        shown.Append(m)
      End If
    Next
    If cursor < 0 Then cursor = shown.Length
    Return (shown.ToString(), If(digits.Length = 0, "", FillMaskResult(digits.ToString())), cursor)
  End Function

  Private Shared Function FillMaskResult(digits As String) As String
    Dim sb As New System.Text.StringBuilder
    Dim di = 0, pending As New System.Text.StringBuilder
    For Each m In m_inMask
      If m = "#"c Then
        If di >= digits.Length Then Exit For
        sb.Append(pending.ToString()) : pending.Clear()
        sb.Append(digits(di)) : di += 1
      Else
        pending.Append(m)
      End If
    Next
    Return sb.ToString()
  End Function

  Private Shared Sub InputPaint(text As String, cursor As Integer, showCursor As Boolean)
    Dim t = m_inState
    If t Is Nothing Then Return
    Dim cw = CellW(t), ch = CellH(t)
    Dim width = Math.Max(m_inPrev, text.Length) + 1
    Dim ww = Math.Min(width * cw, CurW() - m_inX)
    If ww > 0 Then Pge.FillRect(m_inX, m_inY, ww, ch, If(t.Inverse <> 0, t.Ink, t.Paper))
    For i = 0 To text.Length
      Dim x = m_inX + i * cw
      If x + cw > CurW() Then Exit For
      Dim isCursor = showCursor AndAlso i = cursor
      Dim code = If(i < text.Length, AscW(text(i)) And 255, 32)
      If isCursor Then
        Dim saved = t.Inverse
        t.Inverse = If(saved <> 0, 0, 1)
        DrawGlyph(code, x, m_inY, t)
        t.Inverse = saved
      ElseIf i < text.Length Then
        DrawGlyph(code, x, m_inY, t)
      End If
    Next
    m_inPrev = text.Length
  End Sub

  ''' <summary>Called each frame while the line is being typed: draws the text so far and a block cursor that blinks.</summary>
  Public Shared Sub INPUTECHO(text As String, cursor As Integer)
    If m_inMask IsNot Nothing Then
      Dim f = FillMask(text)
      InputPaint(f.Shown, f.Cursor, (Environment.TickCount And 512) = 0)
      Return
    End If
    InputPaint(text, cursor, (Environment.TickCount And 512) = 0)
  End Sub

  ''' <summary>The line is finished: it stays on the screen and the cursor goes to the start of the next line.</summary>
  Public Shared Function INPUTEND(text As String) As String
    Dim result = text
    If m_inMask IsNot Nothing Then
      Dim f = FillMask(text)
      text = f.Shown : result = f.Result
      m_inMask = Nothing
    End If
    InputPaint(text, -1, False)
    Dim t = m_inState
    If t Is Nothing Then Return result
    CursorX = m_inX : CursorY = m_inY
    CursorX += Math.Min(text.Length, Math.Max(0, (CurW() - m_inX) \ CellW(t))) * CellW(t)
    PrintNewLine(t)
    m_inState = Nothing
    Return result
  End Function

  ''' <summary>What a numeric INPUT makes of the text typed: a number (a leading $ means hex), 0 if it is not one.</summary>
  Public Shared Function INPUTNUM(text As String) As Double
    Dim t = text.Trim()
    Dim d As Double
    If t.StartsWith("$") Then
      Dim n As Long
      If Long.TryParse(t.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, n) Then Return n
      Return 0
    End If
    If Double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, d) Then Return d
    Return 0
  End Function

  ''' <summary>The way PRINT writes a number: whole numbers as they are, others with up to nine decimals.</summary>
  Private Shared Function PrintNumber(x As Double) As String
    If Double.IsNaN(x) Then Return "NaN"
    If x = Math.Floor(x) AndAlso Math.Abs(x) < 1.0E+15 Then Return CLng(x).ToString(CultureInfo.InvariantCulture)
    Return x.ToString("0.#########", CultureInfo.InvariantCulture)
  End Function

  Private Shared Sub PrintNewLine(t As PrintState)
    Dim ch = CellH(t)
    CursorX = 0
    CursorY += ch
  End Sub

  ''' <summary>The screen scrolls when a character is about to be written below the last line that fits, not as soon as the cursor goes there (so a line ended at the bottom of the screen does not scroll it).</summary>
  Private Shared Sub MakeRoom(t As PrintState)
    Dim ch = CellH(t)
    If CursorY + ch > CurH() Then
      Dim over = CursorY + ch - CurH()
      ScrollCurrent(over, If(t.Inverse <> 0, t.Ink, t.Paper))
      CursorY -= over
    End If
  End Sub

  ''' <summary>Moves what is on the current surface up by some rows of pixels; the part uncovered is filled with a color.</summary>
  Private Shared Sub ScrollCurrent(rows As Integer, fill As Pixel)
    Dim w = CurW(), h = CurH()
    If rows <= 0 Then Return
    Dim sprite = Pge.GetDrawTarget()
    Dim data = sprite.GetData()
    Dim keep = h - rows
    If keep > 0 Then Array.Copy(data, rows * w, data, 0, keep * w)
    Array.Fill(data, fill, Math.Max(0, keep) * w, Math.Min(rows, h) * w)
    If m_indexed AndAlso m_screenIndex IsNot Nothing Then
      Dim idx = m_screenIndex
      If keep > 0 Then Array.Copy(idx, rows * w, idx, 0, keep * w)
      Dim fi = IndexOfPixel(fill)
      Array.Fill(idx, CShort(fi), Math.Max(0, keep) * w, Math.Min(rows, h) * w)
    End If
  End Sub

  Private Shared Function IndexOfPixel(c As Pixel) As Integer
    If m_trueColor Then Return -1
    For i = 0 To 255
      If Palette(i) = c Then Return i
    Next
    Return -1
  End Function

  Private Shared Sub PutChar(ch As Char, t As PrintState)
    Dim cw = CellW(t)
    If AscW(ch) = 13 OrElse AscW(ch) = 10 Then
      PrintNewLine(t)
      Return
    End If
    If CursorX + cw > CurW() Then PrintNewLine(t)
    MakeRoom(t)
    DrawGlyph(AscW(ch) And 255, CursorX, CursorY, t)
    CursorX += cw
  End Sub

  Private Shared Sub PrintFill(x As Integer, y As Integer, w As Integer, h As Integer, c As Pixel)
    If w = 1 AndAlso h = 1 Then Pge.Draw(x, y, c) Else Pge.FillRect(x, y, w, h, c)
  End Sub

  Private Shared Sub DrawGlyph(code As Integer, x As Integer, y As Integer, t As PrintState)
    Dim inkC = If(t.Inverse <> 0, t.Paper, t.Ink)
    Dim paperC = If(t.Inverse <> 0, t.Ink, t.Paper)
    Dim face = t.Face
    For row = 0 To face.H - 1
      Dim y0 = y + CInt(Math.Floor(row * t.ScaleY)), y1 = y + CInt(Math.Floor((row + 1) * t.ScaleY))
      If y1 <= y0 Then y1 = y0 + 1
      Dim shear = If(t.Italic, (face.H - 1 - row) \ 3, 0)
      For col = 0 To face.W - 1
        Dim isOn = face.IsOn(code, col, row)
        Dim x0 = x + CInt(Math.Floor(col * t.ScaleX)) + shear, x1 = x + CInt(Math.Floor((col + 1) * t.ScaleX)) + shear
        If x1 <= x0 Then x1 = x0 + 1
        If t.Bold AndAlso isOn Then x1 += 1
        If isOn AndAlso face.Colored Then
          Dim ci = face.ColorIndex(code, col, row) And 255
          PrintFill(x0, y0, x1 - x0, y1 - y0, If(face.Pal IsNot Nothing AndAlso ci < face.Pal.Length, face.Pal(ci), Palette(ci)))
        ElseIf isOn Then
          PrintFill(x0, y0, x1 - x0, y1 - y0, inkC)
        ElseIf t.Over = 0 AndAlso Not t.Transparent Then
          PrintFill(x0, y0, x1 - x0, y1 - y0, paperC)
        End If
      Next
    Next
  End Sub

  ' ---------------------------------------------------------------- fonts (FONT n, FONT NEW)

  ''' <summary>A font: the cell size and what each of the 256 characters looks like. The built in font keeps a bit for each pixel (8 bytes a character); a font made with FONT NEW keeps a byte for each pixel (a character is w * h bytes in a row, 0 for paper and anything else for ink).</summary>
  Friend NotInheritable Class FontFace
    Friend W As Integer = 8
    Friend H As Integer = 8
    Friend Packed As Boolean = True
    Friend Colored As Boolean      ' each byte is a palette index, drawn in that color (FONT NEW with mode 1)
    Friend Pal As Pixel()          ' the colors of a font loaded from a picture (its own palette); Nothing means the screen palette
    Friend Trans As Integer = -1   ' the palette index that is left transparent in a colored font
    Friend Data As Byte()   ' Nothing for the built in font (it is read from FontRom, which may not be set up yet when the font list is)

    Friend Function IsOn(code As Integer, col As Integer, row As Integer) As Boolean
      If Packed Then
        Dim ix = code * 8 + row
        Return ix < FontRom.Length AndAlso col < 8 AndAlso (FontRom(ix) And (1 << col)) <> 0
      End If
      Dim p = (code And 255) * W * H + row * W + col
      If Colored Then Return p < Data.Length AndAlso Data(p) <> Trans
      Return p < Data.Length AndAlso Data(p) <> 0
    End Function

    Friend Function ColorIndex(code As Integer, col As Integer, row As Integer) As Integer
      Return Data((code And 255) * W * H + row * W + col)
    End Function
  End Class

  Private Shared ReadOnly m_fonts As New List(Of FontFace)
  Private Shared m_font As FontFace = DefaultFace()

  Private Shared Function DefaultFace() As FontFace
    Dim f As New FontFace
    m_fonts.Add(f)
    Return f
  End Function

  ''' <summary>FONT NEW id, w, h, mode [TRANS n]: a font (mode 1: each byte is a palette index, drawn in that color, with the index <paramref name="trans"/> left transparent) whose characters are w by h pixels, all blank to begin with (POKE bytes into it, a character after character, a byte for each pixel). Returns the font's number (the built in font is 1).</summary>
  Public Shared Function FONTNEW(w As Double, h As Double, Optional mode As Double = 0, Optional trans As Double = -1) As Double
    Dim fw = Math.Max(1, Math.Min(256, CInt(w))), fh = Math.Max(1, Math.Min(256, CInt(h)))
    m_fonts.Add(New FontFace With {.W = fw, .H = fh, .Packed = False, .Colored = CInt(mode) <> 0, .Trans = CInt(trans), .Data = New Byte(256 * fw * fh - 1) {}})
    Return m_fonts.Count
  End Function

  ''' <summary>FONT n: PRINT and TEXT draw in that font from now on (an unknown number changes nothing).</summary>
  Public Shared Sub FONTSELECT(id As Double)
    Dim i = CInt(id) - 1
    If i >= 0 AndAlso i < m_fonts.Count Then m_font = m_fonts(i)
  End Sub

  ''' <summary>POKE font, address, value into a font made with FONT NEW (a byte for each pixel).</summary>
  Public Shared Sub FONTBANKPOKE(id As Double, address As Double, value As Double)
    Dim i = CInt(id) - 1
    If i < 0 OrElse i >= m_fonts.Count Then Return
    Dim f = m_fonts(i)
    Dim a = CInt(Math.Floor(address))
    If a >= 0 AndAlso a < f.Data.Length Then f.Data(a) = CByte(CLng(Math.Floor(value)) And 255)
  End Sub

  ' ---------------------------------------------------------------- pattern fills (CIRCLE ... FILL "x", RECTANGLE ... FILL "x")

  Private Shared Sub PatternSpan(x0 As Integer, x1 As Integer, y As Integer, ink As Pixel, paper As Pixel, code As Integer, transparent As Boolean)
    Dim face = m_font
    Dim w = Pge.GetDrawTargetWidth(), h = Pge.GetDrawTargetHeight()
    If y < 0 OrElse y >= h Then Return
    Dim row = ((y Mod face.H) + face.H) Mod face.H
    For x = Math.Max(0, x0) To Math.Min(w - 1, x1)
      Dim col = ((x Mod face.W) + face.W) Mod face.W
      If face.IsOn(code, col, row) Then
        Pge.Draw(x, y, ink)
      ElseIf Not transparent Then
        Pge.Draw(x, y, paper)
      End If
    Next
  End Sub

  Private Shared Function PatternPaper() As Pixel
    Return If(m_inverse <> 0, InkColor, PaperColor)
  End Function

  ''' <summary>RECTANGLE x, y, w, h FILL "c": the rectangle is filled with the 8 by 8 picture of the character c, repeated across the surface (ink where the character has pixels, the paper elsewhere, or nothing there when <paramref name="transparent"/> is set, which is TRANS 1).</summary>
  Public Shared Sub PATTERNRECT(x As Double, y As Double, w As Double, h As Double, ink As Pixel, code As Integer, transparent As Boolean)
    Dim paper = PatternPaper()
    Dim ix = CInt(Math.Round(x)), iy = CInt(Math.Round(y))
    For yy = iy To iy + CInt(Math.Round(h)) - 1
      PatternSpan(ix, ix + CInt(Math.Round(w)) - 1, yy, ink, paper, code, transparent)
    Next
  End Sub

  ''' <summary>CIRCLE x, y, r FILL "c": the circle is filled with the repeated picture of the character c (see <see cref="PATTERNRECT"/>).</summary>
  Public Shared Sub PATTERNCIRCLE(cx As Double, cy As Double, r As Double, ink As Pixel, code As Integer, transparent As Boolean)
    Dim paper = PatternPaper()
    Dim ix = CInt(Math.Round(cx)), iy = CInt(Math.Round(cy)), ir = Math.Max(0, CInt(Math.Round(r)))
    For dy = -ir To ir
      Dim half = CInt(Math.Round(Math.Sqrt(Math.Max(0.0, CDbl(ir) * ir - CDbl(dy) * dy))))
      PatternSpan(ix - half, ix + half, iy + dy, ink, paper, code, transparent)
    Next
  End Sub

  ''' <summary>FONTw: the width of a character in the current font.</summary>
  Public Shared Function FONTW() As Double
    Return m_font.W
  End Function

  ''' <summary>FONTh: the height of a character in the current font.</summary>
  Public Shared Function FONTH() As Double
    Return m_font.H
  End Function

  ''' <summary>TEXT in a font made with FONT NEW: the characters are drawn at a pixel position in the ink (on the paper when it was asked for).</summary>
  Private Shared Sub TextInFont(px As Integer, py As Integer, s As String)
    Dim t As New PrintState With {.Ink = DrawColor, .Over = 1, .Transparent = Not m_textPaper}
    If m_textPaper Then t.Paper = m_textPaperColor : t.Over = 0
    t.ScaleX = 1 : t.ScaleY = 1
    For i = 0 To s.Length - 1
      DrawGlyph(AscW(s(i)) And 255, px + i * t.Face.W, py, t)
    Next
  End Sub

  ''' <summary>UDG a$: the address, in the font (bank 1), of the 8 bytes that draw the user defined character a$ names. SpecBAS keeps the user defined characters at 128 more than their letters, so UDG "a" is character 225 and UDG " " is 160; later characters follow (UDG "a" + 8 is the next character).</summary>
  Public Shared Function UDG(name As String) As Double
    If String.IsNullOrEmpty(name) Then Return 0.0
    Return ((AscW(name(0)) + 128) And 255) * 8.0
  End Function

  ''' <summary>POKE 1, address, value: changes one byte of the font, so the characters PRINT draws change (a row of eight pixels, the lowest bit on the left).</summary>
  Public Shared Sub FONTPOKE(address As Double, value As Double)
    Dim a = CInt(Math.Floor(address))
    If a >= 0 AndAlso a < FontRom.Length Then FontRom(a) = CByte(CLng(Math.Floor(value)) And 255)
  End Sub

  ''' <summary>POKE$ 1, address, text: puts the characters of the text into the font, one byte each.</summary>
  Public Shared Sub FONTPOKES(address As Double, text As String)
    For i = 0 To text.Length - 1
      FONTPOKE(address + i, AscW(text(i)) And 255)
    Next
  End Sub

  ''' <summary>The 8 by 8 bitmap font (the PC ROM font, code page 437): one byte a row, the lowest bit is the leftmost pixel.</summary>
  Private Shared ReadOnly FontRom As Byte() = {
    0, 0, 0, 0, 0, 0, 0, 0,
    126, 129, 165, 129, 189, 153, 129, 126,
    126, 255, 219, 255, 195, 231, 255, 126,
    54, 127, 127, 127, 62, 28, 8, 0,
    8, 28, 62, 127, 62, 28, 8, 0,
    28, 62, 28, 127, 127, 62, 28, 62,
    8, 8, 28, 62, 127, 62, 28, 62,
    0, 0, 0, 0, 0, 0, 0, 0,
    255, 255, 231, 195, 195, 231, 255, 255,
    0, 0, 0, 0, 0, 0, 0, 0,
    0, 0, 0, 0, 0, 0, 0, 0,
    0, 0, 0, 0, 0, 0, 0, 0,
    0, 0, 0, 0, 0, 0, 0, 0,
    0, 0, 0, 0, 0, 0, 0, 0,
    254, 198, 254, 198, 198, 230, 103, 3,
    153, 90, 60, 231, 231, 60, 90, 153,
    1, 7, 31, 127, 31, 7, 1, 0,
    64, 112, 124, 127, 124, 112, 64, 0,
    24, 60, 126, 24, 24, 126, 60, 24,
    102, 102, 102, 102, 102, 0, 102, 0,
    254, 219, 219, 222, 216, 216, 216, 0,
    124, 198, 28, 54, 54, 28, 51, 30,
    0, 0, 0, 0, 126, 126, 126, 0,
    24, 60, 126, 24, 126, 60, 24, 255,
    24, 60, 126, 24, 24, 24, 24, 0,
    24, 24, 24, 24, 126, 60, 24, 0,
    0, 24, 48, 127, 48, 24, 0, 0,
    0, 12, 6, 127, 6, 12, 0, 0,
    0, 0, 0, 0, 0, 0, 0, 0,
    0, 0, 0, 0, 0, 0, 0, 0,
    0, 0, 0, 0, 0, 0, 0, 0,
    0, 0, 0, 0, 0, 0, 0, 0,
    0, 0, 0, 0, 0, 0, 0, 0,
    12, 30, 30, 12, 12, 0, 12, 0,
    54, 54, 54, 0, 0, 0, 0, 0,
    54, 54, 127, 54, 127, 54, 54, 0,
    12, 62, 3, 30, 48, 31, 12, 0,
    0, 99, 51, 24, 12, 102, 99, 0,
    28, 54, 28, 110, 59, 51, 110, 0,
    6, 6, 3, 0, 0, 0, 0, 0,
    24, 12, 6, 6, 6, 12, 24, 0,
    6, 12, 24, 24, 24, 12, 6, 0,
    0, 102, 60, 255, 60, 102, 0, 0,
    0, 12, 12, 63, 12, 12, 0, 0,
    0, 0, 0, 0, 0, 12, 12, 6,
    0, 0, 0, 63, 0, 0, 0, 0,
    0, 0, 0, 0, 0, 12, 12, 0,
    96, 48, 24, 12, 6, 3, 1, 0,
    62, 99, 115, 123, 111, 103, 62, 0,
    12, 14, 12, 12, 12, 12, 63, 0,
    30, 51, 48, 28, 6, 51, 63, 0,
    30, 51, 48, 28, 48, 51, 30, 0,
    56, 60, 54, 51, 127, 48, 120, 0,
    63, 3, 31, 48, 48, 51, 30, 0,
    28, 6, 3, 31, 51, 51, 30, 0,
    63, 51, 48, 24, 12, 12, 12, 0,
    30, 51, 51, 30, 51, 51, 30, 0,
    30, 51, 51, 62, 48, 24, 14, 0,
    0, 12, 12, 0, 0, 12, 12, 0,
    0, 12, 12, 0, 0, 12, 12, 6,
    24, 12, 6, 3, 6, 12, 24, 0,
    0, 0, 63, 0, 0, 63, 0, 0,
    6, 12, 24, 48, 24, 12, 6, 0,
    30, 51, 48, 24, 12, 0, 12, 0,
    62, 99, 123, 123, 123, 3, 30, 0,
    12, 30, 51, 51, 63, 51, 51, 0,
    63, 102, 102, 62, 102, 102, 63, 0,
    60, 102, 3, 3, 3, 102, 60, 0,
    31, 54, 102, 102, 102, 54, 31, 0,
    127, 70, 22, 30, 22, 70, 127, 0,
    127, 70, 22, 30, 22, 6, 15, 0,
    60, 102, 3, 3, 115, 102, 124, 0,
    51, 51, 51, 63, 51, 51, 51, 0,
    30, 12, 12, 12, 12, 12, 30, 0,
    120, 48, 48, 48, 51, 51, 30, 0,
    103, 102, 54, 30, 54, 102, 103, 0,
    15, 6, 6, 6, 70, 102, 127, 0,
    99, 119, 127, 127, 107, 99, 99, 0,
    99, 103, 111, 123, 115, 99, 99, 0,
    28, 54, 99, 99, 99, 54, 28, 0,
    63, 102, 102, 62, 6, 6, 15, 0,
    30, 51, 51, 51, 59, 30, 56, 0,
    63, 102, 102, 62, 54, 102, 103, 0,
    30, 51, 7, 14, 56, 51, 30, 0,
    63, 45, 12, 12, 12, 12, 30, 0,
    51, 51, 51, 51, 51, 51, 63, 0,
    51, 51, 51, 51, 51, 30, 12, 0,
    99, 99, 99, 107, 127, 119, 99, 0,
    99, 99, 54, 28, 28, 54, 99, 0,
    51, 51, 51, 30, 12, 12, 30, 0,
    127, 99, 49, 24, 76, 102, 127, 0,
    30, 6, 6, 6, 6, 6, 30, 0,
    3, 6, 12, 24, 48, 96, 64, 0,
    30, 24, 24, 24, 24, 24, 30, 0,
    8, 28, 54, 99, 0, 0, 0, 0,
    0, 0, 0, 0, 0, 0, 0, 255,
    12, 12, 24, 0, 0, 0, 0, 0,
    0, 0, 30, 48, 62, 51, 110, 0,
    7, 6, 6, 62, 102, 102, 59, 0,
    0, 0, 30, 51, 3, 51, 30, 0,
    56, 48, 48, 62, 51, 51, 110, 0,
    0, 0, 30, 51, 63, 3, 30, 0,
    28, 54, 6, 15, 6, 6, 15, 0,
    0, 0, 110, 51, 51, 62, 48, 31,
    7, 6, 54, 110, 102, 102, 103, 0,
    12, 0, 14, 12, 12, 12, 30, 0,
    48, 0, 48, 48, 48, 51, 51, 30,
    7, 6, 102, 54, 30, 54, 103, 0,
    14, 12, 12, 12, 12, 12, 30, 0,
    0, 0, 51, 127, 127, 107, 99, 0,
    0, 0, 31, 51, 51, 51, 51, 0,
    0, 0, 30, 51, 51, 51, 30, 0,
    0, 0, 59, 102, 102, 62, 6, 15,
    0, 0, 110, 51, 51, 62, 48, 120,
    0, 0, 59, 110, 102, 6, 15, 0,
    0, 0, 62, 3, 30, 48, 31, 0,
    8, 12, 62, 12, 12, 44, 24, 0,
    0, 0, 51, 51, 51, 51, 110, 0,
    0, 0, 51, 51, 51, 30, 12, 0,
    0, 0, 99, 107, 127, 127, 54, 0,
    0, 0, 99, 54, 28, 54, 99, 0,
    0, 0, 51, 51, 51, 62, 48, 31,
    0, 0, 63, 25, 12, 38, 63, 0,
    56, 12, 12, 7, 12, 12, 56, 0,
    24, 24, 24, 0, 24, 24, 24, 0,
    7, 12, 12, 56, 12, 12, 7, 0,
    110, 59, 0, 0, 0, 0, 0, 0,
    0, 8, 28, 54, 99, 99, 127, 0,
    30, 51, 3, 51, 30, 24, 48, 30,
    0, 51, 0, 51, 51, 51, 126, 0,
    56, 0, 30, 51, 63, 3, 30, 0,
    126, 195, 60, 96, 124, 102, 252, 0,
    51, 0, 30, 48, 62, 51, 126, 0,
    7, 0, 30, 48, 62, 51, 126, 0,
    12, 12, 30, 48, 62, 51, 126, 0,
    0, 0, 30, 3, 3, 30, 48, 28,
    126, 195, 60, 102, 126, 6, 60, 0,
    51, 0, 30, 51, 63, 3, 30, 0,
    7, 0, 30, 51, 63, 3, 30, 0,
    51, 0, 14, 12, 12, 12, 30, 0,
    62, 99, 28, 24, 24, 24, 60, 0,
    7, 0, 14, 12, 12, 12, 30, 0,
    99, 28, 54, 99, 127, 99, 99, 0,
    12, 12, 0, 30, 51, 63, 51, 0,
    56, 0, 63, 6, 30, 6, 63, 0,
    0, 0, 254, 48, 254, 51, 254, 0,
    124, 54, 51, 127, 51, 51, 115, 0,
    30, 51, 0, 30, 51, 51, 30, 0,
    0, 51, 0, 30, 51, 51, 30, 0,
    0, 7, 0, 30, 51, 51, 30, 0,
    30, 51, 0, 51, 51, 51, 126, 0,
    0, 7, 0, 51, 51, 51, 126, 0,
    0, 51, 0, 51, 51, 62, 48, 31,
    195, 24, 60, 102, 102, 60, 24, 0,
    51, 0, 51, 51, 51, 51, 30, 0,
    24, 24, 126, 3, 3, 126, 24, 24,
    28, 54, 38, 15, 6, 103, 63, 0,
    51, 51, 30, 63, 12, 63, 12, 12,
    31, 51, 51, 95, 99, 243, 99, 227,
    112, 216, 24, 60, 24, 24, 27, 14,
    56, 0, 30, 48, 62, 51, 126, 0,
    28, 0, 14, 12, 12, 12, 30, 0,
    0, 56, 0, 30, 51, 51, 30, 0,
    0, 56, 0, 51, 51, 51, 126, 0,
    0, 31, 0, 31, 51, 51, 51, 0,
    63, 0, 51, 55, 63, 59, 51, 0,
    60, 54, 54, 124, 0, 126, 0, 0,
    28, 54, 54, 28, 0, 62, 0, 0,
    12, 0, 12, 6, 3, 51, 30, 0,
    0, 0, 0, 63, 3, 3, 0, 0,
    0, 0, 0, 63, 48, 48, 0, 0,
    195, 99, 51, 123, 204, 102, 51, 240,
    195, 99, 51, 219, 236, 246, 243, 192,
    24, 24, 0, 24, 24, 24, 24, 0,
    0, 204, 102, 51, 102, 204, 0, 0,
    0, 51, 102, 204, 102, 51, 0, 0,
    68, 17, 68, 17, 68, 17, 68, 17,
    170, 85, 170, 85, 170, 85, 170, 85,
    219, 238, 219, 119, 219, 238, 219, 119,
    24, 24, 24, 24, 24, 24, 24, 24,
    24, 24, 24, 24, 31, 24, 24, 24,
    24, 24, 31, 24, 31, 24, 24, 24,
    108, 108, 108, 108, 111, 108, 108, 108,
    0, 0, 0, 0, 127, 108, 108, 108,
    0, 0, 31, 24, 31, 24, 24, 24,
    108, 108, 111, 96, 111, 108, 108, 108,
    108, 108, 108, 108, 108, 108, 108, 108,
    0, 0, 127, 96, 111, 108, 108, 108,
    108, 108, 111, 96, 127, 0, 0, 0,
    108, 108, 108, 108, 127, 0, 0, 0,
    24, 24, 31, 24, 31, 0, 0, 0,
    0, 0, 0, 0, 31, 24, 24, 24,
    24, 24, 24, 24, 248, 0, 0, 0,
    24, 24, 24, 24, 255, 0, 0, 0,
    0, 0, 0, 0, 255, 24, 24, 24,
    24, 24, 24, 24, 248, 24, 24, 24,
    0, 0, 0, 0, 255, 0, 0, 0,
    24, 24, 24, 24, 255, 24, 24, 24,
    24, 24, 248, 24, 248, 24, 24, 24,
    108, 108, 108, 108, 236, 108, 108, 108,
    108, 108, 236, 12, 252, 0, 0, 0,
    0, 0, 252, 12, 236, 108, 108, 108,
    108, 108, 239, 0, 255, 0, 0, 0,
    0, 0, 255, 0, 239, 108, 108, 108,
    108, 108, 236, 12, 236, 108, 108, 108,
    0, 0, 255, 0, 255, 0, 0, 0,
    108, 108, 239, 0, 239, 108, 108, 108,
    24, 24, 255, 0, 255, 0, 0, 0,
    108, 108, 108, 108, 255, 0, 0, 0,
    0, 0, 255, 0, 255, 24, 24, 24,
    0, 0, 0, 0, 255, 108, 108, 108,
    108, 108, 108, 108, 252, 0, 0, 0,
    24, 24, 248, 24, 248, 0, 0, 0,
    0, 0, 248, 24, 248, 24, 24, 24,
    0, 0, 0, 0, 252, 108, 108, 108,
    108, 108, 108, 108, 255, 108, 108, 108,
    24, 24, 255, 24, 255, 24, 24, 24,
    24, 24, 24, 24, 31, 0, 0, 0,
    0, 0, 0, 0, 248, 24, 24, 24,
    255, 255, 255, 255, 255, 255, 255, 255,
    0, 0, 0, 0, 255, 255, 255, 255,
    15, 15, 15, 15, 15, 15, 15, 15,
    240, 240, 240, 240, 240, 240, 240, 240,
    255, 255, 255, 255, 0, 0, 0, 0,
    0, 0, 110, 59, 19, 59, 110, 0,
    0, 30, 51, 31, 51, 31, 3, 3,
    0, 63, 51, 3, 3, 3, 3, 0,
    0, 127, 54, 54, 54, 54, 54, 0,
    63, 51, 6, 12, 6, 51, 63, 0,
    0, 0, 126, 27, 27, 27, 14, 0,
    0, 102, 102, 102, 102, 62, 6, 3,
    0, 110, 59, 24, 24, 24, 24, 0,
    63, 12, 30, 51, 51, 30, 12, 63,
    28, 54, 99, 127, 99, 54, 28, 0,
    28, 54, 99, 99, 54, 54, 119, 0,
    56, 12, 24, 62, 51, 51, 30, 0,
    0, 0, 126, 219, 219, 126, 0, 0,
    96, 48, 126, 219, 219, 126, 6, 3,
    28, 6, 3, 31, 3, 6, 28, 0,
    30, 51, 51, 51, 51, 51, 51, 0,
    0, 63, 0, 63, 0, 63, 0, 0,
    12, 12, 63, 12, 12, 0, 63, 0,
    6, 12, 24, 12, 6, 0, 63, 0,
    24, 12, 6, 12, 24, 0, 63, 0,
    112, 216, 216, 24, 24, 24, 24, 24,
    24, 24, 24, 24, 24, 27, 27, 14,
    12, 12, 0, 63, 0, 12, 12, 0,
    0, 110, 59, 0, 110, 59, 0, 0,
    28, 54, 54, 28, 0, 0, 0, 0,
    0, 0, 0, 24, 24, 0, 0, 0,
    0, 0, 0, 0, 24, 0, 0, 0,
    240, 48, 48, 48, 55, 54, 60, 56,
    30, 54, 54, 54, 54, 0, 0, 0,
    14, 24, 12, 6, 30, 0, 0, 0,
    0, 0, 60, 60, 60, 60, 0, 0,
    0, 0, 0, 0, 0, 0, 0, 0}

  ''' <summary>The characters of a text with the ink code each one carries: CHR$ 16 and a number set the ink for the characters after them (codes 17 to 20 are skipped).</summary>
  Private Shared Function TextChars(text As String) As List(Of (Ch As Integer, Ink As Integer))
    Dim r As New List(Of (Ch As Integer, Ink As Integer))
    Dim ink = -1, i = 0
    Do While i < text.Length
      Dim code = AscW(text(i)) And 255
      If code >= 16 AndAlso code <= 20 AndAlso i + 4 < text.Length Then
        Dim v = AscW(text(i + 1)) And 255
        If code = 16 Then ink = v
        i += 5
      Else
        r.Add((code, ink)) : i += 1
      End If
    Loop
    Return r
  End Function


End Class
