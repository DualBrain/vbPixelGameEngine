Imports System.Runtime.InteropServices

' The text console and a game both want the screen and the keyboard. While a game draws on a virtual console, the console
' is put in graphics mode (so it stops drawing text over the game) and its keyboard is switched off (so key presses do not
' reach the shell behind the game). Both are put back when the game ends. If the program is killed hard they stay as they
' were left; switching to another virtual console and back, or a reboot, fixes it.

''' <summary>Switches the virtual console to graphics mode with its keyboard off, and back.</summary>
Friend NotInheritable Class ConsoleMode

  Private Const KDSETMODE As ULong = &H4B3AUL
  Private Const KDGKBMODE As ULong = &H4B44UL
  Private Const KDSKBMODE As ULong = &H4B45UL
  Private Const KD_TEXT As Integer = 0
  Private Const KD_GRAPHICS As Integer = 1
  Private Const K_OFF As Integer = 4

  Private m_tty As Integer = -1
  Private m_savedKeyboardMode As Integer

  Public Sub Suspend()
    m_tty = Libc.Open("/dev/tty", Libc.O_RDWR)
    If m_tty < 0 Then Return
    If Libc.IoctlRef(m_tty, KDGKBMODE, m_savedKeyboardMode) < 0 Then
      ' Not a virtual console (a terminal inside a desktop, or ssh): leave it alone
      Libc.Close(m_tty)
      m_tty = -1
      Return
    End If
    Libc.IoctlInt(m_tty, KDSKBMODE, K_OFF)
    Libc.IoctlInt(m_tty, KDSETMODE, KD_GRAPHICS)
    AddHandler Console.CancelKeyPress, Sub(sender, e) [Resume]()
    AddHandler AppDomain.CurrentDomain.ProcessExit, Sub(sender, e) [Resume]()
  End Sub

  Public Sub [Resume]()
    If m_tty >= 0 Then
      Libc.IoctlInt(m_tty, KDSETMODE, KD_TEXT)
      Libc.IoctlInt(m_tty, KDSKBMODE, m_savedKeyboardMode)
      Libc.Close(m_tty)
      m_tty = -1
    End If
  End Sub

End Class
