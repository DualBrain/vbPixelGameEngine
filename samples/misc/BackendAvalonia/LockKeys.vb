Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

' The state of the keyboard's lock keys. Avalonia reports the key presses but not whether Caps Lock or Num Lock is on, so this
' asks the system: Windows through GetKeyState, Linux (Caps Lock and Num Lock) through the X server's keyboard extension. (No answer on other systems,
' and the engine then goes by its own count of the presses.) It uses a connection of its own to the X server, since the
' window's belongs to Avalonia.
Friend NotInheritable Class LockKeys

  Private Sub New()
  End Sub

  <DllImport("user32.dll")>
  Private Shared Function GetKeyState(virtKey As Integer) As Short
  End Function

  <DllImport("libX11.so.6")>
  Private Shared Function XOpenDisplay(name As IntPtr) As IntPtr
  End Function

  <DllImport("libX11.so.6")>
  Private Shared Function XkbGetState(display As IntPtr, deviceSpec As UInteger, state As Byte()) As Integer
  End Function

  Private Const VK_CAPITAL As Integer = &H14
  Private Const VK_NUMLOCK As Integer = &H90
  Private Const XkbUseCoreKbd As UInteger = &H100UI
  Private Const LockMask As Integer = &H2
  Private Const Mod2Mask As Integer = &H10

  Private Shared s_display As IntPtr
  Private Shared s_tried As Boolean

  Public Shared Function TryGet(lockKey As LockKey, ByRef isOn As Boolean) As Boolean
    Try
      If OperatingSystem.IsWindows() Then
        Dim vk = If(lockKey = LockKey.CapsLock, VK_CAPITAL, VK_NUMLOCK)
        isOn = (GetKeyState(vk) And 1) <> 0
        Return True
      End If
      If OperatingSystem.IsLinux() Then
        If Not s_tried Then
          s_tried = True
          s_display = XOpenDisplay(IntPtr.Zero)
        End If
        ' XkbStateRec: the effective modifiers are the byte at offset 6. Caps Lock is the Lock modifier, Num Lock is Mod2.
        Dim state(31) As Byte
        If s_display <> IntPtr.Zero AndAlso XkbGetState(s_display, XkbUseCoreKbd, state) = 0 Then
          isOn = (state(6) And If(lockKey = LockKey.CapsLock, LockMask, Mod2Mask)) <> 0
          Return True
        End If
      End If
    Catch ex As Exception When TypeOf ex Is DllNotFoundException OrElse TypeOf ex Is EntryPointNotFoundException
      ' No such library here
    End Try
    Return False
  End Function

End Class
