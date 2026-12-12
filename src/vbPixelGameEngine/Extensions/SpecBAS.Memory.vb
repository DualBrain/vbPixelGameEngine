Imports System
Imports System.Collections.Generic

' SpecBAS's raw memory (STRADDR, DATADDR, WINADDR and MEMRD, DMEMRD, FMEMRD, MEMWRT, MEMWRTD, MEMWRTF). There is no real memory to point into here, so an address is
' a number that stands for a place in a made-up address space: every call that asks for an address (of a text, a picture or a window) gets a region of its own, and
' reading or writing at an address works on that region. The region of a text is a copy of its bytes (padded, because SpecBAS programs do write past the end of a
' short text); the region of a picture or a window is the picture or window itself, a byte there being the palette index of a pixel.
Partial Public Class SpecBAS

  Private NotInheritable Class MemRegion
    Friend Base As Long
    Friend Size As Integer
    Friend Data As Byte()
    Friend Surf As Surface
  End Class

  Private Shared ReadOnly m_mem As New List(Of MemRegion)
  Private Shared m_memNext As Long = &H10000L
  Private Shared m_memLast As MemRegion

  Private Shared Function AddRegion(size As Integer, data As Byte(), surf As Surface) As Double
    Dim r As New MemRegion With {.Base = m_memNext, .Size = size, .Data = data, .Surf = surf}
    m_memNext += ((CLng(size) + 65535L) \ 65536L + 1L) * 65536L
    m_mem.Add(r)
    ' a program that asks for the address of a new text every frame would otherwise keep every one of them: the oldest small text goes
    If m_mem.Count > 64 Then
      For i = 0 To m_mem.Count - 1
        If m_mem(i).Surf Is Nothing AndAlso m_mem(i).Size <= 65536 Then
          If m_memLast Is m_mem(i) Then m_memLast = Nothing
          m_mem.RemoveAt(i)
          Exit For
        End If
      Next
    End If
    Return r.Base
  End Function

  Private Shared Function SurfaceRegion(s As Surface) As Double
    For Each r In m_mem
      If r.Surf Is s Then Return r.Base
    Next
    Return AddRegion(s.W * s.H, Nothing, s)
  End Function

  Private Shared Function RegionAt(addr As Long, ByRef offset As Integer) As MemRegion
    Dim r = m_memLast
    If r IsNot Nothing AndAlso addr >= r.Base AndAlso addr < r.Base + r.Size Then offset = CInt(addr - r.Base) : Return r
    For i = m_mem.Count - 1 To 0 Step -1
      r = m_mem(i)
      If addr >= r.Base AndAlso addr < r.Base + r.Size Then m_memLast = r : offset = CInt(addr - r.Base) : Return r
    Next
    Return Nothing
  End Function

  ''' <summary>STRADDR(a$): the address of the bytes of a text (a copy of them, with room to spare).</summary>
  Public Shared Function STRADDR(s As String) As Double
    Dim bytes = System.Text.Encoding.Latin1.GetBytes(If(s, ""))
    Dim data(Math.Max(bytes.Length + 8, 65536) - 1) As Byte
    Array.Copy(bytes, data, bytes.Length)
    Return AddRegion(data.Length, data, Nothing)
  End Function

  ''' <summary>DATADDR(picture): the address of the pixels of a picture.</summary>
  Public Shared Function DATADDR(id As Double) As Double
    Dim g = GraphicOf(id)
    If g Is Nothing Then Return 0
    Return SurfaceRegion(g)
  End Function

  ''' <summary>WINADDR(window): the address of the pixels of a window (0 is the screen).</summary>
  Public Shared Function WINADDR(id As Double) As Double
    Dim s = If(WindowOf(id), m_screenSurface)
    If s Is Nothing Then Return 0
    Return SurfaceRegion(s)
  End Function

  Private Shared Function MemByte(addr As Long) As Integer
    Dim o As Integer
    Dim r = RegionAt(addr, o)
    If r Is Nothing Then Return 0
    If r.Surf IsNot Nothing Then Return Math.Max(0, CInt(r.Surf.Idx(o))) And 255
    Return r.Data(o)
  End Function

  Private Shared Sub MemSet(addr As Long, v As Integer)
    Dim o As Integer
    Dim r = RegionAt(addr, o)
    If r Is Nothing Then Return
    v = v And 255
    If r.Surf IsNot Nothing Then
      Dim s = r.Surf
      SetSurfacePixel(s, o Mod s.W, o \ s.W, v, IndexColor(s, v))
    Else
      r.Data(o) = CByte(v)
    End If
  End Sub

  ''' <summary>MEMRD(address): the byte there.</summary>
  Public Shared Function MEMRD(addr As Double) As Double
    Return MemByte(CLng(Math.Floor(addr)))
  End Function

  ''' <summary>DMEMRD(address): the two bytes there as a number (low byte first).</summary>
  Public Shared Function DMEMRD(addr As Double) As Double
    Dim a = CLng(Math.Floor(addr))
    Return MemByte(a) Or (MemByte(a + 1) << 8)
  End Function

  ''' <summary>FMEMRD(address): the eight bytes there as a floating point number.</summary>
  Public Shared Function FMEMRD(addr As Double) As Double
    Dim a = CLng(Math.Floor(addr))
    Dim b(7) As Byte
    For i = 0 To 7 : b(i) = CByte(MemByte(a + i)) : Next
    Return BitConverter.ToDouble(b, 0)
  End Function

  ''' <summary>MEMWRT address, value: a byte.</summary>
  Public Shared Sub MEMWRT(addr As Double, v As Double)
    MemSet(CLng(Math.Floor(addr)), CInt(CLng(Math.Floor(v)) And 255L))
  End Sub

  ''' <summary>MEMWRTD address, value: two bytes (low byte first).</summary>
  Public Shared Sub MEMWRTD(addr As Double, v As Double)
    Dim a = CLng(Math.Floor(addr)), n = CLng(Math.Floor(v))
    MemSet(a, CInt(n And 255L)) : MemSet(a + 1, CInt((n >> 8) And 255L))
  End Sub

  ''' <summary>MEMWRTF address, value: a floating point number (eight bytes).</summary>
  Public Shared Sub MEMWRTF(addr As Double, v As Double)
    Dim a = CLng(Math.Floor(addr))
    Dim b = BitConverter.GetBytes(v)
    For i = 0 To 7 : MemSet(a + i, b(i)) : Next
  End Sub

End Class
