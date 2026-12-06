Imports System.Collections.Generic
Imports VbPixelGameEngine
Imports EngineKey = VbPixelGameEngine.PixelGameEngine.Key
Imports AKey = Avalonia.Input.Key

' Avalonia's key names to the engine's. Avalonia reports the key by what it is labeled (the layout), so a French keyboard's A
' key is A, wherever it sits.
Friend NotInheritable Class AvaloniaKeys

  Private Sub New()
  End Sub

  Private Shared ReadOnly Map As Dictionary(Of AKey, EngineKey) = Build()

  Public Shared Function TryMap(key As AKey, ByRef mapped As EngineKey) As Boolean
    Return Map.TryGetValue(key, mapped)
  End Function

  Private Shared Function Build() As Dictionary(Of AKey, EngineKey)

    Dim m As New Dictionary(Of AKey, EngineKey)

    For i = 0 To 25 : m(CType(CInt(AKey.A) + i, AKey)) = CType(CInt(EngineKey.A) + i, EngineKey) : Next ' A-Z
    For i = 0 To 9 : m(CType(CInt(AKey.D0) + i, AKey)) = CType(CInt(EngineKey.K0) + i, EngineKey) : Next ' 0-9
    For i = 0 To 11 : m(CType(CInt(AKey.F1) + i, AKey)) = CType(CInt(EngineKey.F1) + i, EngineKey) : Next ' F1-F12
    For i = 0 To 9 : m(CType(CInt(AKey.NumPad0) + i, AKey)) = CType(CInt(EngineKey.NP0) + i, EngineKey) : Next ' keypad 0-9

    m(AKey.Up) = EngineKey.UP : m(AKey.Down) = EngineKey.DOWN : m(AKey.Left) = EngineKey.LEFT : m(AKey.Right) = EngineKey.RIGHT
    m(AKey.Enter) = EngineKey.ENTER : m(AKey.Escape) = EngineKey.ESCAPE : m(AKey.Back) = EngineKey.BACK
    m(AKey.Tab) = EngineKey.TAB : m(AKey.Space) = EngineKey.SPACE : m(AKey.CapsLock) = EngineKey.CAPS_LOCK
    m(AKey.Scroll) = EngineKey.SCROLL : m(AKey.Pause) = EngineKey.PAUSE
    m(AKey.Insert) = EngineKey.INS : m(AKey.Delete) = EngineKey.DEL
    m(AKey.Home) = EngineKey.HOME : m(AKey.End) = EngineKey.END
    m(AKey.PageUp) = EngineKey.PGUP : m(AKey.PageDown) = EngineKey.PGDN

    m(AKey.Multiply) = EngineKey.NP_MUL : m(AKey.Divide) = EngineKey.NP_DIV : m(AKey.Add) = EngineKey.NP_ADD
    m(AKey.Subtract) = EngineKey.NP_SUB : m(AKey.Decimal) = EngineKey.NP_DECIMAL

    m(AKey.LeftCtrl) = EngineKey.CTRL : m(AKey.RightCtrl) = EngineKey.CTRL
    m(AKey.LeftShift) = EngineKey.SHIFT : m(AKey.RightShift) = EngineKey.SHIFT
    m(AKey.LeftAlt) = EngineKey.ALT : m(AKey.RightAlt) = EngineKey.ALT

    m(AKey.OemMinus) = EngineKey.MINUS : m(AKey.OemPlus) = EngineKey.EQUALS
    m(AKey.OemComma) = EngineKey.COMMA : m(AKey.OemPeriod) = EngineKey.PERIOD
    m(AKey.OemSemicolon) = EngineKey.OEM_1 : m(AKey.OemQuestion) = EngineKey.OEM_2 : m(AKey.OemTilde) = EngineKey.OEM_3
    m(AKey.OemOpenBrackets) = EngineKey.OEM_4 : m(AKey.OemPipe) = EngineKey.OEM_5
    m(AKey.OemCloseBrackets) = EngineKey.OEM_6 : m(AKey.OemQuotes) = EngineKey.OEM_7

    Return m

  End Function

End Class
