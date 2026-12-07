Imports System.Runtime.InteropServices
' A renderer that needs no graphics library at all: it copies each frame to the window with GDI's StretchDIBits,
' which is part of every Windows. It is the Windows counterpart of the library's XRender backend on Linux
' (a window system only, no OpenGL). The window comes from the platform through IWin32Window. It cannot draw decals itself,
' so the engine draws them in software. The same renderer, written out as a stand alone sample for learning how to make your
' own, is the BackendGdi example, in the Examples repository (github.com/DualBrain/Examples).

''' <summary>Draws the screen into a Win32 window with GDI.</summary>
Public NotInheritable Class GdiRenderer
  Implements IRenderer

  Private Const BI_RGB As Integer = 0
  Private Const DIB_RGB_COLORS As UInteger = 0
  Private Const SRCCOPY As UInteger = &HCC0020UI
  Private Const BLACKNESS As UInteger = &H42
  Private Const COLORONCOLOR As Integer = 3

  <StructLayout(LayoutKind.Sequential)>
  Private Structure BITMAPINFOHEADER
    Public biSize As Integer
    Public biWidth As Integer
    Public biHeight As Integer
    Public biPlanes As Short
    Public biBitCount As Short
    Public biCompression As Integer
    Public biSizeImage As Integer
    Public biXPelsPerMeter As Integer
    Public biYPelsPerMeter As Integer
    Public biClrUsed As Integer
    Public biClrImportant As Integer
  End Structure

  <DllImport("user32")> Private Shared Function GetDC(hWnd As IntPtr) As IntPtr
  End Function
  <DllImport("user32")> Private Shared Function ReleaseDC(hWnd As IntPtr, hdc As IntPtr) As Integer
  End Function
  <DllImport("gdi32")> Private Shared Function SetStretchBltMode(hdc As IntPtr, mode As Integer) As Integer
  End Function
  <DllImport("gdi32")> Private Shared Function PatBlt(hdc As IntPtr, x As Integer, y As Integer, width As Integer, height As Integer, rop As UInteger) As Integer
  End Function
  <DllImport("gdi32")> Private Shared Function StretchDIBits(hdc As IntPtr, xDest As Integer, yDest As Integer, destWidth As Integer, destHeight As Integer,
                                                             xSrc As Integer, ySrc As Integer, srcWidth As Integer, srcHeight As Integer,
                                                             bits As UInteger(), ByRef info As BITMAPINFOHEADER, usage As UInteger, rop As UInteger) As Integer
  End Function

  Private m_window As IntPtr
  Private m_deviceContext As IntPtr
  Private m_bits As UInteger()
  Private m_windowWidth As Integer
  Private m_windowHeight As Integer

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice

    Dim window = TryCast(platform, IWin32Window)
    If window Is Nothing OrElse window.WindowHandle = IntPtr.Zero Then Return False
    m_window = window.WindowHandle
    m_deviceContext = GetDC(m_window)
    If m_deviceContext = IntPtr.Zero Then Return False

    ' Nearest neighbor scaling, so pixels stay square and sharp
    SetStretchBltMode(m_deviceContext, COLORONCOLOR)
    Return True

  End Function

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
    If m_deviceContext <> IntPtr.Zero Then
      ReleaseDC(m_window, m_deviceContext)
      m_deviceContext = IntPtr.Zero
    End If
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame

    ' The engine's pixels are R,G,B,A bytes; a 32 bit DIB wants B,G,R,x
    Dim pixels = frame.GetData
    If m_bits Is Nothing OrElse m_bits.Length <> pixels.Length Then m_bits = New UInteger(pixels.Length - 1) {}
    For i = 0 To pixels.Length - 1
      Dim n = pixels(i).N
      m_bits(i) = (n And &HFF00FF00UI) Or ((n And &HFFUI) << 16) Or ((n >> 16) And &HFFUI)
    Next

    ' Black bars around the screen when the window is not the same shape (cleared again only when the window changes)
    If view.WindowWidth <> m_windowWidth OrElse view.WindowHeight <> m_windowHeight Then
      PatBlt(m_deviceContext, 0, 0, view.WindowWidth, view.WindowHeight, BLACKNESS)
      m_windowWidth = view.WindowWidth
      m_windowHeight = view.WindowHeight
    End If

    Dim info As New BITMAPINFOHEADER With {.biSize = Marshal.SizeOf(GetType(BITMAPINFOHEADER)),
                                           .biWidth = frame.Width,
                                           .biHeight = -frame.Height, ' negative: the first row is the top
                                           .biPlanes = 1,
                                           .biBitCount = 32,
                                           .biCompression = BI_RGB}
    StretchDIBits(m_deviceContext, view.ViewX, view.ViewY, view.ViewWidth, view.ViewHeight,
                  0, 0, frame.Width, frame.Height, m_bits, info, DIB_RGB_COLORS, SRCCOPY)

  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    PatBlt(m_deviceContext, 0, 0, m_windowWidth, m_windowHeight, BLACKNESS)
  End Sub

End Class
