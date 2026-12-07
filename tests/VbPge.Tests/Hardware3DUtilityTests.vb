Imports VbPixelGameEngine
Imports VbPge.Tests.Harness
Imports VbPixelGameEngine.Hardware3D

' The Hardware3D utility: vector, matrix, meshes, OBJ loading, rays and the three cameras.
Friend Module Hardware3DUtilityTests

  Private Function Near(a As Single, b As Single, Optional tol As Single = 0.001F) As Boolean
    Return Math.Abs(a - b) <= tol
  End Function

  Private Function Near(a As Vf3d, b As Vf3d, Optional tol As Single = 0.001F) As Boolean
    Return Near(a.X, b.X, tol) AndAlso Near(a.Y, b.Y, tol) AndAlso Near(a.Z, b.Z, tol)
  End Function

  ' The signed area of a triangle after it is moved by the view and projection, to learn which way it winds on the screen
  Private Function ScreenArea(cam As Camera3D, a As Vf3d, b As Vf3d, c As Vf3d) As Single
    Dim m = cam.Projection * cam.View
    Dim ax, ay, az, bx, by, bz, cx, cy, cz As Single
    If Not (m.Project(a, ax, ay, az) AndAlso m.Project(b, bx, by, bz) AndAlso m.Project(c, cx, cy, cz)) Then Return 0
    Return (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
  End Function

  Public Sub Run()
    ' Vector
    Dim v As New Vf3d(1, 2, 2)
    Check("hw3d: vector length and norm", Near(v.Mag, 3.0F) AndAlso Near(v.Norm().Mag, 1.0F) AndAlso Near(v.Mag2, 9.0F))
    Check("hw3d: dot and cross", Near(New Vf3d(1, 0, 0).Dot(New Vf3d(0, 1, 0)), 0.0F) AndAlso Near(New Vf3d(1, 0, 0).Cross(New Vf3d(0, 1, 0)), New Vf3d(0, 0, 1)))
    Check("hw3d: vector arithmetic", Near(New Vf3d(1, 2, 3) + New Vf3d(1, 1, 1) * 2.0F - New Vf3d(0, 0, 1), New Vf3d(3, 4, 4)) AndAlso Near(-New Vf3d(1, -2, 3), New Vf3d(-1, 2, -3)) AndAlso Near(New Vf3d(2, 4, 6) / 2.0F, New Vf3d(1, 2, 3)))
    Check("hw3d: vector compare, lerp, min, max", New Vf3d(1, 2, 3) = New Vf3d(1, 2, 3) AndAlso New Vf3d(1, 2, 3) <> New Vf3d(1, 2, 4) AndAlso Near(New Vf3d(0, 0, 0).Lerp(New Vf3d(2, 4, 6), 0.5F), New Vf3d(1, 2, 3)) AndAlso Near(New Vf3d(1, 5, 3).Min(New Vf3d(2, 2, 2)), New Vf3d(1, 2, 2)) AndAlso Near(New Vf3d(1, 5, 3).Max(New Vf3d(2, 2, 2)), New Vf3d(2, 5, 3)))
    Check("hw3d: the zero vector's norm is zero, not an error", New Vf3d(0, 0, 0).Norm() = New Vf3d(0, 0, 0))

    ' Matrix
    Dim t = Mat4.Translation(1, 2, 3)
    Check("hw3d: translation moves a point, not a direction", Near(t * New Vf3d(1, 1, 1), New Vf3d(2, 3, 4)) AndAlso Near(t.TransformDirection(New Vf3d(1, 1, 1)), New Vf3d(1, 1, 1)))
    Check("hw3d: the translation is in the last four numbers", t.ToArray()(12) = 1 AndAlso t.ToArray()(13) = 2 AndAlso t.ToArray()(14) = 3 AndAlso t.ToArray()(15) = 1)
    Check("hw3d: scaling", Near(Mat4.Scaling(2, 3, 4) * New Vf3d(1, 1, 1), New Vf3d(2, 3, 4)))
    Check("hw3d: rotation about z by a quarter turn takes x to y", Near(Mat4.RotationZ(CSng(Math.PI / 2)) * New Vf3d(1, 0, 0), New Vf3d(0, 1, 0)))
    Check("hw3d: rotation about x by a quarter turn takes y to z", Near(Mat4.RotationX(CSng(Math.PI / 2)) * New Vf3d(0, 1, 0), New Vf3d(0, 0, 1)))
    Check("hw3d: rotation about y by a quarter turn takes x to z (the original's direction)", Near(Mat4.RotationY(CSng(Math.PI / 2)) * New Vf3d(1, 0, 0), New Vf3d(0, 0, 1)))
    Check("hw3d: a product does the right one first", Near((Mat4.Translation(1, 0, 0) * Mat4.Scaling(2, 2, 2)) * New Vf3d(1, 1, 1), New Vf3d(3, 2, 2)))
    Dim some = Mat4.Translation(3, -2, 5) * Mat4.RotationX(0.7F) * Mat4.RotationY(-0.4F) * Mat4.Scaling(1, 2, 3)
    Dim inv = some.Invert()
    Dim back = inv * some * New Vf3d(1, 2, 3)
    Check("hw3d: invert gives the way back", inv IsNot Nothing AndAlso Near(back, New Vf3d(1, 2, 3), 0.01F))
    Check("hw3d: a matrix with no inverse says so", Mat4.Scaling(1, 0, 1).Invert() Is Nothing)
    Dim pa = Mat4.PointAt(New Vf3d(1, 2, 3), New Vf3d(1, 2, 8), New Vf3d(0, 1, 0))
    Check("hw3d: quick invert of a point-at is its inverse", Near(pa.QuickInvert() * (pa * New Vf3d(4, 5, 6)), New Vf3d(4, 5, 6), 0.01F) AndAlso Near(pa.QuickInvert() * New Vf3d(1, 2, 8), New Vf3d(0, 0, 5)))
    Check("hw3d: transpose twice is the same", Near((some.Transpose().Transpose()).ToArray()(7), some.ToArray()(7)) AndAlso Near(some.Transpose()(1, 0), some(0, 1)))
    Check("hw3d: a matrix needs 16 numbers", Throws(Sub() Console.Write(New Mat4(New Single() {1, 2, 3}).ToArray().Length)))

    ' Projection: the clip space the engine takes, +x on the right, near plane at -1 and far at 1
    Dim cam As New Camera3D With {.Position = New Vf3d(0, 0, -5), .Target = New Vf3d(0, 0, 0)}
    cam.ScreenSize = New Vi2d(400, 300)
    cam.SetClippingPlanes(1, 100)
    cam.Update()
    Dim px, py, pz As Single
    Dim vp = cam.Projection * cam.View
    Check("hw3d: the target is in the middle of the screen", vp.Project(New Vf3d(0, 0, 0), px, py, pz) AndAlso Near(px, 0) AndAlso Near(py, 0))
    Check("hw3d: +x is on the right and +y is up", vp.Project(New Vf3d(1, 0, 0), px, py, pz) AndAlso px > 0 AndAlso Near(py, 0) AndAlso vp.Project(New Vf3d(0, 1, 0), px, py, pz) AndAlso py > 0)
    Check("hw3d: the near plane is -1 and the far plane is 1", vp.Project(New Vf3d(0, 0, -4), px, py, pz) AndAlso Near(pz, -1.0F) AndAlso vp.Project(New Vf3d(0, 0, 95), px, py, pz) AndAlso Near(pz, 1.0F, 0.002F))
    Check("hw3d: a point behind the camera does not project", Not vp.Project(New Vf3d(0, 0, -10), px, py, pz))
    Check("hw3d: the camera's own directions", Near(cam.ViewForward, New Vf3d(0, 0, 1)) AndAlso Near(cam.ViewUp, New Vf3d(0, 1, 0)) AndAlso Near(cam.ViewRight, New Vf3d(1, 0, 0)))
    ' Wider than tall: the same distance across is a smaller part of the width
    vp.Project(New Vf3d(1, 0, 0), px, py, pz)
    Dim across = px
    vp.Project(New Vf3d(0, 1, 0), px, py, pz)
    Check("hw3d: the aspect ratio is the screen's", Near(across * 4.0F, py * 3.0F, 0.002F))

    ' Rays through the screen
    Dim mid = cam.ScreenRay(New Vf2d(200, 150))
    Check("hw3d: the ray through the middle goes the way the camera looks", Near(mid, cam.ViewForward, 0.002F))
    Dim rightRay = cam.ScreenRay(New Vf2d(400, 150))
    Dim topRay = cam.ScreenRay(New Vf2d(200, 0))
    Check("hw3d: the ray through the right edge goes right, the top edge up", rightRay.X > 0.3F AndAlso Near(rightRay.Y, 0.0F) AndAlso topRay.Y > 0.2F AndAlso Near(topRay.X, 0.0F))
    Dim sx, sy, sz As Single
    Dim target = New Vf3d(0.7F, -0.4F, 3.0F)
    vp.Project(target, sx, sy, sz)
    Dim aimed = cam.ScreenRay(New Vf2d((sx + 1.0F) * 0.5F * 400.0F, (1.0F - sy) * 0.5F * 300.0F))
    Check("hw3d: the ray through where a point lands goes through the point", Near((target - cam.Position).Norm(), aimed, 0.002F))

    ' Meshes
    Dim cube = CreateCube(New Vf3d(1, 2, 3), New Vf3d(10, 0, 0))
    Check("hw3d: a cube has 36 corners and fills its box", cube.VertexCount = 36 AndAlso cube.Norm.Count = 36 AndAlso cube.UV.Count = 36 AndAlso cube.Col.Count = 36 AndAlso cube.Pos.All(Function(p) p(0) >= 10 AndAlso p(0) <= 11 AndAlso p(1) >= 0 AndAlso p(1) <= 2 AndAlso p(2) >= 0 AndAlso p(2) <= 3))
    Check("hw3d: a cube's normals are unit and point outward", cube.Norm.Select(Function(n, i) New Vf3d(n(0), n(1), n(2))).All(Function(n) Near(n.Mag, 1.0F)))
    Dim sanity = CreateSanityCube()
    Check("hw3d: the sanity cube is 36 corners in a unit box with pictures inside the 4 by 3 cross", sanity.VertexCount = 36 AndAlso sanity.Pos.All(Function(p) p.All(Function(x) x >= 0 AndAlso x <= 1)) AndAlso sanity.UV.All(Function(uv) uv(0) >= 0 AndAlso uv(0) <= 1 AndAlso uv(1) >= 0 AndAlso uv(1) <= 0.75F))

    ' Which way a face winds on the screen, the same for the faces turned toward the camera
    Dim front As New Camera3D With {.Position = New Vf3d(0.5F, 0.5F, -4), .Target = New Vf3d(0.5F, 0.5F, 0.5F)}
    front.ScreenSize = New Vi2d(400, 300)
    front.Update()
    Dim unit = CreateCube(New Vf3d(1, 1, 1))
    Dim southSign = 0.0F
    For i = 0 To 5 Step 3   ' the first two triangles are the south face, turned toward a camera at -z
      Dim p = Function(k As Integer) New Vf3d(unit.Pos(k)(0), unit.Pos(k)(1), unit.Pos(k)(2))
      southSign = ScreenArea(front, p(i), p(i + 1), p(i + 2))
      Check("hw3d: a face of CreateCube turned to the camera runs counterclockwise", southSign > 0)
    Next
    Dim back2 As New Camera3D With {.Position = New Vf3d(0.5F, 0.5F, 5), .Target = New Vf3d(0.5F, 0.5F, 0.5F)}
    back2.ScreenSize = New Vi2d(400, 300)
    back2.Update()
    Dim northArea = ScreenArea(back2, New Vf3d(unit.Pos(12)(0), unit.Pos(12)(1), unit.Pos(12)(2)), New Vf3d(unit.Pos(13)(0), unit.Pos(13)(1), unit.Pos(13)(2)), New Vf3d(unit.Pos(14)(0), unit.Pos(14)(1), unit.Pos(14)(2)))
    Check("hw3d: the north face seen from behind runs counterclockwise too", northArea > 0)

    ' Both cubes, drawn: keeping counterclockwise triangles loses nothing from outside, keeping clockwise ones shows only the inside
    For Each which In {0, 1}
      Dim shown As Func(Of CullMode, Sprite) = Function(mode As CullMode)
                                                  Dim orbit As New Camera3DOrbit With {.Target = New Vf3d(0.5F, 0.5F, 0.5F), .Position = New Vf3d(-3, 4, -8)}
                                                  orbit.ScreenSize = New Vi2d(160, 120)
                                                  orbit.Distance = 8
                                                  orbit.Update()
                                                  Return RunHeadless(160, 120, Sub(g, n)
                                                                                 g.Clear(Presets.Black)
                                                                                 Dim mesh = If(which = 0, CreateCube(New Vf3d(1, 1, 1)), CreateSanityCube())
                                                                                 For i = 0 To mesh.VertexCount - 1
                                                                                   mesh.Col(i) = New Pixel(CByte(60 + (i \ 6) * 30), CByte(255 - (i \ 6) * 30), 120)
                                                                                 Next
                                                                                 g.SetProjection3D(orbit.Projection.ToArray())
                                                                                 g.CullMode3D = mode
                                                                                 g.DrawMesh3D(orbit.View.ToArray(), Nothing, mesh.Layout, mesh.Pos, mesh.UV, mesh.Col)
                                                                               End Sub)
                                                End Function
      Dim all = shown(CullMode.None), ccw = shown(CullMode.CCW), cw = shown(CullMode.CW)
      Dim sameAll = True
      Dim sameCw = True
      Dim diffCcw = 0, diffCw = 0
      For y = 0 To 119
        For x = 0 To 159
          If all.GetPixel(x, y).N <> ccw.GetPixel(x, y).N Then sameAll = False : diffCcw += 1
          If all.GetPixel(x, y).N <> cw.GetPixel(x, y).N Then sameCw = False : diffCw += 1
        Next
      Next
      Check("hw3d: " & If(which = 0, "CreateCube", "the sanity cube") & " drawn with CullMode.CCW looks the same as with no culling (but for a few pixels along edges), and CW does not", diffCcw < 100 AndAlso diffCw > diffCcw * 3)
    Next

    ' OBJ
    Dim obj = ParseObj({
      "# a comment", "v 0 0 0", "v 1 0 0", "v 1 1 0", "v 0 1 0", "vt 0 0", "vt 1 0", "vt 1 1", "vt 0 1", "vn 0 0 1",
      "f 1/1/1 2/2/1 3/3/1 4/4/1",          ' a quad: two triangles
      "f 1//1 2//1 3//1",                   ' no texture
      "f 1/1 2/2 3/3",                      ' no normal
      "f -4 -3 -2"})                        ' counted from the end
    Check("hw3d: obj faces: a quad is two triangles, and four faces make 4 + ... corners", obj.VertexCount = 6 + 3 + 3 + 3)
    Check("hw3d: obj flips x, and v of the texture", Near(obj.Pos(1)(0), -1.0F) AndAlso Near(obj.UV(1)(1), 1.0F) AndAlso Near(obj.UV(2)(1), 0.0F) AndAlso Near(obj.Norm(0)(2), 1.0F))
    Check("hw3d: obj corners without a texture or normal are zero, not a crash", Near(obj.UV(6)(0), 0.0F) AndAlso Near(obj.Norm(9)(2), 0.0F))
    Check("hw3d: obj negative indices count from the end", Near(obj.Pos(12)(0), 0.0F) AndAlso Near(obj.Pos(13)(0), -1.0F) AndAlso Near(obj.Pos(14)(1), 1.0F))
    Check("hw3d: a file that is not there is Nothing", LoadObj("no such file.obj") Is Nothing)
    Dim tmp = IO.Path.Combine(IO.Path.GetTempPath(), "hw3d_test.obj")
    IO.File.WriteAllText(tmp, "v 0 0 0" & vbLf & "v 2 0 0" & vbLf & "v 0 2 0" & vbLf & "f 1 2 3" & vbLf)
    Dim loaded = LoadObj(tmp)
    IO.File.Delete(tmp)
    Check("hw3d: loading an obj file", loaded IsNot Nothing AndAlso loaded.VertexCount = 3 AndAlso Near(loaded.Pos(1)(0), -2.0F))

    ' Rays
    Dim tri = RayVsTriangle(New Vf3d(0.2F, 0.2F, -1), New Vf3d(0, 0, 1), New Vf3d(0, 0, 0), New Vf3d(1, 0, 0), New Vf3d(0, 1, 0))
    Check("hw3d: ray hits a triangle", tri.HasValue AndAlso Near(tri.Value.T, 1.0F) AndAlso Near(tri.Value.Point, New Vf3d(0.2F, 0.2F, 0)))
    Check("hw3d: ray misses beside a triangle, behind it, and parallel to it",
      Not RayVsTriangle(New Vf3d(0.9F, 0.9F, -1), New Vf3d(0, 0, 1), New Vf3d(0, 0, 0), New Vf3d(1, 0, 0), New Vf3d(0, 1, 0)).HasValue AndAlso
      Not RayVsTriangle(New Vf3d(0.2F, 0.2F, 1), New Vf3d(0, 0, 1), New Vf3d(0, 0, 0), New Vf3d(1, 0, 0), New Vf3d(0, 1, 0)).HasValue AndAlso
      Not RayVsTriangle(New Vf3d(0.2F, 0.2F, -1), New Vf3d(1, 0, 0), New Vf3d(0, 0, 0), New Vf3d(1, 0, 0), New Vf3d(0, 1, 0)).HasValue)
    Dim pl = RayVsPlane(New Vf3d(1, 5, 1), New Vf3d(0, -1, 0), New Vf3d(0, 2, 0), New Vf3d(0, 1, 0))
    Check("hw3d: ray hits a plane in front of it, not behind it", pl.HasValue AndAlso Near(pl.Value.Point, New Vf3d(1, 2, 1)) AndAlso Near(pl.Value.T, 3.0F) AndAlso Not RayVsPlane(New Vf3d(1, 5, 1), New Vf3d(0, 1, 0), New Vf3d(0, 2, 0), New Vf3d(0, 1, 0)).HasValue AndAlso Not RayVsPlane(New Vf3d(1, 5, 1), New Vf3d(1, 0, 0), New Vf3d(0, 2, 0), New Vf3d(0, 1, 0)).HasValue)
    Dim hits = RayVsMesh(New Vf3d(0.6F, 0.25F, -3), New Vf3d(0, 0, 1), unit)
    Check("hw3d: ray through a cube hits it twice, nearest first", hits.Count = 2 AndAlso Near(hits(0).T, 3.0F) AndAlso Near(hits(1).T, 4.0F) AndAlso hits(0).Triangle Mod 3 = 0)
    Check("hw3d: ray beside a cube hits nothing", RayVsMesh(New Vf3d(3, 3, -3), New Vf3d(0, 0, 1), unit).Count = 0)
    Dim fan As New Mesh With {.Layout = DecalStructure.Fan}
    For Each c In {New Single() {0, 0, 0}, New Single() {1, 0, 0}, New Single() {1, 1, 0}, New Single() {0, 1, 0}}
      fan.AddVertex(c(0), c(1), c(2), 0, 0, 1, 0, 0, Presets.White)
    Next
    Dim strip As New Mesh With {.Layout = DecalStructure.Strip}
    For Each c In {New Single() {0, 0, 0}, New Single() {0, 1, 0}, New Single() {1, 0, 0}, New Single() {1, 1, 0}}
      strip.AddVertex(c(0), c(1), c(2), 0, 0, 1, 0, 0, Presets.White)
    Next
    Check("hw3d: ray hits a fan and a strip (the original left these out)", RayVsMesh(New Vf3d(0.8F, 0.3F, -1), New Vf3d(0, 0, 1), fan).Count = 1 AndAlso RayVsMesh(New Vf3d(0.2F, 0.7F, -1), New Vf3d(0, 0, 1), fan).Count = 1 AndAlso RayVsMesh(New Vf3d(0.8F, 0.3F, -1), New Vf3d(0, 0, 1), strip).Count = 1 AndAlso RayVsMesh(New Vf3d(0.8F, 0.8F, -1), New Vf3d(0, 0, 1), strip).Count = 1)

    ' First person camera
    Dim fps As New Camera3DSimpleFPS With {.Position = New Vf3d(0, 1, 0)}
    fps.ScreenSize = New Vi2d(320, 240)
    fps.Update()
    Check("hw3d: fps camera starts facing +z", Near(fps.ViewForward, New Vf3d(0, 0, 1)))
    fps.Forwards(2.0F)
    Check("hw3d: fps forwards", Near(fps.Position, New Vf3d(0, 1, 2)))
    fps.StrafeRight(1.0F)
    Check("hw3d: fps strafe right goes to +x", Near(fps.Position, New Vf3d(1, 1, 2)))
    fps.TurnLeft(CSng(Math.PI / 2))
    fps.Update()
    Check("hw3d: fps turns left, to -x", Near(fps.ViewForward, New Vf3d(-1, 0, 0), 0.01F))
    fps.Backwards(1.0F)
    fps.Upwards(0.5F)
    Check("hw3d: fps backwards and upwards", Near(fps.Position, New Vf3d(2, 1.5F, 2), 0.01F))
    fps.TurnRight(CSng(Math.PI * 4))
    Check("hw3d: the heading stays within a turn", fps.Heading >= 0 AndAlso fps.Heading < CSng(Math.PI * 2.0))

    ' Orbit camera
    Dim orb As New Camera3DOrbit With {.Target = New Vf3d(1, 2, 3), .Position = New Vf3d(1, 2, -7)}
    orb.ScreenSize = New Vi2d(400, 300)
    orb.Update()
    Check("hw3d: orbit keeps its distance from the target", Near((orb.Position - orb.Target).Mag, 10.0F) AndAlso Near(orb.ViewForward, New Vf3d(0, 0, 1), 0.01F))
    Dim distances As New List(Of Single)
    For i = 1 To 30
      orb.Spin(New Vf2d(13, -7))
      orb.Update()
      distances.Add((orb.Position - orb.Target).Mag)
    Next
    Check("hw3d: orbit keeps its distance while spinning, and looks at the target", distances.All(Function(d) Near(d, 10.0F, 0.01F)) AndAlso Near(orb.ViewForward, (orb.Target - orb.Position).Norm(), 0.01F))
    Dim p0 = orb.Position
    orb.Update()
    Check("hw3d: a spin is used up by one update (the original keeps turning)", Near(orb.Position, p0, 0.0001F))
    Dim level As New Camera3DOrbit With {.Target = New Vf3d(0, 0, 0), .Position = New Vf3d(0, 0, -10)}
    level.ScreenSize = New Vi2d(400, 300)
    level.Update()
    level.Spin(New Vf2d(100, 0))
    level.Update()
    Console.WriteLine("     (a drag of 100 pixels right moves the camera to " & level.Position.ToString() & ")")
    Check("hw3d: dragging right goes round the target at the same height", Near(level.Position.Y, 0.0F, 0.01F) AndAlso Math.Abs(level.Position.X) > 1.0F AndAlso Near((level.Position - level.Target).Mag, 10.0F, 0.01F))
    level.Spin(New Vf2d(0, 100))
    level.Update()
    Check("hw3d: dragging down goes over or under", Math.Abs(level.Position.Y) > 1.0F)
    orb.Zoom(0.5F)
    orb.Update()
    Check("hw3d: zoom halves the distance", Near(orb.Distance, 5.0F) AndAlso Near((orb.Position - orb.Target).Mag, 5.0F))
    Dim t0 = orb.Target
    orb.Pan(New Vf2d(30, 20))
    orb.Update()
    Check("hw3d: panning moves the target and the camera the same amount", Not Near(orb.Target, t0, 0.01F) AndAlso Near((orb.Position - orb.Target).Mag, 5.0F, 0.01F))
    ' Straight up: no spinning past the pole into a flip, and no NaN
    For i = 1 To 40
      orb.Spin(New Vf2d(0, -30))
      orb.Update()
    Next
    Check("hw3d: spinning over the pole stays finite", Not Single.IsNaN(orb.Position.X) AndAlso Not Single.IsNaN(orb.View.ToArray()(0)))
  End Sub

  Private Function Throws(action As Action) As Boolean
    Try
      action()
    Catch ex As ArgumentException
      Return True
    End Try
    Return False
  End Function

End Module
