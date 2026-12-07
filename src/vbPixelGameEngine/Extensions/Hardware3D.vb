' Port of olcUTIL_Hardware3D v1.01: helpers for the engine's 3D drawing (SetProjection3D, DrawMesh3D): a vector and a matrix, meshes and
' an OBJ loader, rays, and cameras. The world is left handed (x to the right, y up, z away from you), as in the original.
Imports System.Globalization
Imports System.IO

''' <summary>Helpers for the engine's 3D drawing: vectors, matrices, meshes, rays and cameras.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public NotInheritable Class Hardware3D

  Private Sub New()
  End Sub

  Private Const FloatEpsilon As Single = 0.00000011920929F

#Region "Vf3d"

  ''' <summary>A point or direction in 3D.</summary>
  Public Structure Vf3d
    Implements IEquatable(Of Vf3d)

    Public X, Y, Z As Single

    Public Sub New(x As Single, y As Single, z As Single)
      Me.X = x : Me.Y = y : Me.Z = z
    End Sub

    Public ReadOnly Property Mag2 As Single
      Get
        Return X * X + Y * Y + Z * Z
      End Get
    End Property

    Public ReadOnly Property Mag As Single
      Get
        Return CSng(Math.Sqrt(Mag2))
      End Get
    End Property

    ''' <summary>The same direction with a length of 1 (a zero vector stays zero).</summary>
    Public Function Norm() As Vf3d
      Dim m = Mag
      If m = 0.0F Then Return Me
      Return New Vf3d(X / m, Y / m, Z / m)
    End Function

    Public Function Dot(other As Vf3d) As Single
      Return X * other.X + Y * other.Y + Z * other.Z
    End Function

    Public Function Cross(other As Vf3d) As Vf3d
      Return New Vf3d(Y * other.Z - Z * other.Y, Z * other.X - X * other.Z, X * other.Y - Y * other.X)
    End Function

    Public Function Lerp(other As Vf3d, t As Single) As Vf3d
      Return Me * (1.0F - t) + other * t
    End Function

    Public Function Min(other As Vf3d) As Vf3d
      Return New Vf3d(Math.Min(X, other.X), Math.Min(Y, other.Y), Math.Min(Z, other.Z))
    End Function

    Public Function Max(other As Vf3d) As Vf3d
      Return New Vf3d(Math.Max(X, other.X), Math.Max(Y, other.Y), Math.Max(Z, other.Z))
    End Function

    ''' <summary>The three numbers as an array (x, y, z), as the engine's mesh calls take positions.</summary>
    Public Function ToArray() As Single()
      Return {X, Y, Z}
    End Function

    Public Shared Operator +(a As Vf3d, b As Vf3d) As Vf3d
      Return New Vf3d(a.X + b.X, a.Y + b.Y, a.Z + b.Z)
    End Operator

    Public Shared Operator -(a As Vf3d, b As Vf3d) As Vf3d
      Return New Vf3d(a.X - b.X, a.Y - b.Y, a.Z - b.Z)
    End Operator

    Public Shared Operator -(a As Vf3d) As Vf3d
      Return New Vf3d(-a.X, -a.Y, -a.Z)
    End Operator

    Public Shared Operator *(a As Vf3d, k As Single) As Vf3d
      Return New Vf3d(a.X * k, a.Y * k, a.Z * k)
    End Operator

    Public Shared Operator *(k As Single, a As Vf3d) As Vf3d
      Return New Vf3d(a.X * k, a.Y * k, a.Z * k)
    End Operator

    Public Shared Operator /(a As Vf3d, k As Single) As Vf3d
      Return New Vf3d(a.X / k, a.Y / k, a.Z / k)
    End Operator

    Public Shared Operator =(a As Vf3d, b As Vf3d) As Boolean
      Return a.X = b.X AndAlso a.Y = b.Y AndAlso a.Z = b.Z
    End Operator

    Public Shared Operator <>(a As Vf3d, b As Vf3d) As Boolean
      Return Not (a = b)
    End Operator

    Public Overloads Function Equals(other As Vf3d) As Boolean Implements IEquatable(Of Vf3d).Equals
      Return Me = other
    End Function

    Public Overrides Function Equals(obj As Object) As Boolean
      Return TypeOf obj Is Vf3d AndAlso Equals(DirectCast(obj, Vf3d))
    End Function

    Public Overrides Function GetHashCode() As Integer
      Return HashCode.Combine(X, Y, Z)
    End Function

    Public Overrides Function ToString() As String
      Return "(" & X.ToString(CultureInfo.InvariantCulture) & "," & Y.ToString(CultureInfo.InvariantCulture) & "," & Z.ToString(CultureInfo.InvariantCulture) & ")"
    End Function
  End Structure

#End Region

