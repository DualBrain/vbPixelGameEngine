' Shapes asked about a line segment: contains, overlaps, intersects.

Partial Public NotInheritable Class Geometry2D

#Region "Contains(shape, line)"

  ''' <summary>True when the first line holds both ends of the second (so they lie along one another).</summary>
  Public Shared Function Contains(l1 As Line, l2 As Line) As Boolean
    Return Overlaps(l1, l2.Start) AndAlso Overlaps(l1, l2.Finish)
  End Function

  Public Shared Function Contains(r As Rect, l As Line) As Boolean
    Return Contains(r, l.Start) AndAlso Contains(r, l.Finish)
  End Function

  Public Shared Function Contains(c As Circle, l As Line) As Boolean
    Return Contains(c, l.Start) AndAlso Contains(c, l.Finish)
  End Function

  Public Shared Function Contains(t As Triangle, l As Line) As Boolean
    Return Contains(t, l.Start) AndAlso Contains(t, l.Finish)
  End Function

#End Region

#Region "Overlaps(shape, line)"

  ''' <summary>True when two line segments cross or touch. Parallel segments never do, even when they lie along one another.</summary>
  Public Shared Function Overlaps(l1 As Line, l2 As Line) As Boolean
    Dim d As Double = (CDbl(l2.Finish.y) - l2.Start.y) * (CDbl(l1.Finish.x) - l1.Start.x) - (CDbl(l2.Finish.x) - l2.Start.x) * (CDbl(l1.Finish.y) - l1.Start.y)
    Dim uA As Double = ((CDbl(l2.Finish.x) - l2.Start.x) * (CDbl(l1.Start.y) - l2.Start.y) - (CDbl(l2.Finish.y) - l2.Start.y) * (CDbl(l1.Start.x) - l2.Start.x)) / d
    Dim uB As Double = ((CDbl(l1.Finish.x) - l1.Start.x) * (CDbl(l1.Start.y) - l2.Start.y) - (CDbl(l1.Finish.y) - l1.Start.y) * (CDbl(l1.Start.x) - l2.Start.x)) / d
    Return uA >= 0 AndAlso uA <= 1 AndAlso uB >= 0 AndAlso uB <= 1
  End Function

  Public Shared Function Overlaps(r As Rect, l As Line) As Boolean
    Return Contains(r, l.Start) OrElse Overlaps(r.Top(), l) OrElse Overlaps(r.Bottom(), l) OrElse Overlaps(r.Left(), l) OrElse Overlaps(r.Right(), l)
  End Function

  Public Shared Function Overlaps(c As Circle, l As Line) As Boolean
    Dim nearest = Closest(l, c.Pos)
    Return (c.Pos - nearest).Mag2() <= c.Radius * c.Radius
  End Function

  Public Shared Function Overlaps(t As Triangle, l As Line) As Boolean
    Return Overlaps(t, l.Start) OrElse Overlaps(t.Side(0), l) OrElse Overlaps(t.Side(1), l) OrElse Overlaps(t.Side(2), l)
  End Function

#End Region

#Region "Intersects(shape, line)"

  ''' <summary>Where two line segments cross: no points when they do not, or are parallel.</summary>
  Public Shared Function Intersects(l1 As Line, l2 As Line) As List(Of Vf2d)
    Return Intersects(l1, l2, False)
  End Function

  ''' <summary>Where two lines cross; with <paramref name="infinite"/> they are taken to go on forever in both directions, not stop at their ends.</summary>
  Public Shared Function Intersects(l1 As Line, l2 As Line, infinite As Boolean) As List(Of Vf2d)
    Dim rd As Single = l1.Vector().Cross(l2.Vector())
    If rd = 0 Then Return NoPoints() ' Parallel or along one another

    rd = 1.0F / rd

    ' Where along each line the crossing is
    Dim rn As Single = ((l2.Finish.x - l2.Start.x) * (l1.Start.y - l2.Start.y) - (l2.Finish.y - l2.Start.y) * (l1.Start.x - l2.Start.x)) * rd
    Dim sn As Single = ((l1.Finish.x - l1.Start.x) * (l1.Start.y - l2.Start.y) - (l1.Finish.y - l1.Start.y) * (l1.Start.x - l2.Start.x)) * rd

    If Not infinite Then
      If rn < 0.0F OrElse rn > 1.0F OrElse sn < 0.0F OrElse sn > 1.0F Then Return NoPoints()
    End If

    Return OnePoint(l1.Start + l1.Vector() * rn)
  End Function

  Public Shared Function Intersects(r As Rect, l As Line) As List(Of Vf2d)
    Dim found As New List(Of Vf2d)
    For i = 0 To r.SideCount() - 1
      found.AddRange(Intersects(r.Side(i), l))
    Next
    Return FilterDuplicatePoints(found)
  End Function

  ''' <summary>Where a line segment crosses a circle's outline: none, one (it just touches) or two points.</summary>
  Public Shared Function Intersects(c As Circle, l As Line) As List(Of Vf2d)
    Dim closestPointToSegment = Closest(l, c.Pos)
    If Not Overlaps(c, closestPointToSegment) Then Return NoPoints() ' Too far away

    ' The point on the (endless) line nearest to the circle's middle
    Dim d = l.Vector()
    Dim uLine = d.Dot(c.Pos - l.Start) / d.Mag2()
    Dim closestPointToLine = l.Start + d * uLine
    Dim distToLine = (c.Pos - closestPointToLine).Mag2()

    ' The line just touches the circle
    If Math.Abs(distToLine - c.Radius * c.Radius) < Epsilon Then Return OnePoint(closestPointToLine)

    Dim length = MathF.Sqrt(c.Radius * c.Radius - distToLine)
    Dim p1 = closestPointToLine + l.Vector().Norm() * length
    Dim p2 = closestPointToLine - l.Vector().Norm() * length

    Dim found As New List(Of Vf2d)
    If (p1 - Closest(l, p1)).Mag2() < Epsilon * Epsilon Then found.Add(p1)
    If (p2 - Closest(l, p2)).Mag2() < Epsilon * Epsilon Then found.Add(p2)
    Return FilterDuplicatePoints(found)
  End Function

  Public Shared Function Intersects(t As Triangle, l As Line) As List(Of Vf2d)
    Dim found As New List(Of Vf2d)
    For i = 0 To t.SideCount() - 1
      found.AddRange(Intersects(t.Side(i), l))
    Next
    Return FilterDuplicatePoints(found)
  End Function

#End Region

End Class
