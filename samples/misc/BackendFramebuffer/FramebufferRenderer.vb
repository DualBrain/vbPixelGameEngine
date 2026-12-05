Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

' Copies each frame into the screen's memory. The screen's pixel format is whatever the device reports (32 or 16 bits, in
' any channel order), so each frame is converted into a back buffer in that format and then copied across in one go:
' reading and writing the video memory pixel by pixel would be slow.

''' <summary>Draws the screen into a framebuffer, scaled with nearest neighbor.</summary>
Friend NotInheritable Class FramebufferRenderer
  Implements IRenderer

  Private m_screen As IFramebuffer
  Private m_back As Byte()
  Private m_converted As UInteger() ' the frame in the screen's pixel format
  Private m_columns As Integer() ' for each screen column, the frame column it shows
  Private m_columnsViewWidth As Integer
  Private m_columnsFrameWidth As Integer
  Private m_vsync As Boolean
  Private m_cleared As Boolean

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice
    m_screen = TryCast(platform, IFramebuffer)
    If m_screen Is Nothing OrElse m_screen.Memory = IntPtr.Zero Then Return False
    m_back = New Byte(m_screen.Stride * m_screen.Height - 1) {}
    m_vsync = vsync
    Return True
  End Function

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
    ' Leave the screen black rather than showing the last frame over the console
    If m_back IsNot Nothing Then
      Array.Clear(m_back)
      Marshal.Copy(m_back, 0, m_screen.Memory, m_back.Length)
    End If
    m_screen = Nothing
  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    m_cleared = False
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame

    Dim pixels = frame.GetData
    If m_converted Is Nothing OrElse m_converted.Length <> pixels.Length Then m_converted = New UInteger(pixels.Length - 1) {}

    ' The frame in the screen's format
    Dim redShift = m_screen.RedOffset, redDrop = 8 - m_screen.RedLength
    Dim greenShift = m_screen.GreenOffset, greenDrop = 8 - m_screen.GreenLength
    Dim blueShift = m_screen.BlueOffset, blueDrop = 8 - m_screen.BlueLength
    For i = 0 To pixels.Length - 1
      Dim n = pixels(i).N
      m_converted(i) = (((n And &HFFUI) >> redDrop) << redShift) Or
                       ((((n >> 8) And &HFFUI) >> greenDrop) << greenShift) Or
                       ((((n >> 16) And &HFFUI) >> blueDrop) << blueShift)
    Next

    ' Which frame column each column of the view shows
    If m_columns Is Nothing OrElse m_columnsViewWidth <> view.ViewWidth OrElse m_columnsFrameWidth <> frame.Width Then
      m_columns = New Integer(view.ViewWidth - 1) {}
      For x = 0 To view.ViewWidth - 1
        m_columns(x) = x * frame.Width \ view.ViewWidth
      Next
      m_columnsViewWidth = view.ViewWidth
      m_columnsFrameWidth = frame.Width
    End If

    If Not m_cleared Then
      Array.Clear(m_back)
      m_cleared = True
    End If

    Dim bytesPerPixel = m_screen.BitsPerPixel \ 8
    Dim top = Math.Max(view.ViewY, 0)
    Dim bottom = Math.Min(view.ViewY + view.ViewHeight, m_screen.Height)
    Dim left = Math.Max(view.ViewX, 0)
    Dim right = Math.Min(view.ViewX + view.ViewWidth, m_screen.Width)

    If bytesPerPixel = 4 Then
      Dim row32 = MemoryMarshal.Cast(Of Byte, UInteger)(m_back.AsSpan)
      Dim perRow = m_screen.Stride \ 4
      For y = top To bottom - 1
        Dim source = ((y - view.ViewY) * frame.Height \ view.ViewHeight) * frame.Width
        Dim target = y * perRow
        For x = left To right - 1
          row32(target + x) = m_converted(source + m_columns(x - view.ViewX))
        Next
      Next
    Else
      Dim row16 = MemoryMarshal.Cast(Of Byte, UShort)(m_back.AsSpan)
      Dim perRow = m_screen.Stride \ 2
      For y = top To bottom - 1
        Dim source = ((y - view.ViewY) * frame.Height \ view.ViewHeight) * frame.Width
        Dim target = y * perRow
        For x = left To right - 1
          row16(target + x) = CUShort(m_converted(source + m_columns(x - view.ViewX)) And &HFFFFUI)
        Next
      Next
    End If

    If m_vsync Then m_screen.WaitForVerticalBlank()
    Marshal.Copy(m_back, 0, m_screen.Memory, m_back.Length)

  End Sub

End Class
