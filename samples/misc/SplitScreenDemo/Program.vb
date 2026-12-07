Imports VbPixelGameEngine

' Manual rendering: the program draws the frame itself, in pieces, instead of the engine drawing it when the frame ends. Here the window
' is split into two views of the same turning cube, one from the front and one from the top, each in a rectangle of the window with its
' own projection and its own label. It needs a renderer that can be driven by hand (Direct3D 11, OpenGL 3.3 or OpenGL 1.x); on any
' other the engine draws the frame as usual, so you would see the cube from the front only, without the split.
'
'   Space   pause the spin        Escape   quit

Friend Module Program

  Sub Main()
    Dim game As New SplitScreenDemo
    If game.Construct(480, 270, 2, 2) Then
      game.Start()
    End If
  End Sub

End Module

Friend NotInheritable Class SplitScreenDemo
  Inherits PixelGameEngine

  Private m_angle As Single
  Private m_paused As Boolean

  Private Shared ReadOnly Corners As Single()() = {
    New Single() {-1, -1, 1}, New Single() {1, -1, 1}, New Single() {1, 1, 1}, New Single() {-1, 1, 1},
    New Single() {-1, -1, -1}, New Single() {1, -1, -1}, New Single() {1, 1, -1}, New Single() {-1, 1, -1}}
  Private Shared ReadOnly Faces As Integer()() = {
    New Integer() {0, 1, 2, 3}, New Integer() {5, 4, 7, 6}, New Integer() {4, 0, 3, 7},
    New Integer() {1, 5, 6, 2}, New Integer() {3, 2, 6, 7}, New Integer() {4, 5, 1, 0}}
  Private Shared ReadOnly Colors As Pixel() = {Presets.Red, Presets.Yellow, Presets.Green, Presets.Cyan, Presets.Blue, Presets.Magenta}

  Public Sub New()
    AppName = "Split screen"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean
    ManualRendering = True
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    If GetKey(Key.ESCAPE).Pressed Then Return False
    If GetKey(Key.SPACE).Pressed Then m_paused = Not m_paused
    If Not m_paused Then m_angle += elapsedTime

    Dim half = ScreenWidth \ 2
    Dim spin = Multiply(RotateY(m_angle), RotateX(0.4F))

    ' The window is cleared once, by the first view. Each view is a rectangle: the canvas (dark blue) fills it, then the cube and the label.
    Clear(New Pixel(20, 24, 44))
    CullMode3D = CullMode.CCW

    ' Left: from the front
    SetRenderViewport(New Vi2d(0, 0), New Vi2d(half, ScreenHeight), True)
    SetProjection3D(Perspective(55.0F, half / CSng(ScreenHeight), 0.5F, 50.0F))
    DrawCube(Multiply(Translate(0, 0, -5), spin))
    DrawLayer(CByte(0))
    FlushLayerGPUTasks(CByte(0))

    ' Right: the same cube turned to show its top
    SetRenderViewport(New Vi2d(half, 0), New Vi2d(ScreenWidth - half, ScreenHeight), False, True)
    SetProjection3D(Perspective(55.0F, (ScreenWidth - half) / CSng(ScreenHeight), 0.5F, 50.0F))
    DrawCube(Multiply(Translate(0, 0, -5), Multiply(RotateX(CSng(Math.PI / 2)), spin)))
    DrawLayer(CByte(0))
    FlushLayerGPUTasks(CByte(0))

    ' Labels, as decals laid out over their own view (region coordinates: (0, 0) is the view's corner)
    DrawStringDecal(New Vf2d(6, 6), "Front", Presets.White)
    FlushLayerDecals(CByte(0))
    SetRenderViewport(New Vi2d(half, 0), New Vi2d(ScreenWidth - half, ScreenHeight), False, True)
    DrawStringDecal(New Vf2d(6, 6), "Top", Presets.White)
    FlushLayerDecals(CByte(0))
    Return True
  End Function

  Private Sub DrawCube(modelView As Single())
    For f = 0 To 5
      Dim vertices As New List(Of GPUVertex)
      For Each i In Faces(f)
        Dim c = Corners(i)
        vertices.Add(New GPUVertex(c(0), c(1), c(2), 1.0F, 0.0F, 0.0F, Colors(f)))
      Next
      DrawMesh3D(modelView, Nothing, DecalStructure.Fan, vertices)
    Next
  End Sub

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
