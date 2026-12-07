' Port of olcUTIL_Geometry2D v2.0: 2D shapes and the questions you can ask of them (closest point, contains, overlaps, intersects,
' project, collision, reflect, envelopes). The original is generic over the number type; this port works in Single, with Vf2d as the
' point, and leaves out the pairs the original has only as unfinished stubs (see docs/Extensions.md for the table of what is here).

''' <summary>
''' Shapes (<see cref="Line"/>, <see cref="Ray"/>, <see cref="Rect"/>, <see cref="Circle"/>, <see cref="Triangle"/>, <see cref="Polygon"/>)
''' and the functions that compare them. A point is a <see cref="Vf2d"/>. The functions share one name and are told apart by the
''' types they are given, as in the original: <c>Geometry2D.Overlaps(rect, circle)</c>, <c>Geometry2D.Closest(line, point)</c>.
''' </summary>
''' <example>
''' <code>
''' Dim box As New Geometry2D.Rect(New Vf2d(10, 10), New Vf2d(50, 30))
''' Dim ball As New Geometry2D.Circle(New Vf2d(55, 20), 8)
''' If Geometry2D.Overlaps(box, ball) Then ...
''' Dim hits = Geometry2D.Intersects(box, ball)   ' the points where their outlines cross
''' </code>
''' </example>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Partial Public NotInheritable Class Geometry2D

  Private Sub New()
  End Sub

  ''' <summary>Pi.</summary>
  Public Const Pi As Double = 3.1415926535897931

  ''' <summary>The margin for floating point error the comparisons allow.</summary>
  Public Const Epsilon As Double = 0.001

  ''' <summary>A line segment between two points.</summary>
  Public Structure Line
    Public Start As Vf2d
    Public Finish As Vf2d

    Public Sub New(start As Vf2d, finish As Vf2d)
      Me.Start = start
      Me.Finish = finish
    End Sub

    ''' <summary>The vector from the start to the finish.</summary>
    Public Function Vector() As Vf2d
      Return Finish - Start
    End Function

    ''' <summary>The length of the line.</summary>
    Public Function Length() As Single
      Return Vector().Mag()
    End Function

    ''' <summary>The length of the line squared (faster to work out, good for comparing).</summary>
    Public Function Length2() As Single
      Return Vector().Mag2()
    End Function

    ''' <summary>The point a real distance along the line from its start.</summary>
    Public Function RPoint(distance As Single) As Vf2d
      Return Start + Vector().Norm() * distance
    End Function

    ''' <summary>The point a unit distance along the line from its start: 0 is the start, 1 the finish.</summary>
    Public Function UPoint(distance As Single) As Vf2d
      Return Start + Vector() * distance
    End Function

    ''' <summary>Which side of the line a point is on: -1 or 1, or 0 when it is on the line.</summary>
    Public Function Side(point As Vf2d) As Integer
      Dim d As Double = Vector().Cross(point - Start)
      If d < 0 Then Return -1
      If d > 0 Then Return 1
      Return 0
    End Function

    ''' <summary>
    ''' The coefficients of the line's equation "y = m x + a": <c>x</c> is m and <c>y</c> is a. Both are infinity when the line is
    ''' vertical (its x values are less than <see cref="Epsilon"/> apart).
    ''' </summary>
    Public Function Coefficients() As Vd2d
      Dim x1 As Double = Start.x
      Dim x2 As Double = Finish.x
      Dim y1 As Double = Start.y
      Dim y2 As Double = Finish.y
      If Math.Abs(x2 - x1) < Epsilon Then Return New Vd2d(Double.PositiveInfinity, Double.PositiveInfinity)
      Dim m = (y2 - y1) / (x2 - x1)
      Return New Vd2d(m, -m * x1 + y1)
    End Function
  End Structure

  ''' <summary>A ray: an origin and a direction (which the ray functions expect to be of length 1).</summary>
  Public Structure Ray
    Public Origin As Vf2d
    Public Direction As Vf2d

    Public Sub New(origin As Vf2d, direction As Vf2d)
      Me.Origin = origin
      Me.Direction = direction
    End Sub
  End Structure

  ''' <summary>An axis aligned rectangle: its top left corner and its size.</summary>
  Public Structure Rect
    Public Pos As Vf2d
    Public Size As Vf2d

    Public Sub New(pos As Vf2d, size As Vf2d)
      Me.Pos = pos
      Me.Size = size
    End Sub

    Public Function Middle() As Vf2d
      Return Pos + (Size * 0.5F)
    End Function

    Public Function Top() As Line
      Return New Line(Pos, New Vf2d(Pos.x + Size.x, Pos.y))
    End Function

    Public Function Bottom() As Line
      Return New Line(New Vf2d(Pos.x, Pos.y + Size.y), Pos + Size)
    End Function

    Public Function Left() As Line
      Return New Line(Pos, New Vf2d(Pos.x, Pos.y + Size.y))
    End Function

    Public Function Right() As Line
      Return New Line(New Vf2d(Pos.x + Size.x, Pos.y), Pos + Size)
    End Function

    ''' <summary>One of the four sides by index, starting at the top and going clockwise (0 top, 1 right, 2 bottom, 3 left; it wraps).</summary>
    Public Function Side(i As Integer) As Line
      Select Case i And 3
        Case 0 : Return Top()
        Case 1 : Return Right()
        Case 2 : Return Bottom()
        Case Else : Return Left()
      End Select
    End Function

    Public Function Area() As Single
      Return Size.x * Size.y
    End Function

    Public Function Perimeter() As Single
      Return 2.0F * (Size.x + Size.y)
    End Function

    ''' <summary>The number of sides: 4.</summary>
    Public Function SideCount() As Integer
      Return 4
    End Function
  End Structure

  ''' <summary>A circle: its middle and its radius.</summary>
  Public Structure Circle
    Public Pos As Vf2d
    Public Radius As Single

    Public Sub New(pos As Vf2d, radius As Single)
      Me.Pos = pos
      Me.Radius = radius
    End Sub

    Public Function Area() As Single
      Return CSng(Pi) * Radius * Radius
    End Function

    Public Function Perimeter() As Single
      Return CSng(2.0 * Pi) * Radius
    End Function

    ''' <summary>The same as <see cref="Perimeter"/>.</summary>
    Public Function Circumference() As Single
      Return Perimeter()
    End Function
  End Structure

  ''' <summary>A triangle of three points.</summary>
  Public Structure Triangle
    Public A As Vf2d
    Public B As Vf2d
    Public C As Vf2d

    Public Sub New(a As Vf2d, b As Vf2d, c As Vf2d)
      Me.A = a
      Me.B = b
      Me.C = c
    End Sub

    ''' <summary>A corner by index (0, 1 or 2; it wraps).</summary>
    Default Public ReadOnly Property Pos(i As Integer) As Vf2d
      Get
        Select Case ((i Mod 3) + 3) Mod 3
          Case 0 : Return A
          Case 1 : Return B
          Case Else : Return C
        End Select
      End Get
    End Property

    ''' <summary>One of the three sides by index: from that corner to the next.</summary>
    Public Function Side(i As Integer) As Line
      Return New Line(Pos(i), Pos(i + 1))
    End Function

    Public Function Area() As Single
      Return 0.5F * Math.Abs(A.x * (B.y - C.y) + B.x * (C.y - A.y) + C.x * (A.y - B.y))
    End Function

    Public Function Perimeter() As Single
      Return New Line(A, B).Length() + New Line(B, C).Length() + New Line(C, A).Length()
    End Function

    ''' <summary>The number of sides: 3.</summary>
    Public Function SideCount() As Integer
      Return 3
    End Function
  End Structure

  ''' <summary>A polygon: its corners in order. The original has the type but no functions for it, and so does this.</summary>
  Public Class Polygon
    Public ReadOnly Pos As New List(Of Vf2d)
  End Class

  ' Points closer together than Epsilon are the same point: the first of them is kept
  Private Shared Function FilterDuplicatePoints(points As List(Of Vf2d)) As List(Of Vf2d)
    Dim filtered As New List(Of Vf2d)
    For Each point In points
      Dim duplicate = False
      For Each other In filtered
        If Math.Abs(point.x - other.x) < Epsilon AndAlso Math.Abs(point.y - other.y) < Epsilon Then
          duplicate = True
          Exit For
        End If
      Next
      If Not duplicate Then filtered.Add(point)
    Next
    Return filtered
  End Function

  Private Shared Function Clamp01(value As Double) As Double
    Return Math.Min(Math.Max(value, 0.0), 1.0)
  End Function

  Private Shared Function NoPoints() As List(Of Vf2d)
    Return New List(Of Vf2d)
  End Function

  Private Shared Function OnePoint(p As Vf2d) As List(Of Vf2d)
    Return New List(Of Vf2d) From {p}
  End Function

End Class
