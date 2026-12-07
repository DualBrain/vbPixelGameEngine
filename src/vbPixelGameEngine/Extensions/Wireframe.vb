Imports VbPixelGameEngine.PixelGameEngine

' Port of olcPGEX_Wireframe v1.0: hierarchical 2D wireframe models.
'
' A Model owns a polygon outline (a Mesh), a local position and rotation, and any number of
' child models. UpdateInWorld walks the hierarchy and computes every world-space point,
' DrawModel draws the result. Needs nothing from 1.24 beyond DrawLine and FillCircle.
'
' DrawModel takes anything that implements IWireRenderer; the overloads that take a
' PixelGameEngine (or none, when called from an extension) draw straight to the screen.

' Container class for wireframe models
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public Class Wireframe
  Inherits PgeExtension

  ''' <summary>A polygon outline: the points are joined in order, and the last point joins back to the first.</summary>
  ''' <remarks>The C++ original calls this type <c>Mesh</c>; here it is a plain list so it can be built and edited directly.</remarks>
  Public Shared Function NewMesh() As List(Of Vf2d)
    Return New List(Of Vf2d)
  End Function

  ''' <summary>A 3x3 matrix for 2D transforms. As in the original, vectors are rows, so a transform is applied left to right: <c>rotation * translation</c>.</summary>
  Public NotInheritable Class Matrix2D

    Private ReadOnly m_m(8) As Single

    Public Sub New()
      Identity()
    End Sub

    Public Sub New(source As Matrix2D)
      Array.Copy(source.m_m, m_m, 9)
    End Sub

    Default Public Property Item(row As Integer, col As Integer) As Single
      Get
        Return m_m(row * 3 + col)
      End Get
      Set(value As Single)
        m_m(row * 3 + col) = value
      End Set
    End Property

    Public Sub Clear()
      Array.Clear(m_m, 0, 9)
    End Sub

    Public Sub Identity()
      Clear()
      m_m(0) = 1.0F : m_m(4) = 1.0F : m_m(8) = 1.0F
    End Sub

    Public Sub Translate(x As Single, y As Single)
      Identity()
      m_m(6) = x : m_m(7) = y
    End Sub

    Public Sub Translate(v As Vf2d)
      Translate(v.x, v.y)
    End Sub

    Public Sub Scale(x As Single, y As Single)
      Identity()
      m_m(0) = x : m_m(4) = y
    End Sub

    Public Sub Scale(v As Vf2d)
      Scale(v.x, v.y)
    End Sub

    Public Sub Rotate(angle As Single)
      Identity()
      m_m(0) = MathF.Cos(angle) : m_m(1) = MathF.Sin(angle)
      m_m(3) = -m_m(1) : m_m(4) = m_m(0)
    End Sub

    ''' <summary>Transforms a point; the result is divided by the z component, as in the original.</summary>
    Public Shared Operator *(m As Matrix2D, v As Vf2d) As Vf2d
      Dim x = m(0, 0) * v.x + m(1, 0) * v.y + m(2, 0)
      Dim y = m(0, 1) * v.x + m(1, 1) * v.y + m(2, 1)
      Dim z = m(0, 2) * v.x + m(1, 2) * v.y + m(2, 2)
      Return New Vf2d(x / z, y / z)
    End Operator

    Public Shared Operator *(lhs As Matrix2D, rhs As Matrix2D) As Matrix2D
      Dim result As New Matrix2D
      For c = 0 To 2
        For r = 0 To 2
          result(r, c) = lhs(r, 0) * rhs(0, c) + lhs(r, 1) * rhs(1, c) + lhs(r, 2) * rhs(2, c)
        Next
      Next
      Return result
    End Operator

  End Class

  ''' <summary>What DrawModel needs from a renderer. A future TransformedView can implement this; <see cref="DrawModel(PixelGameEngine, Model, Pixel, Byte)"/> covers the plain screen.</summary>
  Public Interface IWireRenderer
    Sub DrawLine(pos1 As Vf2d, pos2 As Vf2d, p As Pixel)
    Sub FillCircle(pos As Vf2d, radius As Single, p As Pixel)
    ''' <summary>Converts a distance in screen pixels to the same distance in world units (1:1 when nothing is zoomed).</summary>
    Function ScaleToWorld(v As Vf2d) As Vf2d
  End Interface

  ' Draws to the screen with no pan or zoom, truncating to whole pixels as the C++ vf2d to vi2d conversion does
  Private NotInheritable Class ScreenRenderer
    Implements IWireRenderer

    Private ReadOnly m_pge As PixelGameEngine

    Public Sub New(pge As PixelGameEngine)
      m_pge = pge
    End Sub

    Public Sub DrawLine(pos1 As Vf2d, pos2 As Vf2d, p As Pixel) Implements IWireRenderer.DrawLine
      m_pge.DrawLine(CInt(Fix(pos1.x)), CInt(Fix(pos1.y)), CInt(Fix(pos2.x)), CInt(Fix(pos2.y)), p)
    End Sub

    Public Sub FillCircle(pos As Vf2d, radius As Single, p As Pixel) Implements IWireRenderer.FillCircle
      m_pge.FillCircle(CInt(Fix(pos.x)), CInt(Fix(pos.y)), CInt(Fix(radius)), p)
    End Sub

    Public Function ScaleToWorld(v As Vf2d) As Vf2d Implements IWireRenderer.ScaleToWorld
      Return v
    End Function

  End Class

  ''' <summary>A wireframe shape that can have child shapes attached to it, positioned and rotated relative to their parent.</summary>
  Public Class Model

    Public Const DRAW_ORIGIN As Byte = &H1
    Public Const DRAW_NODES As Byte = &H2
    Public Const DRAW_MEASURES As Byte = &H4

    Private m_localPoints As New List(Of Vf2d)
    Private m_worldPoints As New List(Of Vf2d)
    Private ReadOnly m_localTranslation As New Matrix2D
    Private ReadOnly m_localRotation As New Matrix2D
    Private m_local As New Matrix2D
    Private m_world As New Matrix2D
    Private ReadOnly m_children As New List(Of Model)

    ''' <summary>Adds a child, placed at <paramref name="position"/> and turned by <paramref name="angle"/> (radians) relative to this model.</summary>
    Public Sub Attach(child As Model, Optional position As Vf2d = Nothing, Optional angle As Single = 0.0F)
      If child IsNot Nothing Then
        child.SetPosition(position)
        child.SetRotation(angle)
        m_children.Add(child)
      End If
    End Sub

    Public Sub SetRotation(angle As Single)
      m_localRotation.Rotate(angle)
      m_local = m_localRotation * m_localTranslation
    End Sub

    Public Sub SetPosition(position As Vf2d)
      m_localTranslation.Translate(position)
      m_local = m_localRotation * m_localTranslation
    End Sub

    ''' <summary>Recomputes this model and all of its children; pass an identity matrix for the root.</summary>
    Public Sub UpdateInWorld(parent As Matrix2D)
      ' Propagate the matrix transform
      m_world = m_local * parent

      ' Transform the vertices
      For i = 0 To m_localPoints.Count - 1
        m_worldPoints(i) = m_world * m_localPoints(i)
      Next

      ' Transform the children
      For Each child In m_children
        child.UpdateInWorld(m_world)
      Next
    End Sub

    ''' <summary>Converts a point in this model's own space to world space (valid after UpdateInWorld).</summary>
    Public Function LocalToWorld(local As Vf2d) As Vf2d
      Return m_world * local
    End Function

    ''' <summary>Sets the outline; the points are copied.</summary>
    Public Sub SetMesh(mesh As IEnumerable(Of Vf2d))
      m_localPoints = New List(Of Vf2d)(mesh)
      m_worldPoints = New List(Of Vf2d)(New Vf2d(m_localPoints.Count - 1) {})
    End Sub

    Public Function GetWorldPoints() As IReadOnlyList(Of Vf2d)
      Return m_worldPoints
    End Function

    Public Function GetChildren() As IReadOnlyList(Of Model)
      Return m_children
    End Function

  End Class

  ''' <summary>A circle of <paramref name="nPoints"/> points around the origin.</summary>
  Public Shared Function MeshCircle(radius As Single, Optional nPoints As Integer = 100) As List(Of Vf2d)
    Dim m As New List(Of Vf2d)
    For i = 0 To nPoints - 1
      Dim theta = (CSng(i) / CSng(nPoints)) * 2.0F * 3.14159F
      m.Add(New Vf2d(MathF.Cos(theta), MathF.Sin(theta)) * radius)
    Next
    Return m
  End Function

  ''' <summary>A rectangle of the given size; <paramref name="offset"/> moves the origin from the top left corner.</summary>
  Public Shared Function MeshRectangle(size As Vf2d, Optional offset As Vf2d = Nothing) As List(Of Vf2d)
    Return New List(Of Vf2d) From {
      -offset,
      New Vf2d(-offset.x + size.x, -offset.y),
      -offset + size,
      New Vf2d(-offset.x, -offset.y + size.y)}
  End Function

  ''' <summary>A gear outline with <paramref name="teeth"/> teeth.</summary>
  Public Shared Function MeshGear(teeth As Integer, outerRadius As Single, innerRadius As Single) As List(Of Vf2d)
    Dim m As New List(Of Vf2d)
    For i = 0 To teeth * 4 - 1
      Dim theta = (CSng(i) / CSng(teeth * 4)) * 2.0F * 3.14159F
      m.Add(New Vf2d(MathF.Cos(theta), MathF.Sin(theta)) * 2.0F * If((i \ 2) Mod 2 <> 0, outerRadius, innerRadius))
    Next
    Return m
  End Function

  ''' <summary>Draws a model and its children: the outline, then (per <paramref name="flags"/>) the nodes in red and the origin in blue.</summary>
  Public Shared Sub DrawModel(render As IWireRenderer, m As Model, col As Pixel, Optional flags As Byte = 255)
    Dim points = m.GetWorldPoints()
    For i = 0 To points.Count - 1
      render.DrawLine(points(i), points((i + 1) Mod points.Count), col)
    Next

    ' Draw the nodes
    If (flags And Model.DRAW_NODES) <> 0 Then
      For i = 0 To points.Count - 1
        render.FillCircle(points(i), render.ScaleToWorld(New Vf2d(3, 3)).x, Presets.Red)
      Next
    End If

    If (flags And Model.DRAW_ORIGIN) <> 0 Then
      render.FillCircle(m.LocalToWorld(New Vf2d(0, 0)), render.ScaleToWorld(New Vf2d(3, 3)).x, Presets.Blue)
      render.DrawLine(m.LocalToWorld(New Vf2d(0, 0)), m.LocalToWorld(render.ScaleToWorld(New Vf2d(10, 0))), Presets.Blue)
    End If

    ' Draw the children
    For Each child In m.GetChildren()
      DrawModel(render, child, col, flags)
    Next
  End Sub

  Public Shared Sub DrawModel(render As IWireRenderer, m As Model)
    DrawModel(render, m, Presets.Black)
  End Sub

  ''' <summary>Draws to the given engine's screen with no pan or zoom.</summary>
  Public Shared Sub DrawModel(engine As PixelGameEngine, m As Model, col As Pixel, Optional flags As Byte = 255)
    DrawModel(New ScreenRenderer(engine), m, col, flags)
  End Sub

  Public Shared Sub DrawModel(engine As PixelGameEngine, m As Model)
    DrawModel(engine, m, Presets.Black)
  End Sub

  ''' <summary>Draws to the screen of the running engine.</summary>
  Public Shared Sub DrawModel(m As Model, col As Pixel, Optional flags As Byte = 255)
    DrawModel(Pge, m, col, flags)
  End Sub

  Public Shared Sub DrawModel(m As Model)
    DrawModel(Pge, m, Presets.Black)
  End Sub

End Class
