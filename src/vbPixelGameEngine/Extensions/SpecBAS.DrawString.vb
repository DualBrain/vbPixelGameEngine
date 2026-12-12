Imports System
Imports System.Collections.Generic

' SpecBAS's DRAW with a string: a little drawing language that steers the pen. It follows SpecBAS's own interpreter (SP_DRAWGW).
Partial Public Class SpecBAS

  Private Shared m_drawScale As Double = 1.0 ' what S sets: the step is this times the number (S n makes it n / 4)

  ''' <summary>
  ''' DRAW a$: runs a string of drawing commands from the pen, which moves as it goes. U D L R go up, down, left and right and E F G H go up-right,
  ''' down-right, down-left and up-left (each followed by how far, 1 if there is no number), turned by the heading, which T sets (T n points it n
  ''' degrees the other way round, as SpecBAS does, and A n turns by quarter turns); S n sets the size of a step to n / 4; M x, y goes to a
  ''' point (relative to the pen when the x has a sign, scaled by S); B before a command moves without drawing; N before a command draws it and
  ''' goes back to where it began; C n sets the ink; P n, m fills the shape the pen is in with ink n, up to ink m. Spaces, lowercase letters and
  ''' anything else are ignored, and a number can be repeated signs, digits and a fraction. A mistake in an M or P (no comma) ends the string.
  ''' </summary>
  Public Shared Sub DRAWSTRING(commands As String)
    If commands Is Nothing Then Return
    Dim s = commands.Replace(" ", "")
    Dim p = 0
    Dim blank = False, back = False
    Dim number As Double

    Dim readNumber = Function(def As Double) As Double
                       Dim neg = False, any = False
                       Do While p < s.Length AndAlso (s(p) = "+"c OrElse s(p) = "-"c)
                         If s(p) = "-"c Then neg = Not neg
                         p += 1
                       Loop
                       Dim v = 0.0
                       Do While p < s.Length AndAlso Char.IsAsciiDigit(s(p))
                         v = v * 10 + (AscW(s(p)) - 48) : p += 1 : any = True
                       Loop
                       If p < s.Length AndAlso s(p) = "."c Then
                         p += 1
                         Dim f = 0.1
                         Do While p < s.Length AndAlso Char.IsAsciiDigit(s(p))
                           v += f * (AscW(s(p)) - 48) : f /= 10 : p += 1 : any = True
                         Loop
                       End If
                       If Not any Then Return def
                       Return If(neg, -v, v)
                     End Function

    Do While p < s.Length
      Dim ch = Char.ToUpperInvariant(s(p))
      p += 1
      Select Case ch
        Case "U"c, "D"c, "L"c, "R"c, "E"c, "F"c, "G"c, "H"c
          number = readNumber(1.0)
          Dim dir As Double
          Select Case ch
            Case "U"c : dir = -Math.PI / 2
            Case "D"c : dir = Math.PI / 2
            Case "L"c : dir = Math.PI
            Case "R"c : dir = 0
            Case "E"c : dir = -Math.PI / 4 : number *= Math.Sqrt(2)
            Case "F"c : dir = Math.PI / 4 : number *= Math.Sqrt(2)
            Case "G"c : dir = -1.25 * Math.PI : number *= Math.Sqrt(2)
            Case Else : dir = 1.25 * Math.PI : number *= Math.Sqrt(2)
          End Select
          Dim a = AngleToRad(m_heading) + dir
          Dim dist = m_drawScale * number
          Dim dx = dist * Math.Cos(a) / m_scaleX
          Dim dy = dist * Math.Sin(a) / m_scaleY
          If m_flip Then dy = -dy
          StringMove(dx, dy, blank, back)
          blank = False : back = False
        Case "M"c
          Dim relative = p < s.Length AndAlso (s(p) = "+"c OrElse s(p) = "-"c)
          Dim x = readNumber(1.0)
          If p >= s.Length OrElse s(p) <> ","c Then Return
          p += 1
          Dim y = readNumber(1.0)
          Dim dx As Double, dy As Double
          If relative Then
            dx = x * m_drawScale / m_scaleX
            dy = y * m_drawScale / m_scaleY
            If m_flip Then dy = -dy
          Else
            dx = TX(x) - m_penX
            dy = TY(y) - m_penY
          End If
          StringMove(dx, dy, blank, back)
          blank = False : back = False
        Case "B"c : blank = True
        Case "N"c : back = True
        Case "S"c : m_drawScale = readNumber(0.0) / 4.0
        Case "T"c
          If p < s.Length AndAlso Char.ToUpperInvariant(s(p)) = "A"c Then p += 1
          m_heading = RadToAngle(-readNumber(0.0) * Math.PI / 180.0)
        Case "A"c : m_heading = RadToAngle(-readNumber(0.0) * Math.PI / 2.0)
        Case "C"c : INK(CLng(Math.Round(readNumber(0.0))))
        Case "P"c
          Dim fillInk = readNumber(0.0)
          If p >= s.Length OrElse s(p) <> ","c Then Return
          p += 1
          Dim edgeInk = readNumber(0.0)
          BoundaryFill(CInt(Math.Round(m_penX)), CInt(Math.Round(m_penY)), ColorOf(CLng(Math.Round(fillInk))), ColorOf(CLng(Math.Round(edgeInk))))
          blank = False
        Case Else
          ' whitespace and anything unknown is skipped
      End Select
    Loop
  End Sub

  Private Shared Sub StringMove(dx As Double, dy As Double, blank As Boolean, back As Boolean)
    Dim x0 = m_penX, y0 = m_penY
    If blank Then
      m_penX += dx : m_penY += dy
    Else
      LineRel(dx, dy)
    End If
    If back Then m_penX = x0 : m_penY = y0
  End Sub

  ''' <summary>Fills the area around a point with one color, stopping at pixels of the edge color (and not crossing the fill color).</summary>
  Private Shared Sub BoundaryFill(x As Integer, y As Integer, fill As Pixel, edge As Pixel)
    Dim target = Pge.GetDrawTarget()
    Dim w = target.Width, h = target.Height
    If x < 0 OrElse y < 0 OrElse x >= w OrElse y >= h Then Return
    Dim open = Function(px As Integer, py As Integer) As Boolean
                 Dim c = target.GetPixel(px, py)
                 Return c <> edge AndAlso c <> fill
               End Function
    If Not open(x, y) Then Return
    Dim stack As New Stack(Of (X As Integer, Y As Integer))
    stack.Push((x, y))
    Do While stack.Count > 0
      Dim seed = stack.Pop()
      If Not open(seed.X, seed.Y) Then Continue Do
      Dim l = seed.X, r = seed.X
      Do While l > 0 AndAlso open(l - 1, seed.Y) : l -= 1 : Loop
      Do While r < w - 1 AndAlso open(r + 1, seed.Y) : r += 1 : Loop
      For i = l To r
        target.SetPixel(i, seed.Y, fill)
      Next
      For Each ny In {seed.Y - 1, seed.Y + 1}
        If ny < 0 OrElse ny >= h Then Continue For
        Dim inRun = False
        For i = l To r
          If open(i, ny) Then
            If Not inRun Then stack.Push((i, ny)) : inRun = True
          Else
            inRun = False
          End If
        Next
      Next
    Loop
  End Sub

End Class
