' Envelopes: the smallest circle (EnvelopeC / BoundingCircle) or rectangle (EnvelopeR / BoundingBox) that holds a shape.

Partial Public NotInheritable Class Geometry2D

#Region "Circles"

  Public Shared Function EnvelopeC(p As Vf2d) As Circle
    Return New Circle(p, 0.0F)
  End Function

  Public Shared Function EnvelopeC(l As Line) As Circle
    Return New Circle(l.UPoint(0.5F), l.Vector().Mag() / 2.0F)
  End Function

  ''' <summary>The circle through the rectangle's corners (built on its diagonal).</summary>
  Public Shared Function EnvelopeC(r As Rect) As Circle
    Return EnvelopeC(New Line(r.Pos, r.Pos + r.Size))
  End Function

  Public Shared Function EnvelopeC(c As Circle) As Circle
    Return c
  End Function

  ''' <summary>The circle through the triangle's corners (its circumcircle).</summary>
  Public Shared Function EnvelopeC(t As Triangle) As Circle
    Dim ax As Double = t.A.x
    Dim ay As Double = t.A.y
    Dim bx As Double = t.B.x
    Dim by As Double = t.B.y
    Dim cx As Double = t.C.x
    Dim cy As Double = t.C.y

    Dim d = 2.0 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by))
    Dim centerX = ((ax * ax + ay * ay) * (by - cy) + (bx * bx + by * by) * (cy - ay) + (cx * cx + cy * cy) * (ay - by)) / d
    Dim centerY = ((ax * ax + ay * ay) * (cx - bx) + (bx * bx + by * by) * (ax - cx) + (cx * cx + cy * cy) * (bx - ax)) / d

    Dim radius = 0.0
    For Each corner In {t.A, t.B, t.C}
      radius = Math.Max(radius, Math.Sqrt((centerX - corner.x) * (centerX - corner.x) + (centerY - corner.y) * (centerY - corner.y)))
    Next

    Return New Circle(New Vf2d(CSng(centerX), CSng(centerY)), CSng(radius))
  End Function

  Public Shared Function BoundingCircle(p As Vf2d) As Circle
    Return EnvelopeC(p)
  End Function

  Public Shared Function BoundingCircle(l As Line) As Circle
    Return EnvelopeC(l)
  End Function

  Public Shared Function BoundingCircle(r As Rect) As Circle
    Return EnvelopeC(r)
  End Function

  Public Shared Function BoundingCircle(c As Circle) As Circle
    Return EnvelopeC(c)
  End Function

  Public Shared Function BoundingCircle(t As Triangle) As Circle
    Return EnvelopeC(t)
  End Function

#End Region

#Region "Rectangles"

  Public Shared Function EnvelopeR(p As Vf2d) As Rect
    Return New Rect(p, New Vf2d(0.0F, 0.0F))
  End Function

  Public Shared Function EnvelopeR(l As Line) As Rect
    Return New Rect(New Vf2d(Math.Min(l.Start.x, l.Finish.x), Math.Min(l.Start.y, l.Finish.y)),
                    New Vf2d(Math.Abs(l.Start.x - l.Finish.x), Math.Abs(l.Start.y - l.Finish.y)))
  End Function

  Public Shared Function EnvelopeR(r As Rect) As Rect
    Return r
  End Function

  Public Shared Function EnvelopeR(c As Circle) As Rect
    Return New Rect(c.Pos - New Vf2d(c.Radius, c.Radius), New Vf2d(c.Radius * 2.0F, c.Radius * 2.0F))
  End Function

  Public Shared Function EnvelopeR(t As Triangle) As Rect
    Dim lowest = t.A.Min(t.B.Min(t.C))
    Dim highest = t.A.Max(t.B.Max(t.C))
    Return New Rect(lowest, highest - lowest)
  End Function

  Public Shared Function BoundingBox(p As Vf2d) As Rect
    Return EnvelopeR(p)
  End Function

  Public Shared Function BoundingBox(l As Line) As Rect
    Return EnvelopeR(l)
  End Function

  Public Shared Function BoundingBox(r As Rect) As Rect
    Return EnvelopeR(r)
  End Function

  Public Shared Function BoundingBox(c As Circle) As Rect
    Return EnvelopeR(c)
  End Function

  Public Shared Function BoundingBox(t As Triangle) As Rect
    Return EnvelopeR(t)
  End Function

#End Region

End Class
