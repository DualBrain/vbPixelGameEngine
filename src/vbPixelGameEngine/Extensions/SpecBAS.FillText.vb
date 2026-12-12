Imports System
Imports System.Collections.Generic

' FILL with a text (ELLIPSE ... FILL a$, RECTANGLE ... FILL a$, POLYGON a() FILL a$): the shape is filled with the characters of the text, one after the other, row
' after row from the top left of the shape (the text starts over when it runs out); the ink codes in the text (CHR$ 16 and a number) choose the ink of the characters
' after them, and only the dots of the characters that fall inside the shape are drawn.
Partial Public Class SpecBAS

  Private Shared Sub TextFillRegion(x0 As Integer, y0 As Integer, x1 As Integer, y1 As Integer, inside As Func(Of Integer, Integer, Boolean), text As String, Optional paper As Long = -1)
    If String.IsNullOrEmpty(text) Then Return
    If m_font Is Nothing Then Return
    Dim chars = TextChars(text)
    If chars.Count = 0 Then Return
    Dim face = m_font
    Dim cols = Math.Max(1, (x1 - x0 + face.W) \ face.W)
    Dim n = 0
    Dim ry = y0
    Do While ry <= y1
      For cx = 0 To cols - 1
        Dim pc = chars(n Mod chars.Count)
        n += 1
        Dim gx = x0 + cx * face.W
        Dim color = If(pc.Ink >= 0, ColorOf(pc.Ink), DrawColor)
        For row = 0 To face.H - 1
          For col = 0 To face.W - 1
            Dim px = gx + col, py = ry + row
            If px < x0 OrElse px > x1 OrElse py < y0 OrElse py > y1 Then Continue For
            If face.IsOn(pc.Ch, col, row) Then
              If inside(px, py) Then Pge.Draw(px, py, color)
            ElseIf paper >= 0 Then
              If inside(px, py) Then Pge.Draw(px, py, ColorOf(paper))
            End If
          Next
        Next
      Next
      ry += face.H
    Loop
  End Sub

  ''' <summary>ELLIPSE x, y, rx, ry FILL text.</summary>
  Public Shared Sub ELLIPSETEXT(cx As Double, cy As Double, rx As Double, ry As Double, text As String, Optional paper As Long = -1)
    Dim x0 = TX(cx), y0 = TY(cy)
    Dim ia = Math.Max(1.0, Math.Abs(TW(rx))), ib = Math.Max(1.0, Math.Abs(TH(ry)))
    Dim xi = CInt(Math.Round(x0)), yi = CInt(Math.Round(y0))
    TextFillRegion(CInt(xi - ia), CInt(yi - ib), CInt(xi + ia), CInt(yi + ib),
                   Function(px, py) ((px - xi) / ia) ^ 2 + ((py - yi) / ib) ^ 2 <= 1.0, text, paper)
  End Sub

  ''' <summary>RECTANGLE x, y TO x2, y2 FILL text (given as the corner and the size, as RECT does).</summary>
  Public Shared Sub RECTTEXT(x As Double, y As Double, w As Double, h As Double, text As String)
    Dim xi = CInt(Math.Round(TX(x))), yi = CInt(Math.Round(TY(y)))
    TextFillRegion(xi, yi, xi + CInt(Math.Abs(TW(w))) - 1, yi + CInt(Math.Abs(TH(h))) - 1, Function(px, py) True, text)
  End Sub

  ''' <summary>POLYGON points FILL text.</summary>
  Public Shared Sub POLYGONTEXT(points As Double(,), first As Integer, text As String)
    Dim rows = points.GetLength(0) - first
    If rows < 3 Then Return
    Dim px(rows - 1) As Double, py(rows - 1) As Double
    Dim minX = Double.MaxValue, minY = Double.MaxValue, maxX = Double.MinValue, maxY = Double.MinValue
    For i = 0 To rows - 1
      px(i) = TX(points(first + i, first)) : py(i) = TY(points(first + i, first + 1))
      minX = Math.Min(minX, px(i)) : maxX = Math.Max(maxX, px(i))
      minY = Math.Min(minY, py(i)) : maxY = Math.Max(maxY, py(i))
    Next
    TextFillRegion(CInt(Math.Floor(minX)), CInt(Math.Floor(minY)), CInt(Math.Ceiling(maxX)), CInt(Math.Ceiling(maxY)),
                   Function(x, y)
                     Dim c = False, j = rows - 1
                     For i = 0 To rows - 1
                       If (py(i) > y) <> (py(j) > y) AndAlso x < (px(j) - px(i)) * (y - py(i)) / (py(j) - py(i)) + px(i) Then c = Not c
                       j = i
                     Next
                     Return c
                   End Function, text)
  End Sub

End Class
