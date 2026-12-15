Public Structure Vf2d

  Public x As Single
  Public y As Single

  Public Sub New(x As Single, y As Single)
    Me.x = x
    Me.y = y
  End Sub

  Public Sub New(v As Vf2d)
    x = v.x
    y = v.y
  End Sub

  Public Function Mag() As Single
    Return MathF.Sqrt(x * x + y * y)
  End Function

  ''' <summary>The area of a rectangle of this size: x times y.</summary>
  Public Function Area() As Single
    Return x * y
  End Function

  Public Function Mag2() As Single
    Return x * x + y * y
  End Function

  Public Function Norm() As Vf2d
    Dim m = Mag()
    Dim r = If(m <> 0, CSng(1 / m), 0)
    Return New Vf2d(x * r, y * r)
  End Function

  Public Function Perp() As Vf2d
    Return New Vf2d(-y, x)
  End Function

  Public Function Floor() As Vf2d
    Return New Vf2d(MathF.Floor(x), MathF.Floor(y))
  End Function

  Public Function Ceil() As Vf2d
    Return New Vf2d(MathF.Ceiling(x), MathF.Ceiling(y))
  End Function

  ''' <summary>Each part rounded to the nearest whole number; a half goes away from zero (2.5 is 3, -2.5 is -3).</summary>
  Public Function Round() As Vf2d
    Return New Vf2d(MathF.Round(x, MidpointRounding.AwayFromZero), MathF.Round(y, MidpointRounding.AwayFromZero))
  End Function

  ''' <summary>Each part made positive.</summary>
  Public Function Abs() As Vf2d
    Return New Vf2d(MathF.Abs(x), MathF.Abs(y))
  End Function

  Public Function [Max](v As Vf2d) As Vf2d
    Return New Vf2d(MathF.Max(x, v.x), MathF.Max(y, v.y))
  End Function

  Public Function [Min](v As Vf2d) As Vf2d
    Return New Vf2d(MathF.Min(x, v.x), MathF.Min(y, v.y))
  End Function

  Public Function Cart() As Vf2d
    Return New Vf2d(MathF.Cos(y) * x, MathF.Sin(y) * x)
  End Function

  Public Function Polar() As Vf2d
    Return New Vf2d(Mag(), MathF.Atan2(y, x))
  End Function

  Public Function Clamp(v1 As Vf2d, v2 As Vf2d) As Vf2d
    Return [Max](v1).Min(v2)
  End Function

  Public Function Lerp(v1 As Vf2d, t As Double) As Vf2d
    Return Me * CSng(1.0 - t) + (v1 * CSng(t))
  End Function

  Public Function Dot(rhs As Vf2d) As Single
    Return x * rhs.x + y * rhs.y
  End Function

  Public Function Cross(rhs As Vf2d) As Single
    Return x * rhs.y - y * rhs.x
  End Function

  ''' <summary>Taking this vector as one that hits a surface, the vector that bounces off it: this - 2 (this . normal) normal. The normal should have length 1.</summary>
  Public Function Reflect(normal As Vf2d) As Vf2d
    Return Me - normal * (2.0F * Dot(normal))
  End Function

  Public Shared Operator +(lhs As Vf2d, rhs As Vf2d) As Vf2d
    Return New Vf2d(lhs.x + rhs.x, lhs.y + rhs.y)
  End Operator

  Public Shared Operator +(left As Vf2d, right As Single) As Vf2d
    Return New Vf2d(left.x + right, left.y + right)
  End Operator

  Public Shared Operator +(left As Single, right As Vf2d) As Vf2d
    Return New Vf2d(right.x + left, right.y + left)
  End Operator

  Public Shared Operator +(left As Vf2d, right As Vi2d) As Vf2d
    Return New Vf2d(left.x + right.x, left.y + right.y)
  End Operator

  Public Shared Operator -(left As Vf2d, right As Vf2d) As Vf2d
    Return New Vf2d(left.x - right.x, left.y - right.y)
  End Operator

  Public Shared Operator -(left As Vf2d, right As Vi2d) As Vf2d
    Return New Vf2d(left.x - right.x, left.y - right.y)
  End Operator

  Public Shared Operator *(left As Vf2d, right As Single) As Vf2d
    Return New Vf2d(left.x * right, left.y * right)
  End Operator

  Public Shared Operator *(left As Single, right As Vf2d) As Vf2d
    Return New Vf2d(right.x * left, right.y * left)
  End Operator

  Public Shared Operator *(left As Vf2d, right As Vf2d) As Vf2d
    Return New Vf2d(left.x * right.x, left.y * right.y)
  End Operator

  Public Shared Operator /(left As Vf2d, right As Single) As Vf2d
    Return New Vf2d(left.x / right, left.y / right)
  End Operator

  Public Shared Operator /(left As Vf2d, right As Vf2d) As Vf2d
    Return New Vf2d(left.x / right.x, left.y / right.y)
  End Operator

  Public Shared Operator +(lhs As Vf2d) As Vf2d
    Return New Vf2d(+lhs.x, +lhs.y)
  End Operator

  Public Shared Operator -(lhs As Vf2d) As Vf2d
    Return New Vf2d(-lhs.x, -lhs.y)
  End Operator

  Public Shared Operator =(lhs As Vf2d, rhs As Vf2d) As Boolean
    Return (lhs.x = rhs.x AndAlso lhs.y = rhs.y)
  End Operator

  Public Shared Operator <>(lhs As Vf2d, rhs As Vf2d) As Boolean
    Return (lhs.x <> rhs.x OrElse lhs.y <> rhs.y)
  End Operator

  Default Public Property Item(index As Integer) As Single
    Get
      Select Case index
        Case 0 : Return x
        Case 1 : Return y
        Case Else : Throw New IndexOutOfRangeException("Index must be 0 (x) or 1 (y).")
      End Select
    End Get
    Set(value As Single)
      Select Case index
        Case 0 : x = value
        Case 1 : y = value
        Case Else : Throw New IndexOutOfRangeException("Index must be 0 (x) or 1 (y).")
      End Select
    End Set
  End Property

  Public Shared Operator /(left As Single, right As Vf2d) As Vf2d
    Return New Vf2d(left / right.x, left / right.y)
  End Operator

  Public Function Str() As String
    Return $"({x},{y})"
  End Function

  Public Overrides Function ToString() As String
    Return Str()
  End Function

  Public Shared Widening Operator CType(v As Vf2d) As Vi2d
    Return New Vi2d(CInt(Fix(v.x)), CInt(Fix(v.y)))
  End Operator

End Structure
