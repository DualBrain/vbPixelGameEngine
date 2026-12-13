''' <summary>
''' Draws layers and decals into a sprite, on the CPU. This is what every backend gets; a renderer that can draw
''' <see cref="GPUTask"/>s itself can do it at the window's resolution instead.
''' </summary>
Friend Module DecalRasterizer

  Private ReadOnly White As Pixel = Presets.White

  ''' <summary>Puts the layers, front one last, and each one's decals, into an opaque picture.</summary>
  Friend Sub Compose(layers As List(Of LayerDesc), dest As Sprite)
    Dim data = dest.GetData()
    Array.Fill(data, New Pixel(0, 0, 0, 255), 0, dest.Width * dest.Height)
    Rasterizer3D.ClearDepth(dest.Width * dest.Height)

    For i = layers.Count - 1 To 0 Step -1
      Dim layer = layers(i)
      If i > 0 AndAlso Not layer.Show Then
        GPUTask.Recycle(layer.Tasks)
        Continue For
      End If

      If layer.Hook IsNot Nothing Then
        layer.Hook()
        GPUTask.Recycle(layer.Tasks)
        Continue For
      End If

      BlendLayer(dest, layer)
      For Each task In layer.Tasks
        DrawTask(dest, task)
      Next
      GPUTask.Recycle(layer.Tasks)
    Next
  End Sub

  Private Sub BlendLayer(dest As Sprite, layer As LayerDesc)
    Dim src = layer.DrawTarget.Sprite()
    Dim d = dest.GetData()
    Dim s = src.GetData()
    Dim w = dest.Width, h = dest.Height
    Dim tint = layer.Tint
    Dim tinted = tint.N <> White.N
    Dim plain = layer.Offset.x = 0 AndAlso layer.Offset.y = 0 AndAlso layer.Scale.x = 1 AndAlso layer.Scale.y = 1 AndAlso src.Width = w AndAlso src.Height = h

    For y = 0 To h - 1
      For x = 0 To w - 1
        Dim p As Pixel
        If plain Then
          p = s(y * w + x)
        Else
          Dim u = (x + 0.5F) / w * layer.Scale.x + layer.Offset.x
          Dim v = (y + 0.5F) / h * layer.Scale.y + layer.Offset.y
          Dim sx = Math.Clamp(CInt(Math.Floor(u * src.Width)), 0, src.Width - 1)
          Dim sy = Math.Clamp(CInt(Math.Floor(v * src.Height)), 0, src.Height - 1)
          p = s(sy * src.Width + sx)
        End If
        If tinted Then p = p * tint
        If p.A = 255 Then
          d(y * w + x) = p
        ElseIf p.A > 0 Then
          Dim a = p.A / 255.0F
          Dim q = d(y * w + x)
          d(y * w + x) = New Pixel(ClampByte(p.R * a + q.R * (1 - a)), ClampByte(p.G * a + q.G * (1 - a)), ClampByte(p.B * a + q.B * (1 - a)), 255)
        End If
      Next
    Next
  End Sub

  Friend NotInheritable Class Context
    Public Data As Pixel()
    Public Width, Height As Integer
    Public Task As GPUTask
    Public Mode As DecalMode
    Public Tint As Pixel
    Public X(), Y() As Single
  End Class

  <ThreadStatic> Private t_context As Context

  Friend Sub DrawTask(dest As Sprite, task As GPUTask)
    Dim n = task.Vertices.Count
    If n = 0 Then Return
    If task.Is3D Then
      Rasterizer3D.DrawTask(dest, task)
      Return
    End If

    ' One working set a thread keeps and refills for each piece, so drawing a piece makes nothing for the garbage collector
    Dim c = t_context
    If c Is Nothing Then
      c = New Context
      t_context = c
    End If
    c.Data = dest.GetData() : c.Width = dest.Width : c.Height = dest.Height : c.Task = task : c.Mode = task.Mode : c.Tint = task.Tint
    If c.X Is Nothing OrElse c.X.Length < n Then
      ReDim c.X(n - 1) : ReDim c.Y(n - 1)
    End If
    For i = 0 To n - 1
      Dim v = task.Vertices(i)
      c.X(i) = (v.X + 1.0F) * 0.5F * c.Width
      c.Y(i) = (1.0F - v.Y) * 0.5F * c.Height
    Next

    If task.Mode = DecalMode.Wireframe Then
      ' The outline of the shape: a loop for a fan (a polygon), the pairs for a line, the triangles' edges for the others
      Select Case task.Layout
        Case DecalStructure.Fan
          For i = 0 To n - 1
            If n = 2 AndAlso i = 1 Then Exit For
            DrawLine(c, i, (i + 1) Mod n)
          Next
        Case DecalStructure.Line
          For i = 0 To n - 2 Step 2
            DrawLine(c, i, i + 1)
          Next
        Case DecalStructure.Strip
          For i = 0 To n - 3
            DrawLine(c, i, i + 1) : DrawLine(c, i + 1, i + 2) : DrawLine(c, i + 2, i)
          Next
        Case Else
          For i = 0 To n - 3 Step 3
            DrawLine(c, i, i + 1) : DrawLine(c, i + 1, i + 2) : DrawLine(c, i + 2, i)
          Next
      End Select
      Return
    End If

    Select Case task.Layout
      Case DecalStructure.Line
        For i = 0 To n - 2
          DrawLine(c, i, i + 1)
        Next
      Case DecalStructure.Fan
        For i = 1 To n - 2
          Triangle(c, 0, i, i + 1)
        Next
      Case DecalStructure.Strip
        For i = 0 To n - 3
          Triangle(c, i, i + 1, i + 2)
        Next
      Case Else
        For i = 0 To n - 3 Step 3
          Triangle(c, i, i + 1, i + 2)
        Next
    End Select
  End Sub

  ' Mixes a color (0 to 255 each, alpha too) into a pixel the way the decal's mode says
  Friend Sub Blend(c As Context, index As Integer, r As Single, g As Single, b As Single, a As Single)
    Dim d = c.Data(index)
    Dim sr = r / 255.0F, sg = g / 255.0F, sb = b / 255.0F, sa = a / 255.0F
    Dim dr = d.R / 255.0F, dg = d.G / 255.0F, db = d.B / 255.0F
    Dim orr, og, ob As Single
    Select Case c.Mode
      Case DecalMode.Additive
        orr = sr * sa + dr : og = sg * sa + dg : ob = sb * sa + db
      Case DecalMode.Multiplicative
        orr = sr * dr + dr * (1 - sa) : og = sg * dg + dg * (1 - sa) : ob = sb * db + db * (1 - sa)
      Case DecalMode.Stencil
        orr = dr * sa : og = dg * sa : ob = db * sa
      Case DecalMode.Illuminate
        orr = sr * (1 - sa) + dr * sa : og = sg * (1 - sa) + dg * sa : ob = sb * (1 - sa) + db * sa
      Case Else
        orr = sr * sa + dr * (1 - sa) : og = sg * sa + dg * (1 - sa) : ob = sb * sa + db * (1 - sa)
    End Select
    c.Data(index) = New Pixel(ToByte(orr), ToByte(og), ToByte(ob), 255)
  End Sub

  ' A half rounds up (CInt would send it to the even number, so every odd value of a picture drawn plain would come out one too bright)
  ' A value in pixel units (0 to 255) to a byte, rounded to the nearest
  Private Function ClampByte(v As Single) As Byte
    Dim i = CInt(Fix(v + 0.5F))
    Return CByte(If(i < 0, 0, If(i > 255, 255, i)))
  End Function

  Private Function ToByte(v As Single) As Byte
    Dim i = CInt(Fix(v * 255.0F + 0.5F))
    Return CByte(If(i < 0, 0, If(i > 255, 255, i)))
  End Function

  Private Sub DrawLine(c As Context, i0 As Integer, i1 As Integer)
    Dim v0 = c.Task.Vertices(i0), v1 = c.Task.Vertices(i1)
    Dim x0 = CInt(Math.Floor(c.X(i0))), y0 = CInt(Math.Floor(c.Y(i0)))
    Dim x1 = CInt(Math.Floor(c.X(i1))), y1 = CInt(Math.Floor(c.Y(i1)))
    Dim dx = Math.Abs(x1 - x0), dy = Math.Abs(y1 - y0)
    Dim steps = Math.Max(dx, dy)
    Dim sx = If(x0 < x1, 1, -1), sy = If(y0 < y1, 1, -1)
    Dim err = dx - dy
    Dim x = x0, y = y0
    For k = 0 To steps
      If x >= 0 AndAlso x < c.Width AndAlso y >= 0 AndAlso y < c.Height Then
        Dim t = If(steps = 0, 0.0F, k / CSng(steps))
        Dim col = Mix(v0.Color, v1.Color, t) * c.Tint
        Blend(c, y * c.Width + x, col.R, col.G, col.B, col.A)
      End If
      Dim e2 = 2 * err
      If e2 > -dy Then err -= dy : x += sx
      If e2 < dx Then err += dx : y += sy
    Next
  End Sub

  Private Function Mix(a As Pixel, b As Pixel, t As Single) As Pixel
    Return New Pixel(CByte(a.R + (b.R - a.R) * t), CByte(a.G + (b.G - a.G) * t), CByte(a.B + (b.B - a.B) * t), CByte(a.A + (b.A - a.A) * t))
  End Function

  ' Whether a pixel centre exactly on an edge belongs to the triangle on its inside: it does for a top or left edge, so that
  ' two triangles sharing an edge never both draw it (or neither)
  Friend Function OwnsEdge(ax As Single, ay As Single, bx As Single, by As Single) As Boolean
    Dim dx = bx - ax, dy = by - ay
    Return dy < 0 OrElse (dy = 0 AndAlso dx > 0)
  End Function

  Private Sub Triangle(c As Context, i0 As Integer, i1 As Integer, i2 As Integer)
    Dim x0 = c.X(i0), y0 = c.Y(i0), x1 = c.X(i1), y1 = c.Y(i1), x2 = c.X(i2), y2 = c.Y(i2)
    Dim area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
    If area = 0 OrElse Single.IsNaN(area) Then Return
    ' One winding, so the inside is where the edge functions are positive
    If area < 0 Then
      Dim t = i1 : i1 = i2 : i2 = t
      x1 = c.X(i1) : y1 = c.Y(i1) : x2 = c.X(i2) : y2 = c.Y(i2)
      area = -area
    End If

    Dim minX = Math.Max(0, CInt(Math.Floor(Math.Min(x0, Math.Min(x1, x2)))))
    Dim maxX = Math.Min(c.Width - 1, CInt(Math.Ceiling(Math.Max(x0, Math.Max(x1, x2)))))
    Dim minY = Math.Max(0, CInt(Math.Floor(Math.Min(y0, Math.Min(y1, y2)))))
    Dim maxY = Math.Min(c.Height - 1, CInt(Math.Ceiling(Math.Max(y0, Math.Max(y1, y2)))))
    If minX > maxX OrElse minY > maxY Then Return

    Dim a = c.Task.Vertices(i0), b = c.Task.Vertices(i1), d = c.Task.Vertices(i2)
    Dim own0 = OwnsEdge(x1, y1, x2, y2), own1 = OwnsEdge(x2, y2, x0, y0), own2 = OwnsEdge(x0, y0, x1, y1)
    Dim decal = c.Task.Decal
    Dim invArea = 1.0F / area

    For y = minY To maxY
      Dim py = y + 0.5F
      For x = minX To maxX
        Dim px = x + 0.5F
        ' Weights of the corners: the edge opposite each one
        Dim e0 = (x2 - x1) * (py - y1) - (y2 - y1) * (px - x1)
        Dim e1 = (x0 - x2) * (py - y2) - (y0 - y2) * (px - x2)
        Dim e2 = (x1 - x0) * (py - y0) - (y1 - y0) * (px - x0)
        If e0 < 0 OrElse e1 < 0 OrElse e2 < 0 Then Continue For
        If (e0 = 0 AndAlso Not own0) OrElse (e1 = 0 AndAlso Not own1) OrElse (e2 = 0 AndAlso Not own2) Then Continue For

        Dim l0 = e0 * invArea, l1 = e1 * invArea, l2 = e2 * invArea
        Dim r = l0 * a.Color.R + l1 * b.Color.R + l2 * d.Color.R
        Dim g = l0 * a.Color.G + l1 * b.Color.G + l2 * d.Color.G
        Dim bl = l0 * a.Color.B + l1 * b.Color.B + l2 * d.Color.B
        Dim al = l0 * a.Color.A + l1 * b.Color.A + l2 * d.Color.A

        If decal IsNot Nothing Then
          Dim q = l0 * a.W + l1 * b.W + l2 * d.W
          If q = 0 Then Continue For
          Dim u = (l0 * a.U + l1 * b.U + l2 * d.U) / q
          Dim v = (l0 * a.V + l1 * b.V + l2 * d.V) / q
          Dim t = decal.Sample(u, v)
          r = r * t.R / 255.0F : g = g * t.G / 255.0F : bl = bl * t.B / 255.0F : al = al * t.A / 255.0F
        End If

        If c.Tint.N <> White.N Then
          r = r * c.Tint.R / 255.0F : g = g * c.Tint.G / 255.0F : bl = bl * c.Tint.B / 255.0F : al = al * c.Tint.A / 255.0F
        End If

        Blend(c, y * c.Width + x, r, g, bl, al)
      Next
    Next
  End Sub

End Module
