' Shapes asked about a rectangle: contains, overlaps, intersects.

Partial Public NotInheritable Class Geometry2D

#Region "Contains(shape, rect)"

  ' A line cannot contain a rectangle
  Public Shared Function Contains(l As Line, r As Rect) As Boolean
    Return False
  End Function

  Public Shared Function Contains(r1 As Rect, r2 As Rect) As Boolean
    Return r2.Pos.x >= r1.Pos.x AndAlso r2.Pos.x + r2.Size.x <= r1.Pos.x + r1.Size.x AndAlso
           r2.Pos.y >= r1.Pos.y AndAlso r2.Pos.y + r2.Size.y <= r1.Pos.y + r1.Size.y
  End Function

  ''' <summary>True when all four corners of the rectangle are in the circle.</summary>
  Public Shared Function Contains(c As Circle, r As Rect) As Boolean
    Return Contains(c, r.Pos) AndAlso
           Contains(c, New Vf2d(r.Pos.x + r.Size.x, r.Pos.y)) AndAlso
           Contains(c, New Vf2d(r.Pos.x, r.Pos.y + r.Size.y)) AndAlso
           Contains(c, r.Pos + r.Size)
  End Function

  ''' <summary>True when all four corners of the rectangle are in the triangle.</summary>
  Public Shared Function Contains(t As Triangle, r As Rect) As Boolean
    Return Contains(t, r.Pos) AndAlso
           Contains(t, r.Pos + r.Size) AndAlso
           Contains(t, New Vf2d(r.Pos.x + r.Size.x, r.Pos.y)) AndAlso
           Contains(t, New Vf2d(r.Pos.x, r.Pos.y + r.Size.y))
  End Function

#End Region

#Region "Overlaps(shape, rect)"

  Public Shared Function Overlaps(l As Line, r As Rect) As Boolean
    Return Overlaps(r, l)
  End Function

  ''' <summary>True when two rectangles touch or overlap.</summary>
  Public Shared Function Overlaps(r1 As Rect, r2 As Rect) As Boolean
    Return r1.Pos.x <= r2.Pos.x + r2.Size.x AndAlso r1.Pos.x + r1.Size.x >= r2.Pos.x AndAlso
           r1.Pos.y <= r2.Pos.y + r2.Size.y AndAlso r1.Pos.y + r1.Size.y >= r2.Pos.y
  End Function

  ''' <summary>True when a circle and a rectangle overlap (a circle that only just touches the rectangle does not count).</summary>
  Public Shared Function Overlaps(c As Circle, r As Rect) As Boolean
    Dim nearest As New Vf2d(Math.Min(Math.Max(c.Pos.x, r.Pos.x), r.Pos.x + r.Size.x), Math.Min(Math.Max(c.Pos.y, r.Pos.y), r.Pos.y + r.Size.y))
    Dim overlap As Double = (nearest - c.Pos).Mag2()
    If Double.IsNaN(overlap) Then overlap = 0
    Return (overlap - (CDbl(c.Radius) * c.Radius)) < 0
  End Function

  Public Shared Function Overlaps(t As Triangle, r As Rect) As Boolean
    Return Overlaps(t, r.Top()) OrElse Overlaps(t, r.Bottom()) OrElse Overlaps(t, r.Left()) OrElse Overlaps(t, r.Right()) OrElse Contains(r, t.A)
  End Function

#End Region

#Region "Intersects(shape, rect)"

  Public Shared Function Intersects(l As Line, r As Rect) As List(Of Vf2d)
    Return Intersects(r, l)
  End Function

  Public Shared Function Intersects(r1 As Rect, r2 As Rect) As List(Of Vf2d)
    Dim found As New List(Of Vf2d)
    For i = 0 To r2.SideCount() - 1
      found.AddRange(Intersects(r1, r2.Side(i)))
    Next
    Return FilterDuplicatePoints(found)
  End Function

  Public Shared Function Intersects(c As Circle, r As Rect) As List(Of Vf2d)
    Dim found As New List(Of Vf2d)
    For i = 0 To r.SideCount() - 1
      found.AddRange(Intersects(c, r.Side(i)))
    Next
    Return FilterDuplicatePoints(found)
  End Function

  Public Shared Function Intersects(t As Triangle, r As Rect) As List(Of Vf2d)
    Dim found As New List(Of Vf2d)
    For i = 0 To r.SideCount() - 1
      found.AddRange(Intersects(t, r.Side(i)))
    Next
    Return FilterDuplicatePoints(found)
  End Function

#End Region

End Class
