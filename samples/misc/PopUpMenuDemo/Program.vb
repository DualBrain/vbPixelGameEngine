Imports VbPixelGameEngine
Imports VbPixelGameEngine.PopUp

' Pop-up menus: nested tables, scrolling, a disabled item and item IDs.
'   Arrow keys move, Space selects (or opens a submenu), Z goes back, Tab reopens the menu after a selection.

Friend Module Program

  Sub Main()
    Dim game As New PopUpMenuDemo
    If game.Construct(320, 240, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class PopUpMenuDemo
  Inherits PixelGameEngine

  Private ReadOnly m_menu As New Menu
  Private ReadOnly m_manager As New Manager
  Private m_sheet As Sprite
  Private m_lastAction As String = "Nothing selected yet"

  Protected Overrides Function OnUserCreate() As Boolean

    ' The root is a 1x5 table; Menu1 is a 1x5 submenu, Menu2 is 3x3 and Menu3 scrolls
    m_menu.SetTable(1, 5)

    m_menu("Menu1").SetTable(1, 5)
    m_menu("Menu1").AddItem("Item1")
    m_menu("Menu1").AddItem("Item2")
    m_menu("Menu1")("Item3").SetTable(4, 3)
    m_menu("Menu1")("Item3").AddItem("Option1")
    m_menu("Menu1")("Item3").AddItem("Option2")
    m_menu("Menu1")("Item3")("Option3").Enable(False)
    m_menu("Menu1")("Item3").AddItem("Option4")
    m_menu("Menu1")("Item3").AddItem("Option5")
    m_menu("Menu1").AddItem("Item4")

    m_menu("Menu2").SetTable(3, 3)
    m_menu("Menu2").AddItem("Item1")
    m_menu("Menu2")("Item2").SetID(1001).Enable(True)
    m_menu("Menu2").AddItem("Item3")

    ' Seven items in a 1x3 table: the panel scrolls
    m_menu("Menu3").SetTable(1, 3)
    For i = 1 To 7
      m_menu("Menu3").AddItem($"Entry {i}").SetID(2000 + i)
    Next

    m_menu.AddItem("Quit")

    ' Work out the sizes once the structure is complete
    m_menu.Build()

    ' The sheet is copied next to the program, so look there rather than in the current folder
    m_sheet = New Sprite(IO.Path.Combine(AppContext.BaseDirectory, "MenuSheet.png"))
    If m_sheet.Width = 0 Then Return False
    m_manager.Open(m_menu)

    Return True

  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean

    If GetKey(Key.UP).Pressed Then m_manager.OnUp()
    If GetKey(Key.DOWN).Pressed Then m_manager.OnDown()
    If GetKey(Key.LEFT).Pressed Then m_manager.OnLeft()
    If GetKey(Key.RIGHT).Pressed Then m_manager.OnRight()
    If GetKey(Key.Z).Pressed Then m_manager.OnBack()
    If GetKey(Key.TAB).Pressed AndAlso Not m_manager.IsOpen Then m_manager.Open(m_menu)

    If GetKey(Key.SPACE).Pressed Then
      Dim command = m_manager.OnConfirm()
      If command IsNot Nothing Then
        m_lastAction = $"Selected: {command.Name}  ID: {command.ID}"
        m_manager.Close()
      End If
    End If

    Clear(Presets.VeryDarkGrey)
    DrawString(10, 200, m_lastAction, Presets.White)
    DrawString(10, 212, "Arrows move, Space selects,", Presets.Grey)
    DrawString(10, 222, "Z goes back, Tab reopens", Presets.Grey)

    m_manager.Draw(m_sheet, New Vi2d(30, 20))

    Return True

  End Function

End Class
