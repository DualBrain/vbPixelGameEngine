Imports System
Imports System.Collections.Generic

' SpecBAS's zones and thumb sticks. ZONE NEW makes a rectangle on the screen and INZONE(x, y) says which zone a point is in (the newest one when they overlap, -1 when none).
' The engine has no game controller, so the two "nubs" of SpecBAS are made from what is there: nub 1 is the arrow keys and nub 2 is the mouse pointer.
' A nub answers from -32768 to 32767, like a thumb stick.
Partial Public Class SpecBAS

  Private NotInheritable Class ZoneObj
    Friend X As Double
    Friend Y As Double
    Friend W As Double
    Friend H As Double
  End Class

  Private Shared ReadOnly m_zones As New Dictionary(Of Integer, ZoneObj)
  Private Shared m_nextZone As Integer = 1

  ''' <summary>ZONE NEW id, x, y, w, h: a rectangle to test points against; returns its number.</summary>
  Public Shared Function ZONENEW(x As Double, y As Double, w As Double, h As Double) As Double
    Dim id = m_nextZone : m_nextZone += 1
    m_zones(id) = New ZoneObj With {.X = x, .Y = y, .W = w, .H = h}
    Return id
  End Function

  ''' <summary>ZONE ERASE id: the zone is gone.</summary>
  Public Shared Sub ZONEERASE(id As Double)
    m_zones.Remove(CInt(id))
  End Sub

  ''' <summary>INZONE(x, y): the number of the newest zone that holds the point, or -1.</summary>
  Public Shared Function INZONE(x As Double, y As Double) As Double
    Dim best = -1
    For Each kv In m_zones
      Dim z = kv.Value
      If x >= z.X AndAlso x < z.X + z.W AndAlso y >= z.Y AndAlso y < z.Y + z.H AndAlso kv.Key > best Then best = kv.Key
    Next
    Return best
  End Function

  Private Shared Function NubKeys(minus As PixelGameEngine.Key, plus As PixelGameEngine.Key) As Double
    Dim v = 0.0
    If Pge.GetKey(minus).Held Then v -= 32768.0
    If Pge.GetKey(plus).Held Then v += 32767.0
    Return v
  End Function

  ''' <summary>NUBX(n): how far thumb stick n is pushed across (nub 1: the left and right arrows; nub 2: where the mouse pointer is across the screen).</summary>
  Public Shared Function NUBX(n As Double) As Double
    If CInt(n) = 1 Then Return NubKeys(PixelGameEngine.Key.LEFT, PixelGameEngine.Key.RIGHT)
    If CInt(n) = 2 Then Return Math.Clamp((Pge.GetMouseX() + 0.5) / Math.Max(1, CurW()) * 65535.0 - 32768.0, -32768.0, 32767.0)
    Return 0
  End Function

  ''' <summary>NUBY(n): how far thumb stick n is pushed down (nub 1: the up and down arrows; nub 2: where the mouse pointer is down the screen).</summary>
  Public Shared Function NUBY(n As Double) As Double
    If CInt(n) = 1 Then Return NubKeys(PixelGameEngine.Key.UP, PixelGameEngine.Key.DOWN)
    If CInt(n) = 2 Then Return Math.Clamp((Pge.GetMouseY() + 0.5) / Math.Max(1, CurH()) * 65535.0 - 32768.0, -32768.0, 32767.0)
    Return 0
  End Function

End Class
