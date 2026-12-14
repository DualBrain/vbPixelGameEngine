' TrueType font file reader, part of the TrueType extension.
' Self-contained: depends only on the .NET base library. Reads the tables needed to draw text (head, maxp, hhea, hmtx, cmap,
' loca, glyf) from a .ttf with TrueType outlines. CFF/OpenType (.otf) outlines are not supported; hinting and kerning are ignored.

Imports System.IO

Namespace Global.VbPixelGameEngine.TrueType

  ''' <summary>One point of a glyph outline, in font units.</summary>
  Friend Structure OutlinePoint
    Public X As Double
    Public Y As Double
    Public OnCurve As Boolean

    Public Sub New(x As Double, y As Double, onCurve As Boolean)
      Me.X = x : Me.Y = y : Me.OnCurve = onCurve
    End Sub
  End Structure

  Friend NotInheritable Class TrueTypeFile

    Private ReadOnly _d As Byte()
    Private ReadOnly _tables As New Dictionary(Of String, Integer)
    Private ReadOnly _glyf As Integer
    Private ReadOnly _loca As Integer
    Private ReadOnly _hmtx As Integer
    Private ReadOnly _locaLong As Boolean
    Private ReadOnly _numHMetrics As Integer
    Private _cmapOffset As Integer = -1
    Private _cmapFormat As Integer

    Friend ReadOnly UnitsPerEm As Integer
    Friend ReadOnly Ascender As Integer
    Friend ReadOnly Descender As Integer      ' negative below the baseline
    Friend ReadOnly LineGap As Integer
    Friend ReadOnly NumGlyphs As Integer

    Friend Sub New(data As Byte())
      ArgumentNullException.ThrowIfNull(data)
      _d = data
      If data.Length < 12 Then Throw New InvalidDataException("Not a TrueType font: file too short.")
      Dim version = U32(0)
      If version = &H4F54544FL Then Throw New NotSupportedException("OpenType fonts with CFF outlines (.otf) are not supported; use a TrueType (.ttf) font.")
      If version <> &H10000L AndAlso version <> &H74727565L Then Throw New InvalidDataException("Not a TrueType font (unknown file signature).")
      Dim n = U16(4)
      For i = 0 To n - 1
        Dim rec = 12 + i * 16
        Dim tag = System.Text.Encoding.ASCII.GetString(data, rec, 4)
        _tables(tag) = CInt(U32(rec + 8))
      Next
      Dim head = Table("head"), maxp = Table("maxp"), hhea = Table("hhea")
      _hmtx = Table("hmtx") : _loca = Table("loca") : _glyf = Table("glyf")
      UnitsPerEm = U16(head + 18)
      If UnitsPerEm < 16 Then Throw New InvalidDataException("Invalid unitsPerEm.")
      _locaLong = S16(head + 50) <> 0
      NumGlyphs = U16(maxp + 4)
      Ascender = S16(hhea + 4) : Descender = S16(hhea + 6) : LineGap = S16(hhea + 8)
      _numHMetrics = Math.Max(1, U16(hhea + 34))
      ChooseCmap()
    End Sub

    Private Function Table(tag As String) As Integer
      Dim o As Integer
      If Not _tables.TryGetValue(tag, o) Then Throw New InvalidDataException($"Font has no '{tag}' table.")
      Return o
    End Function

    ' ---------------------------------------------------------------- big-endian readers

    Private Function U16(o As Integer) As Integer
      If o < 0 OrElse o + 2 > _d.Length Then Throw New InvalidDataException("Font data is truncated or corrupt.")
      Return (CInt(_d(o)) << 8) Or _d(o + 1)
    End Function

    Private Function S16(o As Integer) As Integer
      Dim v = U16(o)
      Return If(v >= &H8000, v - &H10000, v)
    End Function

    Private Function U32(o As Integer) As Long
      If o < 0 OrElse o + 4 > _d.Length Then Throw New InvalidDataException("Font data is truncated or corrupt.")
      Return (CLng(_d(o)) << 24) Or (CLng(_d(o + 1)) << 16) Or (CLng(_d(o + 2)) << 8) Or _d(o + 3)
    End Function

    Private Function S8(o As Integer) As Integer
      If o < 0 OrElse o >= _d.Length Then Throw New InvalidDataException("Font data is truncated or corrupt.")
      Return CInt(CSByte(If(_d(o) > 127, CInt(_d(o)) - 256, CInt(_d(o)))))
    End Function

    Private Function F2Dot14(o As Integer) As Double
      Return S16(o) / 16384.0
    End Function

    ' ---------------------------------------------------------------- character map

    Private Sub ChooseCmap()
      Dim cmap As Integer
      If Not _tables.TryGetValue("cmap", cmap) Then Throw New InvalidDataException("Font has no 'cmap' table.")
      Dim count = U16(cmap + 2)
      Dim best = -1, bestRank = -1
      For i = 0 To count - 1
        Dim rec = cmap + 4 + i * 8
        Dim platform = U16(rec), encoding = U16(rec + 2)
        Dim off = cmap + CInt(U32(rec + 4))
        Dim fmt = U16(off)
        Dim rank = -1
        If platform = 3 AndAlso encoding = 10 AndAlso fmt = 12 Then rank = 4
        If platform = 3 AndAlso encoding = 1 AndAlso fmt = 4 Then rank = 3
        If platform = 0 AndAlso (fmt = 4 OrElse fmt = 12) Then rank = Math.Max(rank, 2)
        If rank > bestRank Then bestRank = rank : best = off
      Next
      If best < 0 Then Throw New InvalidDataException("Font has no usable Unicode character map.")
      _cmapOffset = best
      _cmapFormat = U16(best)
    End Sub

    ''' <summary>The glyph for a Unicode code point (0 = missing).</summary>
    Friend Function GlyphIndex(codePoint As Integer) As Integer
      Dim o = _cmapOffset
      If _cmapFormat = 4 Then
        If codePoint > &HFFFF Then Return 0
        Dim segX2 = U16(o + 6)
        Dim endCodes = o + 14
        Dim startCodes = endCodes + segX2 + 2
        Dim deltas = startCodes + segX2
        Dim ranges = deltas + segX2
        For i = 0 To segX2 \ 2 - 1
          If U16(endCodes + 2 * i) >= codePoint Then
            Dim start = U16(startCodes + 2 * i)
            If start > codePoint Then Return 0
            Dim delta = S16(deltas + 2 * i)
            Dim ro = U16(ranges + 2 * i)
            If ro = 0 Then Return (codePoint + delta) And &HFFFF
            Dim g = U16(ranges + 2 * i + ro + 2 * (codePoint - start))
            Return If(g = 0, 0, (g + delta) And &HFFFF)
          End If
        Next
        Return 0
      End If
      Dim groups = CInt(U32(o + 12))
      For i = 0 To groups - 1
        Dim gp = o + 16 + i * 12
        Dim s = U32(gp), e = U32(gp + 4)
        If codePoint >= s AndAlso codePoint <= e Then Return CInt(U32(gp + 8) + (codePoint - s))
      Next
      Return 0
    End Function

    ''' <summary>Advance width in font units.</summary>
    Friend Function Advance(glyph As Integer) As Integer
      Dim i = If(glyph < _numHMetrics, glyph, _numHMetrics - 1)
      Return U16(_hmtx + 4 * i)
    End Function

    ' ---------------------------------------------------------------- outlines

    Private Function GlyphOffset(index As Integer) As Integer
      Return If(_locaLong, CInt(U32(_loca + 4 * index)), U16(_loca + 2 * index) * 2)
    End Function

    ''' <summary>The contours of a glyph in font units, y up. Empty for blank glyphs such as the space.</summary>
    Friend Function GetOutline(glyph As Integer, Optional depth As Integer = 0) As List(Of List(Of OutlinePoint))
      Dim result As New List(Of List(Of OutlinePoint))
      If glyph < 0 OrElse glyph >= NumGlyphs OrElse depth > 6 Then Return result
      Dim o0 = GlyphOffset(glyph), o1 = GlyphOffset(glyph + 1)
      If o1 <= o0 Then Return result
      Dim p = _glyf + o0
      Dim nContours = S16(p)
      p += 10
      If nContours >= 0 Then
        ReadSimple(p, nContours, result)
      Else
        ReadComposite(p, depth, result)
      End If
      Return result
    End Function

    Private Sub ReadSimple(p As Integer, nContours As Integer, result As List(Of List(Of OutlinePoint)))
      If nContours = 0 Then Return
      Dim ends(nContours - 1) As Integer
      For i = 0 To nContours - 1
        ends(i) = U16(p + 2 * i)
      Next
      p += 2 * nContours
      Dim nPts = ends(nContours - 1) + 1
      p += 2 + U16(p)                 ' skip hinting instructions
      Dim flags(nPts - 1) As Byte
      Dim n = 0
      While n < nPts
        Dim f = _d(p) : p += 1
        flags(n) = f : n += 1
        If (f And 8) <> 0 Then
          Dim rep = _d(p) : p += 1
          For k = 1 To rep
            If n < nPts Then flags(n) = f : n += 1
          Next
        End If
      End While
      Dim xs(nPts - 1) As Integer, ys(nPts - 1) As Integer
      Dim v = 0
      For i = 0 To nPts - 1
        Dim f = flags(i)
        If (f And 2) <> 0 Then
          Dim dx = _d(p) : p += 1
          v += If((f And 16) <> 0, dx, -dx)
        ElseIf (f And 16) = 0 Then
          v += S16(p) : p += 2
        End If
        xs(i) = v
      Next
      v = 0
      For i = 0 To nPts - 1
        Dim f = flags(i)
        If (f And 4) <> 0 Then
          Dim dy = _d(p) : p += 1
          v += If((f And 32) <> 0, dy, -dy)
        ElseIf (f And 32) = 0 Then
          v += S16(p) : p += 2
        End If
        ys(i) = v
      Next
      Dim start = 0
      For c = 0 To nContours - 1
        Dim contour As New List(Of OutlinePoint)
        For i = start To ends(c)
          contour.Add(New OutlinePoint(xs(i), ys(i), (flags(i) And 1) <> 0))
        Next
        start = ends(c) + 1
        result.Add(contour)
      Next
    End Sub

    Private Sub ReadComposite(p As Integer, depth As Integer, result As List(Of List(Of OutlinePoint)))
      Dim flags As Integer
      Do
        flags = U16(p)
        Dim component = U16(p + 2)
        p += 4
        Dim a1 As Integer, a2 As Integer
        If (flags And 1) <> 0 Then
          a1 = S16(p) : a2 = S16(p + 2) : p += 4
        Else
          a1 = S8(p) : a2 = S8(p + 1) : p += 2
        End If
        Dim dx = 0.0, dy = 0.0
        If (flags And 2) <> 0 Then dx = a1 : dy = a2      ' (point matching is not supported: offset stays 0)
        Dim m11 = 1.0, m12 = 0.0, m21 = 0.0, m22 = 1.0
        If (flags And 8) <> 0 Then
          m11 = F2Dot14(p) : m22 = m11 : p += 2
        ElseIf (flags And &H40) <> 0 Then
          m11 = F2Dot14(p) : m22 = F2Dot14(p + 2) : p += 4
        ElseIf (flags And &H80) <> 0 Then
          m11 = F2Dot14(p) : m12 = F2Dot14(p + 2) : m21 = F2Dot14(p + 4) : m22 = F2Dot14(p + 6) : p += 8
        End If
        For Each contour In GetOutline(component, depth + 1)
          Dim moved As New List(Of OutlinePoint)(contour.Count)
          For Each pt In contour
            moved.Add(New OutlinePoint(m11 * pt.X + m21 * pt.Y + dx, m12 * pt.X + m22 * pt.Y + dy, pt.OnCurve))
          Next
          result.Add(moved)
        Next
      Loop While (flags And &H20) <> 0
    End Sub

  End Class

End Namespace
