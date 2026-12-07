' Questions about a point: does a shape contain it, overlap it, cross it. And a point asked about the shapes (it can never contain one).

Partial Public NotInheritable Class Geometry2D

#Region "Contains(shape, point)"

  ''' <summary>True when two points are the same point (closer together than <see cref="Epsilon"/> squared, as the original measures it).</summary>
  Public Shared Function Contains(p1 As Vf2d, p2 As Vf2d) As Boolean
    Return (p1 - p2).Mag2() < Epsilon
  End Function

  ''' <summary>True when the point is on the line segment.</summary>
  Public Shared Function Contains(l As Line, p As Vf2d) As Boolean
    Dim d As Double = (CDbl(p.x) - l.Start.x) * (CDbl(l.Finish.y) - l.Start.y) - (CDbl(p.y) - l.Start.y) * (CDbl(l.Finish.x) - l.Start.x)
    If Math.Abs(d) < Epsilon Then
      ' On the line: is it between the ends?
      Dim u As Double = l.Vector().Dot(p - l.Start) / l.Vector().Mag2()
      Return u >= 0.0 AndAlso u <= 1.0
    End If
    Return False
  End Function

  ''' <summary>True when the point is inside the rectangle or on its edge.</summary>
  Public Shared Function Contains(r As Rect, p As Vf2d) As Boolean
    Return Not (p.x < r.Pos.x OrElse p.y < r.Pos.y OrElse p.x > r.Pos.x + r.Size.x OrElse p.y > r.Pos.y + r.Size.y)
  End Function

  ''' <summary>True when the point is inside the circle or on its edge.</summary>
  Public Shared Function Contains(c As Circle, p As Vf2d) As Boolean
    Return (c.Pos - p).Mag2() <= c.Radius * c.Radius
  End Function

  ''' <summary>True when the point is inside the triangle or on its edge.</summary>
  Public Shared Function Contains(t As Triangle, p As Vf2d) As Boolean
    Dim area As Double = 0.5 * (-CDbl(t.B.y) * t.C.x + CDbl(t.A.y) * (-CDbl(t.B.x) + t.C.x) + CDbl(t.A.x) * (CDbl(t.B.y) - t.C.y) + CDbl(t.B.x) * t.C.y)
    Dim sign As Double = If(area < 0.0, -1.0, 1.0)
    Dim s As Double = (CDbl(t.A.y) * t.C.x - CDbl(t.A.x) * t.C.y + (CDbl(t.C.y) - t.A.y) * p.x + (CDbl(t.A.x) - t.C.x) * p.y) * sign
    Dim v As Double = (CDbl(t.A.x) * t.B.y - CDbl(t.A.y) * t.B.x + (CDbl(t.A.y) - t.B.y) * p.x + (CDbl(t.B.x) - t.A.x) * p.y) * sign
    Return s >= 0.0 AndAlso v >= 0.0 AndAlso (s + v) <= 2.0 * area * sign
  End Function

  ''' <summary>True when the point is on the ray (the ray's direction should be of length 1).</summary>
  Public Shared Function Contains(r As Ray, p As Vf2d) As Boolean
    Dim op = p - r.Origin

    ' Behind the origin?
    Dim dotProduct = op.Dot(r.Direction)
    If dotProduct < 0 Then Return False

    ' The point is on the ray when its projection onto the direction is the point itself
    Dim projection As New Vf2d(r.Direction.x * dotProduct, r.Direction.y * dotProduct)
    Dim distance = Math.Sqrt((projection.x - op.x) * (projection.x - op.x) + (projection.y - op.y) * (projection.y - op.y))
    Return distance < Epsilon
  End Function

#End Region

#Region "Overlaps(shape, point)"

  Public Shared Function Overlaps(p1 As Vf2d, p2 As Vf2d) As Boolean
    Return Contains(p1, p2)
  End Function

  Public Shared Function Overlaps(l As Line, p As Vf2d) As Boolean
    Return Contains(l, p)
  End Function

  Public Shared Function Overlaps(r As Rect, p As Vf2d) As Boolean
    Return Contains(r, p)
  End Function

  Public Shared Function Overlaps(c As Circle, p As Vf2d) As Boolean
    Return Contains(c, p)
  End Function

  Public Shared Function Overlaps(t As Triangle, p As Vf2d) As Boolean
    Return Contains(t, p)
  End Function

#End Region

#Region "Intersects(shape, point)"

  ''' <summary>The point, when the two are the same point; otherwise nothing.</summary>
  Public Shared Function Intersects(p1 As Vf2d, p2 As Vf2d) As List(Of Vf2d)
    If Contains(p1, p2) Then Return OnePoint(p1)
    Return NoPoints()
  End Function

  Public Shared Function Intersects(l As Line, p As Vf2d) As List(Of Vf2d)
    If Contains(l, p) Then Return OnePoint(p)
    Return NoPoints()
  End Function

  ''' <summary>The point, when it is on the rectangle's outline.</summary>
  Public Shared Function Intersects(r As Rect, p As Vf2d) As List(Of Vf2d)
    For i = 0 To r.SideCount() - 1
      If Contains(r.Side(i), p) Then Return OnePoint(p)
    Next
    Return NoPoints()
  End Function

  ''' <summary>The point, when it is on the circle's outline.</summary>
  Public Shared Function Intersects(c As Circle, p As Vf2d) As List(Of Vf2d)
    If Math.Abs((p - c.Pos).Mag2() - (c.Radius * c.Radius)) <= Epsilon Then Return OnePoint(p)
    Return NoPoints()
  End Function

  ''' <summary>The point, when it is on the triangle's outline.</summary>
  Public Shared Function Intersects(t As Triangle, p As Vf2d) As List(Of Vf2d)
    For i = 0 To t.SideCount() - 1
      If Contains(t.Side(i), p) Then Return OnePoint(p)
    Next
    Return NoPoints()
  End Function

#End Region

#Region "A point asked about a shape"

  ' A point cannot contain a shape
  Public Shared Function Contains(p As Vf2d, l As Line) As Boolean
    Return False
  End Function

  Public Shared Function Contains(p As Vf2d, r As Rect) As Boolean
    Return False
  End Function

  Public Shared Function Contains(p As Vf2d, c As Circle) As Boolean
    Return False
  End Function

  Public Shared Function Contains(p As Vf2d, t As Triangle) As Boolean
    Return False
  End Function

  Public Shared Function Overlaps(p As Vf2d, l As Line) As Boolean
    Return Contains(l, p)
  End Function

  Public Shared Function Overlaps(p As Vf2d, r As Rect) As Boolean
    Return Overlaps(r, p)
  End Function

  Public Shared Function Overlaps(p As Vf2d, c As Circle) As Boolean
    Return Overlaps(c, p)
  End Function

  Public Shared Function Overlaps(p As Vf2d, t As Triangle) As Boolean
    Return Overlaps(t, p)
  End Function

  Public Shared Function Intersects(p As Vf2d, l As Line) As List(Of Vf2d)
    Return Intersects(l, p)
  End Function

  Public Shared Function Intersects(p As Vf2d, r As Rect) As List(Of Vf2d)
    Return Intersects(r, p)
  End Function

  Public Shared Function Intersects(p As Vf2d, c As Circle) As List(Of Vf2d)
    Return Intersects(c, p)
  End Function

  Public Shared Function Intersects(p As Vf2d, t As Triangle) As List(Of Vf2d)
    Return Intersects(t, p)
  End Function

#End Region

End Class
