''' <summary>
''' Draws 3D <see cref="GPUTask"/>s (hardware 3D, see <c>PixelGameEngine.DrawMesh3D</c>) into a sprite on the CPU, with a depth buffer: what
''' a backend without a 3D renderer of its own gets. It follows OpenGL: column by column matrices, clip space -1 to 1 in x, y and z
''' (+1 at the top), triangles clipped to the near and far planes, depth tested "less", texture coordinates and colors perspective correct.
''' </summary>
Friend Module Rasterizer3D

  Private ReadOnly White As Pixel = Presets.White
  Private m_depth As Single()
  Private m_depthCount As Integer

  ''' <summary>Makes the depth buffer cover <paramref name="count"/> pixels and sets every depth to the far plane.</summary>
  Friend Sub ClearDepth(count As Integer)
    If m_depth Is Nothing OrElse m_depth.Length < count Then ReDim m_depth(count - 1)
    m_depthCount = count
    Array.Fill(m_depth, 1.0F, 0, count)
  End Sub

  ''' <summary>The depth (-1 near to 1 far) at a pixel of the last frame drawn, or 1 where nothing was.</summary>
  Friend Function DepthAt(index As Integer) As Single
    If m_depth Is Nothing OrElse index < 0 OrElse index >= m_depthCount Then Return 1.0F
    Return m_depth(index)
  End Function

  ''' <summary>The matrix product <paramref name="a"/> times <paramref name="b"/> (16 numbers each, column by column).</summary>
  Friend Function Multiply(a As Single(), b As Single()) As Single()
    Dim r(15) As Single
    For c = 0 To 3
      For row = 0 To 3
        r(c * 4 + row) = a(row) * b(c * 4) + a(4 + row) * b(c * 4 + 1) + a(8 + row) * b(c * 4 + 2) + a(12 + row) * b(c * 4 + 3)
      Next
    Next
    Return r
  End Function

  Friend ReadOnly Property Identity As Single()
    Get
      Return {1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1}
    End Get
  End Property

  ' A corner in clip space, with the things that vary across a shape
  Private Structure ClipVertex
    Public X, Y, Z, W As Single
    Public U, V As Single
    Public R, G, B, A As Single
  End Structure

  ' A corner on the screen: pixel position, depth, 1/w, and each varying thing already divided by w
  Private Structure ScreenVertex
    Public X, Y, Z, InvW As Single
    Public U, V As Single
    Public R, G, B, A As Single
  End Structure

  Private Function Lerp(a As ClipVertex, b As ClipVertex, t As Single) As ClipVertex
    Return New ClipVertex With {
      .X = a.X + (b.X - a.X) * t, .Y = a.Y + (b.Y - a.Y) * t, .Z = a.Z + (b.Z - a.Z) * t, .W = a.W + (b.W - a.W) * t,
      .U = a.U + (b.U - a.U) * t, .V = a.V + (b.V - a.V) * t,
      .R = a.R + (b.R - a.R) * t, .G = a.G + (b.G - a.G) * t, .B = a.B + (b.B - a.B) * t, .A = a.A + (b.A - a.A) * t}
  End Function

  ' Distance of a corner inside a clip plane (near: z >= -w, far: z <= w); negative is outside
  Private Function Inside(v As ClipVertex, plane As Integer) As Single
    Return If(plane = 0, v.Z + v.W, v.W - v.Z)
  End Function

  Friend Sub DrawTask(dest As Sprite, task As GPUTask)
    Dim n = task.Vertices.Count
    If n = 0 Then Return
    Dim w = dest.Width, h = dest.Height
    If m_depth Is Nothing OrElse m_depthCount <> w * h Then ClearDepth(w * h)

    Dim m = If(task.Projection Is Nothing, task.ModelView, Multiply(task.Projection, task.ModelView))
    Dim cv(n - 1) As ClipVertex
    For i = 0 To n - 1
      Dim v = task.Vertices(i)
      cv(i) = New ClipVertex With {
        .X = m(0) * v.X + m(4) * v.Y + m(8) * v.Z + m(12),
        .Y = m(1) * v.X + m(5) * v.Y + m(9) * v.Z + m(13),
        .Z = m(2) * v.X + m(6) * v.Y + m(10) * v.Z + m(14),
        .W = m(3) * v.X + m(7) * v.Y + m(11) * v.Z + m(15),
        .U = v.U, .V = v.V, .R = v.Color.R, .G = v.Color.G, .B = v.Color.B, .A = v.Color.A}
    Next

    Dim c As New DecalRasterizer.Context With {.Data = dest.GetData(), .Width = w, .Height = h, .Task = task, .Mode = task.Mode, .Tint = task.Tint}

    If task.Mode = DecalMode.Wireframe Then
      Select Case task.Layout
        Case DecalStructure.Fan
          For i = 0 To n - 1
            If n = 2 AndAlso i = 1 Then Exit For
            Segment(c, cv(i), cv((i + 1) Mod n))
          Next
        Case DecalStructure.Line
          For i = 0 To n - 2 Step 2
            Segment(c, cv(i), cv(i + 1))
          Next
        Case DecalStructure.Strip
          For i = 0 To n - 3
            Segment(c, cv(i), cv(i + 1)) : Segment(c, cv(i + 1), cv(i + 2)) : Segment(c, cv(i + 2), cv(i))
          Next
        Case Else
          For i = 0 To n - 3 Step 3
            Segment(c, cv(i), cv(i + 1)) : Segment(c, cv(i + 1), cv(i + 2)) : Segment(c, cv(i + 2), cv(i))
          Next
      End Select
      Return
    End If

    Select Case task.Layout
      Case DecalStructure.Line
        For i = 0 To n - 2
          Segment(c, cv(i), cv(i + 1))
        Next
      Case DecalStructure.Fan
        For i = 1 To n - 2
          Triangle(c, cv(0), cv(i), cv(i + 1))
        Next
      Case DecalStructure.Strip
        For i = 0 To n - 3
          ' Every other triangle of a strip runs the other way round; flip it back so that the winding is the mesh's
          If (i And 1) = 0 Then Triangle(c, cv(i), cv(i + 1), cv(i + 2)) Else Triangle(c, cv(i + 1), cv(i), cv(i + 2))
        Next
      Case Else
        For i = 0 To n - 3 Step 3
          Triangle(c, cv(i), cv(i + 1), cv(i + 2))
        Next
    End Select
  End Sub

  Private Function ToScreen(v As ClipVertex, c As DecalRasterizer.Context) As ScreenVertex
    Dim iw = 1.0F / v.W
    Return New ScreenVertex With {
      .X = (v.X * iw + 1.0F) * 0.5F * c.Width, .Y = (1.0F - v.Y * iw) * 0.5F * c.Height, .Z = v.Z * iw, .InvW = iw,
      .U = v.U * iw, .V = v.V * iw, .R = v.R * iw, .G = v.G * iw, .B = v.B * iw, .A = v.A * iw}
  End Function

  ' Whether a point is seen: in front of the depth already there (when depth testing); sets the depth
  Private Function PassDepth(c As DecalRasterizer.Context, index As Integer, z As Single) As Boolean
    If z < -1.0F OrElse z > 1.0F Then Return False
    If Not c.Task.Depth Then Return True
    If z >= m_depth(index) Then Return False
    m_depth(index) = z
    Return True
  End Function

  Private Sub Segment(c As DecalRasterizer.Context, a As ClipVertex, b As ClipVertex)
    For plane = 0 To 1
      Dim da = Inside(a, plane), db = Inside(b, plane)
      If da < 0 AndAlso db < 0 Then Return
      If da < 0 Then
        a = Lerp(a, b, da / (da - db))
      ElseIf db < 0 Then
        b = Lerp(a, b, da / (da - db))
      End If
    Next
    If a.W <= 0 OrElse b.W <= 0 Then Return

    Dim p0 = ToScreen(a, c), p1 = ToScreen(b, c)
    Dim x0 = CInt(Math.Floor(p0.X)), y0 = CInt(Math.Floor(p0.Y))
    Dim x1 = CInt(Math.Floor(p1.X)), y1 = CInt(Math.Floor(p1.Y))
    Dim dx = Math.Abs(x1 - x0), dy = Math.Abs(y1 - y0)
    Dim steps = Math.Max(dx, dy)
    If steps > 100000 Then Return
    Dim sx = If(x0 < x1, 1, -1), sy = If(y0 < y1, 1, -1)
    Dim err = dx - dy
    Dim x = x0, y = y0
    For k = 0 To steps
      If x >= 0 AndAlso x < c.Width AndAlso y >= 0 AndAlso y < c.Height Then
        Dim t = If(steps = 0, 0.0F, k / CSng(steps))
        Dim z = p0.Z + (p1.Z - p0.Z) * t
        Dim index = y * c.Width + x
        If PassDepth(c, index, z) Then
          ' Perspective correct: mix the colors divided by w, then divide by the mixed 1/w
          Dim iw = p0.InvW + (p1.InvW - p0.InvW) * t
          Dim r = (p0.R + (p1.R - p0.R) * t) / iw
          Dim g = (p0.G + (p1.G - p0.G) * t) / iw
          Dim bl = (p0.B + (p1.B - p0.B) * t) / iw
          Dim al = (p0.A + (p1.A - p0.A) * t) / iw
          If c.Tint.N <> White.N Then
            r = r * c.Tint.R / 255.0F : g = g * c.Tint.G / 255.0F : bl = bl * c.Tint.B / 255.0F : al = al * c.Tint.A / 255.0F
          End If
          DecalRasterizer.Blend(c, index, r, g, bl, al)
        End If
      End If
      Dim e2 = 2 * err
      If e2 > -dy Then err -= dy : x += sx
      If e2 < dx Then err += dx : y += sy
    Next
  End Sub

  Private Sub Triangle(c As DecalRasterizer.Context, a As ClipVertex, b As ClipVertex, d As ClipVertex)
    ' Cut to the near and far planes: the result is a polygon of up to 5 corners, in the same winding
    Dim poly As New List(Of ClipVertex) From {a, b, d}
    For plane = 0 To 1
      Dim cut As New List(Of ClipVertex)(poly.Count + 1)
      For i = 0 To poly.Count - 1
        Dim p = poly(i), q = poly((i + 1) Mod poly.Count)
        Dim dp = Inside(p, plane), dq = Inside(q, plane)
        If dp >= 0 Then cut.Add(p)
        If (dp >= 0) <> (dq >= 0) Then cut.Add(Lerp(p, q, dp / (dp - dq)))
      Next
      poly = cut
      If poly.Count < 3 Then Return
    Next

    Dim pv(poly.Count - 1) As ScreenVertex
    For i = 0 To poly.Count - 1
      If poly(i).W <= 0 Then Return
      pv(i) = ToScreen(poly(i), c)
    Next

    ' Which way round it faces, as seen on the screen with y up (counterclockwise is positive)
    Dim facing = (pv(1).X - pv(0).X) * (pv(0).Y - pv(2).Y) - (pv(2).X - pv(0).X) * (pv(0).Y - pv(1).Y)
    If facing = 0 OrElse Single.IsNaN(facing) Then Return
    Select Case c.Task.Cull
      Case CullMode.CW : If facing > 0 Then Return
      Case CullMode.CCW : If facing < 0 Then Return
    End Select

    For i = 1 To pv.Length - 2
      Fill(c, pv(0), pv(i), pv(i + 1))
    Next
  End Sub

  Private Sub Fill(c As DecalRasterizer.Context, p0 As ScreenVertex, p1 As ScreenVertex, p2 As ScreenVertex)
    Dim area = (p1.X - p0.X) * (p2.Y - p0.Y) - (p2.X - p0.X) * (p1.Y - p0.Y)
    If area = 0 OrElse Single.IsNaN(area) Then Return
    ' One winding, so the inside is where the edge functions are positive
    If area < 0 Then
      Dim t = p1 : p1 = p2 : p2 = t
      area = -area
    End If
    Dim x0 = p0.X, y0 = p0.Y, x1 = p1.X, y1 = p1.Y, x2 = p2.X, y2 = p2.Y

    Dim minX = Math.Max(0, CInt(Math.Floor(Math.Min(x0, Math.Min(x1, x2)))))
    Dim maxX = Math.Min(c.Width - 1, CInt(Math.Ceiling(Math.Max(x0, Math.Max(x1, x2)))))
    Dim minY = Math.Max(0, CInt(Math.Floor(Math.Min(y0, Math.Min(y1, y2)))))
    Dim maxY = Math.Min(c.Height - 1, CInt(Math.Ceiling(Math.Max(y0, Math.Max(y1, y2)))))
    If minX > maxX OrElse minY > maxY Then Return

    Dim own0 = DecalRasterizer.OwnsEdge(x1, y1, x2, y2), own1 = DecalRasterizer.OwnsEdge(x2, y2, x0, y0), own2 = DecalRasterizer.OwnsEdge(x0, y0, x1, y1)
    Dim decal = c.Task.Decal
    Dim tinted = c.Tint.N <> White.N
    Dim invArea = 1.0F / area

    For y = minY To maxY
      Dim py = y + 0.5F
      For x = minX To maxX
        Dim px = x + 0.5F
        Dim e0 = (x2 - x1) * (py - y1) - (y2 - y1) * (px - x1)
        Dim e1 = (x0 - x2) * (py - y2) - (y0 - y2) * (px - x2)
        Dim e2 = (x1 - x0) * (py - y0) - (y1 - y0) * (px - x0)
        If e0 < 0 OrElse e1 < 0 OrElse e2 < 0 Then Continue For
        If (e0 = 0 AndAlso Not own0) OrElse (e1 = 0 AndAlso Not own1) OrElse (e2 = 0 AndAlso Not own2) Then Continue For

        Dim l0 = e0 * invArea, l1 = e1 * invArea, l2 = e2 * invArea
        Dim index = y * c.Width + x
        If Not PassDepth(c, index, l0 * p0.Z + l1 * p1.Z + l2 * p2.Z) Then Continue For

        Dim iw = l0 * p0.InvW + l1 * p1.InvW + l2 * p2.InvW
        If iw <= 0 Then Continue For
        Dim k = 1.0F / iw
        Dim r = (l0 * p0.R + l1 * p1.R + l2 * p2.R) * k
        Dim g = (l0 * p0.G + l1 * p1.G + l2 * p2.G) * k
        Dim bl = (l0 * p0.B + l1 * p1.B + l2 * p2.B) * k
        Dim al = (l0 * p0.A + l1 * p1.A + l2 * p2.A) * k

        If decal IsNot Nothing Then
          Dim t = decal.Sample((l0 * p0.U + l1 * p1.U + l2 * p2.U) * k, (l0 * p0.V + l1 * p1.V + l2 * p2.V) * k)
          r = r * t.R / 255.0F : g = g * t.G / 255.0F : bl = bl * t.B / 255.0F : al = al * t.A / 255.0F
        End If
        If tinted Then
          r = r * c.Tint.R / 255.0F : g = g * c.Tint.G / 255.0F : bl = bl * c.Tint.B / 255.0F : al = al * c.Tint.A / 255.0F
        End If

        DecalRasterizer.Blend(c, index, r, g, bl, al)
      Next
    Next
  End Sub

End Module
