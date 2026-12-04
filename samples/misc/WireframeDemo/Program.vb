Imports VbPixelGameEngine
Imports VbPixelGameEngine.Wireframe

' Hierarchical wireframe models: a gear on a base, a two-segment arm hanging off the gear's rim
' and a small "hand" on the arm's tip. Every child turns with its parent.
'   Space toggles the node and origin markers.

Friend Module Program

  Sub Main()
    Dim game As New WireframeDemo
    If game.Construct(320, 240, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class WireframeDemo
  Inherits PixelGameEngine

  Private ReadOnly m_base As New Model
  Private ReadOnly m_gear As New Model
  Private ReadOnly m_upper As New Model
  Private ReadOnly m_lower As New Model
  Private ReadOnly m_hand As New Model
  Private m_angle As Single
  Private m_markers As Boolean = True

  Protected Overrides Function OnUserCreate() As Boolean

    m_base.SetMesh(MeshRectangle(New Vf2d(60, 12), New Vf2d(30, 0)))
    m_gear.SetMesh(MeshGear(10, 14, 10))
    m_upper.SetMesh(MeshRectangle(New Vf2d(70, 8), New Vf2d(4, 4)))
    m_lower.SetMesh(MeshRectangle(New Vf2d(50, 6), New Vf2d(3, 3)))
    m_hand.SetMesh(MeshCircle(7, 12))

    ' Positions and angles are relative to the parent
    m_base.SetPosition(New Vf2d(160, 190))
    m_base.Attach(m_gear, New Vf2d(0, -30), 0.0F)
    m_gear.Attach(m_upper, New Vf2d(0, 0), 0.0F)
    m_upper.Attach(m_lower, New Vf2d(70, 0), 0.0F)
    m_lower.Attach(m_hand, New Vf2d(50, 0), 0.0F)

    Return True

  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean

    m_angle += elapsedTime
    If GetKey(Key.SPACE).Pressed Then m_markers = Not m_markers

    m_gear.SetRotation(m_angle)
    m_upper.SetRotation(-m_angle * 0.5F)
    m_lower.SetRotation(MathF.Sin(m_angle * 2.0F))
    m_hand.SetRotation(m_angle * 3.0F)

    ' Update from the root, then draw
    m_base.UpdateInWorld(New Matrix2D)

    Clear(Presets.White)
    Dim flags = If(m_markers, CByte(255), CByte(0))
    DrawModel(Me, m_base, Presets.Black, flags)
    DrawString(4, 4, "Space: toggle markers", Presets.Grey)

    Return True

  End Function

End Class
