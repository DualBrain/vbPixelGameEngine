' Closest(shape, other): the point on the first shape that is nearest to the second.

Partial Public NotInheritable Class Geometry2D

  ''' <summary>A point is its own closest point to anything.</summary>
  Public Shared Function Closest(p As Vf2d, other As Vf2d) As Vf2d
    Return p
  End Function

  Public Shared Function Closest(p As Vf2d, other As Line) As Vf2d
    Return p
  End Function

  Public Shared Function Closest(p As Vf2d, other As Rect) As Vf2d
    Return p
  End Function

  Public Shared Function Closest(p As Vf2d, other As Circle) As Vf2d
    Return p
  End Function

  Public Shared Function Closest(p As Vf2d, other As Triangle) As Vf2d
    Return p
  End Function

  Public Shared Function Closest(p As Vf2d, other As Ray) As Vf2d
    Return p
  End Function

  ''' <summary>The point on a line segment nearest to a point.</summary>
  Public Shared Function Closest(l As Line, p As Vf2d) As Vf2d
    Dim d = l.Vector()
    Dim u = Clamp01(CDbl(d.Dot(p - l.Start)) / d.Mag2())
    Return l.Start + d * CSng(u)
  End Function

  ''' <summary>The point on a circle's outline nearest to a point.</summary>
  Public Shared Function Closest(c As Circle, p As Vf2d) As Vf2d
    Return c.Pos + (p - c.Pos).Norm() * c.Radius
  End Function

  ''' <summary>The point on a rectangle's outline nearest to a point.</summary>
  Public Shared Function Closest(r As Rect, p As Vf2d) As Vf2d
    Dim best = Closest(r.Top(), p)
    Dim bestDistance = (best - p).Mag2()
    For i = 1 To 3
      Dim candidate = Closest(r.Side(i), p)
      Dim distance = (candidate - p).Mag2()
      If distance < bestDistance Then
        bestDistance = distance
        best = candidate
      End If
    Next
    Return best
  End Function

  ''' <summary>The point on a triangle's outline nearest to a point.</summary>
  Public Shared Function Closest(t As Triangle, p As Vf2d) As Vf2d
    Dim p0 = Closest(New Line(t.A, t.B), p)
    Dim p1 = Closest(New Line(t.A, t.C), p)
    Dim p2 = Closest(New Line(t.B, t.C), p)
    Dim d0 = (p0 - p).Mag2()
    Dim d1 = (p1 - p).Mag2()
    Dim d2 = (p2 - p).Mag2()
    If d0 <= d1 AndAlso d0 <= d2 Then Return p0
    If d1 <= d0 AndAlso d1 <= d2 Then Return p1
    Return p2
  End Function

  ''' <summary>The point on a ray nearest to a point. (The original has this as an unfinished stub that returns the point it was given; this one is worked out.)</summary>
  Public Shared Function Closest(r As Ray, p As Vf2d) As Vf2d
    Dim along = r.Direction.Dot(p - r.Origin) / r.Direction.Mag2()
    Return r.Origin + r.Direction * Math.Max(along, 0.0F)
  End Function

  ''' <summary>The point on a circle's outline nearest to a line.</summary>
  Public Shared Function Closest(c As Circle, l As Line) As Vf2d
    Dim p1 = Closest(l, c.Pos)
    Return c.Pos + (p1 - c.Pos).Norm() * c.Radius
  End Function

  ''' <summary>The point on a line nearest to a circle.</summary>
  Public Shared Function Closest(l As Line, c As Circle) As Vf2d
    Return Closest(l, Closest(c, l))
  End Function

  ''' <summary>
  ''' The point of a rectangle (the whole of it, not only its outline) nearest to a circle's center: the center itself when it is inside,
  ''' otherwise where it is pushed back to the nearest edge or corner. (Added in olcPixelGameEngine 3; the circle's size is not used.)
  ''' </summary>
  Public Shared Function Closest(r As Rect, c As Circle) As Vf2d
    Return New Vf2d(Math.Clamp(c.Pos.x, r.Pos.x, r.Pos.x + r.Size.x), Math.Clamp(c.Pos.y, r.Pos.y, r.Pos.y + r.Size.y))
  End Function

  ''' <summary>The point on the first circle's outline nearest to the second circle.</summary>
  Public Shared Function Closest(c1 As Circle, c2 As Circle) As Vf2d
    Return Closest(c1, c2.Pos)
  End Function

End Class