#Region "Mat4"

  ''' <summary>
  ''' A 4x4 matrix, kept column by column as the engine's 3D calls take it (<see cref="ToArray"/>), with the translation in the last
  ''' column. <c>m(column, row)</c> reads one number. A new matrix is the identity.
  ''' </summary>
  Public NotInheritable Class Mat4

    Private ReadOnly m_m(15) As Single

    Public Sub New()
      m_m(0) = 1.0F : m_m(5) = 1.0F : m_m(10) = 1.0F : m_m(15) = 1.0F
    End Sub

    Public Sub New(values As Single())
      If values Is Nothing OrElse values.Length < 16 Then Throw New ArgumentException("A matrix is 16 numbers.", NameOf(values))
      Array.Copy(values, m_m, 16)
    End Sub

    Default Public Property Item(column As Integer, row As Integer) As Single
      Get
        Return m_m(column * 4 + row)
      End Get
      Set(value As Single)
        m_m(column * 4 + row) = value
      End Set
    End Property

    ''' <summary>The 16 numbers, column by column: what <c>SetProjection3D</c> and <c>DrawMesh3D</c> take.</summary>
    Public Function ToArray() As Single()
      Return CType(m_m.Clone(), Single())
    End Function

    Public Shared Function Identity() As Mat4
      Return New Mat4()
    End Function

    Public Shared Function Translation(x As Single, y As Single, z As Single) As Mat4
      Dim r As New Mat4
      r(3, 0) = x : r(3, 1) = y : r(3, 2) = z
      Return r
    End Function

    Public Shared Function Translation(v As Vf3d) As Mat4
      Return Translation(v.X, v.Y, v.Z)
    End Function

    Public Shared Function Scaling(x As Single, y As Single, z As Single) As Mat4
      Dim r As New Mat4
      r(0, 0) = x : r(1, 1) = y : r(2, 2) = z
      Return r
    End Function

    Public Shared Function Scaling(v As Vf3d) As Mat4
      Return Scaling(v.X, v.Y, v.Z)
    End Function

    Public Shared Function RotationX(radians As Single) As Mat4
      Dim r As New Mat4
      Dim c = CSng(Math.Cos(radians)), s = CSng(Math.Sin(radians))
      r(1, 1) = c : r(1, 2) = s : r(2, 1) = -s : r(2, 2) = c
      Return r
    End Function

    ''' <summary>Turns about the y axis (as in the original, the other way round from a right handed world).</summary>
    Public Shared Function RotationY(radians As Single) As Mat4
      Dim r As New Mat4
      Dim c = CSng(Math.Cos(radians)), s = CSng(Math.Sin(radians))
      r(0, 0) = c : r(0, 2) = s : r(2, 0) = -s : r(2, 2) = c
      Return r
    End Function

    Public Shared Function RotationZ(radians As Single) As Mat4
      Dim r As New Mat4
      Dim c = CSng(Math.Cos(radians)), s = CSng(Math.Sin(radians))
      r(0, 0) = c : r(0, 1) = s : r(1, 0) = -s : r(1, 1) = c
      Return r
    End Function

    ''' <summary>
    ''' A perspective projection for the world described above, in the clip space the engine takes (-1 to 1 on every axis). The field of
    ''' view is the vertical angle in radians; the aspect ratio is width over height.
    ''' </summary>
    Public Shared Function Projection(fieldOfView As Single, aspectRatio As Single, nearPlane As Single, farPlane As Single) As Mat4
      Dim f = CSng(1.0 / Math.Tan(fieldOfView * 0.5))
      Dim r As New Mat4
      r(0, 0) = -f / aspectRatio     ' the minus is the left handed world: +x is on the right of the screen
      r(1, 1) = f
      r(2, 2) = (farPlane + nearPlane) / (nearPlane - farPlane)
      r(3, 2) = 2.0F * farPlane * nearPlane / (nearPlane - farPlane)
      r(2, 3) = -1.0F
      r(3, 3) = 0.0F
      Return r
    End Function

    ''' <summary>A matrix that puts something at <paramref name="origin"/> facing <paramref name="target"/>, with its head toward <paramref name="up"/>.</summary>
    Public Shared Function PointAt(origin As Vf3d, target As Vf3d, up As Vf3d) As Mat4
      Dim forward = (target - origin).Norm()
      Dim u = (up - forward * up.Dot(forward)).Norm()
      Dim right = u.Cross(forward)
      Dim r As New Mat4
      r(0, 0) = right.X : r(0, 1) = right.Y : r(0, 2) = right.Z
      r(1, 0) = u.X : r(1, 1) = u.Y : r(1, 2) = u.Z
      r(2, 0) = forward.X : r(2, 1) = forward.Y : r(2, 2) = forward.Z
      r(3, 0) = origin.X : r(3, 1) = origin.Y : r(3, 2) = origin.Z
      Return r
    End Function

    Public Function Transpose() As Mat4
      Dim r As New Mat4
      For c = 0 To 3
        For row = 0 To 3
          r(c, row) = Me(row, c)
        Next
      Next
      Return r
    End Function

    ''' <summary>The inverse of a matrix made only of turns and moves (such as <see cref="PointAt"/>); much quicker than <see cref="Invert"/>.</summary>
    Public Function QuickInvert() As Mat4
      Dim r As New Mat4
      r(0, 0) = Me(0, 0) : r(0, 1) = Me(1, 0) : r(0, 2) = Me(2, 0)
      r(1, 0) = Me(0, 1) : r(1, 1) = Me(1, 1) : r(1, 2) = Me(2, 1)
      r(2, 0) = Me(0, 2) : r(2, 1) = Me(1, 2) : r(2, 2) = Me(2, 2)
      r(3, 0) = -(Me(3, 0) * r(0, 0) + Me(3, 1) * r(1, 0) + Me(3, 2) * r(2, 0))
      r(3, 1) = -(Me(3, 0) * r(0, 1) + Me(3, 1) * r(1, 1) + Me(3, 2) * r(2, 1))
      r(3, 2) = -(Me(3, 0) * r(0, 2) + Me(3, 1) * r(1, 2) + Me(3, 2) * r(2, 2))
      Return r
    End Function

    ''' <summary>The inverse of any matrix, or Nothing if it has none (the original divides by zero).</summary>
    Public Function Invert() As Mat4
      Dim m = m_m
      Dim o(15) As Single
      o(0) = m(5) * m(10) * m(15) - m(5) * m(11) * m(14) - m(9) * m(6) * m(15) + m(9) * m(7) * m(14) + m(13) * m(6) * m(11) - m(13) * m(7) * m(10)
      o(4) = -m(4) * m(10) * m(15) + m(4) * m(11) * m(14) + m(8) * m(6) * m(15) - m(8) * m(7) * m(14) - m(12) * m(6) * m(11) + m(12) * m(7) * m(10)
      o(8) = m(4) * m(9) * m(15) - m(4) * m(11) * m(13) - m(8) * m(5) * m(15) + m(8) * m(7) * m(13) + m(12) * m(5) * m(11) - m(12) * m(7) * m(9)
      o(12) = -m(4) * m(9) * m(14) + m(4) * m(10) * m(13) + m(8) * m(5) * m(14) - m(8) * m(6) * m(13) - m(12) * m(5) * m(10) + m(12) * m(6) * m(9)
      o(1) = -m(1) * m(10) * m(15) + m(1) * m(11) * m(14) + m(9) * m(2) * m(15) - m(9) * m(3) * m(14) - m(13) * m(2) * m(11) + m(13) * m(3) * m(10)
      o(5) = m(0) * m(10) * m(15) - m(0) * m(11) * m(14) - m(8) * m(2) * m(15) + m(8) * m(3) * m(14) + m(12) * m(2) * m(11) - m(12) * m(3) * m(10)
      o(9) = -m(0) * m(9) * m(15) + m(0) * m(11) * m(13) + m(8) * m(1) * m(15) - m(8) * m(3) * m(13) - m(12) * m(1) * m(11) + m(12) * m(3) * m(9)
      o(13) = m(0) * m(9) * m(14) - m(0) * m(10) * m(13) - m(8) * m(1) * m(14) + m(8) * m(2) * m(13) + m(12) * m(1) * m(10) - m(12) * m(2) * m(9)
      o(2) = m(1) * m(6) * m(15) - m(1) * m(7) * m(14) - m(5) * m(2) * m(15) + m(5) * m(3) * m(14) + m(13) * m(2) * m(7) - m(13) * m(3) * m(6)
      o(6) = -m(0) * m(6) * m(15) + m(0) * m(7) * m(14) + m(4) * m(2) * m(15) - m(4) * m(3) * m(14) - m(12) * m(2) * m(7) + m(12) * m(3) * m(6)
      o(10) = m(0) * m(5) * m(15) - m(0) * m(7) * m(13) - m(4) * m(1) * m(15) + m(4) * m(3) * m(13) + m(12) * m(1) * m(7) - m(12) * m(3) * m(5)
      o(14) = -m(0) * m(5) * m(14) + m(0) * m(6) * m(13) + m(4) * m(1) * m(14) - m(4) * m(2) * m(13) - m(12) * m(1) * m(6) + m(12) * m(2) * m(5)
      o(3) = -m(1) * m(6) * m(11) + m(1) * m(7) * m(10) + m(5) * m(2) * m(11) - m(5) * m(3) * m(10) - m(9) * m(2) * m(7) + m(9) * m(3) * m(6)
      o(7) = m(0) * m(6) * m(11) - m(0) * m(7) * m(10) - m(4) * m(2) * m(11) + m(4) * m(3) * m(10) + m(8) * m(2) * m(7) - m(8) * m(3) * m(6)
      o(11) = -m(0) * m(5) * m(11) + m(0) * m(7) * m(9) + m(4) * m(1) * m(11) - m(4) * m(3) * m(9) - m(8) * m(1) * m(7) + m(8) * m(3) * m(5)
      o(15) = m(0) * m(5) * m(10) - m(0) * m(6) * m(9) - m(4) * m(1) * m(10) + m(4) * m(2) * m(9) + m(8) * m(1) * m(6) - m(8) * m(2) * m(5)
      Dim det = m(0) * o(0) + m(1) * o(4) + m(2) * o(8) + m(3) * o(12)
      If det = 0.0F Then Return Nothing
      Dim inv = 1.0F / det
      For i = 0 To 15
        o(i) *= inv
      Next
      Return New Mat4(o)
    End Function

    ''' <summary>Both together: the result moves things as <paramref name="b"/> does, then as <paramref name="a"/> does.</summary>
    Public Shared Operator *(a As Mat4, b As Mat4) As Mat4
      Dim r As New Mat4
      For c = 0 To 3
        For row = 0 To 3
          r(c, row) = a(0, row) * b(c, 0) + a(1, row) * b(c, 1) + a(2, row) * b(c, 2) + a(3, row) * b(c, 3)
        Next
      Next
      Return r
    End Operator

    ''' <summary>Moves a point (what a translation does to it is applied).</summary>
    Public Shared Operator *(a As Mat4, v As Vf3d) As Vf3d
      Return New Vf3d(
        a(0, 0) * v.X + a(1, 0) * v.Y + a(2, 0) * v.Z + a(3, 0),
        a(0, 1) * v.X + a(1, 1) * v.Y + a(2, 1) * v.Z + a(3, 1),
        a(0, 2) * v.X + a(1, 2) * v.Y + a(2, 2) * v.Z + a(3, 2))
    End Operator

    ''' <summary>Turns a direction (a translation does nothing to it).</summary>
    Public Function TransformDirection(v As Vf3d) As Vf3d
      Return New Vf3d(
        Me(0, 0) * v.X + Me(1, 0) * v.Y + Me(2, 0) * v.Z,
        Me(0, 1) * v.X + Me(1, 1) * v.Y + Me(2, 1) * v.Z,
        Me(0, 2) * v.X + Me(1, 2) * v.Y + Me(2, 2) * v.Z)
    End Function

    ''' <summary>Where a point lands on the screen: x and y from -1 to 1 (y up) after projection, and the depth; False if it is behind the camera.</summary>
    Public Function Project(point As Vf3d, ByRef x As Single, ByRef y As Single, ByRef z As Single) As Boolean
      Dim cx = Me(0, 0) * point.X + Me(1, 0) * point.Y + Me(2, 0) * point.Z + Me(3, 0)
      Dim cy = Me(0, 1) * point.X + Me(1, 1) * point.Y + Me(2, 1) * point.Z + Me(3, 1)
      Dim cz = Me(0, 2) * point.X + Me(1, 2) * point.Y + Me(2, 2) * point.Z + Me(3, 2)
      Dim cw = Me(0, 3) * point.X + Me(1, 3) * point.Y + Me(2, 3) * point.Z + Me(3, 3)
      If cw <= 0.0F Then Return False
      x = cx / cw : y = cy / cw : z = cz / cw
      Return True
    End Function
  End Class

#End Region

#Region "Meshes"

  ''' <summary>A shape as lists of corners, side by side: position, normal, texture coordinate and color. What <c>DrawMesh3D</c> takes.</summary>
  Public NotInheritable Class Mesh
    Public ReadOnly Pos As New List(Of Single())      ' x, y, z
    Public ReadOnly Norm As New List(Of Single())     ' x, y, z
    Public ReadOnly UV As New List(Of Single())       ' u, v
    Public ReadOnly Col As New List(Of Pixel)
    Public Layout As DecalStructure = DecalStructure.List

    Public ReadOnly Property VertexCount As Integer
      Get
        Return Pos.Count
      End Get
    End Property

    Public Sub AddVertex(x As Single, y As Single, z As Single, nx As Single, ny As Single, nz As Single, u As Single, v As Single, color As Pixel)
      Pos.Add({x, y, z})
      Norm.Add({nx, ny, nz})
      UV.Add({u, v})
      Col.Add(color)
    End Sub
  End Class

  Private Shared Sub AddFace(m As Mesh, a As Vf3d, b As Vf3d, c As Vf3d, d As Vf3d, nx As Single, ny As Single, nz As Single)
    ' Two triangles, a c b and a d c, counterclockwise as seen from outside (the way round CullMode.CCW keeps), with the texture
    ' running (0,1) (0,0) (1,0) (1,1) over a b c d
    m.AddVertex(a.X, a.Y, a.Z, nx, ny, nz, 0, 1, Presets.White)
    m.AddVertex(c.X, c.Y, c.Z, nx, ny, nz, 1, 0, Presets.White)
    m.AddVertex(b.X, b.Y, b.Z, nx, ny, nz, 0, 0, Presets.White)
    m.AddVertex(a.X, a.Y, a.Z, nx, ny, nz, 0, 1, Presets.White)
    m.AddVertex(d.X, d.Y, d.Z, nx, ny, nz, 1, 1, Presets.White)
    m.AddVertex(c.X, c.Y, c.Z, nx, ny, nz, 1, 0, Presets.White)
  End Sub

  ''' <summary>A box from the origin (or from a corner, with the overload that takes an offset) to that plus <paramref name="size"/>: 6 sides, 36 corners, each side with the whole texture. Its triangles run counterclockwise as seen from outside, so <c>CullMode.CCW</c> hides only the inside.</summary>
  Public Shared Function CreateCube(size As Vf3d) As Mesh
    Return CreateCube(size, New Vf3d(0, 0, 0))
  End Function

  Public Shared Function CreateCube(size As Vf3d, offset As Vf3d) As Mesh
    Dim v0 = New Vf3d(0, 0, 0) + offset
    Dim v1 = New Vf3d(0, size.Y, 0) + offset
    Dim v2 = New Vf3d(size.X, size.Y, 0) + offset
    Dim v3 = New Vf3d(size.X, 0, 0) + offset
    Dim v4 = New Vf3d(0, 0, size.Z) + offset
    Dim v5 = New Vf3d(0, size.Y, size.Z) + offset
    Dim v6 = New Vf3d(size.X, size.Y, size.Z) + offset
    Dim v7 = New Vf3d(size.X, 0, size.Z) + offset
    Dim m As New Mesh
    AddFace(m, v0, v1, v2, v3, 0, 0, -1)     ' south
    AddFace(m, v3, v2, v6, v7, 1, 0, 0)      ' east
    AddFace(m, v7, v6, v5, v4, 0, 0, 1)      ' north
    AddFace(m, v4, v5, v1, v0, -1, 0, 0)     ' west
    AddFace(m, v1, v5, v6, v2, 0, 1, 0)      ' top
    AddFace(m, v7, v4, v0, v3, 0, -1, 0)     ' bottom
    Return m
  End Function

  ''' <summary>
  ''' A cube from 0 to 1 whose sides take their pictures from one texture laid out as a cross (a 4 by 3 grid of squares: the top above
  ''' the south side, the bottom below it, and west, south, east and north in a row), so a test texture shows which side is which.
  ''' </summary>
  Public Shared Function CreateSanityCube() As Mesh
    Dim m As New Mesh
    Dim side = Sub(p As Single()(), n As Single(), u0 As Single, v0 As Single)
                 ' p: four corners (a, b, c, d) as for a face; the picture square starts at (u0, v0) and is a quarter wide
                 Dim w = 0.25F
                 Dim uv As Single()() = {New Single() {u0, v0 + w}, New Single() {u0 + w, v0 + w}, New Single() {u0 + w, v0}, New Single() {u0, v0}}
                 For Each i In {0, 1, 2, 0, 2, 3}
                   m.AddVertex(p(i)(0), p(i)(1), p(i)(2), n(0), n(1), n(2), uv(i)(0), uv(i)(1), Presets.White)
                 Next
               End Sub
    side({New Single() {0, 0, 0}, New Single() {1, 0, 0}, New Single() {1, 1, 0}, New Single() {0, 1, 0}}, {0, 0, -1}, 0.25F, 0.25F)   ' south
    side({New Single() {1, 0, 0}, New Single() {1, 0, 1}, New Single() {1, 1, 1}, New Single() {1, 1, 0}}, {1, 0, 0}, 0.5F, 0.25F)      ' east
    side({New Single() {1, 0, 1}, New Single() {0, 0, 1}, New Single() {0, 1, 1}, New Single() {1, 1, 1}}, {0, 0, 1}, 0.75F, 0.25F)     ' north
    side({New Single() {0, 0, 1}, New Single() {0, 0, 0}, New Single() {0, 1, 0}, New Single() {0, 1, 1}}, {-1, 0, 0}, 0.0F, 0.25F)    ' west
    side({New Single() {0, 1, 0}, New Single() {1, 1, 0}, New Single() {1, 1, 1}, New Single() {0, 1, 1}}, {0, 1, 0}, 0.25F, 0.0F)      ' top
    side({New Single() {0, 0, 1}, New Single() {1, 0, 1}, New Single() {1, 0, 0}, New Single() {0, 0, 0}}, {0, -1, 0}, 0.25F, 0.5F)     ' bottom
    Return m
  End Function

  ''' <summary>
  ''' Reads a Wavefront OBJ file (positions, texture coordinates, normals and faces, with any mix of <c>v</c>, <c>v/vt</c>, <c>v//vn</c>
  ''' and <c>v/vt/vn</c>, and negative indices). Faces with more than three corners are cut into triangles. Like the original it flips the
  ''' x axis for the left handed world and the v of the texture. Nothing if the file cannot be read.
  ''' </summary>
  Public Shared Function LoadObj(path As String) As Mesh
    If Not File.Exists(path) Then Return Nothing
    Try
      Return ParseObj(File.ReadLines(path))
    Catch ex As IOException
      Return Nothing
    End Try
  End Function

  ''' <summary>The same from the lines of the file.</summary>
  Public Shared Function ParseObj(lines As IEnumerable(Of String)) As Mesh
    Dim verts As New List(Of Vf3d), norms As New List(Of Vf3d), texs As New List(Of Single())
    Dim m As New Mesh
    For Each raw In lines
      Dim line = raw.Trim()
      If line.Length = 0 OrElse line(0) = "#"c Then Continue For
      Dim t = line.Split({" "c, ControlChars.Tab}, StringSplitOptions.RemoveEmptyEntries)
      Select Case t(0)
        Case "v"
          If t.Length >= 4 Then verts.Add(New Vf3d(-ParseF(t(1)), ParseF(t(2)), ParseF(t(3))))
        Case "vn"
          If t.Length >= 4 Then norms.Add(New Vf3d(-ParseF(t(1)), ParseF(t(2)), ParseF(t(3))))
        Case "vt"
          If t.Length >= 3 Then texs.Add({ParseF(t(1)), 1.0F - ParseF(t(2))})
        Case "f"
          Dim corners As New List(Of Integer())
          For i = 1 To t.Length - 1
            Dim parts = t(i).Split("/"c)
            corners.Add({ObjIndex(parts, 0, verts.Count), ObjIndex(parts, 1, texs.Count), ObjIndex(parts, 2, norms.Count)})
          Next
          For i = 1 To corners.Count - 2
            For Each c In {corners(0), corners(i), corners(i + 1)}
              Dim p = If(c(0) >= 0, verts(c(0)), New Vf3d(0, 0, 0))
              Dim n = If(c(2) >= 0, norms(c(2)), New Vf3d(0, 0, 0))
              Dim uv = If(c(1) >= 0, texs(c(1)), New Single() {0, 0})
              m.AddVertex(p.X, p.Y, p.Z, n.X, n.Y, n.Z, uv(0), uv(1), Presets.White)
            Next
          Next
      End Select
    Next
    Return m
  End Function

  Private Shared Function ParseF(s As String) As Single
    Return Single.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture)
  End Function

  ' The zero based index of part i of a face corner, or -1 when it is missing or out of range. Negative numbers count from the end.
  Private Shared Function ObjIndex(parts As String(), i As Integer, count As Integer) As Integer
    If i >= parts.Length OrElse parts(i).Length = 0 Then Return -1
    Dim n As Integer
    If Not Integer.TryParse(parts(i), NumberStyles.Integer, CultureInfo.InvariantCulture, n) Then Return -1
    Dim idx = If(n < 0, count + n, n - 1)
    Return If(idx >= 0 AndAlso idx < count, idx, -1)
  End Function

#End Region

#Region "Rays"

  ''' <summary>Where a ray hit something and how far along its direction that was (in steps of the direction's length).</summary>
  Public Structure RayHit
    Public Point As Vf3d
    Public T As Single
    ''' <summary>For a hit on a mesh: the index of the first corner of the triangle that was hit.</summary>
    Public Triangle As Integer
  End Structure

  ''' <summary>Where a ray meets a triangle in front of it, or Nothing.</summary>
  Public Shared Function RayVsTriangle(origin As Vf3d, direction As Vf3d, a As Vf3d, b As Vf3d, c As Vf3d) As RayHit?
    Dim e1 = b - a
    Dim e2 = c - a
    Dim rayCrossE2 = direction.Cross(e2)
    Dim det = e1.Dot(rayCrossE2)
    If det > -FloatEpsilon AndAlso det < FloatEpsilon Then Return Nothing
    Dim invDet = 1.0F / det
    Dim s = origin - a
    Dim u = invDet * s.Dot(rayCrossE2)
    If (u < 0 AndAlso Math.Abs(u) > FloatEpsilon) OrElse (u > 1 AndAlso Math.Abs(u - 1) > FloatEpsilon) Then Return Nothing
    Dim sCrossE1 = s.Cross(e1)
    Dim v = invDet * direction.Dot(sCrossE1)
    If (v < 0 AndAlso Math.Abs(v) > FloatEpsilon) OrElse (u + v > 1 AndAlso Math.Abs(u + v - 1) > FloatEpsilon) Then Return Nothing
    Dim t = invDet * e2.Dot(sCrossE1)
    If t <= FloatEpsilon Then Return Nothing
    Return New RayHit With {.Point = origin + direction * t, .T = t}
  End Function

  ''' <summary>Where a ray meets an endless plane (through <paramref name="planePoint"/>, facing <paramref name="planeNormal"/>) in front of it, or Nothing (the original also gave points behind the ray).</summary>
  Public Shared Function RayVsPlane(origin As Vf3d, direction As Vf3d, planePoint As Vf3d, planeNormal As Vf3d) As RayHit?
    Dim denominator = direction.Dot(planeNormal)
    If denominator > -FloatEpsilon AndAlso denominator < FloatEpsilon Then Return Nothing
    Dim t = (planePoint - origin).Dot(planeNormal) / denominator
    If t < 0.0F Then Return Nothing
    Return New RayHit With {.Point = origin + direction * t, .T = t}
  End Function

  ''' <summary>Every triangle of a mesh a ray goes through, nearest first when <paramref name="sort"/> is true. Lists, fans and strips are all handled.</summary>
  Public Shared Function RayVsMesh(origin As Vf3d, direction As Vf3d, mesh As Mesh, Optional sort As Boolean = True) As List(Of RayHit)
    Dim hits As New List(Of RayHit)
    Dim pos = mesh.Pos
    Dim point = Function(i As Integer) New Vf3d(pos(i)(0), pos(i)(1), pos(i)(2))
    Dim test = Sub(i0 As Integer, i1 As Integer, i2 As Integer)
                 Dim hit = RayVsTriangle(origin, direction, point(i0), point(i1), point(i2))
                 If hit.HasValue Then
                   Dim h = hit.Value
                   h.Triangle = i0
                   hits.Add(h)
                 End If
               End Sub
    Select Case mesh.Layout
      Case DecalStructure.List
        For i = 0 To pos.Count - 3 Step 3
          test(i, i + 1, i + 2)
        Next
      Case DecalStructure.Fan
        For i = 1 To pos.Count - 2
          test(0, i, i + 1)
        Next
      Case DecalStructure.Strip
        For i = 0 To pos.Count - 3
          If i Mod 2 = 0 Then test(i, i + 1, i + 2) Else test(i + 1, i, i + 2)
        Next
    End Select
    If sort Then hits.Sort(Function(a, b) a.T.CompareTo(b.T))
    Return hits
  End Function

#End Region

#Region "Cameras"

  ''' <summary>
  ''' A camera: where it is and what it looks at, and the view and projection matrices that follow, ready for the engine:
  ''' <c>SetProjection3D(camera.Projection.ToArray())</c> and <c>camera.View * model</c> as the model view of a mesh.
  ''' Call <see cref="Update"/> after changing anything, before reading <see cref="View"/>.
  ''' </summary>
  Public Class Camera3D

    Protected m_position As New Vf3d(0, 0, 0)
    Protected m_target As New Vf3d(0, 0, 1)
    Protected m_viewBack As Vf3d = New Vf3d(0, 0, -1)    ' points from the target to the camera
    Protected m_viewUp As Vf3d = New Vf3d(0, 1, 0)
    Protected m_viewRight As Vf3d = New Vf3d(-1, 0, 0)
    Protected m_view As New Mat4
    Protected m_viewInverse As New Mat4
    Protected m_projection As Mat4
    Protected m_projectionInverse As Mat4
    Protected m_screenSize As New Vi2d(4, 3)
    Protected m_fieldOfView As Single = CSng(Math.PI / 3.0)
    Protected m_aspectRatio As Single = 4.0F / 3.0F
    Protected m_nearPlane As Single = 0.1F
    Protected m_farPlane As Single = 1000.0F
    Protected ReadOnly AxisUp As New Vf3d(0, 1, 0)

    Public Sub New()
      RegenerateProjection()
      Update()
    End Sub

    Public Property Position As Vf3d
      Get
        Return m_position
      End Get
      Set(value As Vf3d)
        m_position = value
      End Set
    End Property

    Public Property Target As Vf3d
      Get
        Return m_target
      End Get
      Set(value As Vf3d)
        m_target = value
      End Set
    End Property

    ''' <summary>The vertical field of view in radians (60 degrees to begin with).</summary>
    Public Property FieldOfView As Single
      Get
        Return m_fieldOfView
      End Get
      Set(value As Single)
        m_fieldOfView = value
        RegenerateProjection()
      End Set
    End Property

    ''' <summary>The size of the screen, for the aspect ratio and for <see cref="ScreenRay"/>.</summary>
    Public Property ScreenSize As Vi2d
      Get
        Return m_screenSize
      End Get
      Set(value As Vi2d)
        m_screenSize = value
        m_aspectRatio = value.x / CSng(Math.Max(1, value.y))
        RegenerateProjection()
      End Set
    End Property

    Public ReadOnly Property NearPlane As Single
      Get
        Return m_nearPlane
      End Get
    End Property

    Public ReadOnly Property FarPlane As Single
      Get
        Return m_farPlane
      End Get
    End Property

    Public Sub SetClippingPlanes(nearPlane As Single, farPlane As Single)
      m_nearPlane = nearPlane
      m_farPlane = farPlane
      RegenerateProjection()
    End Sub

    Public ReadOnly Property Projection As Mat4
      Get
        Return m_projection
      End Get
    End Property

    ''' <summary>Takes the world to what the camera sees. Up to date after <see cref="Update"/>.</summary>
    Public ReadOnly Property View As Mat4
      Get
        Return m_view
      End Get
    End Property

    ''' <summary>The direction the camera's head points.</summary>
    Public ReadOnly Property ViewUp As Vf3d
      Get
        Return m_viewUp
      End Get
    End Property

    ''' <summary>The direction to the camera's right.</summary>
    Public ReadOnly Property ViewRight As Vf3d
      Get
        Return -m_viewRight
      End Get
    End Property

    ''' <summary>The direction the camera looks.</summary>
    Public ReadOnly Property ViewForward As Vf3d
      Get
        Return -m_viewBack
      End Get
    End Property

    Protected Sub RegenerateProjection()
      m_projection = Mat4.Projection(m_fieldOfView, m_aspectRatio, m_nearPlane, m_farPlane)
      m_projectionInverse = m_projection.Invert()
    End Sub

    ''' <summary>Works the axes and the view matrix out from the position, target and up.</summary>
    Protected Sub RegenerateView()
      m_viewBack = (m_position - m_target).Norm()
      m_viewUp = (AxisUp - m_viewBack * AxisUp.Dot(m_viewBack)).Norm()
      m_viewRight = m_viewUp.Cross(m_viewBack)
      m_viewInverse = New Mat4
      m_viewInverse(0, 0) = m_viewRight.X : m_viewInverse(0, 1) = m_viewRight.Y : m_viewInverse(0, 2) = m_viewRight.Z
      m_viewInverse(1, 0) = m_viewUp.X : m_viewInverse(1, 1) = m_viewUp.Y : m_viewInverse(1, 2) = m_viewUp.Z
      m_viewInverse(2, 0) = m_viewBack.X : m_viewInverse(2, 1) = m_viewBack.Y : m_viewInverse(2, 2) = m_viewBack.Z
      m_viewInverse(3, 0) = m_position.X : m_viewInverse(3, 1) = m_position.Y : m_viewInverse(3, 2) = m_position.Z
      m_view = m_viewInverse.QuickInvert()
    End Sub

    Public Overridable Sub Update()
      RegenerateView()
    End Sub

    ''' <summary>
    ''' The direction (length 1) of the line from the camera through a point of the screen, in the world: for finding what is under the mouse,
    ''' with <see cref="RayVsMesh"/> from <see cref="Position"/>. Needs <see cref="Update"/> to have run.
    ''' </summary>
    Public Function ScreenRay(screenPos As Vf2d) As Vf3d
      Dim ndcX = 2.0F * screenPos.x / m_screenSize.x - 1.0F
      Dim ndcY = 1.0F - 2.0F * screenPos.y / m_screenSize.y
      ' A point on the far plane, taken back into the view; only its direction matters
      Dim p = m_projectionInverse
      Dim vx = p(0, 0) * ndcX + p(1, 0) * ndcY + p(2, 0) + p(3, 0)
      Dim vy = p(0, 1) * ndcX + p(1, 1) * ndcY + p(2, 1) + p(3, 1)
      Dim vz = p(0, 2) * ndcX + p(1, 2) * ndcY + p(2, 2) + p(3, 2)
      Dim vw = p(0, 3) * ndcX + p(1, 3) * ndcY + p(2, 3) + p(3, 3)
      If vw < 0.0F Then
        vx = -vx : vy = -vy : vz = -vz
      End If
      Return m_viewInverse.TransformDirection(New Vf3d(vx, vy, vz)).Norm()
    End Function
  End Class

  ''' <summary>A camera that walks about and turns on the spot, as in a first person game.</summary>
  Public Class Camera3DSimpleFPS
    Inherits Camera3D

    Private m_heading As Single = CSng(Math.PI * 0.5)

    ''' <summary>Which way it faces on the ground, in radians: pi/2 is along +z.</summary>
    Public Property Heading As Single
      Get
        Return m_heading
      End Get
      Set(value As Single)
        m_heading = Wrap(value)
      End Set
    End Property

    Private Shared Function Wrap(a As Single) As Single
      Dim full = CSng(Math.PI * 2.0)
      a = a Mod full
      If a < 0 Then a += full
      Return a
    End Function

    Public Sub Forwards(distance As Single)
      m_position += ViewForward * distance
    End Sub

    Public Sub Backwards(distance As Single)
      m_position -= ViewForward * distance
    End Sub

    Public Sub Upwards(distance As Single)
      m_position += ViewUp * distance
    End Sub

    Public Sub Downwards(distance As Single)
      m_position -= ViewUp * distance
    End Sub

    Public Sub StrafeLeft(distance As Single)
      m_position -= ViewRight * distance
    End Sub

    Public Sub StrafeRight(distance As Single)
      m_position += ViewRight * distance
    End Sub

    Public Sub TurnLeft(radians As Single)
      Heading += radians
    End Sub

    Public Sub TurnRight(radians As Single)
      Heading -= radians
    End Sub

    Public Overrides Sub Update()
      m_target = m_position + New Vf3d(CSng(Math.Cos(m_heading)), 0.0F, CSng(Math.Sin(m_heading)))
      MyBase.Update()
    End Sub
  End Class

  ''' <summary>
  ''' A camera that circles its target at a distance: <see cref="Spin"/> it with a mouse drag, <see cref="Zoom"/> it, <see cref="Pan"/> it. Its
  ''' <see cref="Position"/> is worked out by <see cref="Update"/> from the direction it was already in. The spin follows the gesture of
  ''' the turning trackball camera of p5.js.
  ''' </summary>
  Public Class Camera3DOrbit
    Inherits Camera3D

    Private m_radius As Single = 10.0F
    Private m_spin As Vf2d

    ''' <summary>How far the camera is from its target.</summary>
    Public Property Distance As Single
      Get
        Return m_radius
      End Get
      Set(value As Single)
        m_radius = Math.Max(0.0001F, value)
      End Set
    End Property

    ''' <summary>Makes the distance a number of times what it was (below 1 to come closer).</summary>
    Public Sub Zoom(factor As Single)
      Distance = m_radius * factor
    End Sub

    ''' <summary>Moves the target and camera together by a movement of the picture, in world units per unit of distance (the original's form).</summary>
    Public Sub Pan(screenMoved As Vf3d)
      m_target -= screenMoved * m_radius
      m_position -= screenMoved * m_radius
    End Sub

    ''' <summary>Moves the target and camera together so a point of the scene follows the mouse: the pixels the mouse moved.</summary>
    Public Sub Pan(pixelsMoved As Vf2d)
      Dim perPixel = 2.0F * CSng(Math.Tan(m_fieldOfView * 0.5)) / Math.Max(1, m_screenSize.y)
      Pan(ViewRight * (pixelsMoved.x * perPixel) - ViewUp * (pixelsMoved.y * perPixel))
    End Sub

    ''' <summary>Turns the camera about its target by a mouse drag in pixels. Taken on the next <see cref="Update"/> and then used up (the original keeps turning until it is told zero).</summary>
    Public Sub Spin(pixelsMoved As Vf2d)
      m_spin = New Vf2d(m_spin.x + 2.0F * pixelsMoved.x / m_screenSize.x * m_aspectRatio, m_spin.y + 2.0F * pixelsMoved.y / m_screenSize.y * m_aspectRatio)
    End Sub

    Public Overrides Sub Update()
      Dim forward = (m_position - m_target).Norm()
      If forward.Mag2 = 0.0F Then forward = New Vf3d(0, 0, -1)
      Dim up = (AxisUp - forward * AxisUp.Dot(forward)).Norm()
      Dim right = up.Cross(forward)

      ' The drag turned into a turn about an axis through the camera
      Dim direction = CSng(-Math.Atan2(m_spin.y, m_spin.x))
      Dim magnitude = CSng(Math.Sqrt(m_spin.x * m_spin.x + m_spin.y * m_spin.y))
      Dim rotation = up * CSng(Math.Sin(direction)) - right * CSng(Math.Cos(direction))
      m_spin = New Vf2d(0, 0)

      ' Panning: forward is normal and a right angle to the rotation, so the new direction is a mix of the two
      Dim s = CSng(Math.Sin(magnitude))
      Dim c = CSng(Math.Cos(magnitude))
      Dim moved = (forward * c - rotation * s).Norm()
      m_position = m_target + moved * m_radius
      RegenerateView()
    End Sub
  End Class

#End Region

End Class
