Imports Avalonia
Imports Avalonia.Controls
Imports Avalonia.Media
Imports Avalonia.Media.Imaging
Imports Avalonia.Platform
Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

''' <summary>
''' A control that shows the engine's screen. It is the only part of the backend that draws, and it can be put anywhere in an
''' Avalonia window next to ordinary controls: <see cref="Show"/> gives it a frame, and Avalonia draws it with the rest of the UI.
''' </summary>
''' <remarks>
''' Avalonia sizes things in device independent units, and the engine counts pixels, so the control converts: a view in
''' pixels (from <see cref="RenderView"/>) is divided by <see cref="Scaling"/> to get units.
''' </remarks>
Friend NotInheritable Class PixelScreen
  Inherits Control

  Private m_bitmap As WriteableBitmap
  Private m_view As RenderView
  Private m_bytes As Byte()

  Public Sub New()
    ' Nearest neighbor, so the pixels stay square
    RenderOptions.SetBitmapInterpolationMode(Me, BitmapInterpolationMode.None)
    ClipToBounds = True
  End Sub

  ''' <summary>Device pixels per unit of Avalonia's layout (1 on a normal display, 2 on a 200% one).</summary>
  Public ReadOnly Property Scaling As Double
    Get
      Dim top = TopLevel.GetTopLevel(Me)
      Return If(top Is Nothing, 1.0, top.RenderScaling)
    End Get
  End Property

  ''' <summary>Copies a frame (RGBA pixels, as the engine makes them) into the bitmap Avalonia draws, and asks for a redraw.</summary>
  Public Sub Show(frame As Sprite, view As RenderView)

    ' The screen size can change while the program runs
    If m_bitmap Is Nothing OrElse m_bitmap.PixelSize.Width <> frame.Width OrElse m_bitmap.PixelSize.Height <> frame.Height Then
      m_bitmap?.Dispose()
      m_bitmap = New WriteableBitmap(New PixelSize(frame.Width, frame.Height), New Vector(96, 96), PixelFormat.Rgba8888, AlphaFormat.Opaque)
    End If

    ' The engine's pixels are four bytes each, R G B A, which is what Rgba8888 is
    Dim rowBytes = frame.Width * 4
    If m_bytes Is Nothing OrElse m_bytes.Length <> rowBytes * frame.Height Then ReDim m_bytes(rowBytes * frame.Height - 1)
    MemoryMarshal.AsBytes(frame.GetData.AsSpan()).CopyTo(m_bytes)

    Using locked = m_bitmap.Lock()
      If locked.RowBytes = rowBytes Then
        Marshal.Copy(m_bytes, 0, locked.Address, m_bytes.Length)
      Else
        ' The bitmap pads its rows
        For y = 0 To frame.Height - 1
          Marshal.Copy(m_bytes, y * rowBytes, locked.Address + y * locked.RowBytes, rowBytes)
        Next
      End If
    End Using

    m_view = view
    InvalidateVisual()

  End Sub

  ''' <summary>Blanks the screen.</summary>
  Public Sub Clear()
    m_bitmap?.Dispose()
    m_bitmap = Nothing
    InvalidateVisual()
  End Sub

  Public Overrides Sub Render(context As DrawingContext)

    ' The letterbox (what the screen does not fill) is black
    context.FillRectangle(Brushes.Black, New Rect(Bounds.Size))
    If m_bitmap Is Nothing Then Return

    Dim unitsPerPixel = 1.0 / Scaling
    Dim target As New Rect(m_view.ViewX * unitsPerPixel, m_view.ViewY * unitsPerPixel, m_view.ViewWidth * unitsPerPixel, m_view.ViewHeight * unitsPerPixel)
    context.DrawImage(m_bitmap, New Rect(0, 0, m_bitmap.PixelSize.Width, m_bitmap.PixelSize.Height), target)

  End Sub

End Class
