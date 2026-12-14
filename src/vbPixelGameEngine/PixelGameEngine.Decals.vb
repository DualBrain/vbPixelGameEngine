' Decals and layers (olcPixelGameEngine 2.x). A decal is a picture drawn as a shape with corners anywhere (rotated, scaled, warped,
' tinted, blended in several ways) rather than as pixels, and a layer is a screen sized picture of its own that decals can be
' drawn over. Every decal call queues a GPUTask on the layer that is the draw target; at the end of the frame the layers are
' put together, back to front, and shown.
'
' The engine draws them itself, on the CPU, at the canvas's resolution, so they work on every backend.

Partial Public MustInherit Class PixelGameEngine

#Region "Layers"

  Private ReadOnly m_layers As New List(Of LayerDesc)
  Private m_targetLayer As Integer
  Private m_composite As Sprite

  ' Layer 0 is the canvas itself; the others are given a picture of the canvas's size
  Private Sub ResetLayers()
    If m_layers.Count = 0 Then m_layers.Add(New LayerDesc With {.Show = True})
    m_layers(0).DrawTarget = New Renderable(m_defaultDrawTarget)
    For i = 1 To m_layers.Count - 1
      m_layers(i).DrawTarget = New Renderable(New Sprite(m_screenWidth, m_screenHeight))
    Next
    m_targetLayer = 0
  End Sub

  ''' <summary>Makes a new layer, behind all the others, and returns its number. Its picture starts opaque black: clear it to a transparent color (<c>Clear(Presets.Blank)</c> while it is the draw target) to see the layers behind it.</summary>
  Public Function CreateLayer() As Integer
    Dim layer As New LayerDesc With {.DrawTarget = New Renderable(New Sprite(m_screenWidth, m_screenHeight))}
    m_layers.Add(layer)
    Return m_layers.Count - 1
  End Function

  ''' <summary>
  ''' Draws into a layer from now on (its pixels, and the decals). Layer 0 is the canvas. This is olcPixelGameEngine's
  ''' <c>SetDrawTarget(layer, dirty)</c>; with one argument see <see cref="SetDrawLayer"/> (VB cannot tell <c>SetDrawTarget(Nothing)</c>
  ''' from a layer number, so the layer needs both arguments here).
  ''' </summary>
  Public Sub SetDrawTarget(layer As Byte, dirty As Boolean)
    If layer >= m_layers.Count Then Return
    m_drawTarget = m_layers(layer).DrawTarget.Sprite()
    m_layers(layer).Update = dirty
    m_targetLayer = layer
  End Sub

  ''' <summary>Draws into a layer from now on.</summary>
  Public Sub SetDrawLayer(layer As Byte)
    SetDrawTarget(layer, True)
  End Sub

  ''' <summary>Shows or hides a layer. Layer 0 always shows.</summary>
  Public Sub EnableLayer(layer As Byte, show As Boolean)
    If layer < m_layers.Count Then m_layers(layer).Show = show OrElse layer = 0
  End Sub

  Public Sub SetLayerOffset(layer As Byte, offset As Vf2d)
    If layer < m_layers.Count Then m_layers(layer).Offset = offset
  End Sub

  Public Sub SetLayerOffset(layer As Byte, x As Single, y As Single)
    SetLayerOffset(layer, New Vf2d(x, y))
  End Sub

  Public Sub SetLayerScale(layer As Byte, scale As Vf2d)
    If layer < m_layers.Count Then m_layers(layer).Scale = scale
  End Sub

  Public Sub SetLayerScale(layer As Byte, x As Single, y As Single)
    SetLayerScale(layer, New Vf2d(x, y))
  End Sub

  ''' <summary>A color the layer's pixels are multiplied by (its alpha makes the whole layer see-through).</summary>
  Public Sub SetLayerTint(layer As Byte, tint As Pixel)
    If layer < m_layers.Count Then m_layers(layer).Tint = tint
  End Sub

  ''' <summary>Has the engine call <paramref name="hook"/> in place of drawing the layer, for a program that draws it by itself.</summary>
  Public Sub SetLayerCustomRenderFunction(layer As Byte, hook As Action)
    If layer < m_layers.Count Then m_layers(layer).Hook = hook
  End Sub

  Public Function GetLayers() As List(Of LayerDesc)
    Return m_layers
  End Function

  ''' <summary>
  ''' True (the default) to let a renderer that implements <see cref="IDecalRenderer"/> draw layers and decals itself, at the window's
  ''' resolution. False makes the engine draw them in software, at the canvas's resolution, whatever the renderer can do.
  ''' </summary>
  Public Property HardwareDecals As Boolean = True

  ''' <summary>True when the frame just shown (or about to be) was drawn by the renderer's own decal drawing rather than the engine's.</summary>
  Public ReadOnly Property IsHardwareDecalsActive As Boolean
    Get
      Return HardwareDecals AndAlso TypeOf m_renderer Is IDecalRenderer
    End Get
  End Property

  ' At the end of the frame: shows it. Only when something needs them are the layers put together (by the renderer if it can, else
  ' by the engine); the canvas alone is shown as it is.
  Private Sub ShowFrame(view As RenderView)
    Dim needed = m_layers(0).Tasks.Count > 0 OrElse m_layers(0).Hook IsNot Nothing
    For i = 1 To m_layers.Count - 1
      If m_layers(i).Show Then needed = True
    Next

    If Not needed Then
      CountFrame(False)
      For Each layer In m_layers
        GPUTask.Recycle(layer.Tasks)
      Next
      m_renderer.DisplayFrame(m_defaultDrawTarget, view)
      Return
    End If

    Dim hardware = If(HardwareDecals, TryCast(m_renderer, IDecalRenderer), Nothing)
    ' 3D drawing goes to the GPU only when the renderer knows how; otherwise the whole frame is put together in software
    If hardware IsNot Nothing AndAlso Not TypeOf m_renderer Is IHardware3DRenderer Then
      For Each layer In m_layers
        If layer.Tasks.Exists(Function(t) t.Is3D) Then hardware = Nothing : Exit For
      Next
    End If
    CountFrame(hardware Is Nothing)
    If hardware IsNot Nothing Then
      hardware.DisplayLayers(m_layers, view)
      For i = 0 To m_layers.Count - 1
        GPUTask.Recycle(m_layers(i).Tasks)
        If i > 0 Then m_layers(i).Update = False
      Next
      Return
    End If

    If m_composite Is Nothing OrElse m_composite.Width <> m_screenWidth OrElse m_composite.Height <> m_screenHeight Then
      m_composite = New Sprite(m_screenWidth, m_screenHeight)
    End If
    DecalRasterizer.Compose(m_layers, m_composite)
    m_renderer.DisplayFrame(m_composite, view)
  End Sub

#End Region

#Region "Decals"

  Private m_decalMode As DecalMode = DecalMode.Normal
  Private m_decalStructure As DecalStructure = DecalStructure.Fan

  ''' <summary>How the decals drawn from now on are blended.</summary>
  Public Sub SetDecalMode(mode As DecalMode)
    m_decalMode = mode
  End Sub

  ''' <summary>How the vertices of the decals drawn from now on make triangles.</summary>
  Public Sub SetDecalStructure(layout As DecalStructure)
    m_decalStructure = layout
  End Sub

  Private Function ToClip(p As Vf2d) As Vf2d
    Dim w = If(m_regionWidth > 0, m_regionWidth, m_screenWidth)
    Dim h = If(m_regionHeight > 0, m_regionHeight, m_screenHeight)
    Return New Vf2d(p.x / w * 2.0F - 1.0F, -(p.y / h * 2.0F - 1.0F))
  End Function

  ' Queues one piece of drawing: positions in pixels, texture coordinates already multiplied by w
  Private Sub Queue(decal As Decal, count As Integer, pos As IList(Of Vf2d), uv As IList(Of Vf2d), w As IList(Of Single), col As IList(Of Pixel), mode As DecalMode)
    Dim task = GPUTask.Rent()
    task.Decal = decal : task.Mode = mode : task.Layout = m_decalStructure
    For i = 0 To count - 1
      Dim c = ToClip(pos(i))
      task.Vertices.Add(New GPUVertex(c.x, c.y, 0.0F, If(w Is Nothing, 1.0F, w(i)), uv(i).x, uv(i).y, col(i)))
    Next
    m_layers(m_targetLayer).Tasks.Add(task)
  End Sub

  Private Sub Queue(decal As Decal, count As Integer, pos As IList(Of Vf2d), uv As IList(Of Vf2d), w As IList(Of Single), col As IList(Of Pixel))
    Queue(decal, count, pos, uv, w, col, m_decalMode)
  End Sub

  ' A rectangle from the picture with corners (top left, bottom left, bottom right, top right) given in pixels
  Private Sub QueueQuad(decal As Decal, p As Vf2d(), uvTl As Vf2d, uvBr As Vf2d, tint As Pixel)
    QueueQuad(decal, p(0), p(1), p(2), p(3), uvTl, uvBr, tint)
  End Sub

  ' The same, with the corners given one by one and the piece made without any arrays on the way
  Private Sub QueueQuad(decal As Decal, p0 As Vf2d, p1 As Vf2d, p2 As Vf2d, p3 As Vf2d, uvTl As Vf2d, uvBr As Vf2d, tint As Pixel)
    Dim task = GPUTask.Rent()
    task.Decal = decal : task.Mode = m_decalMode : task.Layout = m_decalStructure
    Dim c = ToClip(p0)
    task.Vertices.Add(New GPUVertex(c.x, c.y, 0.0F, 1.0F, uvTl.x, uvTl.y, tint))
    c = ToClip(p1)
    task.Vertices.Add(New GPUVertex(c.x, c.y, 0.0F, 1.0F, uvTl.x, uvBr.y, tint))
    c = ToClip(p2)
    task.Vertices.Add(New GPUVertex(c.x, c.y, 0.0F, 1.0F, uvBr.x, uvBr.y, tint))
    c = ToClip(p3)
    task.Vertices.Add(New GPUVertex(c.x, c.y, 0.0F, 1.0F, uvBr.x, uvTl.y, tint))
    m_layers(m_targetLayer).Tasks.Add(task)
  End Sub

  ''' <summary>Draws a whole decal with its top left corner at <paramref name="pos"/>.</summary>
  Public Sub DrawDecal(pos As Vf2d, decal As Decal)
    DrawDecal(pos, decal, New Vf2d(1, 1), Presets.White)
  End Sub

  Public Sub DrawDecal(pos As Vf2d, decal As Decal, scale As Vf2d)
    DrawDecal(pos, decal, scale, Presets.White)
  End Sub

  Public Sub DrawDecal(pos As Vf2d, decal As Decal, scale As Vf2d, tint As Pixel)
    Dim size As New Vf2d(decal.Width * scale.x, decal.Height * scale.y)
    QueueQuad(decal, pos, New Vf2d(pos.x, pos.y + size.y), pos + size, New Vf2d(pos.x + size.x, pos.y), New Vf2d(0, 0), New Vf2d(1, 1), tint)
  End Sub

  ''' <summary>Draws a part of a decal: from <paramref name="sourcePos"/>, <paramref name="sourceSize"/> big (in the picture's pixels).</summary>
  Public Sub DrawPartialDecal(pos As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d)
    DrawPartialDecal(pos, decal, sourcePos, sourceSize, New Vf2d(1, 1), Presets.White)
  End Sub

  Public Sub DrawPartialDecal(pos As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d, scale As Vf2d)
    DrawPartialDecal(pos, decal, sourcePos, sourceSize, scale, Presets.White)
  End Sub

  ''' <summary>As in 2.x, the corners are rounded to the nearest pixel of the window (of the canvas when the engine draws the decals itself), so a part of a sheet of tiles or letters lands on whole pixels and keeps its edges.</summary>
  Public Sub DrawPartialDecal(pos As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d, scale As Vf2d, tint As Pixel)
    Dim w = CSng(If(m_regionWidth > 0, m_regionWidth, m_screenWidth))
    Dim h = CSng(If(m_regionHeight > 0, m_regionHeight, m_screenHeight))
    Dim viewW = CSng(If(IsHardwareDecalsActive AndAlso m_viewW > 0, m_viewW, m_screenWidth))
    Dim viewH = CSng(If(IsHardwareDecalsActive AndAlso m_viewH > 0, m_viewH, m_screenHeight))

    Dim invW = 1.0F / w, invH = 1.0F / h ' multiplied, not divided, as the original does, so a tie rounds the same way
    Dim posX = (pos.x * invW) * 2.0F - 1.0F
    Dim posY = -((pos.y * invH) * 2.0F - 1.0F)
    Dim dimX = ((pos.x + sourceSize.x * scale.x) * invW) * 2.0F - 1.0F
    Dim dimY = -(((pos.y + sourceSize.y * scale.y) * invH) * 2.0F - 1.0F)

    Dim qx0 = CSng(Math.Floor(posX * viewW + 0.5F)) / viewW
    Dim qy0 = CSng(Math.Floor(posY * viewH + 0.5F)) / viewH
    Dim qx1 = CSng(Math.Ceiling(dimX * viewW + 0.5F)) / viewW
    Dim qy1 = CSng(Math.Ceiling(dimY * viewH - 0.5F)) / viewH

    Dim e As New Vf2d(0.0001F, 0.0001F)
    Dim uvtl = (sourcePos + e) * decal.UVScale
    Dim uvbr = (sourcePos + sourceSize - e) * decal.UVScale
    Dim task = GPUTask.Rent()
    task.Decal = decal : task.Mode = m_decalMode : task.Layout = m_decalStructure
    task.Vertices.Add(New GPUVertex(qx0, qy0, 0.0F, 1.0F, uvtl.x, uvtl.y, tint))
    task.Vertices.Add(New GPUVertex(qx0, qy1, 0.0F, 1.0F, uvtl.x, uvbr.y, tint))
    task.Vertices.Add(New GPUVertex(qx1, qy1, 0.0F, 1.0F, uvbr.x, uvbr.y, tint))
    task.Vertices.Add(New GPUVertex(qx1, qy0, 0.0F, 1.0F, uvbr.x, uvtl.y, tint))
    m_layers(m_targetLayer).Tasks.Add(task)
  End Sub

  ''' <summary>Draws a part of a decal stretched to an exact size on the screen.</summary>
  Public Sub DrawPartialDecal(pos As Vf2d, size As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d)
    DrawPartialDecal(pos, size, decal, sourcePos, sourceSize, Presets.White)
  End Sub

  Public Sub DrawPartialDecal(pos As Vf2d, size As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d, tint As Pixel)
    ' A hair in from the edges, so a smoothed picture does not show its neighbor's pixels
    Dim e As New Vf2d(0.0001F, 0.0001F)
    Dim uvtl = (sourcePos + e) * decal.UVScale
    Dim uvbr = (sourcePos + sourceSize - e) * decal.UVScale
    QueueQuad(decal, pos, New Vf2d(pos.x, pos.y + size.y), pos + size, New Vf2d(pos.x + size.x, pos.y), uvtl, uvbr, tint)
  End Sub

  ''' <summary>Draws a shape of any number of corners (per <see cref="SetDecalStructure"/>), with a picture's texture coordinates (0 to 1) and a color for each corner. <paramref name="decal"/> may be Nothing for plain colors.</summary>
  Public Sub DrawExplicitDecal(decal As Decal, pos As Vf2d(), uv As Vf2d(), col As Pixel(), Optional elements As Integer = 4)
    Queue(decal, elements, pos, uv, Nothing, col)
  End Sub

  ''' <summary>Draws a decal on four corners (top left, bottom left, bottom right, top right) of any shape, with the picture warped to fit as it would be seen in perspective.</summary>
  Public Sub DrawWarpedDecal(decal As Decal, pos As Vf2d())
    DrawWarpedDecal(decal, pos, Presets.White)
  End Sub

  Public Sub DrawWarpedDecal(decal As Decal, pos As Vf2d(), tint As Pixel)
    QueueWarped(decal, pos, New Vf2d(0, 0), New Vf2d(1, 1), tint)
  End Sub

  Public Sub DrawPartialWarpedDecal(decal As Decal, pos As Vf2d(), sourcePos As Vf2d, sourceSize As Vf2d)
    DrawPartialWarpedDecal(decal, pos, sourcePos, sourceSize, Presets.White)
  End Sub

  Public Sub DrawPartialWarpedDecal(decal As Decal, pos As Vf2d(), sourcePos As Vf2d, sourceSize As Vf2d, tint As Pixel)
    Dim uvtl = sourcePos * decal.UVScale
    QueueWarped(decal, pos, uvtl, uvtl + sourceSize * decal.UVScale, tint)
  End Sub

  ' The texture is given a perspective factor from where the quad's diagonals cross, after
  ' http://www.reedbeta.com/blog/quadrilateral-interpolation-part-1/
  Private Sub QueueWarped(decal As Decal, pos As Vf2d(), uvTl As Vf2d, uvBr As Vf2d, tint As Pixel)
    Dim rd = (pos(2).x - pos(0).x) * (pos(3).y - pos(1).y) - (pos(3).x - pos(1).x) * (pos(2).y - pos(0).y)
    If rd = 0 Then Return
    rd = 1.0F / rd
    Dim rn = ((pos(3).x - pos(1).x) * (pos(0).y - pos(1).y) - (pos(3).y - pos(1).y) * (pos(0).x - pos(1).x)) * rd
    Dim sn = ((pos(2).x - pos(0).x) * (pos(0).y - pos(1).y) - (pos(2).y - pos(0).y) * (pos(0).x - pos(1).x)) * rd
    Dim center As New Vf2d(0, 0)
    If Not (rn < 0.0F OrElse rn > 1.0F OrElse sn < 0.0F OrElse sn > 1.0F) Then center = pos(0) + (pos(2) - pos(0)) * rn

    Dim uv = {uvTl, New Vf2d(uvTl.x, uvBr.y), uvBr, New Vf2d(uvBr.x, uvTl.y)}
    Dim d(3) As Single, w(3) As Single
    For i = 0 To 3
      d(i) = (pos(i) - center).Mag()
    Next
    For i = 0 To 3
      Dim q = If(d(i) = 0.0F, 1.0F, (d(i) + d((i + 2) And 3)) / d((i + 2) And 3))
      uv(i) = uv(i) * q
      w(i) = q
    Next
    Queue(decal, 4, pos, uv, w, {tint, tint, tint, tint})
  End Sub

  ''' <summary>Draws a decal turned by <paramref name="angle"/> (radians) about a center (the middle of the picture unless you give one), a point in the picture's own pixels.</summary>
  Public Sub DrawRotatedDecal(pos As Vf2d, decal As Decal, angle As Single)
    DrawRotatedDecal(pos, decal, angle, New Vf2d(0, 0), New Vf2d(1, 1), Presets.White)
  End Sub

  Public Sub DrawRotatedDecal(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d)
    DrawRotatedDecal(pos, decal, angle, center, New Vf2d(1, 1), Presets.White)
  End Sub

  Public Sub DrawRotatedDecal(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d, scale As Vf2d)
    DrawRotatedDecal(pos, decal, angle, center, scale, Presets.White)
  End Sub

  Public Sub DrawRotatedDecal(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d, scale As Vf2d, tint As Pixel)
    QueueRotated(pos, decal, angle, center, New Vf2d(0, 0), New Vf2d(decal.Width, decal.Height), scale, tint, New Vf2d(0, 0), New Vf2d(1, 1))
  End Sub

  Public Sub DrawPartialRotatedDecal(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d, sourcePos As Vf2d, sourceSize As Vf2d)
    DrawPartialRotatedDecal(pos, decal, angle, center, sourcePos, sourceSize, New Vf2d(1, 1), Presets.White)
  End Sub

  Public Sub DrawPartialRotatedDecal(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d, sourcePos As Vf2d, sourceSize As Vf2d, scale As Vf2d)
    DrawPartialRotatedDecal(pos, decal, angle, center, sourcePos, sourceSize, scale, Presets.White)
  End Sub

  Public Sub DrawPartialRotatedDecal(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d, sourcePos As Vf2d, sourceSize As Vf2d, scale As Vf2d, tint As Pixel)
    Dim e As New Vf2d(0.0001F, 0.0001F)
    QueueRotated(pos, decal, angle, center, New Vf2d(0, 0), sourceSize, scale, tint, (sourcePos + e) * decal.UVScale, (sourcePos + sourceSize - e) * decal.UVScale)
  End Sub

  Private Sub QueueRotated(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d, origin As Vf2d, size As Vf2d, scale As Vf2d, tint As Pixel, uvTl As Vf2d, uvBr As Vf2d)
    Dim c = CSng(Math.Cos(angle)), s = CSng(Math.Sin(angle))
    Dim q0 = (New Vf2d(0, 0) - center) * scale
    Dim q1 = (New Vf2d(0, size.y) - center) * scale
    Dim q2 = (New Vf2d(size.x, size.y) - center) * scale
    Dim q3 = (New Vf2d(size.x, 0) - center) * scale
    QueueQuad(decal,
              pos + New Vf2d(q0.x * c - q0.y * s, q0.x * s + q0.y * c), pos + New Vf2d(q1.x * c - q1.y * s, q1.x * s + q1.y * c),
              pos + New Vf2d(q2.x * c - q2.y * s, q2.x * s + q2.y * c), pos + New Vf2d(q3.x * c - q3.y * s, q3.x * s + q3.y * c),
              uvTl, uvBr, tint)
  End Sub

  ''' <summary>Fills a rectangle with a color, as a decal.</summary>
  Public Sub FillRectDecal(pos As Vf2d, size As Vf2d)
    FillRectDecal(pos, size, Presets.White)
  End Sub

  Public Sub FillRectDecal(pos As Vf2d, size As Vf2d, col As Pixel)
    GradientFillRectDecal(pos, size, col, col, col, col)
  End Sub

  ''' <summary>Fills a rectangle with a color at each corner (top left, bottom left, bottom right, top right) that blend across it.</summary>
  Public Sub GradientFillRectDecal(pos As Vf2d, size As Vf2d, colTL As Pixel, colBL As Pixel, colBR As Pixel, colTR As Pixel)
    Dim z As New Vf2d(0, 0)
    Queue(Nothing, 4, {pos, New Vf2d(pos.x, pos.y + size.y), pos + size, New Vf2d(pos.x + size.x, pos.y)}, {z, z, z, z}, Nothing, {colTL, colBL, colBR, colTR})
  End Sub

  ''' <summary>Draws the outline of a rectangle, as a decal.</summary>
  Public Sub DrawRectDecal(pos As Vf2d, size As Vf2d)
    DrawRectDecal(pos, size, Presets.White)
  End Sub

  Public Sub DrawRectDecal(pos As Vf2d, size As Vf2d, col As Pixel)
    Dim z As New Vf2d(0, 0)
    Queue(Nothing, 4, {pos, New Vf2d(pos.x, pos.y + size.y), pos + size, New Vf2d(pos.x + size.x, pos.y)}, {z, z, z, z}, Nothing, {col, col, col, col}, DecalMode.Wireframe)
  End Sub

  Public Sub FillTriangleDecal(p0 As Vf2d, p1 As Vf2d, p2 As Vf2d)
    FillTriangleDecal(p0, p1, p2, Presets.White)
  End Sub

  Public Sub FillTriangleDecal(p0 As Vf2d, p1 As Vf2d, p2 As Vf2d, col As Pixel)
    GradientTriangleDecal(p0, p1, p2, col, col, col)
  End Sub

  Public Sub GradientTriangleDecal(p0 As Vf2d, p1 As Vf2d, p2 As Vf2d, c0 As Pixel, c1 As Pixel, c2 As Pixel)
    Dim z As New Vf2d(0, 0)
    Queue(Nothing, 3, {p0, p1, p2}, {z, z, z}, Nothing, {c0, c1, c2})
  End Sub

  ''' <summary>Draws a line, as a decal.</summary>
  Public Sub DrawLineDecal(pos1 As Vf2d, pos2 As Vf2d)
    DrawLineDecal(pos1, pos2, Presets.White)
  End Sub

  Public Sub DrawLineDecal(pos1 As Vf2d, pos2 As Vf2d, p As Pixel)
    Dim z As New Vf2d(0, 0)
    Queue(Nothing, 2, {pos1, pos2}, {z, z}, Nothing, {p, p}, DecalMode.Wireframe)
  End Sub

  ''' <summary>Draws a convex shape with a picture on it. The texture coordinates run 0 to 1 across the picture.</summary>
  Public Sub DrawPolygonDecal(decal As Decal, pos As IList(Of Vf2d), uv As IList(Of Vf2d))
    DrawPolygonDecal(decal, pos, uv, Presets.White)
  End Sub

  Public Sub DrawPolygonDecal(decal As Decal, pos As IList(Of Vf2d), uv As IList(Of Vf2d), tint As Pixel)
    Dim cols(pos.Count - 1) As Pixel
    Array.Fill(cols, tint)
    Queue(decal, pos.Count, pos, uv, Nothing, cols)
  End Sub

  ''' <summary>With a color for each corner.</summary>
  Public Sub DrawPolygonDecal(decal As Decal, pos As IList(Of Vf2d), uv As IList(Of Vf2d), tint As IList(Of Pixel))
    Queue(decal, pos.Count, pos, uv, Nothing, tint)
  End Sub

  ''' <summary>With a color for each corner, all multiplied by <paramref name="tint"/>.</summary>
  Public Sub DrawPolygonDecal(decal As Decal, pos As IList(Of Vf2d), uv As IList(Of Vf2d), colours As IList(Of Pixel), tint As Pixel)
    Dim cols(pos.Count - 1) As Pixel
    For i = 0 To cols.Length - 1
      cols(i) = colours(i) * tint
    Next
    Queue(decal, pos.Count, pos, uv, Nothing, cols)
  End Sub

  ''' <summary>With a perspective factor for each corner (the way a warped decal is drawn); the texture coordinates are given multiplied by it.</summary>
  Public Sub DrawPolygonDecal(decal As Decal, pos As IList(Of Vf2d), depth As IList(Of Single), uv As IList(Of Vf2d), tint As Pixel)
    Dim cols(pos.Count - 1) As Pixel
    Array.Fill(cols, tint)
    Queue(decal, pos.Count, pos, uv, depth, cols)
  End Sub

  Public Sub DrawPolygonDecal(decal As Decal, pos As IList(Of Vf2d), depth As IList(Of Single), uv As IList(Of Vf2d), colours As IList(Of Pixel), tint As Pixel)
    Dim cols(pos.Count - 1) As Pixel
    For i = 0 To cols.Length - 1
      cols(i) = colours(i) * tint
    Next
    Queue(decal, pos.Count, pos, uv, depth, cols)
  End Sub

  ''' <summary>Draws a patch of a decal with its top left corner at <paramref name="pos"/>, as big in pixels as the size you give (as olcPixelGameEngine 2.x does: it is a size here, not a factor).</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX001")>
  Public Sub DrawDecal(pos As Vf2d, patch As DecalPatch)
    DrawDecal(pos, patch, New Vf2d(1, 1))
  End Sub

  <System.Diagnostics.CodeAnalysis.Experimental("PGEX001")>
  Public Sub DrawDecal(pos As Vf2d, patch As DecalPatch, scale As Vf2d)
    Dim verts = {New Vf2d(pos.x, pos.y + scale.y), pos, New Vf2d(pos.x + scale.x, pos.y), pos + scale}
    DrawPolygonDecal(patch.Decal, verts, patch.Coords, Presets.White)
  End Sub

  ''' <summary>Draws a patch of a sprite, as big in pixels as the size you give, with the sprite's pixels (see <see cref="DrawDecal(Vf2d, DecalPatch, Vf2d)"/>).</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX001")>
  Public Sub DrawSprite(pos As Vf2d, patch As SpritePatch)
    DrawSprite(pos, patch, New Vf2d(1, 1))
  End Sub

  <System.Diagnostics.CodeAnalysis.Experimental("PGEX001")>
  Public Sub DrawSprite(pos As Vf2d, patch As SpritePatch, scale As Vf2d)
    Dim verts = {New Vf2d(pos.x, pos.y + scale.y), pos, New Vf2d(pos.x + scale.x, pos.y), pos + scale}
    FillTexturedPolygon(verts, patch.Coords, {Presets.White, Presets.White, Presets.White, Presets.White}, patch.Sprite, DecalStructure.Fan)
  End Sub

  ''' <summary>Does nothing here. In olcPixelGameEngine 2.x it keeps the layers' pixels from being sent to the GPU; drawing here has no such step.</summary>
  Public Sub EnablePixelTransfer(Optional enable As Boolean = True)
  End Sub

  ''' <summary>Fills a triangle of the canvas (the draw target) with a picture's pixels, a color per corner multiplied in. Texture coordinates run 0 to 1 across the sprite; <paramref name="sprite"/> may be Nothing for colors only. Honors the pixel mode.</summary>
  Public Sub FillTexturedTriangle(points As IList(Of Vf2d), tex As IList(Of Vf2d), colour As IList(Of Pixel), sprite As Sprite)
    Dim x0 = points(0).x, y0 = points(0).y, x1 = points(1).x, y1 = points(1).y, x2 = points(2).x, y2 = points(2).y
    Dim i1 = 1, i2 = 2
    Dim area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
    If area = 0 OrElse Single.IsNaN(area) Then Return
    If area < 0 Then
      i1 = 2 : i2 = 1
      x1 = points(i1).x : y1 = points(i1).y : x2 = points(i2).x : y2 = points(i2).y
      area = -area
    End If

    Dim minX = Math.Max(0, CInt(Math.Floor(Math.Min(x0, Math.Min(x1, x2)))))
    Dim maxX = Math.Min(GetDrawTargetWidth() - 1, CInt(Math.Ceiling(Math.Max(x0, Math.Max(x1, x2)))))
    Dim minY = Math.Max(0, CInt(Math.Floor(Math.Min(y0, Math.Min(y1, y2)))))
    Dim maxY = Math.Min(GetDrawTargetHeight() - 1, CInt(Math.Ceiling(Math.Max(y0, Math.Max(y1, y2)))))
    Dim own0 = DecalRasterizer.OwnsEdge(x1, y1, x2, y2), own1 = DecalRasterizer.OwnsEdge(x2, y2, x0, y0), own2 = DecalRasterizer.OwnsEdge(x0, y0, x1, y1)
    Dim c0 = colour(0), c1 = colour(i1), c2 = colour(i2)
    Dim t0 = tex(0), t1 = tex(i1), t2 = tex(i2)
    Dim invArea = 1.0F / area

    For y = minY To maxY
      For x = minX To maxX
        Dim px = x + 0.5F, py = y + 0.5F
        Dim e0 = (x2 - x1) * (py - y1) - (y2 - y1) * (px - x1)
        Dim e1 = (x0 - x2) * (py - y2) - (y0 - y2) * (px - x2)
        Dim e2 = (x1 - x0) * (py - y0) - (y1 - y0) * (px - x0)
        If e0 < 0 OrElse e1 < 0 OrElse e2 < 0 Then Continue For
        If (e0 = 0 AndAlso Not own0) OrElse (e1 = 0 AndAlso Not own1) OrElse (e2 = 0 AndAlso Not own2) Then Continue For
        Dim l0 = e0 * invArea, l1 = e1 * invArea, l2 = e2 * invArea
        Dim r = l0 * c0.R + l1 * c1.R + l2 * c2.R
        Dim g = l0 * c0.G + l1 * c1.G + l2 * c2.G
        Dim b = l0 * c0.B + l1 * c1.B + l2 * c2.B
        Dim a = l0 * c0.A + l1 * c1.A + l2 * c2.A
        If sprite IsNot Nothing Then
          Dim t = sprite.Sample(l0 * t0.x + l1 * t1.x + l2 * t2.x, l0 * t0.y + l1 * t1.y + l2 * t2.y)
          r = r * t.R / 255.0F : g = g * t.G / 255.0F : b = b * t.B / 255.0F : a = a * t.A / 255.0F
        End If
        Draw(x, y, New Pixel(ClampByte(r), ClampByte(g), ClampByte(b), ClampByte(a)))
      Next
    Next
  End Sub

  ' A half rounds up (CInt would send it to the even number, so every odd value of a picture drawn plain would come out one too bright)
  Private Shared Function ClampByte(v As Single) As Byte
    Dim i = CInt(Fix(v + 0.5F))
    Return CByte(If(i < 0, 0, If(i > 255, 255, i)))
  End Function

  ''' <summary>Fills a shape of any number of corners with a picture's pixels (see <see cref="FillTexturedTriangle"/>), the corners making triangles as <paramref name="layout"/> says (Line does nothing).</summary>
  Public Sub FillTexturedPolygon(points As IList(Of Vf2d), tex As IList(Of Vf2d), colour As IList(Of Pixel), sprite As Sprite, Optional layout As DecalStructure = DecalStructure.List)
    If layout = DecalStructure.Line Then Return
    If points.Count < 3 OrElse tex.Count < 3 OrElse colour.Count < 3 Then Return

    Select Case layout
      Case DecalStructure.List
        For tri = 0 To points.Count \ 3 - 1
          FillTexturedTriangle({points(tri * 3), points(tri * 3 + 1), points(tri * 3 + 2)}, {tex(tri * 3), tex(tri * 3 + 1), tex(tri * 3 + 2)},
                               {colour(tri * 3), colour(tri * 3 + 1), colour(tri * 3 + 2)}, sprite)
        Next
      Case DecalStructure.Strip
        For tri = 2 To points.Count - 1
          FillTexturedTriangle({points(tri - 2), points(tri - 1), points(tri)}, {tex(tri - 2), tex(tri - 1), tex(tri)}, {colour(tri - 2), colour(tri - 1), colour(tri)}, sprite)
        Next
      Case DecalStructure.Fan
        For tri = 2 To points.Count - 1
          FillTexturedTriangle({points(0), points(tri - 1), points(tri)}, {tex(0), tex(tri - 1), tex(tri)}, {colour(0), colour(tri - 1), colour(tri)}, sprite)
        Next
    End Select
  End Sub

  ''' <summary>Draws text as decals (so it can be scaled by any amount, also less than 1). Handles new lines and tabs.</summary>
  Public Sub DrawStringDecal(pos As Vf2d, text As String)
    DrawStringDecal(pos, text, Presets.White, New Vf2d(1, 1))
  End Sub

  Public Sub DrawStringDecal(pos As Vf2d, text As String, col As Pixel)
    DrawStringDecal(pos, text, col, New Vf2d(1, 1))
  End Sub

  Public Sub DrawStringDecal(pos As Vf2d, text As String, col As Pixel, scale As Vf2d)
    DrawGlyphs(pos, text, col, scale, False)
  End Sub

  ''' <summary>As <see cref="DrawStringDecal(Vf2d, String)"/> but with each letter as wide as it is (not monospaced).</summary>
  Public Sub DrawStringPropDecal(pos As Vf2d, text As String)
    DrawStringPropDecal(pos, text, Presets.White, New Vf2d(1, 1))
  End Sub

  Public Sub DrawStringPropDecal(pos As Vf2d, text As String, col As Pixel)
    DrawStringPropDecal(pos, text, col, New Vf2d(1, 1))
  End Sub

  Public Sub DrawStringPropDecal(pos As Vf2d, text As String, col As Pixel, scale As Vf2d)
    DrawGlyphs(pos, text, col, scale, True)
  End Sub

  Private Sub DrawGlyphs(pos As Vf2d, text As String, col As Pixel, scale As Vf2d, proportional As Boolean)
    Dim decal = m_font.GetDecal()
    Dim spos As New Vf2d(0, 0)
    For Each ch In text
      If ch = vbLf Then
        spos = New Vf2d(0, spos.y + m_font.LineHeight * scale.y)
      ElseIf ch = vbTab Then
        spos = New Vf2d(spos.x + m_font.CellWidth * m_font.TabWidth * scale.x, spos.y)
      Else
        Dim glyph As Glyph
        If m_font.TryGetGlyph(m_font.CodeOf(ch), glyph) Then
          Dim at = pos + spos
          If glyph.OffsetX <> 0 OrElse glyph.OffsetY <> 0 Then at += New Vf2d(glyph.OffsetX * scale.x, glyph.OffsetY * scale.y)
          If glyph.SourceWidth = 0 OrElse glyph.SourceHeight = 0 Then
            ' nothing to draw (the space of an outline font): only the pen moves
            spos = New Vf2d(spos.x + If(proportional, glyph.PropAdvance, glyph.MonoAdvance) * scale.x, spos.y)
          ElseIf proportional Then
            DrawPartialDecal(at, decal, New Vf2d(glyph.SourceX + glyph.Leading, glyph.SourceY), New Vf2d(glyph.PropWidth, glyph.SourceHeight), scale, col)
            spos = New Vf2d(spos.x + glyph.PropAdvance * scale.x, spos.y)
          Else
            DrawPartialDecal(at, decal, New Vf2d(glyph.SourceX, glyph.SourceY), New Vf2d(glyph.SourceWidth, glyph.SourceHeight), scale, col)
            spos = New Vf2d(spos.x + glyph.MonoAdvance * scale.x, spos.y)
          End If
        End If
      End If
    Next
  End Sub

  ''' <summary>Draws text turned by <paramref name="angle"/> (radians) about a center (the middle of the text unless you give one), a point in the text's own pixels.</summary>
  Public Sub DrawRotatedStringDecal(pos As Vf2d, text As String, angle As Single)
    DrawRotatedStringDecal(pos, text, angle, New Vf2d(0, 0), Presets.White, New Vf2d(1, 1))
  End Sub

  Public Sub DrawRotatedStringDecal(pos As Vf2d, text As String, angle As Single, center As Vf2d)
    DrawRotatedStringDecal(pos, text, angle, center, Presets.White, New Vf2d(1, 1))
  End Sub

  Public Sub DrawRotatedStringDecal(pos As Vf2d, text As String, angle As Single, center As Vf2d, col As Pixel)
    DrawRotatedStringDecal(pos, text, angle, center, col, New Vf2d(1, 1))
  End Sub

  Public Sub DrawRotatedStringDecal(pos As Vf2d, text As String, angle As Single, center As Vf2d, col As Pixel, scale As Vf2d)
    DrawRotatedGlyphs(pos, text, angle, center, col, scale, False)
  End Sub

  Public Sub DrawRotatedStringPropDecal(pos As Vf2d, text As String, angle As Single)
    DrawRotatedStringPropDecal(pos, text, angle, New Vf2d(0, 0), Presets.White, New Vf2d(1, 1))
  End Sub

  Public Sub DrawRotatedStringPropDecal(pos As Vf2d, text As String, angle As Single, center As Vf2d)
    DrawRotatedStringPropDecal(pos, text, angle, center, Presets.White, New Vf2d(1, 1))
  End Sub

  Public Sub DrawRotatedStringPropDecal(pos As Vf2d, text As String, angle As Single, center As Vf2d, col As Pixel)
    DrawRotatedStringPropDecal(pos, text, angle, center, col, New Vf2d(1, 1))
  End Sub

  Public Sub DrawRotatedStringPropDecal(pos As Vf2d, text As String, angle As Single, center As Vf2d, col As Pixel, scale As Vf2d)
    DrawRotatedGlyphs(pos, text, angle, center, col, scale, True)
  End Sub

  Private Sub DrawRotatedGlyphs(pos As Vf2d, text As String, angle As Single, center As Vf2d, col As Pixel, scale As Vf2d, proportional As Boolean)
    Dim decal = m_font.GetDecal()
    Dim spos = center
    For Each ch In text
      If ch = vbLf Then
        spos = New Vf2d(center.x, spos.y - m_font.LineHeight)
      ElseIf ch = vbTab Then
        spos = New Vf2d(spos.x + m_font.CellWidth * m_font.TabWidth * scale.x, spos.y)
      Else
        Dim glyph As Glyph
        If m_font.TryGetGlyph(m_font.CodeOf(ch), glyph) Then
          Dim pivot = spos
          If glyph.OffsetX <> 0 OrElse glyph.OffsetY <> 0 Then pivot -= New Vf2d(glyph.OffsetX, glyph.OffsetY)
          If glyph.SourceWidth = 0 OrElse glyph.SourceHeight = 0 Then
            spos = New Vf2d(spos.x - If(proportional, glyph.PropAdvance, glyph.MonoAdvance), spos.y)
          ElseIf proportional Then
            DrawPartialRotatedDecal(pos, decal, angle, pivot, New Vf2d(glyph.SourceX + glyph.Leading, glyph.SourceY), New Vf2d(glyph.PropWidth, glyph.SourceHeight), scale, col)
            spos = New Vf2d(spos.x - glyph.PropAdvance, spos.y)
          Else
            DrawPartialRotatedDecal(pos, decal, angle, pivot, New Vf2d(glyph.SourceX, glyph.SourceY), New Vf2d(glyph.SourceWidth, glyph.SourceHeight), scale, col)
            spos = New Vf2d(spos.x - glyph.MonoAdvance, spos.y)
          End If
        End If
      End If
    Next
  End Sub

#End Region

End Class
