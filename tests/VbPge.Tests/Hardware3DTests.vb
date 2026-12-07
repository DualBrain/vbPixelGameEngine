Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Hardware 3D (SetProjection3D, DepthTest3D, CullMode3D, DrawMesh3D, DrawLine3D, DrawBox3D) on the windowless backend, which draws
' them with the engine's software rasterizer: the same results a GPU renderer is held to.
Friend Module Hardware3DTests

  Private Const W As Integer = 64
  Private Const H As Integer = 48

  Private ReadOnly Identity As Single() = {1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1}

  Private Function V3(x As Single, y As Single, z As Single) As Single()
    Return {x, y, z}
  End Function

  Private Function V2(u As Single, v As Single) As Single()
    Return {u, v}
  End Function

  Private Function Translate(x As Single, y As Single, z As Single) As Single()
    Return {1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, x, y, z, 1}
  End Function

  ' OpenGL's perspective matrix: the camera looks down -z
  Private Function Perspective(fovDegrees As Single, aspect As Single, near As Single, far As Single) As Single()
    Dim f = CSng(1.0 / Math.Tan(fovDegrees * Math.PI / 360.0))
    Return {f / aspect, 0, 0, 0, 0, f, 0, 0, 0, 0, (far + near) / (near - far), -1, 0, 0, 2 * far * near / (near - far), 0}
  End Function

  ' A flat color triangle (counterclockwise with y up) around (cx, cy) at depth z, half the screen wide
  Private Function Tri(cx As Single, cy As Single, z As Single, col As Pixel) As GPUVertex()
    Return {New GPUVertex(cx - 0.5F, cy - 0.5F, z, 1, 0, 0, col), New GPUVertex(cx + 0.5F, cy - 0.5F, z, 1, 0, 0, col), New GPUVertex(cx, cy + 0.5F, z, 1, 0, 0, col)}
  End Function

  Private Function Frame(draw As Action(Of ScriptGame)) As Sprite
    Return RunHeadless(W, H, Sub(g, n)
                               g.Clear(Presets.Black)
                               draw(g)
                             End Sub)
  End Function

  Private Function Same(p As Pixel, c As Pixel) As Boolean
    Return p.R = c.R AndAlso p.G = c.G AndAlso p.B = c.B
  End Function

  Private Function CountLit(s As Sprite) As Integer
    Dim n = 0
    For y = 0 To s.Height - 1
      For x = 0 To s.Width - 1
        If Lit(s.GetPixel(x, y)) Then n += 1
      Next
    Next
    Return n
  End Function

  Friend Const SceneWidth As Integer = 160
  Friend Const SceneHeight As Integer = 120

  ''' <summary>A scene for comparing renderers: a textured quad turned toward the camera, a cube (culled, depth tested) that pokes through a plane, a wire box and a line.</summary>
  Friend Sub DrawScene(g As PixelGameEngine, decal As Decal)
    g.Clear(New Pixel(20, 20, 40))
    g.SetProjection3D(Perspective(60.0F, SceneWidth / CSng(SceneHeight), 0.5F, 40.0F))
    Dim white = Presets.White

    ' A tilted textured quad
    Dim tilt = Multiply(Translate(-1.2F, 0.3F, -4), RotateY(0.6F))
    g.DrawMesh3D(tilt, decal, DecalStructure.Fan,
                 {New GPUVertex(-1, -1, 0, 1, 0, 1, white), New GPUVertex(1, -1, 0, 1, 1, 1, white), New GPUVertex(1, 1, 0, 1, 1, 0, white), New GPUVertex(-1, 1, 0, 1, 0, 0, white)})

    ' A cube with a color for each face, the faces turned away left out, and a plane through it
    g.CullMode3D = CullMode.CCW
    Dim spin = Multiply(Translate(1.3F, 0, -4.5F), Multiply(RotateY(0.7F), RotateX(0.5F)))
    Dim corner = {V3(-1, -1, 1), V3(1, -1, 1), V3(1, 1, 1), V3(-1, 1, 1), V3(-1, -1, -1), V3(1, -1, -1), V3(1, 1, -1), V3(-1, 1, -1)}
    Dim faceCorners = {New Integer() {0, 1, 2, 3}, New Integer() {5, 4, 7, 6}, New Integer() {4, 0, 3, 7}, New Integer() {1, 5, 6, 2}, New Integer() {3, 2, 6, 7}, New Integer() {4, 5, 1, 0}}
    Dim faceColors = {Presets.Red, Presets.Green, Presets.Blue, Presets.Yellow, Presets.Cyan, Presets.Magenta}
    For f = 0 To 5
      Dim v As New List(Of GPUVertex)
      For Each i In faceCorners(f)
        v.Add(New GPUVertex(corner(i)(0), corner(i)(1), corner(i)(2), 1, 0, 0, faceColors(f)))
      Next
      g.DrawMesh3D(spin, Nothing, DecalStructure.Fan, v)
    Next
    g.CullMode3D = CullMode.None
    Dim plane = {New GPUVertex(-2, -0.3F, -1.5F, 1, 0, 0, white), New GPUVertex(2, -0.3F, -1.5F, 1, 0, 0, white),
                 New GPUVertex(2, -0.3F, 1.5F, 1, 0, 0, New Pixel(200, 200, 200, 255)), New GPUVertex(-2, -0.3F, 1.5F, 1, 0, 0, New Pixel(200, 200, 200, 255))}
    g.DrawMesh3D(Translate(1.3F, -0.2F, -4.5F), Nothing, DecalStructure.Fan, plane)

    g.DrawBox3D(Translate(0, -1.5F, -6), V3(-3, 0, -1), V3(6, 0.5F, 2), Presets.Green)
    g.DrawLine3D(Translate(0, 0, -3), V3(-1.5F, -1, 0), V3(1.5F, 1, 0), Presets.Red)
  End Sub

  ' a times b, column by column
  Private Function Multiply(a As Single(), b As Single()) As Single()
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

  Private Function RotateY(a As Single) As Single()
    Dim c = CSng(Math.Cos(a)), s = CSng(Math.Sin(a))
    Return {c, 0, -s, 0, 0, 1, 0, 0, s, 0, c, 0, 0, 0, 0, 1}
  End Function

  Private Function RotateX(a As Single) As Single()
    Dim c = CSng(Math.Cos(a)), s = CSng(Math.Sin(a))
    Return {1, 0, 0, 0, 0, c, s, 0, 0, -s, c, 0, 0, 0, 0, 1}
  End Function

  Public Sub Run()
    Dim red = Presets.Red, green = Presets.Green

    ' A triangle in clip space: its color inside, nothing outside
    Dim plain = Frame(Sub(g) g.DrawMesh3D(Identity, Nothing, DecalStructure.List, Tri(0, 0, 0, red)))
    Check("a 3D triangle is drawn in its color", Same(plain.GetPixel(32, 28), red) AndAlso Same(plain.GetPixel(2, 2), Presets.Black) AndAlso Same(plain.GetPixel(61, 45), Presets.Black))

    ' The model view matrix moves it: a translation of +0.5 in x shifts it right by a quarter of the screen
    Dim moved = Frame(Sub(g) g.DrawMesh3D(Translate(0.5F, 0, 0), Nothing, DecalStructure.List, Tri(0, 0, 0, red)))
    Check("the model view matrix moves a shape", Same(moved.GetPixel(48, 28), red) AndAlso Same(moved.GetPixel(20, 28), Presets.Black))

    ' Depth: the nearer triangle wins whichever is drawn first
    Dim near = Tri(0, 0, -0.5F, red), far = Tri(0, 0, 0.5F, green)
    Dim nearFirst = Frame(Sub(g)
                            g.DrawMesh3D(Identity, Nothing, DecalStructure.List, near)
                            g.DrawMesh3D(Identity, Nothing, DecalStructure.List, far)
                          End Sub)
    Dim farFirst = Frame(Sub(g)
                           g.DrawMesh3D(Identity, Nothing, DecalStructure.List, far)
                           g.DrawMesh3D(Identity, Nothing, DecalStructure.List, near)
                         End Sub)
    Check("the nearer shape is in front, drawn first or last", Same(nearFirst.GetPixel(32, 28), red) AndAlso Same(farFirst.GetPixel(32, 28), red))

    Dim noDepth = Frame(Sub(g)
                          g.DepthTest3D = False
                          g.DrawMesh3D(Identity, Nothing, DecalStructure.List, near)
                          g.DrawMesh3D(Identity, Nothing, DecalStructure.List, far)
                        End Sub)
    Check("with the depth test off the last shape is in front", Same(noDepth.GetPixel(32, 28), green))

    ' Culling: this triangle runs counterclockwise (with y up); CW keeps only clockwise ones, CCW only counterclockwise ones
    Dim ccw = Tri(0, 0, 0, red)
    Dim keepCw = Frame(Sub(g)
                         g.CullMode3D = CullMode.CW
                         g.DrawMesh3D(Identity, Nothing, DecalStructure.List, ccw)
                       End Sub)
    Dim keepCcw = Frame(Sub(g)
                          g.CullMode3D = CullMode.CCW
                          g.DrawMesh3D(Identity, Nothing, DecalStructure.List, ccw)
                        End Sub)
    Dim keepAll = Frame(Sub(g)
                          g.CullMode3D = CullMode.None
                          g.DrawMesh3D(Identity, Nothing, DecalStructure.List, ccw)
                        End Sub)
    Check("CullMode CW hides a counterclockwise triangle", CountLit(keepCw) = 0)
    Check("CullMode CCW shows a counterclockwise triangle", CountLit(keepCcw) > 100 AndAlso CountLit(keepCcw) = CountLit(keepAll))
    Dim cw = {ccw(0), ccw(2), ccw(1)}
    Dim cwKept = Frame(Sub(g)
                         g.CullMode3D = CullMode.CW
                         g.DrawMesh3D(Identity, Nothing, DecalStructure.List, cw)
                       End Sub)
    Check("CullMode CW shows a clockwise triangle", CountLit(cwKept) = CountLit(keepAll))

    ' Perspective: the same square is smaller the farther it is
    Dim proj = Perspective(90.0F, W / CSng(H), 0.1F, 50.0F)
    Dim quad = {New GPUVertex(-1, -1, 0, 1, 0, 0, red), New GPUVertex(1, -1, 0, 1, 0, 0, red), New GPUVertex(1, 1, 0, 1, 0, 0, red), New GPUVertex(-1, 1, 0, 1, 0, 0, red)}
    Dim nearQuad = Frame(Sub(g)
                           g.SetProjection3D(proj)
                           g.DrawMesh3D(Translate(0, 0, -3), Nothing, DecalStructure.Fan, quad)
                         End Sub)
    Dim farQuad = Frame(Sub(g)
                          g.SetProjection3D(proj)
                          g.DrawMesh3D(Translate(0, 0, -6), Nothing, DecalStructure.Fan, quad)
                        End Sub)
    Dim nearCount = CountLit(nearQuad), farCount = CountLit(farQuad)
    Check("a farther shape is smaller (about a quarter of the area at twice the distance)", nearCount > 0 AndAlso farCount > 0 AndAlso Math.Abs(nearCount / CSng(farCount) - 4.0F) < 0.5F)
    Check("a shape is centered", Same(nearQuad.GetPixel(32, 24), red))

    ' Each piece of drawing keeps the projection of its time
    Dim keeps = Frame(Sub(g)
                        g.SetProjection3D({0.5F, 0, 0, 0, 0, 0.5F, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1})
                        g.DrawMesh3D(Translate(-1, 0, 0), Nothing, DecalStructure.List, Tri(0, 0, 0, red))
                        g.SetProjection3D(Identity)
                        g.DrawMesh3D(Translate(0.5F, 0.5F, 0), Nothing, DecalStructure.List, Tri(0, 0, 0, green))
                      End Sub)
    Check("a later projection does not change shapes queued before it", Same(keeps.GetPixel(16, 26), red) AndAlso Same(keeps.GetPixel(48, 12), green))

    ' A shape that reaches behind the camera is cut at the near plane instead of vanishing or smearing
    Dim through = Frame(Sub(g)
                          g.SetProjection3D(proj)
                          Dim floorQuad = {New GPUVertex(-2, -1, 2, 1, 0, 0, red), New GPUVertex(2, -1, 2, 1, 0, 0, red), New GPUVertex(2, -1, -20, 1, 0, 0, red), New GPUVertex(-2, -1, -20, 1, 0, 0, red)}
                          g.DrawMesh3D(Identity, Nothing, DecalStructure.Fan, floorQuad)
                        End Sub)
    Check("a floor that passes the camera fills the lower screen only", Same(through.GetPixel(32, 45), red) AndAlso Same(through.GetPixel(32, 2), Presets.Black))

    ' Textures: the left half of the picture is red, the right half green
    Dim pic As New Sprite(2, 1)
    pic.SetPixel(0, 0, red) : pic.SetPixel(1, 0, green)
    Dim decal As New Decal(pic)
    Dim texQuad = {New GPUVertex(-1, -1, 0, 1, 0, 1, Presets.White), New GPUVertex(1, -1, 0, 1, 1, 1, Presets.White), New GPUVertex(1, 1, 0, 1, 1, 0, Presets.White), New GPUVertex(-1, 1, 0, 1, 0, 0, Presets.White)}
    Dim textured = Frame(Sub(g) g.DrawMesh3D(Identity, decal, DecalStructure.Fan, texQuad))
    Check("a 3D shape is textured", Same(textured.GetPixel(10, 24), red) AndAlso Same(textured.GetPixel(54, 24), green))
    Dim tinted = Frame(Sub(g) g.DrawMesh3D(Identity, decal, DecalStructure.Fan, texQuad, New Pixel(0, 255, 255)))
    Check("a tint multiplies the colors", Same(tinted.GetPixel(10, 24), Presets.Black) AndAlso Same(tinted.GetPixel(54, 24), green))

    ' The overload that takes positions, texture coordinates and colors separately (as the 2.x engine does)
    Dim parts = Frame(Sub(g)
                        g.DrawMesh3D(Identity, Nothing, DecalStructure.List,
                                     {V3(-0.5F, -0.5F, 0), V3(0.5F, -0.5F, 0), V3(0, 0.5F, 0)},
                                     {V2(0, 0), V2(0, 0), V2(0, 0)}, {red, red, red})
                      End Sub)
    Check("positions, texture coordinates and colors can be given separately", Same(parts.GetPixel(32, 28), red))

    ' Lines and boxes; a line behind a shape is hidden
    Dim line = Frame(Sub(g) g.DrawLine3D(Identity, V3(-0.9F, 0, 0), V3(0.9F, 0, 0), green))
    Check("a 3D line is drawn", Same(line.GetPixel(32, 24), green) AndAlso Same(line.GetPixel(5, 24), green) AndAlso Same(line.GetPixel(32, 10), Presets.Black))
    Dim hidden = Frame(Sub(g)
                         g.DrawMesh3D(Identity, Nothing, DecalStructure.List, Tri(0, 0, -0.5F, red))
                         g.DrawLine3D(Identity, V3(-0.1F, 0, 0.5F), V3(0.1F, 0, 0.5F), green)
                       End Sub)
    Check("a line behind a shape is hidden", Same(hidden.GetPixel(32, 24), red))
    Dim box = Frame(Sub(g)
                      g.SetProjection3D(proj)
                      g.DrawBox3D(Translate(0, 0, -4), V3(-1, -1, -1), V3(2, 2, 2), green)
                    End Sub)
    Dim boxLit = CountLit(box)
    Check("a 3D box has its edges drawn and the inside empty", boxLit > 40 AndAlso Same(box.GetPixel(32, 24), Presets.Black))

    ' A frame with no 3D drawing is unchanged by all this
    Dim twoD = Frame(Sub(g) g.FillRect(10, 10, 5, 5, red))
    Check("2D drawing is not affected", Same(twoD.GetPixel(12, 12), red) AndAlso CountLit(twoD) = 25)

    ' 3D drawing goes to the layer that is the draw target, behind the layers in front of it
    Dim layered = RunHeadless(W, H, Sub(g, n)
                                       If n = 1 Then g.CreateLayer()
                                       g.SetDrawLayer(CByte(0))
                                       g.Clear(Pixel.Blank)
                                       g.SetDrawLayer(CByte(1))
                                       g.EnableLayer(CByte(1), True)
                                       g.Clear(Presets.Black)
                                       g.DrawMesh3D(Identity, Nothing, DecalStructure.List, Tri(0, 0, 0, green))
                                       g.SetDrawLayer(CByte(0))
                                     End Sub)
    Check("3D drawing on a back layer shows through the clear front layer", Same(layered.GetPixel(32, 28), green))
  End Sub

End Module
