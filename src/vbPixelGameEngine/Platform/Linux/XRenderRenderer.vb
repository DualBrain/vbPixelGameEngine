Imports System.Runtime.InteropServices
Imports System.Threading

''' <summary>
''' The built-in XRender renderer for X11. It copies the screen into the window with the XRender extension, scaling it
''' to fit, so it needs no OpenGL. It draws into the window of a platform that implements <see cref="IX11Window"/>,
''' such as <see cref="X11Platform"/>.
''' </summary>
Public Class XRenderRenderer
  Implements IRenderer

  Private m_display As IntPtr
  Private m_window As IntPtr
  Private m_visual As IntPtr
  Private m_bits As UInteger()
  Private m_depth As Integer
  Private m_renderFormat As IntPtr
  Private m_windowPicture As UInteger

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice

    Dim x11Window = TryCast(platform, IX11Window)
    If x11Window Is Nothing Then Return False

    m_display = x11Window.Display
    m_window = x11Window.Window
    m_visual = x11Window.Visual
    m_depth = x11Window.Depth

    ' Check for XRender extension
    Dim major, minor, firstEvent, firstError As Integer
    If X11.XQueryExtension(m_display, "RENDER", major, minor, firstEvent, firstError) = 0 Then
      Console.WriteLine("ERROR: XRender extension not supported on this display.")
      Return False
    End If

    ' Get XRender format for the visual
    m_renderFormat = X11.XRenderFindVisualFormat(m_display, m_visual)
    If m_renderFormat = IntPtr.Zero Then
      Console.WriteLine("ERROR: XRenderFindVisualFormat failed.")
      Return False
    End If

    ' Create XRender Picture for the window
    m_windowPicture = X11.XRenderCreatePicture(m_display, m_window, m_renderFormat, 0, IntPtr.Zero)
    If m_windowPicture = 0 Then
      Console.WriteLine("ERROR: XRenderCreatePicture for window failed.")
      Return False
    End If

    ' Note: VSYNC is not directly supported in XRender; frame timing handled in DisplayFrame
    If Not vsync Then
      Console.WriteLine("NOTE: VSYNC control is not available with XRender.")
      Console.WriteLine("      Frame rate may be capped to display refresh rate.")
    End If

    Return True

  End Function

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
    If m_windowPicture <> 0 Then
      X11.XRenderFreePicture(m_display, m_windowPicture)
      m_windowPicture = 0
    End If
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame

    ' XRender rendering
    ' The engine's pixels are R,G,B,A bytes; X wants B,G,R,A
    Dim pixels = frame.GetData
    If m_bits Is Nothing OrElse m_bits.Length <> pixels.Length Then m_bits = New UInteger(pixels.Length - 1) {}
    For i = 0 To pixels.Length - 1
      Dim n = pixels(i).N
      m_bits(i) = (n And &HFF00FF00UI) Or ((n And &HFFUI) << 16) Or ((n >> 16) And &HFFUI)
    Next
    Dim pixel = GCHandle.Alloc(m_bits, GCHandleType.Pinned)
    Try
      Try
        Dim pixmap = X11.XCreatePixmap(m_display, m_window, CUInt(frame.Width), CUInt(frame.Height), CUInt(m_depth))
        If pixmap <> IntPtr.Zero Then
          Dim image = X11.XCreateImage(m_display, m_visual, CUInt(m_depth), 2, 0, pixel.AddrOfPinnedObject(), CUInt(frame.Width), CUInt(frame.Height), 32, 0)
          If image <> IntPtr.Zero Then
            Dim gc = X11.XCreateGC(m_display, pixmap, 0, IntPtr.Zero)
            If gc <> IntPtr.Zero Then
              X11.XPutImage(m_display, pixmap, gc, image, 0, 0, 0, 0, CUInt(frame.Width), CUInt(frame.Height))

              Dim pixPicture = X11.XRenderCreatePicture(m_display, pixmap, m_renderFormat, 0, IntPtr.Zero)
              If pixPicture <> 0 Then
                ' Set transform for scaling to fill the window
                Dim transform As X11.XTransform
                Dim scaleX = frame.Width / view.ViewWidth
                Dim scaleY = frame.Height / view.ViewHeight
                transform.m11 = CInt(scaleX * (1 << 16))
                transform.m12 = 0
                transform.m13 = 0
                transform.m21 = 0
                transform.m22 = CInt(scaleY * (1 << 16))
                transform.m23 = 0
                transform.m31 = 0
                transform.m32 = 0
                transform.m33 = 1 << 16
                Dim transformPtr = Marshal.AllocHGlobal(Marshal.SizeOf(transform))
                Marshal.StructureToPtr(transform, transformPtr, False)
                X11.XRenderSetPictureTransform(m_display, pixPicture, transformPtr)
                Marshal.FreeHGlobal(transformPtr)

                ' Clear the entire window to black
                Dim blackColor As X11.XRenderColor
                blackColor.red = 0
                blackColor.green = 0
                blackColor.blue = 0
                blackColor.alpha = &HFFFF
                Dim colorPtr = Marshal.AllocHGlobal(Marshal.SizeOf(blackColor))
                Marshal.StructureToPtr(blackColor, colorPtr, False)
                X11.XRenderFillRectangle(m_display, X11.PictOpSrc, m_windowPicture, colorPtr, 0, 0, CUInt(view.WindowWidth), CUInt(view.WindowHeight))
                Marshal.FreeHGlobal(colorPtr)

                ' XRenderComposite with transform applied to src
                'Console.WriteLine("View: " & view.ViewWidth & "x" & view.ViewHeight & " Screen: " & frame.Width & "x" & frame.Height & " Scale: " & scaleX)
                X11.XRenderComposite(m_display, X11.PictOpSrc, pixPicture, 0, m_windowPicture, 0, 0, 0, 0, view.ViewX, view.ViewY, CUInt(view.ViewWidth), CUInt(view.ViewHeight))

                ' Cleanup
                X11.XRenderFreePicture(m_display, pixPicture)
              End If
              X11.XFreeGC(m_display, gc)
            End If
            ' XDestroyImage  ' Avoid freeing pinned data
          End If
          X11.XFreePixmap(m_display, pixmap)
        End If
      Catch ex As Exception
        Console.WriteLine("Error in XRender rendering: " & ex.Message)
      End Try
    Finally
      pixel.Free()
    End Try
    ' Flush to display
    X11.XFlush(m_display)

    ' Cap frame rate to reduce X server load
    Thread.Sleep(16)  ' ~60 FPS

  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    ' Every frame starts by clearing the window, so there is nothing to do
  End Sub

End Class
