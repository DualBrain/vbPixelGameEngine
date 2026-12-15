Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Geometry2D: every function on every pair of shapes it has, worked out by hand. None of it needs a running engine.
Friend Module GeometryTests

  Private Function V(x As Single, y As Single) As Vf2d
    Return New Vf2d(x, y)
  End Function

  Private Function Close(a As Vf2d, x As Single, y As Single) As Boolean
    Return Math.Abs(a.x - x) < 0.01F AndAlso Math.Abs(a.y - y) < 0.01F
  End Function

  ' The points found are these, in any order (the numbers are x, y, x, y ...)
  Private Function Same(found As List(Of Vf2d), ParamArray expected As Single()) As Boolean
    If found.Count <> expected.Length \ 2 Then Return False
    Dim used(found.Count - 1) As Boolean
    For i = 0 To expected.Length - 1 Step 2
      Dim ok = False
      For j = 0 To found.Count - 1
        If Not used(j) AndAlso Close(found(j), expected(i), expected(i + 1)) Then
          used(j) = True
          ok = True
          Exit For
        End If
      Next
      If Not ok Then Return False
    Next
    Return True
  End Function

  Private Function Segment(x1 As Single, y1 As Single, x2 As Single, y2 As Single) As Geometry2D.Line
    Return New Geometry2D.Line(V(x1, y1), V(x2, y2))
  End Function

  Private Function Box(x As Single, y As Single, w As Single, h As Single) As Geometry2D.Rect
    Return New Geometry2D.Rect(V(x, y), V(w, h))
  End Function

  Private Function Disc(x As Single, y As Single, r As Single) As Geometry2D.Circle
    Return New Geometry2D.Circle(V(x, y), r)
  End Function

  Private Function Tri(ax As Single, ay As Single, bx As Single, by As Single, cx As Single, cy As Single) As Geometry2D.Triangle
    Return New Geometry2D.Triangle(V(ax, ay), V(bx, by), V(cx, cy))
  End Function

  Private Function Beam(x As Single, y As Single, dx As Single, dy As Single) As Geometry2D.Ray
    Return New Geometry2D.Ray(V(x, y), V(dx, dy))
  End Function

  Public Sub Run()
    ShapeChecks()
    ClosestChecks()
    PointChecks()
    LineChecks()
    RectChecks()
    CircleChecks()
    TriangleChecks()
    RayChecks()
    CollisionChecks()
    ProjectChecks()
    EnvelopeChecks()
  End Sub

  Private Sub ShapeChecks()
    Dim l = Segment(0, 0, 3, 4)
    Check("geometry: line length", Math.Abs(l.Length() - 5.0F) < 0.001F AndAlso Math.Abs(l.Length2() - 25.0F) < 0.001F AndAlso Close(l.Vector(), 3, 4))
    Check("geometry: line points", Close(l.RPoint(2.5F), 1.5F, 2.0F) AndAlso Close(l.UPoint(0.5F), 1.5F, 2.0F))
    Check("geometry: line side", l.Side(V(0, 5)) = 1 AndAlso l.Side(V(5, 0)) = -1 AndAlso l.Side(V(6, 8)) = 0)
    Dim slope = Segment(0, 1, 2, 5).Coefficients()
    Check("geometry: line coefficients", Math.Abs(slope.x - 2.0) < 0.001 AndAlso Math.Abs(slope.y - 1.0) < 0.001)
    Check("geometry: a vertical line has infinite coefficients", Double.IsInfinity(Segment(3, 0, 3, 9).Coefficients().x))

    Dim r = Box(2, 3, 10, 20)
    Check("geometry: rect", Close(r.Middle(), 7, 13) AndAlso r.Area() = 200 AndAlso r.Perimeter() = 60 AndAlso r.SideCount() = 4)
    Check("geometry: rect sides", Close(r.Top().Start, 2, 3) AndAlso Close(r.Top().Finish, 12, 3) AndAlso Close(r.Bottom().Start, 2, 23) AndAlso Close(r.Bottom().Finish, 12, 23) AndAlso
                                  Close(r.Left().Finish, 2, 23) AndAlso Close(r.Right().Start, 12, 3) AndAlso Close(r.Right().Finish, 12, 23))
    Check("geometry: rect side by index goes clockwise and wraps", Close(r.Side(0).Finish, 12, 3) AndAlso Close(r.Side(1).Finish, 12, 23) AndAlso Close(r.Side(2).Finish, 12, 23) AndAlso Close(r.Side(3).Finish, 2, 23) AndAlso Close(r.Side(4).Finish, 12, 3))

    Dim c = Disc(0, 0, 2)
    Check("geometry: circle", Math.Abs(c.Area() - 4.0F * CSng(Math.PI)) < 0.001F AndAlso Math.Abs(c.Perimeter() - 4.0F * CSng(Math.PI)) < 0.001F AndAlso c.Circumference() = c.Perimeter())

    Dim t = Tri(0, 0, 10, 0, 0, 10)
    Check("geometry: triangle", Math.Abs(t.Area() - 50.0F) < 0.001F AndAlso Math.Abs(t.Perimeter() - (20.0F + 14.1421F)) < 0.01F AndAlso t.SideCount() = 3)
    Check("geometry: triangle sides and corners wrap", Close(t.Side(2).Start, 0, 10) AndAlso Close(t.Side(2).Finish, 0, 0) AndAlso Close(t(3), 0, 0) AndAlso Close(t(-1), 0, 10))
  End Sub

  Private Sub ClosestChecks()
    Dim l = Segment(0, 0, 10, 0)
    Check("geometry: closest on a line", Close(Geometry2D.Closest(l, V(5, 3)), 5, 0) AndAlso Close(Geometry2D.Closest(l, V(-4, 2)), 0, 0) AndAlso Close(Geometry2D.Closest(l, V(14, -2)), 10, 0))
    Check("geometry: closest on a circle", Close(Geometry2D.Closest(Disc(5, 5, 3), V(11, 5)), 8, 5))
    Dim r = Box(0, 0, 10, 10)
    Check("geometry: closest on a rect", Close(Geometry2D.Closest(r, V(12, 5)), 10, 5) AndAlso Close(Geometry2D.Closest(r, V(2, 5)), 0, 5))
    Dim t = Tri(0, 0, 10, 0, 0, 10)
    Check("geometry: closest on a triangle", Close(Geometry2D.Closest(t, V(10, 10)), 5, 5) AndAlso Close(Geometry2D.Closest(t, V(3, -2)), 3, 0))
    Dim q = Beam(0, 0, 1, 0)
    Check("geometry: closest on a ray stops at its origin", Close(Geometry2D.Closest(q, V(5, 3)), 5, 0) AndAlso Close(Geometry2D.Closest(q, V(-4, 3)), 0, 0))
    Check("geometry: closest on a point is the point", Close(Geometry2D.Closest(V(1, 2), V(9, 9)), 1, 2) AndAlso Close(Geometry2D.Closest(V(1, 2), r), 1, 2) AndAlso Close(Geometry2D.Closest(V(1, 2), t), 1, 2))
    Check("geometry: closest on a circle to a line", Close(Geometry2D.Closest(Disc(5, 5, 3), l), 5, 2))
    Check("geometry: closest on a line to a circle", Close(Geometry2D.Closest(l, Disc(5, 5, 3)), 5, 0))
    Check("geometry: closest on a circle to a circle", Close(Geometry2D.Closest(Disc(0, 0, 2), Disc(10, 0, 1)), 2, 0))
    ' A rectangle to a circle (olcPixelGameEngine 3): the nearest point of the whole rectangle to the circle's center
    Check("geometry: closest on a rect to a circle beside it is on the edge", Close(Geometry2D.Closest(r, Disc(15, 5, 2)), 10, 5))
    Check("geometry: closest on a rect to a circle past a corner is the corner", Close(Geometry2D.Closest(r, Disc(14, -3, 1)), 10, 0) AndAlso Close(Geometry2D.Closest(r, Disc(-2, 12, 1)), 0, 10))
    Check("geometry: closest on a rect to a circle with its center inside is the center", Close(Geometry2D.Closest(r, Disc(3, 7, 5)), 3, 7))
  End Sub

  Private Sub PointChecks()
    Check("geometry: point contains point", Geometry2D.Contains(V(1, 1), V(1, 1.0001F)) AndAlso Not Geometry2D.Contains(V(1, 1), V(1, 2)))
    Dim l = Segment(0, 0, 10, 0)
    Check("geometry: line contains point", Geometry2D.Contains(l, V(5, 0)) AndAlso Not Geometry2D.Contains(l, V(5, 1)) AndAlso Not Geometry2D.Contains(l, V(11, 0)))
    Dim r = Box(0, 0, 10, 10)
    Check("geometry: rect contains point", Geometry2D.Contains(r, V(10, 10)) AndAlso Geometry2D.Contains(r, V(5, 5)) AndAlso Not Geometry2D.Contains(r, V(10.1F, 5)))
    Dim c = Disc(5, 5, 3)
    Check("geometry: circle contains point", Geometry2D.Contains(c, V(8, 5)) AndAlso Not Geometry2D.Contains(c, V(8.1F, 5)))
    Dim t = Tri(0, 0, 10, 0, 0, 10)
    Check("geometry: triangle contains point", Geometry2D.Contains(t, V(2, 2)) AndAlso Geometry2D.Contains(t, V(5, 5)) AndAlso Not Geometry2D.Contains(t, V(6, 6)) AndAlso Not Geometry2D.Contains(t, V(-1, 1)))
    Dim t2 = Tri(0, 0, 0, 10, 10, 0)
    Check("geometry: triangle contains point, either winding", Geometry2D.Contains(t2, V(2, 2)) AndAlso Not Geometry2D.Contains(t2, V(6, 6)))
    Dim q = Beam(0, 0, 1, 0)
    Check("geometry: ray contains point", Geometry2D.Contains(q, V(5, 0)) AndAlso Not Geometry2D.Contains(q, V(-1, 0)) AndAlso Not Geometry2D.Contains(q, V(5, 1)))

    Check("geometry: overlaps a point", Geometry2D.Overlaps(V(1, 1), V(1, 1)) AndAlso Geometry2D.Overlaps(l, V(5, 0)) AndAlso Geometry2D.Overlaps(r, V(5, 5)) AndAlso Geometry2D.Overlaps(c, V(5, 5)) AndAlso Geometry2D.Overlaps(t, V(2, 2)) AndAlso
                                    Not Geometry2D.Overlaps(r, V(50, 5)) AndAlso Not Geometry2D.Overlaps(c, V(50, 5)) AndAlso Not Geometry2D.Overlaps(t, V(6, 6)) AndAlso Not Geometry2D.Overlaps(l, V(5, 5)))
    Check("geometry: a point overlaps a shape", Geometry2D.Overlaps(V(5, 0), l) AndAlso Geometry2D.Overlaps(V(5, 5), r) AndAlso Geometry2D.Overlaps(V(5, 5), c) AndAlso Geometry2D.Overlaps(V(2, 2), t) AndAlso Not Geometry2D.Overlaps(V(50, 5), r))
    Check("geometry: a point contains nothing", Not Geometry2D.Contains(V(1, 1), l) AndAlso Not Geometry2D.Contains(V(1, 1), r) AndAlso Not Geometry2D.Contains(V(1, 1), c) AndAlso Not Geometry2D.Contains(V(1, 1), t))

    Check("geometry: intersects a point", Same(Geometry2D.Intersects(V(1, 1), V(1, 1)), 1, 1) AndAlso Same(Geometry2D.Intersects(V(1, 1), V(2, 2))) AndAlso Same(Geometry2D.Intersects(l, V(5, 0)), 5, 0))
    Check("geometry: a rect, circle or triangle outline meets a point on it", Same(Geometry2D.Intersects(r, V(5, 0)), 5, 0) AndAlso Same(Geometry2D.Intersects(r, V(5, 5))) AndAlso
                                    Same(Geometry2D.Intersects(c, V(8, 5)), 8, 5) AndAlso Same(Geometry2D.Intersects(c, V(5, 5))) AndAlso
                                    Same(Geometry2D.Intersects(t, V(5, 5)), 5, 5) AndAlso Same(Geometry2D.Intersects(t, V(2, 2))))
    Check("geometry: a point intersects a shape", Same(Geometry2D.Intersects(V(5, 0), l), 5, 0) AndAlso Same(Geometry2D.Intersects(V(5, 0), r), 5, 0) AndAlso Same(Geometry2D.Intersects(V(8, 5), c), 8, 5) AndAlso Same(Geometry2D.Intersects(V(5, 5), t), 5, 5))
  End Sub

  Private Sub LineChecks()
    Check("geometry: line contains line", Geometry2D.Contains(Segment(0, 0, 10, 0), Segment(2, 0, 6, 0)) AndAlso Not Geometry2D.Contains(Segment(0, 0, 10, 0), Segment(2, 0, 12, 0)))
    Check("geometry: rect contains line", Geometry2D.Contains(Box(0, 0, 10, 10), Segment(1, 1, 9, 9)) AndAlso Not Geometry2D.Contains(Box(0, 0, 10, 10), Segment(1, 1, 11, 1)))
    Check("geometry: circle contains line", Geometry2D.Contains(Disc(5, 5, 3), Segment(4, 4, 6, 6)) AndAlso Not Geometry2D.Contains(Disc(5, 5, 3), Segment(4, 4, 9, 9)))
    Check("geometry: triangle contains line", Geometry2D.Contains(Tri(0, 0, 10, 0, 0, 10), Segment(1, 1, 2, 2)) AndAlso Not Geometry2D.Contains(Tri(0, 0, 10, 0, 0, 10), Segment(1, 1, 20, 20)))

    Check("geometry: line overlaps line", Geometry2D.Overlaps(Segment(0, 0, 10, 10), Segment(0, 10, 10, 0)) AndAlso Not Geometry2D.Overlaps(Segment(0, 0, 10, 0), Segment(0, 1, 10, 1)) AndAlso Not Geometry2D.Overlaps(Segment(0, 0, 1, 1), Segment(5, 0, 5, 10)))
    Check("geometry: rect overlaps line", Geometry2D.Overlaps(Box(0, 0, 10, 10), Segment(2, 2, 3, 3)) AndAlso Geometry2D.Overlaps(Box(0, 0, 10, 10), Segment(-5, 5, 15, 5)) AndAlso Not Geometry2D.Overlaps(Box(0, 0, 10, 10), Segment(20, 0, 30, 0)))
    Check("geometry: circle overlaps line", Geometry2D.Overlaps(Disc(5, 5, 3), Segment(5, 0, 5, 10)) AndAlso Geometry2D.Overlaps(Disc(5, 5, 3), Segment(0, 8, 10, 8)) AndAlso Not Geometry2D.Overlaps(Disc(5, 5, 3), Segment(0, 20, 10, 20)))
    Check("geometry: triangle overlaps line", Geometry2D.Overlaps(Tri(0, 0, 10, 0, 0, 10), Segment(1, 1, 2, 1)) AndAlso Geometry2D.Overlaps(Tri(0, 0, 10, 0, 0, 10), Segment(-1, 5, 11, 5)) AndAlso Not Geometry2D.Overlaps(Tri(0, 0, 10, 0, 0, 10), Segment(20, 20, 30, 30)))
    Check("geometry: a shape overlaps a line either way round", Geometry2D.Overlaps(Segment(-5, 5, 15, 5), Box(0, 0, 10, 10)) AndAlso Geometry2D.Overlaps(Segment(5, 0, 5, 10), Disc(5, 5, 3)) AndAlso Geometry2D.Overlaps(Segment(1, 1, 2, 1), Tri(0, 0, 10, 0, 0, 10)))

    Check("geometry: line intersects line", Same(Geometry2D.Intersects(Segment(0, 0, 10, 10), Segment(0, 10, 10, 0)), 5, 5) AndAlso Same(Geometry2D.Intersects(Segment(0, 0, 10, 0), Segment(0, 1, 10, 1))))
    Check("geometry: line intersects line, endless", Same(Geometry2D.Intersects(Segment(0, 0, 1, 1), Segment(0, 10, 10, 0)))  AndAlso Same(Geometry2D.Intersects(Segment(0, 0, 1, 1), Segment(0, 10, 10, 0), True), 5, 5))
    Check("geometry: rect intersects line", Same(Geometry2D.Intersects(Box(0, 0, 10, 10), Segment(-5, 5, 15, 5)), 0, 5, 10, 5) AndAlso Same(Geometry2D.Intersects(Box(0, 0, 10, 10), Segment(2, 2, 3, 3))))
    Check("geometry: circle intersects line", Same(Geometry2D.Intersects(Disc(5, 5, 3), Segment(5, -5, 5, 15)), 5, 2, 5, 8) AndAlso Same(Geometry2D.Intersects(Disc(5, 5, 3), Segment(-5, 8, 15, 8)), 5, 8) AndAlso Same(Geometry2D.Intersects(Disc(5, 5, 3), Segment(0, 20, 10, 20))))
    Check("geometry: circle intersects a line that stops inside it", Same(Geometry2D.Intersects(Disc(5, 5, 3), Segment(5, 5, 5, 20)), 5, 8))
    Check("geometry: triangle intersects line", Same(Geometry2D.Intersects(Tri(0, 0, 10, 0, 0, 10), Segment(-5, 5, 15, 5)), 0, 5, 5, 5) AndAlso Same(Geometry2D.Intersects(Tri(0, 0, 10, 0, 0, 10), Segment(20, 20, 30, 30))))
    Check("geometry: a line intersects a shape either way round", Same(Geometry2D.Intersects(Segment(-5, 5, 15, 5), Box(0, 0, 10, 10)), 0, 5, 10, 5) AndAlso Same(Geometry2D.Intersects(Segment(5, -5, 5, 15), Disc(5, 5, 3)), 5, 2, 5, 8) AndAlso Same(Geometry2D.Intersects(Segment(-5, 5, 15, 5), Tri(0, 0, 10, 0, 0, 10)), 0, 5, 5, 5))
    Check("geometry: a line contains no shape", Not Geometry2D.Contains(Segment(0, 0, 10, 0), Box(0, 0, 1, 1)) AndAlso Not Geometry2D.Contains(Segment(0, 0, 10, 0), Disc(1, 1, 1)) AndAlso Not Geometry2D.Contains(Segment(0, 0, 10, 0), Tri(0, 0, 1, 0, 0, 1)))
  End Sub

  Private Sub RectChecks()
    Check("geometry: rect contains rect", Geometry2D.Contains(Box(0, 0, 10, 10), Box(2, 2, 3, 3)) AndAlso Not Geometry2D.Contains(Box(0, 0, 10, 10), Box(5, 5, 10, 10)))
    Check("geometry: circle contains rect", Geometry2D.Contains(Disc(5, 5, 3), Box(4, 4, 2, 2)) AndAlso Not Geometry2D.Contains(Disc(5, 5, 3), Box(0, 0, 10, 10)))
    Check("geometry: triangle contains rect", Geometry2D.Contains(Tri(0, 0, 10, 0, 0, 10), Box(1, 1, 2, 2)) AndAlso Not Geometry2D.Contains(Tri(0, 0, 10, 0, 0, 10), Box(5, 5, 5, 5)))
    Check("geometry: rect overlaps rect", Geometry2D.Overlaps(Box(0, 0, 10, 10), Box(5, 5, 10, 10)) AndAlso Geometry2D.Overlaps(Box(0, 0, 10, 10), Box(10, 0, 5, 5)) AndAlso Not Geometry2D.Overlaps(Box(0, 0, 10, 10), Box(20, 20, 5, 5)))
    Check("geometry: circle overlaps rect", Geometry2D.Overlaps(Disc(5, 5, 3), Box(7, 0, 10, 10)) AndAlso Not Geometry2D.Overlaps(Disc(5, 5, 3), Box(20, 20, 5, 5)) AndAlso Not Geometry2D.Overlaps(Disc(5, 5, 3), Box(8, 0, 4, 10)))
    Check("geometry: triangle overlaps rect", Geometry2D.Overlaps(Tri(0, 0, 10, 0, 0, 10), Box(1, 1, 2, 2)) AndAlso Geometry2D.Overlaps(Tri(0, 0, 10, 0, 0, 10), Box(-5, -5, 20, 20)) AndAlso Not Geometry2D.Overlaps(Tri(0, 0, 10, 0, 0, 10), Box(20, 20, 1, 1)))
    Check("geometry: a shape overlaps a rect either way round", Geometry2D.Overlaps(Box(5, 5, 10, 10), Box(0, 0, 10, 10)) AndAlso Geometry2D.Overlaps(Box(7, 0, 10, 10), Disc(5, 5, 3)) AndAlso Geometry2D.Overlaps(Box(1, 1, 2, 2), Tri(0, 0, 10, 0, 0, 10)))
    Check("geometry: rect intersects rect", Same(Geometry2D.Intersects(Box(0, 0, 10, 10), Box(5, 5, 10, 10)), 10, 5, 5, 10) AndAlso Same(Geometry2D.Intersects(Box(0, 0, 10, 10), Box(20, 20, 5, 5))))
    Check("geometry: circle intersects rect", Same(Geometry2D.Intersects(Disc(5, 5, 3), Box(7, 0, 10, 10)), 7, 2.7639F, 7, 7.2361F) AndAlso Same(Geometry2D.Intersects(Disc(5, 5, 3), Box(0, 0, 10, 10))))
    Check("geometry: triangle intersects rect", Same(Geometry2D.Intersects(Tri(0, 0, 10, 0, 0, 10), Box(6, 1, 10, 2)), 9, 1, 7, 3))
    Check("geometry: a rect intersects a shape either way round", Same(Geometry2D.Intersects(Box(7, 0, 10, 10), Disc(5, 5, 3)), 7, 2.7639F, 7, 7.2361F) AndAlso Same(Geometry2D.Intersects(Box(6, 1, 10, 2), Tri(0, 0, 10, 0, 0, 10)), 9, 1, 7, 3))
  End Sub

  Private Sub CircleChecks()
    Check("geometry: rect contains circle", Geometry2D.Contains(Box(0, 0, 10, 10), Disc(5, 5, 3)) AndAlso Not Geometry2D.Contains(Box(0, 0, 10, 10), Disc(8, 5, 3)))
    Check("geometry: circle contains circle", Geometry2D.Contains(Disc(5, 5, 3), Disc(5, 5, 1)) AndAlso Not Geometry2D.Contains(Disc(5, 5, 3), Disc(7, 5, 3)))
    Check("geometry: triangle contains circle", Geometry2D.Contains(Tri(0, 0, 10, 0, 0, 10), Disc(2, 2, 1)) AndAlso Not Geometry2D.Contains(Tri(0, 0, 10, 0, 0, 10), Disc(1, 1, 2)))
    Check("geometry: circle overlaps circle", Geometry2D.Overlaps(Disc(0, 0, 2), Disc(3, 0, 1)) AndAlso Not Geometry2D.Overlaps(Disc(0, 0, 2), Disc(4, 0, 1)))
    Check("geometry: triangle overlaps circle", Geometry2D.Overlaps(Tri(0, 0, 10, 0, 0, 10), Disc(12, 0, 3)) AndAlso Geometry2D.Overlaps(Tri(0, 0, 10, 0, 0, 10), Disc(2, 2, 0.5F)) AndAlso Not Geometry2D.Overlaps(Tri(0, 0, 10, 0, 0, 10), Disc(20, 20, 1)))
    Check("geometry: a shape overlaps a circle either way round", Geometry2D.Overlaps(Segment(5, 0, 5, 10), Disc(5, 5, 3)) AndAlso Geometry2D.Overlaps(Box(7, 0, 10, 10), Disc(5, 5, 3)) AndAlso Geometry2D.Overlaps(Tri(0, 0, 10, 0, 0, 10), Disc(12, 0, 3)) AndAlso Geometry2D.Overlaps(V(5, 5), Disc(5, 5, 3)))
    Check("geometry: circle intersects circle at two points", Same(Geometry2D.Intersects(Disc(0, 0, 5), Disc(8, 0, 5)), 4, 3, 4, -3))
    Check("geometry: circles that touch from outside meet at one point", Same(Geometry2D.Intersects(Disc(0, 0, 1), Disc(2, 0, 1)), 1, 0))
    Check("geometry: circles that do not cross meet nowhere", Same(Geometry2D.Intersects(Disc(0, 0, 1), Disc(5, 0, 1))) AndAlso Same(Geometry2D.Intersects(Disc(0, 0, 5), Disc(1, 0, 1))) AndAlso Same(Geometry2D.Intersects(Disc(0, 0, 5), Disc(0, 0, 5))) AndAlso Same(Geometry2D.Intersects(Disc(0, 0, 5), Disc(3, 0, 2))))
    Check("geometry: triangle intersects circle", Same(Geometry2D.Intersects(Tri(0, 0, 10, 0, 0, 10), Disc(0, 0, 5)), 5, 0, 0, 5))
    Check("geometry: a shape intersects a circle either way round", Same(Geometry2D.Intersects(Tri(0, 0, 10, 0, 0, 10), Disc(0, 0, 5)), 5, 0, 0, 5) AndAlso Same(Geometry2D.Intersects(Disc(0, 0, 5), Tri(0, 0, 10, 0, 0, 10)), 5, 0, 0, 5) AndAlso Same(Geometry2D.Intersects(Segment(5, -5, 5, 15), Disc(5, 5, 3)), 5, 2, 5, 8))
  End Sub

  Private Sub TriangleChecks()
    Dim t = Tri(0, 0, 10, 0, 0, 10)
    Check("geometry: rect contains triangle", Geometry2D.Contains(Box(-1, -1, 12, 12), t) AndAlso Not Geometry2D.Contains(Box(0, 0, 5, 5), t))
    Check("geometry: circle contains triangle", Geometry2D.Contains(Disc(3, 3, 10), t) AndAlso Not Geometry2D.Contains(Disc(3, 3, 2), t))
    Check("geometry: triangle contains triangle", Geometry2D.Contains(Tri(0, 0, 20, 0, 0, 20), t) AndAlso Not Geometry2D.Contains(t, Tri(0, 0, 20, 0, 0, 20)))
    Check("geometry: triangle overlaps triangle", Geometry2D.Overlaps(t, Tri(5, 5, 15, 5, 5, 15)) AndAlso Geometry2D.Overlaps(Tri(0, 0, 20, 0, 0, 20), t) AndAlso Not Geometry2D.Overlaps(t, Tri(30, 30, 40, 30, 30, 40)))
    Check("geometry: triangle intersects triangle", Same(Geometry2D.Intersects(t, Tri(5, -5, 5, 15, 15, 5)), 5, 0, 5, 5, 10, 0) AndAlso Same(Geometry2D.Intersects(t, Tri(30, 30, 40, 30, 30, 40))))
    Check("geometry: a triangle contains no bigger shape and is no shape's container", Not Geometry2D.Contains(t, Box(5, 5, 5, 5)) AndAlso Not Geometry2D.Contains(Segment(0, 0, 10, 0), t))
  End Sub

  Private Sub RayChecks()
    Check("geometry: ray intersects ray", Same(Geometry2D.Intersects(Beam(0, 0, 1, 0), Beam(5, -5, 0, 1)), 5, 0) AndAlso Same(Geometry2D.Intersects(Beam(0, 0, 1, 0), Beam(-5, -5, 0, 1))) AndAlso Same(Geometry2D.Intersects(Beam(0, 0, 1, 0), Beam(0, 1, 1, 0))))
    Check("geometry: rays along one another meet at the first one's origin", Same(Geometry2D.Intersects(Beam(0, 0, 1, 0), Beam(4, 0, 1, 0)), 0, 0))
    Check("geometry: ray intersects point", Same(Geometry2D.Intersects(Beam(0, 0, 1, 0), V(5, 0)), 5, 0) AndAlso Same(Geometry2D.Intersects(Beam(0, 0, 1, 0), V(-5, 0))) AndAlso Same(Geometry2D.Intersects(Beam(0, 0, 1, 0), V(5, 1))))
    Check("geometry: ray intersects line", Same(Geometry2D.Intersects(Beam(0, 5, 1, 0), Segment(8, 0, 8, 10)), 8, 5) AndAlso Same(Geometry2D.Intersects(Beam(0, 5, 1, 0), Segment(-3, 0, -3, 10))) AndAlso Same(Geometry2D.Intersects(Beam(0, 5, 1, 0), Segment(8, 6, 8, 10))))
    Check("geometry: ray intersects circle", Same(Geometry2D.Intersects(Beam(-10, 5, 1, 0), Disc(5, 5, 3)), 2, 5, 8, 5) AndAlso Same(Geometry2D.Intersects(Beam(5, 5, 1, 0), Disc(5, 5, 3)), 8, 5) AndAlso Same(Geometry2D.Intersects(Beam(-10, 20, 1, 0), Disc(5, 5, 3))) AndAlso Same(Geometry2D.Intersects(Beam(20, 5, 1, 0), Disc(5, 5, 3))))
    Check("geometry: ray intersects circle, nearer point first", Close(Geometry2D.Intersects(Beam(-10, 5, 1, 0), Disc(5, 5, 3))(0), 2, 5) AndAlso Close(Geometry2D.Intersects(Beam(20, 5, -1, 0), Disc(5, 5, 3))(0), 8, 5))
    Check("geometry: ray intersects rect", Same(Geometry2D.Intersects(Beam(-5, 5, 1, 0), Box(0, 0, 10, 10)), 0, 5, 10, 5) AndAlso Same(Geometry2D.Intersects(Beam(-5, 50, 1, 0), Box(0, 0, 10, 10))))
    Check("geometry: ray intersects triangle", Same(Geometry2D.Intersects(Beam(-5, 2, 1, 0), Tri(0, 0, 10, 0, 0, 10)), 0, 2, 8, 2))
  End Sub

  Private Sub CollisionChecks()
    Dim lineHit = Geometry2D.Collision(Beam(0, 5, 1, 0), Segment(8, 0, 8, 10))
    Check("geometry: collision with a line", lineHit.HasValue AndAlso Close(lineHit.Value.Point, 8, 5) AndAlso Close(lineHit.Value.Normal, -1, 0))
    Check("geometry: no collision with a line it misses", Not Geometry2D.Collision(Beam(0, 5, 1, 0), Segment(-3, 0, -3, 10)).HasValue)
    Dim rectHit = Geometry2D.Collision(Beam(-5, 5, 1, 0), Box(0, 0, 10, 10))
    Check("geometry: collision with a rect is the nearer side", rectHit.HasValue AndAlso Close(rectHit.Value.Point, 0, 5) AndAlso Math.Abs(rectHit.Value.Normal.x) > 0.99F)
    Dim circleHit = Geometry2D.Collision(Beam(-10, 5, 1, 0), Disc(5, 5, 3))
    Check("geometry: collision with a circle", circleHit.HasValue AndAlso Close(circleHit.Value.Point, 2, 5) AndAlso Close(circleHit.Value.Normal, -1, 0))
    Dim triangleHit = Geometry2D.Collision(Beam(-5, 2, 1, 0), Tri(0, 0, 10, 0, 0, 10))
    Check("geometry: collision with a triangle is the nearer side", triangleHit.HasValue AndAlso Close(triangleHit.Value.Point, 0, 2))
    Check("geometry: no collision with a rect, circle or triangle it misses", Not Geometry2D.Collision(Beam(-5, 50, 1, 0), Box(0, 0, 10, 10)).HasValue AndAlso Not Geometry2D.Collision(Beam(-5, 50, 1, 0), Disc(5, 5, 3)).HasValue AndAlso Not Geometry2D.Collision(Beam(-5, 50, 1, 0), Tri(0, 0, 10, 0, 0, 10)).HasValue)

    Dim d = CSng(Math.Sqrt(0.5))
    Dim bounce = Geometry2D.Reflect(Beam(0, 0, d, d), Segment(-10, 5, 10, 5))
    Check("geometry: reflect off a line", bounce.HasValue AndAlso Close(bounce.Value.Origin, 5, 5) AndAlso Close(bounce.Value.Direction, d, -d))
    Dim rebound = Geometry2D.Reflect(Beam(-5, 5, 1, 0), Box(0, 0, 10, 10))
    Check("geometry: reflect off a rect", rebound.HasValue AndAlso Close(rebound.Value.Origin, 0, 5) AndAlso Close(rebound.Value.Direction, -1, 0))
    Dim backCircle = Geometry2D.Reflect(Beam(-10, 5, 1, 0), Disc(5, 5, 3))
    Check("geometry: reflect off a circle", backCircle.HasValue AndAlso Close(backCircle.Value.Origin, 2, 5) AndAlso Close(backCircle.Value.Direction, -1, 0))
    Dim backTriangle = Geometry2D.Reflect(Beam(-5, 2, 1, 0), Tri(0, 0, 10, 0, 0, 10))
    Check("geometry: reflect off a triangle", backTriangle.HasValue AndAlso Close(backTriangle.Value.Origin, 0, 2) AndAlso Close(backTriangle.Value.Direction, -1, 0))
    Dim glance = Geometry2D.Reflect(Beam(-10, 5, d, d), Disc(5, 5, 3))
    Check("geometry: reflect keeps the length of the direction", Not glance.HasValue OrElse Math.Abs(glance.Value.Direction.Mag() - 1.0F) < 0.001F)
    Check("geometry: nothing to reflect off when it misses", Not Geometry2D.Reflect(Beam(0, 5, 1, 0), Segment(-3, 0, -3, 10)).HasValue AndAlso Not Geometry2D.Reflect(Beam(-5, 50, 1, 0), Box(0, 0, 10, 10)).HasValue)
  End Sub

  Private Sub ProjectChecks()
    Dim ball = Disc(0, 0, 1)
    Dim along = Beam(0, 0, 1, 0)
    Dim toPoint = Geometry2D.Project(ball, V(10, 0), along)
    Check("geometry: project a circle onto a point", toPoint.HasValue AndAlso Close(toPoint.Value, 9, 0))
    Dim toCircle = Geometry2D.Project(ball, Disc(10, 0, 2), along)
    Check("geometry: project a circle onto a circle", toCircle.HasValue AndAlso Close(toCircle.Value, 7, 0))
    Check("geometry: project away from it finds nothing", Not Geometry2D.Project(ball, V(10, 0), Beam(0, 0, -1, 0)).HasValue AndAlso Not Geometry2D.Project(ball, Disc(10, 0, 2), Beam(0, 0, -1, 0)).HasValue)
    Check("geometry: project past a miss finds nothing", Not Geometry2D.Project(ball, V(10, 5), along).HasValue)
    Dim toLine = Geometry2D.Project(ball, Segment(10, -5, 10, 5), along)
    Check("geometry: project a circle onto a line", toLine.HasValue AndAlso Close(toLine.Value, 9, 0))
    Dim toRect = Geometry2D.Project(ball, Box(10, -5, 10, 10), along)
    Check("geometry: project a circle onto a rect", toRect.HasValue AndAlso Close(toRect.Value, 9, 0))
    Dim toTriangle = Geometry2D.Project(ball, Tri(10, -5, 20, -5, 10, 5), along)
    Check("geometry: project a circle onto a triangle", toTriangle.HasValue AndAlso Close(toTriangle.Value, 9, 0))
    Check("geometry: project onto a line, rect or triangle that is not in the way", Not Geometry2D.Project(ball, Segment(10, 5, 10, 9), along).HasValue AndAlso Not Geometry2D.Project(ball, Box(10, 5, 10, 5), along).HasValue AndAlso Not Geometry2D.Project(ball, Tri(10, 5, 20, 5, 10, 9), along).HasValue)
  End Sub

  Private Sub EnvelopeChecks()
    Dim point = Geometry2D.EnvelopeC(V(3, 4))
    Check("geometry: circle around a point", Close(point.Pos, 3, 4) AndAlso point.Radius = 0)
    Dim line = Geometry2D.EnvelopeC(Segment(0, 0, 10, 0))
    Check("geometry: circle around a line", Close(line.Pos, 5, 0) AndAlso Math.Abs(line.Radius - 5.0F) < 0.001F)
    Dim rect = Geometry2D.EnvelopeC(Box(0, 0, 6, 8))
    Check("geometry: circle around a rect", Close(rect.Pos, 3, 4) AndAlso Math.Abs(rect.Radius - 5.0F) < 0.001F)
    Dim circle = Geometry2D.EnvelopeC(Disc(5, 5, 3))
    Check("geometry: circle around a circle is itself", Close(circle.Pos, 5, 5) AndAlso circle.Radius = 3)
    Dim triangle = Geometry2D.EnvelopeC(Tri(0, 0, 10, 0, 0, 10))
    Check("geometry: circle around a triangle", Close(triangle.Pos, 5, 5) AndAlso Math.Abs(triangle.Radius - 7.0711F) < 0.01F)
    Check("geometry: bounding circle is the same", Close(Geometry2D.BoundingCircle(Box(0, 0, 6, 8)).Pos, 3, 4) AndAlso Math.Abs(Geometry2D.BoundingCircle(Tri(0, 0, 10, 0, 0, 10)).Radius - 7.0711F) < 0.01F AndAlso Geometry2D.BoundingCircle(Disc(5, 5, 3)).Radius = 3 AndAlso Geometry2D.BoundingCircle(V(1, 1)).Radius = 0 AndAlso Math.Abs(Geometry2D.BoundingCircle(Segment(0, 0, 10, 0)).Radius - 5.0F) < 0.001F)

    Dim pointBox = Geometry2D.EnvelopeR(V(3, 4))
    Check("geometry: rect around a point", Close(pointBox.Pos, 3, 4) AndAlso Close(pointBox.Size, 0, 0))
    Dim lineBox = Geometry2D.EnvelopeR(Segment(10, 5, 2, 1))
    Check("geometry: rect around a line", Close(lineBox.Pos, 2, 1) AndAlso Close(lineBox.Size, 8, 4))
    Check("geometry: rect around a rect is itself", Close(Geometry2D.EnvelopeR(Box(1, 2, 3, 4)).Pos, 1, 2) AndAlso Close(Geometry2D.EnvelopeR(Box(1, 2, 3, 4)).Size, 3, 4))
    Dim circleBox = Geometry2D.EnvelopeR(Disc(5, 5, 3))
    Check("geometry: rect around a circle", Close(circleBox.Pos, 2, 2) AndAlso Close(circleBox.Size, 6, 6))
    Dim triangleBox = Geometry2D.EnvelopeR(Tri(0, 0, 10, 0, 0, 10))
    Check("geometry: rect around a triangle", Close(triangleBox.Pos, 0, 0) AndAlso Close(triangleBox.Size, 10, 10))
    Check("geometry: bounding box is the same", Close(Geometry2D.BoundingBox(Disc(5, 5, 3)).Pos, 2, 2) AndAlso Close(Geometry2D.BoundingBox(Tri(0, 0, 10, 0, 0, 10)).Size, 10, 10) AndAlso Close(Geometry2D.BoundingBox(Segment(10, 5, 2, 1)).Size, 8, 4) AndAlso Close(Geometry2D.BoundingBox(V(1, 1)).Size, 0, 0) AndAlso Close(Geometry2D.BoundingBox(Box(1, 2, 3, 4)).Size, 3, 4))
  End Sub

  ' Vector reflection: the direction after bouncing off a surface with a given normal (v_2d::reflect in the original)
  Public Sub ReflectChecks()
    Dim f = New Vf2d(3, -4).Reflect(New Vf2d(0, 1))
    Check("vectors: Vf2d.Reflect bounces off a floor", Math.Abs(f.x - 3) < 0.0001F AndAlso Math.Abs(f.y - 4) < 0.0001F)
    Dim w = New Vf2d(2, 1).Reflect(New Vf2d(-1, 0))
    Check("vectors: Vf2d.Reflect bounces off a wall", Math.Abs(w.x + 2) < 0.0001F AndAlso Math.Abs(w.y - 1) < 0.0001F)
    Dim s = 1.0F / MathF.Sqrt(2.0F)
    Dim d = New Vf2d(1, 0).Reflect(New Vf2d(-s, s))
    Check("vectors: Vf2d.Reflect off a slope turns a sideways ray upward", Math.Abs(d.x) < 0.0001F AndAlso Math.Abs(d.y - 1) < 0.0001F)
    Dim dd = New Vd2d(3, -4).Reflect(New Vd2d(0, 1))
    Check("vectors: Vd2d.Reflect", Math.Abs(dd.x - 3) < 0.000001 AndAlso Math.Abs(dd.y - 4) < 0.000001)
    Dim i = New Vi2d(3, -4).Reflect(New Vi2d(0, 1))
    Check("vectors: Vi2d.Reflect with a whole-number normal", i.x = 3 AndAlso i.y = 4)
    ' a ray bouncing off a wall uses it
    Dim bounce = Geometry2D.Reflect(New Geometry2D.Ray(New Vf2d(0, 5), New Vf2d(1, 1)), New Geometry2D.Line(New Vf2d(10, 0), New Vf2d(10, 20)))
    Check("geometry: a ray bounces off a line with the reflected direction", bounce.HasValue AndAlso Math.Abs(bounce.Value.Direction.x + 1) < 0.0001F AndAlso Math.Abs(bounce.Value.Direction.y - 1) < 0.0001F)
  End Sub

End Module
