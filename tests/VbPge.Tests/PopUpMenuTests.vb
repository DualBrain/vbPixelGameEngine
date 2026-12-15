Imports VbPixelGameEngine
Imports VbPixelGameEngine.PopUp
Imports VbPge.Tests.Harness

' PopUpMenu: the keys move a cursor through a table of items (scrolling when the table is taller than it shows),
' a submenu opens on top of its parent, and a disabled item cannot be chosen. Drawing needs a patch sheet.
Friend Module PopUpMenuTests

  Private Function Selected(man As Manager, root As Menu) As String
    Dim m = root
    Return m.GetSelectedItem()?.Name
  End Function

  Public Sub Run()
    ' A 1 column table showing 3 rows, 5 items
    Dim root As New Menu
    root.SetTable(1, 3)
    For Each n In {"One", "Two", "Three", "Four", "Five"}
      root.AddItem(n)
    Next
    root.Build()
    Dim man As New Manager
    man.Open(root)
    Check("popup: the first item is selected to begin with", root.GetSelectedItem().Name = "One" AndAlso man.IsOpen)

    man.OnUp()
    Check("popup: up at the top stays at the top", root.GetSelectedItem().Name = "One")
    man.OnDown() : man.OnDown()
    Check("popup: down moves down", root.GetSelectedItem().Name = "Three")
    man.OnDown() : man.OnDown()
    Check("popup: down scrolls the table and stops at the last item", root.GetSelectedItem().Name = "Five")
    man.OnDown()
    Check("popup: down at the bottom stays at the bottom", root.GetSelectedItem().Name = "Five")
    man.OnUp() : man.OnUp() : man.OnUp() : man.OnUp() : man.OnUp()
    Check("popup: up goes all the way back to the first", root.GetSelectedItem().Name = "One")
    man.OnLeft() : man.OnRight()
    Check("popup: left and right do nothing in a 1 column table", root.GetSelectedItem().Name = "One")

    ' Choosing: a plain item is returned, with its ID
    Dim withIds As New Menu
    withIds.SetTable(1, 3)
    withIds("Open").SetID(10)
    withIds("Save").SetID(11)
    withIds("Quit").SetID(12).Enable(False)
    withIds.Build()
    man.Open(withIds)
    man.OnDown()
    Dim chosen = man.OnConfirm()
    Check("popup: confirming an item gives that item and its ID", chosen IsNot Nothing AndAlso chosen.Name = "Save" AndAlso chosen.ID = 11)
    man.OnDown()
    Check("popup: a disabled item cannot be chosen", man.OnConfirm() Is Nothing AndAlso Not withIds("Quit").Enabled)
    Check("popup: an item with no ID has ID -1", New Menu("x").ID = -1)

    ' Submenus
    Dim top As New Menu
    top.SetTable(2, 2)
    top("File").SetTable(1, 3)
    top("File")("New").SetID(1)
    top("File")("Open").SetID(2)
    top("Edit").SetTable(1, 2)
    top("Edit")("Copy").SetID(3)
    top("Help").Enable(False)
    top.Build()
    man.Open(top)
    Check("popup: confirming a submenu opens it and returns nothing yet", man.OnConfirm() Is Nothing)
    man.OnDown()
    Dim inFile = man.OnConfirm()
    Check("popup: the submenu's keys move in the submenu", inFile IsNot Nothing AndAlso inFile.Name = "Open" AndAlso inFile.ID = 2)
    man.OnBack()
    Check("popup: back closes the front panel and returns to the parent", top.GetSelectedItem().Name = "File")
    man.OnRight()
    Check("popup: right moves along a row", top.GetSelectedItem().Name = "Edit")
    man.OnDown()
    Check("popup: down moves to the next row of a table", top.GetSelectedItem().Name = "Help")
    Check("popup: a disabled submenu does not open, and nothing is returned", man.OnConfirm() Is Nothing)
    man.OnBack()
    Check("popup: back from the top menu closes everything", Not man.IsOpen)
    man.OnUp() : man.OnConfirm() : man.OnBack()
    Check("popup: keys with nothing open do nothing", Not man.IsOpen)

    ' A table with a short last row: 5 items in 2 columns, the cursor cannot go past the last item
    Dim grid As New Menu
    grid.SetTable(2, 3)
    For Each n In {"a", "b", "c", "d", "e"}
      grid.AddItem(n)
    Next
    grid.Build()
    man.Open(grid)
    man.OnDown() : man.OnDown() : man.OnRight()
    Check("popup: the cursor on a short last row stays on the last item", grid.GetSelectedItem().Name = "e")
    man.OnLeft()
    Check("popup: ... and moves back along the row", grid.GetSelectedItem().Name = "e")
    man.OnUp() : man.OnRight()
    Check("popup: ... and right on a full row goes to the second column", grid.GetSelectedItem().Name = "d")

    ' An empty menu is harmless
    Dim empty As New Menu
    empty.SetTable(1, 3)
    empty.Build()
    man.Open(empty)
    man.OnDown() : man.OnUp() : man.OnRight() : man.OnLeft()
    Check("popup: an empty menu has no selection and nothing to confirm", empty.GetSelectedItem() Is Nothing AndAlso man.OnConfirm() Is Nothing)

    ' Drawing: each patch is a block of one color so the panel can be recognised
    Dim sheet As New Sprite(48, 24)
    For py = 0 To 2
      For px = 0 To 5
        For y = 0 To 7
          For x = 0 To 7
            sheet.SetPixel(px * 8 + x, py * 8 + y, New Pixel(CByte(30 + px * 40), CByte(30 + py * 80), 220, 255))
          Next
        Next
      Next
    Next
    Dim modeAfter As Pixel.Mode = Pixel.Mode.Alpha
    Dim drawn = RunHeadless(120, 80, Sub(g, n)
                                       g.Clear(Presets.Black)
                                       Dim m2 As New Manager
                                       m2.Open(root)
                                       m2.Draw(sheet, New Vi2d(10, 10))
                                       modeAfter = g.GetPixelMode
                                     End Sub)
    Check("popup: drawing keeps the pixel mode the game was using", modeAfter = Pixel.Mode.Normal)
    Check("popup: the panel's corner patch is drawn at the offset", drawn.GetPixel(10, 10).Equals(sheet.GetPixel(0, 0)) AndAlso drawn.GetPixel(17, 17).Equals(sheet.GetPixel(7, 7)))
    Check("popup: the panel's middle patch fills the inside", drawn.GetPixel(22, 22).Equals(sheet.GetPixel(8 + 3, 8 + 3)))
    Check("popup: nothing is drawn before the offset", drawn.GetPixel(9, 10).R = 0 AndAlso drawn.GetPixel(10, 9).R = 0)
    Dim whites = 0
    For y = 10 To 40
      For x = 10 To 60
        Dim p = drawn.GetPixel(x, y)
        If p.R = 255 AndAlso p.G = 255 AndAlso p.B = 255 Then whites += 1
      Next
    Next
    Check("popup: the item names are drawn in white over the panel", whites > 20)
  End Sub

End Module
