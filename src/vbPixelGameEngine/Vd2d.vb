Public Structure Vd2d

  Public x As Double
  Public y As Double

  Public Sub New(x As Double, y As Double)
    Me.x = x
    Me.y = y
  End Sub

  Public Sub New(v As Vd2d)
    x = v.x
    y = v.y
  End Sub

  Public Function Mag() As Double
    Return Math.Sqrt(x * x + y * y)
  End Function

  ''' <summary>The area of a rectangle of this size: x times y.</summary>
  Public Function Area() As Double
    Return x * y
  End Function

  Public Function Mag2() As Double
    Return x * x + y * y
  End Function

  Public Function Norm() As Vd2d
    Dim m = Mag()
    Dim r = If(m <> 0, CDbl(1 / m), 0)
    Return New Vd2d(x * r, y * r)
  End Function

  Public Function Perp() As Vd2d
    Return New Vd2d(-y, x)
  End Function

  Public Function Floor() As Vd2d
    Return New Vd2d(Math.Floor(x), Math.Floor(y))
  End Function

  Public Function Ceil() As Vd2d
    Return New Vd2d(Math.Ceiling(x), Math.Ceiling(y))
  End Function

  ''' <summary>Each part rounded to the nearest whole number; a half goes away from zero (2.5 is 3, -2.5 is -3).</summary>
  Public Function Round() As Vd2d
    Return New Vd2d(Math.Round(x, MidpointRounding.AwayFromZero), Math.Round(y, MidpointRounding.AwayFromZero))
  End Function

  ''' <summary>Each part made positive.</summary>
  Public Function Abs() As Vd2d
    Return New Vd2d(Math.Abs(x), Math.Abs(y))
  End Function

  Public Function [Max](v As Vd2d) As Vd2d
    Return New Vd2d(Math.Max(x, v.x), Math.Max(y, v.y))
  End Function

  Public Function [Min](v As Vd2d) As Vd2d
    Return New Vd2d(Math.Min(x, v.x), Math.Min(y, v.y))
  End Function

  Public Function Cart() As Vd2d
    Return New Vd2d(Math.Cos(y) * x, Math.Sin(y) * x)
  End Function

  Public Function Polar() As Vd2d
    Return New Vd2d(Mag(), Math.Atan2(y, x))
  End Function

  Public Function Clamp(v1 As Vd2d, v2 As Vd2d) As Vd2d
    Return [Max](v1).Min(v2)
  End Function

  Public Function Lerp(v1 As Vd2d, t As Double) As Vd2d
    Return Me * CDbl(1.0 - t) + (v1 * CDbl(t))
  End Function

  Public Function Dot(rhs As Vd2d) As Double
    Return x * rhs.x + y * rhs.y
  End Function

  ''' <summary>Taking this vector as one that hits a surface, the vector that bounces off it: this - 2 (this . normal) normal. The normal should have length 1.</summary>
  Public Function Reflect(normal As Vd2d) As Vd2d
    Return Me - normal * (2.0 * Dot(normal))
  End Function

  Public Function Cross(rhs As Vd2d) As Double
    Return x * rhs.y - y * rhs.x
  End Function

  Public Shared Operator +(lhs As Vd2d, rhs As Vd2d) As Vd2d
    Return New Vd2d(lhs.x + rhs.x, lhs.y + rhs.y)
  End Operator

  Public Shared Operator +(left As Vd2d, right As Double) As Vd2d
    Return New Vd2d(left.x + right, left.y + right)
  End Operator

  Public Shared Operator +(left As Double, right As Vd2d) As Vd2d
    Return New Vd2d(right.x + left, right.y + left)
  End Operator

  Public Shared Operator +(left As Vd2d, right As Vi2d) As Vd2d
    Return New Vd2d(left.x + right.x, left.y + right.y)
  End Operator

  Public Shared Operator -(left As Vd2d, right As Vd2d) As Vd2d
    Return New Vd2d(left.x - right.x, left.y - right.y)
  End Operator

  Public Shared Operator -(left As Vd2d, right As Vi2d) As Vd2d
    Return New Vd2d(left.x - right.x, left.y - right.y)
  End Operator

  Public Shared Operator *(left As Vd2d, right As Double) As Vd2d
    Return New Vd2d(left.x * right, left.y * right)
  End Operator

  Public Shared Operator *(left As Double, right As Vd2d) As Vd2d
    Return New Vd2d(right.x * left, right.y * left)
  End Operator

  Public Shared Operator *(left As Vd2d, right As Vd2d) As Vd2d
    Return New Vd2d(left.x * right.x, left.y * right.y)
  End Operator

  Public Shared Operator /(left As Vd2d, right As Double) As Vd2d
    Return New Vd2d(left.x / right, left.y / right)
  End Operator

  Public Shared Operator /(left As Vd2d, right As Vd2d) As Vd2d
    Return New Vd2d(left.x / right.x, left.y / right.y)
  End Operator

  Public Shared Operator +(lhs As Vd2d) As Vd2d
    Return New Vd2d(+lhs.x, +lhs.y)
  End Operator

  Public Shared Operator -(lhs As Vd2d) As Vd2d
    Return New Vd2d(-lhs.x, -lhs.y)
  End Operator

  Public Shared Operator =(lhs As Vd2d, rhs As Vd2d) As Boolean
    Return (lhs.x = rhs.x AndAlso lhs.y = rhs.y)
  End Operator

  Public Shared Operator <>(lhs As Vd2d, rhs As Vd2d) As Boolean
    Return (lhs.x <> rhs.x OrElse lhs.y <> rhs.y)
  End Operator

  Default Public Property Item(index As Integer) As Double
    Get
      Select Case index
        Case 0 : Return x
        Case 1 : Return y
        Case Else : Throw New IndexOutOfRangeException("Index must be 0 (x) or 1 (y).")
      End Select
    End Get
    Set(value As Double)
      Select Case index
        Case 0 : x = value
        Case 1 : y = value
        Case Else : Throw New IndexOutOfRangeException("Index must be 0 (x) or 1 (y).")
      End Select
    End Set
  End Property

  Public Shared Operator /(left As Double, right As Vd2d) As Vd2d
    Return New Vd2d(left / right.x, left / right.y)
  End Operator

  Public Function Str() As String
    Return $"({x},{y})"
  End Function

  Public Overrides Function ToString() As String
    Return Str()
  End Function

  Public Shared Narrowing Operator CType(v As Vd2d) As Vi2d
    Return New Vi2d(CInt(Fix(v.x)), CInt(Fix(v.y)))
  End Operator

  Public Shared Narrowing Operator CType(v As Vd2d) As Vf2d
    Return New Vf2d(CSng(v.x), CSng(v.y))
  End Operator

  Public Shared Widening Operator CType(v As Vi2d) As Vd2d
    Return New Vd2d(v.x, v.y)
  End Operator

  Public Shared Widening Operator CType(v As Vf2d) As Vd2d
    Return New Vd2d(v.x, v.y)
  End Operator

End Structure
