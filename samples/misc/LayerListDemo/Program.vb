Imports VbPixelGameEngine

' Container.SingleSelection: a list of layers with one selected, like the layers panel of an image editor. The list is drawn from the
' top layer down; the selected one is outlined.
'
'   Up / Down      change the selection         Shift + Up / Down   move the selected layer (the selection goes with it)
'   N              add a layer after it         Delete               remove it         Escape   quit

Friend Module Program

  Sub Main()
    Dim game As New LayerListDemo
    If game.Construct(320, 200, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend NotInheritable Class LayerListDemo
  Inherits PixelGameEngine

  Private ReadOnly m_layers As New Container.SingleSelection(Of Pixel)({Presets.Red, Presets.Green, Presets.Blue})
  Private m_next As Integer = 3

  Public Sub New()
    AppName = "Layer list"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    If GetKey(Key.ESCAPE).Pressed Then Return False
    Dim shift = GetKey(Key.SHIFT).Held
    ' "Up" is toward the end of the list, which is drawn at the top
    If GetKey(Key.UP).Pressed Then
      If shift Then m_layers.MoveUp() Else m_layers.Select(m_layers.Selection + 1)
    End If
    If GetKey(Key.DOWN).Pressed Then
      If shift Then m_layers.MoveDown() Else m_layers.Select(m_layers.Selection - 1)
    End If
    If GetKey(Key.N).Pressed Then
      Dim c As New Pixel(CByte(60 + (m_next * 53) Mod 190), CByte(60 + (m_next * 97) Mod 190), CByte(60 + (m_next * 29) Mod 190))
      m_next += 1
      If m_layers.Count = 0 Then m_layers.Add(c) Else m_layers.InsertAfter(m_layers.Selection, c)
    End If
    If GetKey(Key.DEL).Pressed AndAlso m_layers.Count > 0 Then m_layers.RemoveAt(m_layers.Selection)

    Clear(New Pixel(20, 22, 36))
    ' The picture: the layers stacked, each a little further across, the first (index 0) at the back
    For i = 0 To m_layers.Count - 1
      FillRect(New Vi2d(150 + i * 14, 30 + i * 10), New Vi2d(90, 90), m_layers(i))
    Next
    ' The panel: the top layer first
    DrawString(New Vi2d(8, 8), "Layers", Presets.White)
    For row = 0 To m_layers.Count - 1
      Dim i = m_layers.Count - 1 - row
      Dim y = 24 + row * 22
      FillRect(New Vi2d(10, y), New Vi2d(20, 16), m_layers(i))
      DrawString(New Vi2d(38, y + 4), "Layer " & i.ToString(), Presets.White)
      If i = m_layers.Selection Then DrawRect(New Vi2d(6, y - 3), New Vi2d(110, 22), Presets.Yellow)
    Next
    DrawString(New Vi2d(8, 186), "Up/Down select  Shift move  N new  Del remove", Presets.Grey)
    Return True
  End Function

End Class
