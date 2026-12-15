#Disable Warning PGEX002 ' the experimental extensions are what is being tested
Imports VbPixelGameEngine
Imports VbPixelGameEngine.QuickGui
Imports VbPge.Tests.Harness

' QuickGui's controls driven by the mouse and keys the windowless harness sends: clicks, drags, toggles, selection and typing.
' The input arrives at the start of a frame; each test looks at what the controls did over the whole run, so it does not depend on which frame an edge shows in.
Friend Module QuickGuiInputTests

  ' Runs a game 200 x 100 for a number of frames; the script sends input at the start of each frame, and the frame function sees the result
  Private Sub Play(frames As Integer, script As Action(Of IEngineHost, Integer), frame As Action(Of ScriptGame, Integer))
    Dim renderer As New HeadlessRenderer
    Dim game As New ScriptGame With {.Frames = frames, .Frame = frame}
    game.Construct(200, 100, 1, 1)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(script), Function() renderer)
    game.Start()
  End Sub

  ' The left button down at frame start and up two frames later
  Private Sub Click(host As IEngineHost, n As Integer, start As Integer)
    If n = start Then host.UpdateMouseButton(0, True)
    If n = start + 2 Then host.UpdateMouseButton(0, False)
  End Sub

  Private Sub Keep(control As BaseControl)
  End Sub

  Public Sub Run()
    Buttons()
    Boxes()
    Sliders()
    Lists()
    Typing()
  End Sub

  Private Sub Buttons()
    ' A click inside: one Clicked, one Pressed, one Released, and Held while it is down
    Dim clicks = 0, pressed = 0, released = 0, held = 0
    Dim button As Button = Nothing
    Dim gui As Manager = Nothing
    Play(8, Sub(host, n)
              If n = 1 Then host.UpdateMouse(20, 15)
              Click(host, n, 3)
            End Sub,
         Sub(g, n)
           If n = 1 Then
             gui = New Manager(False)
             button = New Button(gui, "Go", New Vf2d(10, 10), New Vf2d(60, 20))
             AddHandler button.Clicked, Sub() clicks += 1
           End If
           gui.Update(g)
           If button.Pressed Then pressed += 1
           If button.Released Then released += 1
           If button.Held Then held += 1
         End Sub)
    Check("quickgui input: a click on a button raises Clicked once", clicks = 1)
    Check("quickgui input: ... Pressed shows for one frame and Released for one frame", pressed = 1 AndAlso released = 1)
    Check("quickgui input: ... and Held shows while the mouse is down", held >= 2)

    ' Hovering without a click does nothing
    clicks = 0
    Play(5, Sub(host, n) If n = 1 Then host.UpdateMouse(20, 15),
         Sub(g, n)
           If n = 1 Then
             gui = New Manager(False)
             button = New Button(gui, "Go", New Vf2d(10, 10), New Vf2d(60, 20))
             AddHandler button.Clicked, Sub() clicks += 1
           End If
           gui.Update(g)
         End Sub)
    Check("quickgui input: the mouse over a button without a click raises nothing", clicks = 0)

    ' A click outside does nothing; so does one that starts outside and moves in while held
    clicks = 0
    Play(10, Sub(host, n)
               If n = 1 Then host.UpdateMouse(150, 80)
               Click(host, n, 2)
               If n = 3 Then host.UpdateMouse(20, 15)
             End Sub,
         Sub(g, n)
           If n = 1 Then
             gui = New Manager(False)
             button = New Button(gui, "Go", New Vf2d(10, 10), New Vf2d(60, 20))
             AddHandler button.Clicked, Sub() clicks += 1
           End If
           gui.Update(g)
         End Sub)
    Check("quickgui input: a click that starts outside a button, even if it ends inside, does not click it", clicks = 0)

    ' As in the original, a click that started on the button ends when the mouse is released, wherever that is
    clicks = 0
    Play(10, Sub(host, n)
               If n = 1 Then host.UpdateMouse(20, 15)
               Click(host, n, 2)
               If n = 3 Then host.UpdateMouse(150, 80)
             End Sub,
         Sub(g, n)
           If n = 1 Then
             gui = New Manager(False)
             button = New Button(gui, "Go", New Vf2d(10, 10), New Vf2d(60, 20))
             AddHandler button.Clicked, Sub() clicks += 1
           End If
           gui.Update(g)
         End Sub)
    Check("quickgui input: as in the original, releasing outside the button still ends the click", clicks = 1)

    ' Disabled and hidden buttons ignore the mouse, and an enabled one works again; only the button under the mouse is clicked
    Dim first = 0, second = 0
    Dim a As Button = Nothing, b As Button = Nothing
    Play(30, Sub(host, n)
               If n = 1 Then host.UpdateMouse(20, 15)
               Click(host, n, 3)
               Click(host, n, 8)
               If n = 12 Then host.UpdateMouse(120, 15)
               Click(host, n, 13)
               Click(host, n, 18)
               Click(host, n, 23)
             End Sub,
         Sub(g, n)
           If n = 1 Then
             gui = New Manager(False)
             a = New Button(gui, "A", New Vf2d(10, 10), New Vf2d(60, 20))
             b = New Button(gui, "B", New Vf2d(100, 10), New Vf2d(60, 20))
             AddHandler a.Clicked, Sub() first += 1
             AddHandler b.Clicked, Sub() second += 1
             a.Enable(False)
           End If
           If n = 7 Then a.Enable(True)
           If n = 16 Then b.Visible = False
           If n = 21 Then b.Visible = True
           gui.Update(g)
         End Sub)
    Check("quickgui input: a disabled button ignores a click, and works again once enabled", first = 1)
    Check("quickgui input: only the button under the mouse is clicked, and a hidden one is not", second = 2)
  End Sub

  Private Sub Boxes()
    Dim states As New List(Of Boolean)
    Dim box As CheckBox = Nothing
    Dim gui As Manager = Nothing
    Play(12, Sub(host, n)
               If n = 1 Then host.UpdateMouse(20, 15)
               Click(host, n, 2)
               Click(host, n, 7)
             End Sub,
         Sub(g, n)
           If n = 1 Then
             gui = New Manager(False)
             box = New CheckBox(gui, "Sound", False, New Vf2d(10, 10), New Vf2d(60, 20))
           End If
           gui.Update(g)
           states.Add(box.Checked)
         End Sub)
    Check("quickgui input: a check box starts as it was made and a click turns it on", Not states(0) AndAlso states.Last() = False AndAlso states.Contains(True))
    Dim changes = 0
    For i = 1 To states.Count - 1
      If states(i) <> states(i - 1) Then changes += 1
    Next
    Check("quickgui input: ... and a second click turns it off again, each click changing it once", changes = 2)

    Dim imageStates As New List(Of Boolean)
    Dim icon As New Sprite(8, 8)
    Dim imageBox As ImageCheckBox = Nothing
    Play(8, Sub(host, n)
              If n = 1 Then host.UpdateMouse(20, 15)
              Click(host, n, 3)
            End Sub,
         Sub(g, n)
           If n = 1 Then
             gui = New Manager(False)
             imageBox = New ImageCheckBox(gui, icon, True, New Vf2d(10, 10), New Vf2d(40, 40))
           End If
           gui.Update(g)
           imageStates.Add(imageBox.Checked)
         End Sub)
    Check("quickgui input: an image check box made checked turns off on a click", imageStates(0) AndAlso Not imageStates.Last())

    Dim lostClick As Boolean
    Dim disabledBox As CheckBox = Nothing
    Play(6, Sub(host, n)
              If n = 1 Then host.UpdateMouse(20, 15)
              Click(host, n, 2)
            End Sub,
         Sub(g, n)
           If n = 1 Then
             gui = New Manager(False)
             disabledBox = New CheckBox(gui, "Off", True, New Vf2d(10, 10), New Vf2d(60, 20))
             disabledBox.Enable(False)
           End If
           gui.Update(g)
           lostClick = disabledBox.Checked
         End Sub)
    Check("quickgui input: a disabled check box does not change", lostClick)
  End Sub

  Private Sub Sliders()
    Dim values As New Dictionary(Of Integer, Single)
    Dim slider As Slider = Nothing
    Dim gui As Manager = Nothing
    Play(19, Sub(host, n)
               ' The knob starts at (20, 50) and the slider runs to (120, 50), from 0 to 100
               If n = 1 Then host.UpdateMouse(20, 50)
               If n = 3 Then host.UpdateMouseButton(0, True)
               If n = 5 Then host.UpdateMouse(70, 50)
               If n = 7 Then host.UpdateMouse(300, 50)
               If n = 9 Then host.UpdateMouse(-100, 50)
               If n = 11 Then host.UpdateMouseButton(0, False)
               If n = 13 Then host.UpdateMouse(100, 50)
               Click(host, n, 14)
             End Sub,
         Sub(g, n)
           If n = 1 Then
             gui = New Manager(False)
             slider = New Slider(gui, New Vf2d(20, 50), New Vf2d(120, 50), 0, 100, 0)
           End If
           gui.Update(g)
           values(n) = slider.Value
         End Sub)
    Check("quickgui input: pressing on the knob and moving the mouse along the line sets the value", Math.Abs(values(6) - 50.0F) < 0.5F)
    Check("quickgui input: ... past the end it stops at the maximum, and before the start at the minimum", values(8) = 100.0F AndAlso values(10) = 0.0F)
    Check("quickgui input: ... and after the button is released the knob stays where it was left", values(12) = 0.0F AndAlso values(13) = 0.0F)
    Check("quickgui input: pressing away from the knob does not move it", values(18) = 0.0F)
  End Sub

  Private Sub Lists()
    Dim items As New List(Of String)
    For i = 0 To 9
      items.Add("item" & i)
    Next
    Dim list As ListBox = Nothing
    Dim gui As Manager = Nothing
    Dim changed = 0
    Dim selected As New Dictionary(Of Integer, Integer)
    Play(26, Sub(host, n)
               ' The list is at (10, 10), 120 x 60: a row is 10 pixels
               If n = 1 Then host.UpdateMouse(30, 35)
               Click(host, n, 2)
               Click(host, n, 6)
               If n = 9 Then host.UpdateMouse(30, 65)
               Click(host, n, 10)
               If n = 15 Then host.UpdateMouse(30, 12)
               Click(host, n, 16)
               If n = 20 Then host.UpdateMouse(160, 35)
               Click(host, n, 21)
             End Sub,
         Sub(g, n)
           If n = 1 Then
             gui = New Manager(False)
             list = New ListBox(gui, items, New Vf2d(10, 10), New Vf2d(120, 60))
           End If
           If n = 14 Then list.Slider.Value = 3
           gui.Update(g)
           If list.SelectionChanged Then changed += 1
           selected(n) = list.SelectedItem
         End Sub)
    Check("quickgui input: a click on the third row selects item 2", selected(5) = 2)
    Check("quickgui input: ... clicking the item already selected is not a change", selected(9) = 2)
    Check("quickgui input: a click on the sixth row selects item 5", selected(13) = 5)
    Check("quickgui input: scrolling the list moves the rows: the first row is then item 3", selected(19) = 3)
    Check("quickgui input: a click outside the list leaves the selection alone", selected(25) = 3)
    Check("quickgui input: SelectionChanged was raised once for each change of selection", changed = 3)

    ' An empty list takes a click without trouble
    Dim empty As New List(Of String)
    Dim emptySelected = -1
    Dim failed As Exception = Nothing
    Try
      Play(6, Sub(host, n)
                If n = 1 Then host.UpdateMouse(30, 35)
                Click(host, n, 2)
              End Sub,
           Sub(g, n)
             If n = 1 Then
               gui = New Manager(False)
               list = New ListBox(gui, empty, New Vf2d(10, 10), New Vf2d(120, 60))
             End If
             gui.Update(g)
             emptySelected = list.SelectedItem
           End Sub)
    Catch ex As Exception
      failed = ex
    End Try
    Check("quickgui input: a click on an empty list selects nothing and does not fail", failed Is Nothing AndAlso emptySelected = 0)
  End Sub

  Private Sub Typing()
    Dim box As TextBox = Nothing
    Dim gui As Manager = Nothing
    Dim whileEditing As Boolean
    Dim afterwards As Boolean = True
    Dim texts As New Dictionary(Of Integer, String)
    Play(16, Sub(host, n)
               ' Click in the box, type X, then click outside it
               If n = 1 Then host.UpdateMouse(30, 20)
               Click(host, n, 2)
               If n = 6 Then host.UpdateKey(PixelGameEngine.Key.X, True)
               If n = 8 Then host.UpdateKey(PixelGameEngine.Key.X, False)
               If n = 10 Then host.UpdateMouse(150, 80)
               Click(host, n, 11)
             End Sub,
         Sub(g, n)
           If n = 1 Then
             gui = New Manager(False)
             box = New TextBox(gui, "hi", New Vf2d(10, 10), New Vf2d(100, 20))
           End If
           gui.Update(g)
           texts(n) = box.Text
           If n = 5 Then whileEditing = g.IsTextEntryEnabled()
           If n = 16 Then afterwards = g.IsTextEntryEnabled()
         End Sub)
    Check("quickgui input: a click in a text box starts text entry, with the box's text in it", whileEditing AndAlso texts(5) = "hi")
    Check("quickgui input: typing while it is editing changes the box's text", texts(10).StartsWith("hi") AndAlso texts(10).EndsWith("x") AndAlso texts(10).Length = 3)
    Check("quickgui input: a click outside ends text entry and keeps the text", Not afterwards AndAlso texts(16) = texts(10))
  End Sub

End Module
