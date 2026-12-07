' Shapes asked about a circle: contains, overlaps, intersects.

Partial Public NotInheritable Class Geometry2D

#Region "Contains(shape, circle)"

  ' A line cannot contain a circle
  Public Shared Function Contains(l As Line, c As Circle) As Boolean
    Return False
  End Function

  ''' <summary>True when the circle is wholly inside the rectangle.</summary>
  Public Shared Function Contains(r As Rect, c As Circle) As Boolean
    Return r.Pos.x + c.Radius <= c.Pos.x AndAlso
           c.Pos.x <= r.Pos.x + r.Size.x - c.Radius AndAlso
           r.Pos.y + c.Radius <= c.Pos.y AndAlso
           c.Pos.y <= r.Pos.y + r.Size.y - c.Radius
  End Function

  ''' <summary>True when the second circle is wholly inside the first (touching from inside counts).</summary>
  Public Shared Function Contains(c1 As Circle, c2 As Circle) As Boolean
    Return (Math.Sqrt(Math.Pow(CDbl(c2.Pos.x) - c1.Pos.x, 2) + Math.Pow(CDbl(c2.Pos.y) - c1.Pos.y, 2)) + c2.Radius) <= c1.Radius
  End Function

  ''' <summary>True when the circle's middle is in the triangle and no nearer to its outline than the radius.</summary>
  Public Shared Function Contains(t As Triangle, c As Circle) As Boolean
    Return Contains(t, c.Pos) AndAlso (c.Pos - Closest(t, c.Pos)).Mag2() >= c.Radius * c.Radius
  End Function

#End Region

#Region "Overlaps(shape, circle)"

  Public Shared Function Overlaps(l As Line, c As Circle) As Boolean
    Return Overlaps(c, l)
  End Function

  Public Shared Function Overlaps(r As Rect, c As Circle) As Boolean
    Return Overlaps(c, r)
  End Function

  Public Shared Function Overlaps(c1 As Circle, c2 As Circle) As Boolean
    Return (c1.Pos - c2.Pos).Mag2() <= (c1.Radius + c2.Radius) * (c1.Radius + c2.Radius)
  End Function

  Public Shared Function Overlaps(t As Triangle, c As Circle) As Boolean
    Return Contains(t, c.Pos) OrElse (c.Pos - Closest(t, c.Pos)).Mag2() <= c.Radius * c.Radius
  End Function

#End Region

#Region "Intersects(shape, circle)"

  Public Shared Function Intersects(l As Line, c As Circle) As List(Of Vf2d)
    Return Intersects(c, l)
  End Function

  Public Shared Function Intersects(r As Rect, c As Circle) As List(Of Vf2d)
    Return Intersects(c, r)
  End Function

  ''' <summary>Where two circles' outlines cross: none (apart, one inside the other, or the same circle), one (they touch) or two points.</summary>
  Public Shared Function Intersects(c1 As Circle, c2 As Circle) As List(Of Vf2d)
    ' The same middle: one is within the other, or they are the same circle, which has no good answer as points
    If c1.Pos = c2.Pos Then Return NoPoints()

    Dim between = c2.Pos - c1.Pos
    Dim dist2 = between.Mag2()
    Dim radiusSum = c1.Radius + c2.Radius
    If dist2 > radiusSum * radiusSum Then Return NoPoints() ' Too far apart to touch
    If Contains(c1, c2) OrElse Contains(c2, c1) Then Return NoPoints() ' One is inside the other

    ' Touching at exactly one point (the original compares dist2 with radiusSum, so it never saw this case; here it does)
    If Math.Abs(dist2 - radiusSum * radiusSum) < Epsilon Then Return OnePoint(c1.Pos + between.Norm() * c1.Radius)

    ' Otherwise at two. O is where the line between the two crossing points meets the line between the middles: ccDist from the first
    ' middle, found from the two right triangles, (L - x)^2 + h^2 = r2^2 and x^2 + h^2 = r1^2, which gives x = (L^2 + r1^2 - r2^2) / 2L.
    ' Then the crossing points are half a chord, h = sqrt(r1^2 - x^2), either side of O, at right angles to the line between the middles.
    Dim dist = MathF.Sqrt(dist2)
    Dim ccDist = (dist2 + c1.Radius * c1.Radius - c2.Radius * c2.Radius) / (2.0F * dist)
    Dim chordCenter = c1.Pos + between.Norm() * ccDist
    Dim halfChord = between.Norm().Perp() * MathF.Sqrt(Math.Max(c1.Radius * c1.Radius - ccDist * ccDist, 0.0F))
    Return New List(Of Vf2d) From {chordCenter + halfChord, chordCenter - halfChord}
  End Function

  Public Shared Function Intersects(t As Triangle, c As Circle) As List(Of Vf2d)
    Dim found As New List(Of Vf2d)
    For i = 0 To t.SideCount() - 1
      found.AddRange(Intersects(c, t.Side(i)))
    Next
    Return FilterDuplicatePoints(found)
  End Function

#End Region

End Class
