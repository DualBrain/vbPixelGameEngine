Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Gfx3D: the matrix and vector functions and the clipping of a triangle against a plane, against values worked out by hand.
' Vectors are rows multiplied by a matrix, so a matrix applied first is the left one in Mat_MultiplyMatrix(first, second).
Friend Module Gfx3DTests

  Private Function Near(a As Single, b As Single) As Boolean
    Return Math.Abs(a - b) < 0.0005F
  End Function

  Private Function At(v As Gfx3D.Vec3d, x As Single, y As Single, z As Single) As Boolean
    Return Near(v.X, x) AndAlso Near(v.Y, y) AndAlso Near(v.Z, z)
  End Function

  Private Function Apply(m As Gfx3D.Mat4x4, x As Single, y As Single, z As Single) As Gfx3D.Vec3d
    Dim v As New Gfx3D.Vec3d(x, y, z)
    Return Gfx3D.Math.Mat_MultiplyVector(m, v)
  End Function

  Private Function IsIdentity(m As Gfx3D.Mat4x4) As Boolean
    For r = 0 To 3
      For c = 0 To 3
        If Not Near(m.M(r, c), If(r = c, 1.0F, 0.0F)) Then Return False
      Next
    Next
    Return True
  End Function

  ' A triangle from three points and three texture coordinates, with a different color at each corner
  Private Function Tri(p As Single(), t As Single()) As Gfx3D.Triangle
    Dim values As New List(Of Single)
    For i = 0 To 2
      values.AddRange({p(i * 3), p(i * 3 + 1), p(i * 3 + 2), 1.0F})
    Next
    For i = 0 To 2
      values.AddRange({t(i * 2), t(i * 2 + 1), 1.0F})
    Next
    Dim result As New Gfx3D.Triangle(values.ToArray())
    result.Col(0) = New Pixel(255, 0, 0, 255)
    result.Col(1) = New Pixel(0, 255, 0, 255)
    result.Col(2) = New Pixel(0, 0, 255, 255)
    Return result
  End Function

  Public Sub Run()
    MatrixChecks()
    VectorChecks()
    ClipChecks()
  End Sub

  Private Sub MatrixChecks()
    Dim m = Gfx3D.Math.Mat_MakeIdentity()
    Check("gfx3d: the identity leaves a point alone", At(Apply(m, 3, -4, 5), 3, -4, 5))
    Check("gfx3d: translation moves a point", At(Apply(Gfx3D.Math.Mat_MakeTranslation(1, 2, 3), 5, 5, 5), 6, 7, 8))
    Check("gfx3d: translation keeps w at 1", Near(Apply(Gfx3D.Math.Mat_MakeTranslation(1, 2, 3), 0, 0, 0).W, 1.0F))
    Check("gfx3d: scale scales a point", At(Apply(Gfx3D.Math.Mat_MakeScale(2, 3, 4), 1, 1, 1), 2, 3, 4))
    Dim halfTurn = MathF.PI / 2
    Check("gfx3d: rotation about Z turns x toward y", At(Apply(Gfx3D.Math.Mat_MakeRotationZ(halfTurn), 1, 0, 0), 0, 1, 0))
    Check("gfx3d: rotation about X turns y toward z", At(Apply(Gfx3D.Math.Mat_MakeRotationX(halfTurn), 0, 1, 0), 0, 0, 1))
    Check("gfx3d: rotation about Y turns z toward -x", At(Apply(Gfx3D.Math.Mat_MakeRotationY(halfTurn), 0, 0, 1), -1, 0, 0))

    Dim scale = Gfx3D.Math.Mat_MakeScale(2, 2, 2)
    Dim move = Gfx3D.Math.Mat_MakeTranslation(1, 0, 0)
    Dim both = Gfx3D.Math.Mat_MultiplyMatrix(scale, move)
    Check("gfx3d: a matrix product applies the left matrix first", At(Apply(both, 1, 1, 1), 3, 2, 2))
    Dim other = Gfx3D.Math.Mat_MultiplyMatrix(move, scale)
    Check("gfx3d: ... and the other order is different", At(Apply(other, 1, 1, 1), 4, 2, 2))

    ' Inverses: a rotation and a move, then a scale as well
    Dim rotMove = Gfx3D.Math.Mat_MultiplyMatrix(Gfx3D.Math.Mat_MakeRotationY(0.7F), Gfx3D.Math.Mat_MakeTranslation(3, -2, 5))
    Dim quick = Gfx3D.Math.Mat_QuickInverse(rotMove)
    Check("gfx3d: QuickInverse undoes a rotation and a move", IsIdentity(Gfx3D.Math.Mat_MultiplyMatrix(rotMove, quick)))
    Dim full = Gfx3D.Math.Mat_MultiplyMatrix(rotMove, Gfx3D.Math.Mat_MakeScale(2, 0.5F, 3))
    Dim inverse = Gfx3D.Math.Mat_Inverse(full)
    Check("gfx3d: Inverse undoes a matrix with a scale as well", IsIdentity(Gfx3D.Math.Mat_MultiplyMatrix(full, inverse)) AndAlso IsIdentity(Gfx3D.Math.Mat_MultiplyMatrix(inverse, full)))
    Check("gfx3d: Inverse takes a transformed point back", At(Apply(inverse, Apply(full, 1, 2, 3).X, Apply(full, 1, 2, 3).Y, Apply(full, 1, 2, 3).Z), 1, 2, 3))

    ' Projection: 90 degrees, square, near 0.1, far 1000; a point 10 ahead lands at depth 0.99 after the divide by w
    Dim proj = Gfx3D.Math.Mat_MakeProjection(90, 1, 0.1F, 1000)
    Dim p = Apply(proj, 0, 0, 10)
    Check("gfx3d: projection puts the distance in w", Near(p.W, 10.0F))
    Check("gfx3d: projection depth, after dividing by w", Near(p.Z / p.W, 0.99F))
    Dim off = Apply(proj, 5, 0, 10)
    Check("gfx3d: a point at 45 degrees off axis reaches x/w = 0.5 at 90 degrees of view", Near(off.X / off.W, 0.5F))
    Dim wide = Apply(Gfx3D.Math.Mat_MakeProjection(90, 0.5F, 0.1F, 1000), 5, 0, 10)
    Check("gfx3d: the aspect ratio scales x", Near(wide.X / wide.W, 0.25F))

    ' PointAt: from the origin looking down z is the identity; from (1,2,3) it is a move there, and QuickInverse brings it back
    Dim atOrigin = Gfx3D.Math.Mat_PointAt(New Gfx3D.Vec3d(0, 0, 0), New Gfx3D.Vec3d(0, 0, 1), New Gfx3D.Vec3d(0, 1, 0))
    Check("gfx3d: PointAt along z from the origin is the identity", IsIdentity(atOrigin))
    Dim moved = Gfx3D.Math.Mat_PointAt(New Gfx3D.Vec3d(1, 2, 3), New Gfx3D.Vec3d(1, 2, 4), New Gfx3D.Vec3d(0, 1, 0))
    Check("gfx3d: PointAt from another place moves the origin there", At(Apply(moved, 0, 0, 0), 1, 2, 3))
    Check("gfx3d: the inverse of PointAt is a view that puts that place at the origin", At(Apply(Gfx3D.Math.Mat_QuickInverse(moved), 1, 2, 3), 0, 0, 0))
    Dim side = Gfx3D.Math.Mat_PointAt(New Gfx3D.Vec3d(0, 0, 0), New Gfx3D.Vec3d(1, 0, 0), New Gfx3D.Vec3d(0, 1, 0))
    Check("gfx3d: PointAt toward +x turns the z axis to +x", At(Apply(side, 0, 0, 1), 1, 0, 0) AndAlso At(Apply(side, 1, 0, 0), 0, 0, -1))
    Dim tilted = Gfx3D.Math.Mat_PointAt(New Gfx3D.Vec3d(0, 0, 0), New Gfx3D.Vec3d(0, 0, 1), New Gfx3D.Vec3d(0, 1, 1))
    Check("gfx3d: PointAt corrects an up vector that is not at right angles to the view", At(Apply(tilted, 0, 1, 0), 0, 1, 0))
  End Sub

  Private Sub VectorChecks()
    Dim a As New Gfx3D.Vec3d(1, 2, 3)
    Dim b As New Gfx3D.Vec3d(4, 5, 6)
    Check("gfx3d: Vec_Add", At(Gfx3D.Math.Vec_Add(a, b), 5, 7, 9))
    Check("gfx3d: Vec_Sub", At(Gfx3D.Math.Vec_Sub(b, a), 3, 3, 3))
    Check("gfx3d: Vec_Mul and Vec_Div", At(Gfx3D.Math.Vec_Mul(a, 2), 2, 4, 6) AndAlso At(Gfx3D.Math.Vec_Div(b, 2), 2, 2.5F, 3))
    Check("gfx3d: Vec_DotProduct", Near(Gfx3D.Math.Vec_DotProduct(a, b), 32.0F))
    Dim three4 As New Gfx3D.Vec3d(3, 4, 0)
    Check("gfx3d: Vec_Length", Near(Gfx3D.Math.Vec_Length(three4), 5.0F))
    Check("gfx3d: Vec_Normalise gives length 1 in the same direction", At(Gfx3D.Math.Vec_Normalise(three4), 0.6F, 0.8F, 0))
    Dim x As New Gfx3D.Vec3d(1, 0, 0)
    Dim y As New Gfx3D.Vec3d(0, 1, 0)
    Check("gfx3d: Vec_CrossProduct follows the right hand rule", At(Gfx3D.Math.Vec_CrossProduct(x, y), 0, 0, 1) AndAlso At(Gfx3D.Math.Vec_CrossProduct(y, x), 0, 0, -1))
    Check("gfx3d: a new vector has w = 1", Near(New Gfx3D.Vec3d(1, 2, 3).W, 1.0F) AndAlso Near(New Gfx3D.Vec3d().W, 1.0F))

    Dim t As Single
    Dim hit = Gfx3D.Math.Vec_IntersectPlane(New Gfx3D.Vec3d(0, 0, 5), New Gfx3D.Vec3d(0, 0, 1), New Gfx3D.Vec3d(0, 0, 0), New Gfx3D.Vec3d(0, 0, 10), t)
    Check("gfx3d: a line meets a plane halfway when the plane is halfway", At(hit, 0, 0, 5) AndAlso Near(t, 0.5F))
    Dim slanted = Gfx3D.Math.Vec_IntersectPlane(New Gfx3D.Vec3d(0, 0, 5), New Gfx3D.Vec3d(0, 0, 4), New Gfx3D.Vec3d(0, 0, 0), New Gfx3D.Vec3d(10, 0, 10), t)
    Check("gfx3d: ... along a slanted line, with a normal that is not of length 1", At(slanted, 5, 0, 5) AndAlso Near(t, 0.5F))
  End Sub

  Private Sub ClipChecks()
    ' The plane the renderer clips against: z = 0.1, facing +z; a point is inside when its z is above 0.1
    Dim planeP As New Gfx3D.Vec3d(0, 0, 0.1F)
    Dim planeN As New Gfx3D.Vec3d(0, 0, 1)
    Dim a As New Gfx3D.Triangle, b As New Gfx3D.Triangle

    ' One corner in front of the plane, two behind: a smaller triangle
    Dim one = Tri({0, 0, 1, 2, 0, -1, 0, 2, -1}, {0, 0, 1, 0, 0, 1})
    Dim n1 = Gfx3D.Math.Triangle_ClipAgainstPlane(planeP, planeN, one, a, b)
    Check("gfx3d clip: one corner in front gives one triangle", n1 = 1)
    Check("gfx3d clip: ... that keeps the corner in front", At(a.P(0), 0, 0, 1))
    Check("gfx3d clip: ... and meets the plane along the two edges", At(a.P(1), 0.9F, 0, 0.1F) AndAlso At(a.P(2), 0, 0.9F, 0.1F))
    Check("gfx3d clip: ... with texture coordinates interpolated to match", Near(a.T(0).X, 0) AndAlso Near(a.T(1).X, 0.45F) AndAlso Near(a.T(1).Y, 0) AndAlso Near(a.T(2).X, 0) AndAlso Near(a.T(2).Y, 0.45F))
    Check("gfx3d clip: ... and the colors of the original", a.Col(0).Equals(one.Col(0)) AndAlso a.Col(1).Equals(one.Col(1)) AndAlso a.Col(2).Equals(one.Col(2)))

    ' Two corners in front, one behind: a quad, as two triangles
    Dim two = Tri({0, 0, 1, 2, 0, 1, 0, 2, -1}, {0, 0, 1, 0, 0, 1})
    Dim n2 = Gfx3D.Math.Triangle_ClipAgainstPlane(planeP, planeN, two, a, b)
    Check("gfx3d clip: two corners in front give two triangles", n2 = 2)
    Check("gfx3d clip: ... the first has both corners in front and the new point on one edge", At(a.P(0), 0, 0, 1) AndAlso At(a.P(1), 2, 0, 1) AndAlso At(a.P(2), 0, 0.9F, 0.1F))
    Check("gfx3d clip: ... the second shares that point, the second corner and a new point on the other edge", At(b.P(0), 0, 0.9F, 0.1F) AndAlso At(b.P(1), 2, 0, 1) AndAlso At(b.P(2), 1.1F, 0.9F, 0.1F))
    Check("gfx3d clip: ... with interpolated texture coordinates", Near(a.T(2).Y, 0.45F) AndAlso Near(b.T(0).Y, 0.45F) AndAlso Near(b.T(2).X, 0.55F) AndAlso Near(b.T(2).Y, 0.45F))
    Check("gfx3d clip: ... and the colors of the original on both", b.Col(1).Equals(two.Col(1)) AndAlso a.Col(2).Equals(two.Col(2)))

    ' The corner behind may be any of the three
    Dim first = Tri({0, 2, -1, 2, 0, 1, 0, 0, 1}, {0, 1, 1, 0, 0, 0})
    Dim n3 = Gfx3D.Math.Triangle_ClipAgainstPlane(planeP, planeN, first, a, b)
    Check("gfx3d clip: the same cut when the corner behind comes first", n3 = 2 AndAlso At(a.P(0), 2, 0, 1) AndAlso At(a.P(1), 0, 0, 1) AndAlso At(a.P(2), 1.1F, 0.9F, 0.1F) AndAlso At(b.P(0), 1.1F, 0.9F, 0.1F) AndAlso At(b.P(1), 0, 0, 1) AndAlso At(b.P(2), 0, 0.9F, 0.1F))

    ' A corner exactly on the plane counts as in front; a plane normal that is not of length 1 gives the same cut
    Dim onPlane = Tri({0, 0, 0.1F, 2, 0, 1, 0, 2, 1}, {0, 0, 1, 0, 0, 1})
    Check("gfx3d clip: a corner exactly on the plane is kept (the triangle is whole)", Gfx3D.Math.Triangle_ClipAgainstPlane(planeP, planeN, onPlane, a, b) = 1 AndAlso At(a.P(0), 0, 0, 0.1F))
    Dim scaledNormal = Gfx3D.Math.Triangle_ClipAgainstPlane(planeP, New Gfx3D.Vec3d(0, 0, 7), one, a, b)
    Check("gfx3d clip: a plane normal of any length gives the same cut", scaledNormal = 1 AndAlso At(a.P(1), 0.9F, 0, 0.1F))

    ' Whole triangles
    Dim front = Tri({0, 0, 1, 2, 0, 2, 0, 2, 3}, {0, 0, 1, 0, 0, 1})
    Dim n4 = Gfx3D.Math.Triangle_ClipAgainstPlane(planeP, planeN, front, a, b)
    Check("gfx3d clip: a triangle wholly in front is returned whole, with its colors", n4 = 1 AndAlso At(a.P(2), 0, 2, 3) AndAlso a.Col(2).Equals(front.Col(2)) AndAlso Near(a.T(1).X, 1.0F))
    a.P(0).X = 99
    Check("gfx3d clip: ... as a copy, so changing the output does not change the input", Near(front.P(0).X, 0))
    Dim behind = Tri({0, 0, -1, 2, 0, -2, 0, 2, -3}, {0, 0, 1, 0, 0, 1})
    Check("gfx3d clip: a triangle wholly behind is dropped", Gfx3D.Math.Triangle_ClipAgainstPlane(planeP, planeN, behind, a, b) = 0)
    Dim unchanged = Near(one.P(1).X, 2) AndAlso Near(one.P(2).Y, 2)
    Gfx3D.Math.Triangle_ClipAgainstPlane(planeP, planeN, one, a, b)
    Check("gfx3d clip: clipping leaves the input triangle as it was", unchanged AndAlso Near(one.P(1).X, 2) AndAlso Near(one.P(2).Y, 2) AndAlso Near(one.P(1).Z, -1))
  End Sub

End Module
