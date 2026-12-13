' Hardware 3D (olcPixelGameEngine 2.x, HW3D_*): lightweight 3D drawing with a projection matrix, a depth buffer and face culling. Each
' call queues a 3D GPUTask on the layer that is the draw target, like the decals; at the end of the frame a renderer that is an
' IHardware3DRenderer draws them on the GPU, and anywhere else the engine draws them in software (Rasterizer3D), so they work on
' every backend.
'
' Matrices are 16 numbers, column by column, as OpenGL takes them (the translation is the last four numbers); the identity is
' {1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1}. Clip space is OpenGL's: -1 to 1 in x, y and z, +1 at the top and far away.

Partial Public MustInherit Class PixelGameEngine

#Region "Hardware 3D"

  Private m_projection3D As Single() = Rasterizer3D.Identity

  ''' <summary>
  ''' Sets the projection matrix (16 numbers, column by column) for the 3D drawing queued from now on. Each piece of drawing keeps the
  ''' matrix that was set when it was queued. The identity is used until this is called.
  ''' </summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX003")>
  Public Sub SetProjection3D(matrix As Single())
    If matrix Is Nothing OrElse matrix.Length < 16 Then Throw New ArgumentException("A matrix is 16 numbers.", NameOf(matrix))
    m_projection3D = CType(matrix.Clone(), Single())
  End Sub

  ''' <summary>True (the default) to hide what is behind what is nearer, for the 3D drawing queued from now on.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX003")>
  Public Property DepthTest3D As Boolean = True

  ''' <summary>
  ''' Which faces of 3D shapes are drawn, for the drawing queued from now on: <see cref="CullMode.None"/> (the default) draws all,
  ''' <see cref="CullMode.CW"/> only triangles that run clockwise on the screen, <see cref="CullMode.CCW"/> only counterclockwise ones.
  ''' </summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX003")>
  Public Property CullMode3D As CullMode = CullMode.None

  Private Function NewTask3D(modelView As Single(), decal As Decal, layout As DecalStructure, mode As DecalMode, tint As Pixel) As GPUTask
    If modelView Is Nothing OrElse modelView.Length < 16 Then Throw New ArgumentException("A matrix is 16 numbers.", NameOf(modelView))
    Dim task = GPUTask.Rent()
    task.Decal = decal : task.Layout = layout : task.Mode = mode : task.Tint = tint
    task.ModelView = CType(modelView.Clone(), Single()) : task.Projection = m_projection3D : task.Depth = DepthTest3D : task.Cull = CullMode3D
    Return task
  End Function

  ''' <summary>
  ''' Draws a 3D shape: the corners in <paramref name="vertices"/> (X, Y, Z in model space, U and V as texture coordinates 0 to 1, and a
  ''' color; W is ignored), made into triangles as <paramref name="layout"/> says, moved by <paramref name="modelView"/> and then by the
  ''' projection. <paramref name="decal"/> may be Nothing for plain colors.
  ''' </summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX003")>
  Public Sub DrawMesh3D(modelView As Single(), decal As Decal, layout As DecalStructure, vertices As IReadOnlyList(Of GPUVertex))
    DrawMesh3D(modelView, decal, layout, vertices, Presets.White)
  End Sub

  <System.Diagnostics.CodeAnalysis.Experimental("PGEX003")>
  Public Sub DrawMesh3D(modelView As Single(), decal As Decal, layout As DecalStructure, vertices As IReadOnlyList(Of GPUVertex), tint As Pixel)
    Dim task = NewTask3D(modelView, decal, layout, m_decalMode, tint)
    For Each v In vertices
      task.Vertices.Add(New GPUVertex(v.X, v.Y, v.Z, 1.0F, v.U, v.V, v.Color))
    Next
    m_layers(m_targetLayer).Tasks.Add(task)
  End Sub

  ''' <summary>The same, with the corners as the 2.x engine takes them: a position (x, y, z), a texture coordinate (u, v) and a color for each.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX003")>
  Public Sub DrawMesh3D(modelView As Single(), decal As Decal, layout As DecalStructure, pos As IReadOnlyList(Of Single()), uv As IReadOnlyList(Of Single()), col As IReadOnlyList(Of Pixel))
    DrawMesh3D(modelView, decal, layout, pos, uv, col, Presets.White)
  End Sub

  <System.Diagnostics.CodeAnalysis.Experimental("PGEX003")>
  Public Sub DrawMesh3D(modelView As Single(), decal As Decal, layout As DecalStructure, pos As IReadOnlyList(Of Single()), uv As IReadOnlyList(Of Single()), col As IReadOnlyList(Of Pixel), tint As Pixel)
    Dim task = NewTask3D(modelView, decal, layout, m_decalMode, tint)
    For i = 0 To pos.Count - 1
      task.Vertices.Add(New GPUVertex(pos(i)(0), pos(i)(1), pos(i)(2), 1.0F, uv(i)(0), uv(i)(1), col(i)))
    Next
    m_layers(m_targetLayer).Tasks.Add(task)
  End Sub

  ''' <summary>Draws a line in 3D from <paramref name="p1"/> to <paramref name="p2"/> (each x, y, z in model space).</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX003")>
  Public Sub DrawLine3D(modelView As Single(), p1 As Single(), p2 As Single(), col As Pixel)
    Dim task = NewTask3D(modelView, Nothing, DecalStructure.Line, DecalMode.Wireframe, Presets.White)
    task.Vertices.Add(New GPUVertex(p1(0), p1(1), p1(2), 1.0F, 0.0F, 0.0F, col))
    task.Vertices.Add(New GPUVertex(p2(0), p2(1), p2(2), 1.0F, 0.0F, 0.0F, col))
    m_layers(m_targetLayer).Tasks.Add(task)
  End Sub

  ''' <summary>Draws the edges of a box in 3D: <paramref name="pos"/> is the corner with the smallest x, y and z, and <paramref name="size"/> how far it goes along each.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX003")>
  Public Sub DrawBox3D(modelView As Single(), pos As Single(), size As Single(), col As Pixel)
    Dim task = NewTask3D(modelView, Nothing, DecalStructure.Line, m_decalMode, Presets.White)
    Dim x = pos(0), y = pos(1), z = pos(2)
    Dim sx = size(0), sy = size(1), sz = size(2)
    Dim c = {New Single() {x, y, z}, New Single() {x + sx, y, z}, New Single() {x + sx, y + sy, z}, New Single() {x, y + sy, z},
             New Single() {x, y, z + sz}, New Single() {x + sx, y, z + sz}, New Single() {x + sx, y + sy, z + sz}, New Single() {x, y + sy, z + sz}}
    ' One line strip that walks all twelve edges (three of them twice)
    For Each i In {0, 1, 2, 3, 0, 4, 5, 1, 5, 6, 2, 6, 7, 3, 7, 4}
      task.Vertices.Add(New GPUVertex(c(i)(0), c(i)(1), c(i)(2), 1.0F, 0.0F, 0.0F, col))
    Next
    m_layers(m_targetLayer).Tasks.Add(task)
  End Sub

#End Region

End Class
