Imports VbPixelGameEngine
Imports VbPixelGameEngine.QuickGui

' Shows every QuickGui control in one window:
'   Label, Button (with its Clicked event), CheckBox, Slider, TextBox, ListBox,
'   ImageButton, ImageCheckBox and the ModalDialog file selector.

Friend Module Program

  Sub Main()
    Dim game As New QuickGuiDemo
    ' The file dialog's list boxes are 500 pixels tall, so the window needs the room
    If game.Construct(660, 540, 1, 1) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class QuickGuiDemo
  Inherits PixelGameEngine

  Private ReadOnly m_gui As New Manager

  Private m_title As Label
  Private m_button As Button
  Private m_clickLabel As Label
  Private m_checkBox As CheckBox
  Private m_valueLabel As Label
  Private m_slider As Slider
  Private m_textBox As TextBox
  Private m_echoLabel As Label
  Private m_listBox As ListBox
  Private m_selectionLabel As Label
  Private m_imageButton As ImageButton
  Private m_imageCheckBox As ImageCheckBox
  Private m_iconLabel As Label
  Private m_dialogButton As Button

  Private m_dialog As ModalDialog
  Private m_clicks As Integer

  Protected Overrides Function OnUserCreate() As Boolean

    ' You can change the look of everything a manager creates
    m_gui.NormalColor = Presets.DarkBlue
    m_gui.HoverColor = Presets.Blue
    m_gui.ClickColor = Presets.Cyan

    m_title = New Label(m_gui, "QuickGUI demo", New Vf2d(10, 10), New Vf2d(240, 20)) With {.HasBorder = True, .HasBackground = True}

    ' Button: Clicked is raised once per click, when the mouse button is released
    m_button = New Button(m_gui, "Click me", New Vf2d(10, 40), New Vf2d(110, 20))
    AddHandler m_button.Clicked, Sub() m_clicks += 1
    m_clickLabel = New Label(m_gui, "", New Vf2d(130, 40), New Vf2d(120, 20)) With {.Alignment = Alignment.Left}

    ' CheckBox and Slider
    m_checkBox = New CheckBox(m_gui, "Show value", True, New Vf2d(10, 70), New Vf2d(110, 20))
    m_valueLabel = New Label(m_gui, "", New Vf2d(130, 70), New Vf2d(120, 20)) With {.Alignment = Alignment.Left}
    m_slider = New Slider(m_gui, New Vf2d(20, 110), New Vf2d(240, 110), 0, 100, 50)

    ' TextBox: click it to type, click anywhere else to finish
    m_textBox = New TextBox(m_gui, "Edit me", New Vf2d(10, 140), New Vf2d(240, 20))
    m_echoLabel = New Label(m_gui, "", New Vf2d(10, 165), New Vf2d(240, 20)) With {.Alignment = Alignment.Left}

    ' ListBox: click an item; the slider on its right scrolls
    m_listBox = New ListBox(m_gui, New List(Of String) From {"Apple", "Banana", "Cherry", "Date", "Elderberry", "Fig",
                                                              "Grape", "Honeydew", "Kiwi", "Lemon", "Mango", "Nectarine"},
                            New Vf2d(270, 40), New Vf2d(120, 100))
    m_selectionLabel = New Label(m_gui, "", New Vf2d(270, 145), New Vf2d(190, 20)) With {.Alignment = Alignment.Left}

    ' Image buttons take a Sprite as their icon
    Dim icon = MakeIcon(Presets.Yellow)
    m_imageButton = New ImageButton(m_gui, icon, New Vf2d(410, 40), New Vf2d(24, 24))
    m_imageCheckBox = New ImageCheckBox(m_gui, MakeIcon(Presets.Green), False, New Vf2d(440, 40), New Vf2d(24, 24))
    m_iconLabel = New Label(m_gui, "", New Vf2d(410, 70), New Vf2d(190, 20)) With {.Alignment = Alignment.Left}

    ' ModalDialog: call its Update at the start of OnUserUpdate
    m_dialog = New ModalDialog()
    m_dialogButton = New Button(m_gui, "Open file dialog", New Vf2d(270, 180), New Vf2d(150, 20))
    AddHandler m_dialogButton.Clicked, Sub() m_dialog.ShowFileOpen("/")

    Return True

  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean

    Clear(Presets.Black)

    ' While the file dialog is open it takes over the screen; press Backspace to go up a folder, Escape to close it
    If m_dialog.Update() Then Return True

    m_gui.Update(Me)

    m_clickLabel.Text = $"Clicked {m_clicks} times"
    m_valueLabel.Visible = m_checkBox.Checked
    m_valueLabel.Text = $"Value: {m_slider.Value:0}"
    m_echoLabel.Text = $"You typed: {m_textBox.Text}"
    m_selectionLabel.Text = $"Selected: {m_listBox.List(m_listBox.SelectedItem)}"
    m_iconLabel.Text = $"Icon on: {m_imageCheckBox.Checked}   Pressed: {m_imageButton.Held}"

    m_gui.Draw(Me)

    DrawString(10, 230, "Hover, click and drag the controls above.", Presets.Grey)
    DrawString(10, 242, $"Current folder of the file dialog: {m_dialog.CurrentPath}", Presets.Grey)

    ' Escape closes the file dialog, so it does not quit the demo; close the window to exit
    Return True

  End Function

  Private Shared Function MakeIcon(color As Pixel) As Sprite
    Dim s As New Sprite(16, 16)
    For y = 0 To 15
      For x = 0 To 15
        Dim edge = x = 0 OrElse y = 0 OrElse x = 15 OrElse y = 15
        s.SetPixel(x, y, If(edge, Presets.White, color))
      Next
    Next
    Return s
  End Function

End Class
