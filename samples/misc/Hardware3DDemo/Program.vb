Imports VbPixelGameEngine

' Hardware 3D: a projection matrix, a depth buffer and face culling, with meshes drawn as decals are (queued, then drawn at the
' end of the frame, on the GPU where the renderer can and in software everywhere else).
'
'   Space      pause the spin          C   cycle culling: none, clockwise only, counterclockwise only
'   D          depth test on / off     W   wire frame on / off
'   Escape     quit
' Three cubes turn at different distances. With culling on, you can no longer see the insides of the cubes; with the depth
' test off, the cubes are drawn in the order they were queued instead of nearest in front.
' Matrices are 16 numbers, column by column (as OpenGL takes them).

Friend Module Program

  Sub Main()
    Dim game As New Hardware3DDemo
    If game.Construct(480, 270, 2, 2) Then
      game.Start()
    End If
  End Sub

End Module

Friend NotInheritable Class Hardware3DDemo
  Inherits PixelGameEngine

  Private m_texture As Decal
  Private m_angle As Single
  Private m_paused As Boolean
  Private m_depth As Boolean = True
  Private m_wire As Boolean
  Private m_cull As CullMode = CullMode.None

  ' The six faces of a cube, as indexes of the eight corners, each running counterclockwise as seen from outside
  Private Shared ReadOnly Corners As Single()() = {
    New Single() {-1, -1, 1}, New Single() {1, -1, 1}, New Single() {1, 1, 1}, New Single() {-1, 1, 1},
    New Single() {-1, -1, -1}, New Single() {1, -1, -1}, New Single() {1, 1, -1}, New Single() {-1, 1, -1}}
  Private Shared ReadOnly Faces As Integer()() = {
    New Integer() {0, 1, 2, 3}, New Integer() {5, 4, 7, 6}, New Integer() {4, 0, 3, 7},
    New Integer() {1, 5, 6, 2}, New Integer() {3, 2, 6, 7}, New Integer() {4, 5, 1, 0}}
  Private Shared ReadOnly Tints As Pixel() = {Presets.White, Presets.Yellow, Presets.Cyan, Presets.Magenta, Presets.Green, New Pixel(255, 160, 80)}

  Public Sub New()
    AppName = "Hardware 3D"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean
    ' A texture made here: a checkerboard with a border
    Dim sprite As New Sprite(64, 64)
    For y = 0 To 63
      For x = 0 To 63
        Dim edge = x < 3 OrElse y < 3 OrElse x > 60 OrElse y > 60
        Dim dark = ((x \ 8) + (y \ 8)) And 1
        sprite.SetPixel(x, y, If(edge, New Pixel(30, 30, 30), If(dark = 0, New Pixel(235, 235, 235), New Pixel(120, 120, 140))))
      Next
    Next
    m_texture = New Decal(sprite)
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    If GetKey(Key.ESCAPE).Pressed Then Return False
    If GetKey(Key.SPACE).Pressed Then m_paused = Not m_paused
    If GetKey(Key.D).Pressed Then m_depth = Not m_depth
    If GetKey(Key.W).Pressed Then m_wire = Not m_wire
    If GetKey(Key.C).Pressed Then
      m_cull = If(m_cull = CullMode.None, CullMode.CW, If(m_cull = CullMode.CW, CullMode.CCW, CullMode.None))
    End If
    If Not m_paused Then m_angle += elapsedTime

    Clear(New Pixel(24, 28, 44))

    SetProjection3D(Perspective(60.0F, ScreenWidth / CSng(ScreenHeight), 0.5F, 60.0F))
    DepthTest3D = m_depth
    CullMode3D = m_cull
    If m_wire Then SetDecalMode(DecalMode.Wireframe)

    ' Queued far to near, so that without the depth test the nearer cubes are covered by the farther ones
    DrawCube(Multiply(Translate(2.6F, 0.4F, -9.0F), Multiply(RotateY(m_angle * 0.6F), RotateX(m_angle * 0.4F))), 1.0F)
    DrawCube(Multiply(Translate(-2.8F, -0.2F, -7.0F), Multiply(RotateY(-m_angle * 0.8F), RotateX(0.5F))), 1.0F)
    DrawCube(Multiply(Translate(0.0F, 0.0F, -4.6F), Multiply(RotateY(m_angle), RotateX(m_angle * 0.7F))), 0.8F)
    If m_wire Then SetDecalMode(DecalMode.Normal)

    ' A floor of lines, and the box around the middle cube
    CullMode3D = CullMode.None
    DepthTest3D = True
    For i = -6 To 6 Step 2
      DrawLine3D(Translate(0, -2.2F, -8.0F), New Single() {i, 0, -8}, New Single() {i, 0, 8}, New Pixel(70, 80, 110))
      DrawLine3D(Translate(0, -2.2F, -8.0F), New Single() {-6, 0, i}, New Single() {6, 0, i}, New Pixel(70, 80, 110))
    Next
    DrawBox3D(Translate(0.0F, 0.0F, -4.6F), New Single() {-1.3F, -1.3F, -1.3F}, New Single() {2.6F, 2.6F, 2.6F}, New Pixel(255, 90, 90))

    DrawString(4, 4, "Space: spin   C: culling " & CullName(m_cull) & "   D: depth " & If(m_depth, "on", "off") & "   W: wire frame " & If(m_wire, "on", "off"), Presets.White)
    Return True
  End Function

  Private Shared Function CullName(mode As CullMode) As String
    Select Case mode
      Case CullMode.CW : Return "clockwise"
      Case CullMode.CCW : Return "counterclockwise"
      Case Else : Return "none"
    End Select
  End Function

  ' One cube of the given half size, textured, each face with its own tint
  Private Sub DrawCube(modelView As Single(), size As Single)
    Dim uv = {New Single() {0, 1}, New Single() {1, 1}, New Single() {1, 0}, New Single() {0, 0}}
    For f = 0 To 5
      Dim vertices As New List(Of GPUVertex)
      For k = 0 To 3
        Dim c = Corners(Faces(f)(k))
        vertices.Add(New GPUVertex(c(0) * size, c(1) * size, c(2) * size, 1.0F, uv(k)(0), uv(k)(1), Tints(f)))
      Next
      DrawMesh3D(modelView, m_texture, DecalStructure.Fan, vertices)
    Next
  End Sub

  ' OpenGL style matrices: 16 numbers, column by column
  Private Shared Function Perspective(fovDegrees As Single, aspect As Single, near As Single, far As Single) As Single()
    Dim f = CSng(1.0 / Math.Tan(fovDegrees * Math.PI / 360.0))
    Return {f / aspect, 0, 0, 0, 0, f, 0, 0, 0, 0, (far + near) / (near - far), -1, 0, 0, 2 * far * near / (near - far), 0}
  End Function

  Private Shared Function Translate(x As Single, y As Single, z As Single) As Single()
    Return {1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, x, y, z, 1}
  End Function

  Private Shared Function RotateX(a As Single) As Single()
    Dim c = CSng(Math.Cos(a)), s = CSng(Math.Sin(a))
    Return {1, 0, 0, 0, 0, c, s, 0, 0, -s, c, 0, 0, 0, 0, 1}
  End Function

  Private Shared Function RotateY(a As Single) As Single()
    Dim c = CSng(Math.Cos(a)), s = CSng(Math.Sin(a))
    Return {c, 0, -s, 0, 0, 1, 0, 0, s, 0, c, 0, 0, 0, 0, 1}
  End Function

  ' a times b: b is applied first
  Private Shared Function Multiply(a As Single(), b As Single()) As Single()
    Dim r(15) As Single
    For c = 0 To 3
      For row = 0 To 3
        For k = 0 To 3
          r(c * 4 + row) += a(k * 4 + row) * b(c * 4 + k)
        Next
      Next
    Next
    Return r
  End Function

End Class
