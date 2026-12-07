' Shapes asked about a triangle: contains, overlaps, intersects.

Partial Public NotInheritable Class Geometry2D

#Region "Contains(shape, triangle)"

  ' A line cannot contain a triangle
  Public Shared Function Contains(l As Line, t As Triangle) As Boolean
    Return False
  End Function

  Public Shared Function Contains(r As Rect, t As Triangle) As Boolean
    Return Contains(r, t.Side(0)) AndAlso Contains(r, t.Side(1)) AndAlso Contains(r, t.Side(2))
  End Function

  Public Shared Function Contains(c As Circle, t As Triangle) As Boolean
    Return Contains(c, t.A) AndAlso Contains(c, t.B) AndAlso Contains(c, t.C)
  End Function

  Public Shared Function Contains(t1 As Triangle, t2 As Triangle) As Boolean
    Return Contains(t1, t2.A) AndAlso Contains(t1, t2.B) AndAlso Contains(t1, t2.C)
  End Function

#End Region

#Region "Overlaps(shape, triangle)"

  Public Shared Function Overlaps(l As Line, t As Triangle) As Boolean
    Return Overlaps(t, l)
  End Function

  Public Shared Function Overlaps(r As Rect, t As Triangle) As Boolean
    Return Overlaps(t, r)
  End Function

  Public Shared Function Overlaps(c As Circle, t As Triangle) As Boolean
    Return Overlaps(t, c)
  End Function

  Public Shared Function Overlaps(t1 As Triangle, t2 As Triangle) As Boolean
    Return Overlaps(t1, t2.Side(0)) OrElse Overlaps(t1, t2.Side(1)) OrElse Overlaps(t1, t2.Side(2)) OrElse Overlaps(t2, t1.A)
  End Function

#End Region

#Region "Intersects(shape, triangle)"

  Public Shared Function Intersects(l As Line, t As Triangle) As List(Of Vf2d)
    Return Intersects(t, l)
  End Function

  Public Shared Function Intersects(r As Rect, t As Triangle) As List(Of Vf2d)
    Return Intersects(t, r)
  End Function

  Public Shared Function Intersects(c As Circle, t As Triangle) As List(Of Vf2d)
    Return Intersects(t, c)
  End Function

  Public Shared Function Intersects(t1 As Triangle, t2 As Triangle) As List(Of Vf2d)
    Dim found As New List(Of Vf2d)
    For i = 0 To t2.SideCount() - 1
      found.AddRange(Intersects(t1, t2.Side(i)))
    Next
    Return FilterDuplicatePoints(found)
  End Function

#End Region

End Class
