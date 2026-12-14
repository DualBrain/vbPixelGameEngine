' Anti-aliased glyph rasterizer, part of the TrueType extension.
' Flattens the quadratic outlines into lines and accumulates exact pixel coverage (signed-area method), so edges are smooth
' without supersampling. Self-contained: depends only on the .NET base library.

Namespace Global.VbPixelGameEngine.TrueType

  ''' <summary>A rendered glyph: 8-bit coverage, row by row. <c>OffsetX</c> is from the pen to the left edge; <c>Top</c> is from the baseline up to the top edge.</summary>
  Friend NotInheritable Class GlyphBitmap
    Friend Width As Integer
    Friend Height As Integer
    Friend OffsetX As Integer
    Friend Top As Integer
    Friend Alpha As Byte() = Array.Empty(Of Byte)()
  End Class

  Friend NotInheritable Class GlyphRasterizer

    Private Sub New()
    End Sub

    ''' <param name="scale">Pixels per font unit.</param>
    ''' <param name="gamma">Coverage curve; below 1 makes text bolder, 1 leaves coverage as computed.</param>
    Friend Shared Function Render(contours As List(Of List(Of OutlinePoint)), scale As Double, gamma As Double) As GlyphBitmap
      Dim bmp As New GlyphBitmap
      Dim any = False
      Dim minX = Double.MaxValue, minY = Double.MaxValue, maxX = Double.MinValue, maxY = Double.MinValue
      For Each c In contours
        For Each p In c
          any = True
          minX = Math.Min(minX, p.X * scale) : maxX = Math.Max(maxX, p.X * scale)
          minY = Math.Min(minY, p.Y * scale) : maxY = Math.Max(maxY, p.Y * scale)
        Next
      Next
      If Not any Then Return bmp

      Dim bx0 = CInt(Math.Floor(minX)), bx1 = CInt(Math.Ceiling(maxX))
      Dim by0 = CInt(Math.Floor(minY)), by1 = CInt(Math.Ceiling(maxY))
      Dim w = Math.Max(1, bx1 - bx0), h = Math.Max(1, by1 - by0)
      Dim stride = w + 3
      Dim acc(stride * h - 1) As Single

      For Each c In contours
        Flatten(c, scale, bx0, by1, Sub(x0, y0, x1, y1) AddLine(acc, stride, w, h, x0, y0, x1, y1))
      Next

      Dim table(255) As Byte
      For i = 0 To 255
        table(i) = CByte(Math.Clamp(CInt(Math.Round(Math.Pow(i / 255.0, gamma) * 255.0)), 0, 255))
      Next
      bmp.Width = w : bmp.Height = h : bmp.OffsetX = bx0 : bmp.Top = by1
      ReDim bmp.Alpha(w * h - 1)
      For y = 0 To h - 1
        Dim sum As Double = 0
        For x = 0 To w - 1
          sum += acc(y * stride + x)
          Dim cov = Math.Min(1.0, Math.Abs(sum))
          bmp.Alpha(y * w + x) = table(CInt(Math.Round(cov * 255.0)))
        Next
      Next
      Return bmp
    End Function

    ' ---------------------------------------------------------------- outline to lines

    Private Shared Sub Flatten(contour As List(Of OutlinePoint), scale As Double, bx0 As Integer, by1 As Integer,
                               emit As Action(Of Double, Double, Double, Double))
      Dim n = contour.Count
      If n < 2 Then Return
      ' Start on an on-curve point (if the contour has none, start at the midpoint of the last and first).
      Dim pts As New List(Of OutlinePoint)(n + 1)
      If contour(0).OnCurve Then
        pts.AddRange(contour)
      ElseIf contour(n - 1).OnCurve Then
        pts.Add(contour(n - 1))
        For i = 0 To n - 2 : pts.Add(contour(i)) : Next
      Else
        pts.Add(New OutlinePoint((contour(n - 1).X + contour(0).X) / 2, (contour(n - 1).Y + contour(0).Y) / 2, True))
        pts.AddRange(contour)
      End If
      Dim m = pts.Count
      ' to pixel space (y down)
      Dim px(m - 1) As Double, py(m - 1) As Double
      For i = 0 To m - 1
        px(i) = pts(i).X * scale - bx0
        py(i) = by1 - pts(i).Y * scale
      Next
      Dim cx = px(0), cy = py(0)
      Dim k = 1
      While k <= m
        Dim a = k Mod m
        If pts(a).OnCurve Then
          emit(cx, cy, px(a), py(a))
          cx = px(a) : cy = py(a)
          k += 1
        Else
          Dim b = (k + 1) Mod m
          If pts(b).OnCurve Then
            Quad(cx, cy, px(a), py(a), px(b), py(b), emit)
            cx = px(b) : cy = py(b)
            k += 2
          Else
            Dim mx = (px(a) + px(b)) / 2, my = (py(a) + py(b)) / 2
            Quad(cx, cy, px(a), py(a), mx, my, emit)
            cx = mx : cy = my
            k += 1
          End If
        End If
      End While
    End Sub

    Private Shared Sub Quad(x0 As Double, y0 As Double, x1 As Double, y1 As Double, x2 As Double, y2 As Double,
                            emit As Action(Of Double, Double, Double, Double))
      Dim length = Math.Sqrt((x1 - x0) ^ 2 + (y1 - y0) ^ 2) + Math.Sqrt((x2 - x1) ^ 2 + (y2 - y1) ^ 2)
      Dim steps = Math.Clamp(CInt(Math.Ceiling(length / 1.5)), 2, 32)
      Dim px = x0, py = y0
      For i = 1 To steps
        Dim t = i / steps, u = 1 - t
        Dim x = u * u * x0 + 2 * u * t * x1 + t * t * x2
        Dim y = u * u * y0 + 2 * u * t * y1 + t * t * y2
        emit(px, py, x, y)
        px = x : py = y
      Next
    End Sub

    ' ---------------------------------------------------------------- exact-area coverage accumulation

    Private Shared Sub AddLine(a As Single(), stride As Integer, w As Integer, h As Integer,
                               x0 As Double, y0 As Double, x1 As Double, y1 As Double)
      If y0 = y1 Then Return
      Dim dir As Double = 1
      If y0 > y1 Then
        Dim tx = x0 : x0 = x1 : x1 = tx
        Dim ty = y0 : y0 = y1 : y1 = ty
        dir = -1
      End If
      Dim dxdy = (x1 - x0) / (y1 - y0)
      Dim x = x0
      Dim yStart As Integer
      If y0 < 0 Then
        x -= y0 * dxdy
        yStart = 0
      Else
        yStart = CInt(Math.Floor(y0))
      End If
      Dim yEnd = Math.Min(h, CInt(Math.Ceiling(y1)))
      For y = yStart To yEnd - 1
        Dim row = y * stride
        Dim dy = Math.Min(y + 1.0, y1) - Math.Max(CDbl(y), y0)
        Dim xnext = x + dxdy * dy
        Dim d = dy * dir
        Dim xa = Math.Clamp(Math.Min(x, xnext), 0.0, CDbl(w))
        Dim xb = Math.Clamp(Math.Max(x, xnext), 0.0, CDbl(w))
        Dim x0floor = Math.Floor(xa)
        Dim x0i = CInt(x0floor)
        Dim x1ceil = Math.Ceiling(xb)
        Dim x1i = CInt(x1ceil)
        If x1i <= x0i + 1 Then
          Dim xmf = 0.5 * (xa + xb) - x0floor
          a(row + x0i) += CSng(d - d * xmf)
          a(row + x0i + 1) += CSng(d * xmf)
        Else
          Dim s = 1.0 / (xb - xa)
          Dim x0f = xa - x0floor
          Dim a0 = 0.5 * s * (1.0 - x0f) * (1.0 - x0f)
          Dim x1f = xb - x1ceil + 1.0
          Dim am = 0.5 * s * x1f * x1f
          a(row + x0i) += CSng(d * a0)
          If x1i = x0i + 2 Then
            a(row + x0i + 1) += CSng(d * (1.0 - a0 - am))
          Else
            Dim a1 = s * (1.5 - x0f)
            a(row + x0i + 1) += CSng(d * (a1 - a0))
            For xi = x0i + 2 To x1i - 2
              a(row + xi) += CSng(d * s)
            Next
            Dim a2 = a1 + (x1i - x0i - 3) * s
            a(row + x1i - 1) += CSng(d * (1.0 - a2 - am))
          End If
          a(row + x1i) += CSng(d * am)
        End If
        x = xnext
      Next
    End Sub

  End Class

End Namespace
