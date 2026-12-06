''' <summary>
''' The engine's default window icon: the three blocks of the vbPixelGameEngine logo, drawn at run time so that
''' no icon file has to ship with the application. A platform uses it until the application sets its own.
''' </summary>
Public NotInheritable Class EngineIcon

  Private Sub New()
  End Sub

  ' The blocks in the logo's own units (docs/icon.svg): three isometric cubes, drawn back to front
  Private Shared ReadOnly Faces As (Points As Single(), Color As UInteger)() = BuildFaces()

  Private Shared Function BuildFaces() As (Points As Single(), Color As UInteger)()
    Dim list As New List(Of (Points As Single(), Color As UInteger))
    Dim cube = Sub(cx As Single, cy As Single, top As UInteger, left As UInteger, right As UInteger)
                 list.Add(({cx, cy - 24, cx + 21, cy - 12, cx, cy, cx - 21, cy - 12}, top))
                 list.Add(({cx - 21, cy - 12, cx, cy, cx, cy + 24, cx - 21, cy + 12}, left))
                 list.Add(({cx, cy, cx + 21, cy - 12, cx + 21, cy + 12, cx, cy + 24}, right))
               End Sub
    cube(-21, 24, &HFFFFC36BUI, &HFFF08A00UI, &HFFC96A00UI) ' orange
    cube(21, 24, &HFFB794F6UI, &HFF8B5CF6UI, &HFF6D3FD6UI) ' purple
    cube(0, -12, &HFF7FE0FFUI, &HFF2FB6EEUI, &HFF1D8CC2UI) ' cyan
    Return list.ToArray()
  End Function

  Private Shared Function Inside(p As Single(), x As Single, y As Single) As Boolean
    ' Convex quadrilateral, either winding
    Dim sign = 0
    For i = 0 To 3
      Dim j = (i + 1) And 3
      Dim cross = (p(j * 2) - p(i * 2)) * (y - p(i * 2 + 1)) - (p(j * 2 + 1) - p(i * 2 + 1)) * (x - p(i * 2))
      Dim s = Math.Sign(cross)
      If s = 0 Then Continue For
      If sign = 0 Then sign = s
      If s <> sign Then Return False
    Next
    Return True
  End Function

  ''' <summary>
  ''' The pixels of a window's icon at size x size, RGBA bytes, top row first: the application's own icon (any size, scaled to
  ''' fit with its proportions kept and a transparent margin; a pixel's alpha is used) or, when it is Nothing, the engine's.
  ''' </summary>
  Public Shared Function RenderFor(icon As Sprite, size As Integer) As Byte()
    If icon Is Nothing OrElse icon.Width <= 0 OrElse icon.Height <= 0 Then Return Render(size)
    Dim pixels(size * size * 4 - 1) As Byte
    Dim scale = Math.Max(icon.Width, icon.Height) / CDbl(size) ' source pixels per icon pixel
    Dim shownW = CInt(Math.Round(icon.Width / scale)), shownH = CInt(Math.Round(icon.Height / scale))
    Dim offX = (size - shownW) \ 2, offY = (size - shownH) \ 2
    For y = 0 To shownH - 1
      For x = 0 To shownW - 1
        ' The average of the source pixels this one covers (a box filter), weighted by alpha so a transparent edge does not darken
        Dim x0 = CInt(Math.Floor(x * scale)), x1 = Math.Min(icon.Width, Math.Max(x0 + 1, CInt(Math.Ceiling((x + 1) * scale))))
        Dim y0 = CInt(Math.Floor(y * scale)), y1 = Math.Min(icon.Height, Math.Max(y0 + 1, CInt(Math.Ceiling((y + 1) * scale))))
        Dim r As Long = 0, g As Long = 0, b As Long = 0, a As Long = 0, n As Long = 0
        For sy = y0 To y1 - 1
          For sx = x0 To x1 - 1
            Dim p = icon.GetPixel(sx, sy)
            r += CLng(p.R) * p.A : g += CLng(p.G) * p.A : b += CLng(p.B) * p.A : a += p.A : n += 1
          Next
        Next
        Dim o = ((offY + y) * size + offX + x) * 4
        If a > 0 Then
          pixels(o) = CByte(r \ a) : pixels(o + 1) = CByte(g \ a) : pixels(o + 2) = CByte(b \ a) : pixels(o + 3) = CByte(a \ n)
        End If
      Next
    Next
    Return pixels
  End Function

  ''' <summary>Renders the icon as size x size pixels, RGBA bytes, top row first, with a transparent background.</summary>
  Public Shared Function Render(size As Integer) As Byte()
    Const Extent As Single = 92.0F ' the blocks span 84 units both ways, plus a margin
    Dim scale = Extent / size
    Dim pixels(size * size * 4 - 1) As Byte
    Const Sub4 = 4
    For y = 0 To size - 1
      For x = 0 To size - 1
        ' VB keeps a local across loop passes, so these start from zero explicitly
        Dim r As Integer = 0, g As Integer = 0, b As Integer = 0, a As Integer = 0
        For sy = 0 To Sub4 - 1
          For sx = 0 To Sub4 - 1
            Dim u = (x + (sx + 0.5F) / Sub4) * scale - Extent / 2
            Dim v = (y + (sy + 0.5F) / Sub4) * scale - Extent / 2 + 6 ' the blocks span y -36 to 48
            For i = Faces.Length - 1 To 0 Step -1
              If Inside(Faces(i).Points, u, v) Then
                Dim c = Faces(i).Color
                r += CInt((c >> 16) And &HFFUI) : g += CInt((c >> 8) And &HFFUI) : b += CInt(c And &HFFUI) : a += 255
                Exit For
              End If
            Next
          Next
        Next
        Dim n = Sub4 * Sub4
        Dim o = (y * size + x) * 4
        If a > 0 Then
          ' Colors are averaged over the covered samples only (not premultiplied)
          Dim covered = a \ 255
          pixels(o) = CByte(r \ covered) : pixels(o + 1) = CByte(g \ covered) : pixels(o + 2) = CByte(b \ covered)
          pixels(o + 3) = CByte(a \ n)
        End If
      Next
    Next
    Return pixels
  End Function

End Class
