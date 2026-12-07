Imports System.IO
Imports System.Drawing
Imports System.Runtime.InteropServices

Public Class Sprite

  Private m_pixelColData As Pixel()
  Private m_modeSample As Mode = Mode.Normal

  Public Enum Mode
    Normal
    Periodic
    ''' <summary>Reading outside the sprite gives the nearest edge pixel.</summary>
    Clamp
  End Enum

  ''' <summary>Which way <see cref="PixelGameEngine.DrawSprite"/> and DrawPartialSprite mirror the picture. The values combine: <c>Flip.Horizontal Or Flip.Vertical</c>.</summary>
  <Flags>
  Public Enum Flip
    None = 0
    Horizontal = 1
    Vertical = 2
  End Enum

  Public Property Width As Integer
  Public Property Height As Integer

  ''' <summary>The decoder used to load image files. Nothing (the default) means the system's own: GDI+ on Windows, libpng on Linux.</summary>
  Public Shared Property ImageLoader As IImageLoader

  Public Sub New()
    m_pixelColData = Nothing
    Width = 0
    Height = 0
  End Sub

  Public Sub New(imageFile As String, Optional pack As ResourcePack = Nothing)
    LoadFromFile(imageFile, pack)
  End Sub

  Public Sub New(w As Integer, h As Integer)
    If m_pixelColData IsNot Nothing Then
      Erase m_pixelColData
    End If
    Width = w
    Height = h
    m_pixelColData = New Pixel(Width * Height - 1) {}
    For i = 0 To Width * Height - 1
      m_pixelColData(i) = New Pixel(&H0, &H0, &H0, &HFF)
    Next
  End Sub

  Protected Overrides Sub Finalize()
    If m_pixelColData IsNot Nothing Then
      Erase m_pixelColData
    End If
  End Sub

  ''' <summary>Loads a sprite saved by <see cref="SaveToPGESprFile"/>: two Int32 values (width, height) followed by the packed pixels. Returns NoFile if the file is missing and Fail if its contents are not a valid sprite.</summary>
  Public Function LoadFromPGESprFile(imageFile As String, Optional pack As ResourcePack = Nothing) As PixelGameEngine.RCode

    Dim ReadData As Func(Of Stream, PixelGameEngine.RCode) =
      Function(iis As Stream) As PixelGameEngine.RCode
        Dim header = New Byte(7) {}
        iis.ReadExactly(header, 0, 8)
        Dim w = BitConverter.ToInt32(header, 0)
        Dim h = BitConverter.ToInt32(header, 4)
        If w < 0 OrElse h < 0 OrElse CLng(w) * h > Integer.MaxValue \ 4 Then Return PixelGameEngine.RCode.Fail
        Dim bytes = New Byte(w * h * 4 - 1) {}
        iis.ReadExactly(bytes, 0, bytes.Length)
        Dim data = New Pixel(w * h - 1) {}
        For i = 0 To data.Length - 1
          data(i).N = BitConverter.ToUInt32(bytes, i * 4)
        Next
        Width = w
        Height = h
        m_pixelColData = data
        Return PixelGameEngine.RCode.Ok
      End Function

    Try
      If pack Is Nothing Then
        Using ifs = New FileStream(imageFile, FileMode.Open, FileAccess.Read)
          Return ReadData(ifs)
        End Using
      Else
        Dim rb = pack.GetFileBuffer(imageFile)
        Using iss = New MemoryStream(rb.Data)
          Return ReadData(iss)
        End Using
      End If
    Catch ex As Exception When TypeOf ex Is FileNotFoundException OrElse TypeOf ex Is DirectoryNotFoundException
      Return PixelGameEngine.RCode.NoFile
    Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is KeyNotFoundException
      Return PixelGameEngine.RCode.Fail
    End Try

  End Function

  Public Function SaveToPGESprFile(imageFile As String) As PixelGameEngine.RCode

    If m_pixelColData Is Nothing Then
      Return PixelGameEngine.RCode.Fail
    End If

    Try
      Dim bytes = New Byte(8 + Width * Height * 4 - 1) {}
      BitConverter.TryWriteBytes(bytes.AsSpan(0, 4), Width)
      BitConverter.TryWriteBytes(bytes.AsSpan(4, 4), Height)
      For i = 0 To Width * Height - 1
        Dim p = m_pixelColData(i)
        BitConverter.TryWriteBytes(bytes.AsSpan(8 + i * 4, 4), p.N)
      Next
      File.WriteAllBytes(imageFile, bytes)
    Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is NotSupportedException
      Return PixelGameEngine.RCode.Fail
    End Try

    Return PixelGameEngine.RCode.Ok

  End Function

  Public Function LoadFromFile(imageFile As String, Optional pack As ResourcePack = Nothing) As PixelGameEngine.RCode

    If String.IsNullOrWhiteSpace(imageFile) Then Return PixelGameEngine.RCode.Ok

    If ImageLoader IsNot Nothing Then Return LoadFromFileWith(imageFile, pack, AddressOf ImageLoader.Decode)
    If OperatingSystem.IsBrowser() Then Return LoadFromFileWith(imageFile, pack, AddressOf New ManagedPngLoader().Decode) ' a page has no decoder of its own
    If OperatingSystem.IsWindowsVersionAtLeast(7) Then Return LoadFromFileWindows(imageFile, pack)
    If OperatingSystem.IsLinux() Then Return LoadFromFileLinux(imageFile, pack)

    Return PixelGameEngine.RCode.NoFile

  End Function

  <Runtime.Versioning.SupportedOSPlatform("windows7.0")>
  Private Function LoadFromFileWindows(imageFile As String, pack As ResourcePack) As PixelGameEngine.RCode

    Dim bmp As Bitmap = Nothing

    Try
      If pack IsNot Nothing Then
        ' Load sprite from input stream
        Dim rb = pack.GetFileBuffer(imageFile)
        Dim ms = New MemoryStream(rb.vMemory.ToArray())
        bmp = DirectCast(Bitmap.FromStream(ms), Bitmap)
      Else
        ' Load sprite from file
        bmp = DirectCast(Bitmap.FromFile(imageFile), Bitmap)
      End If
    Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is OutOfMemoryException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is KeyNotFoundException OrElse TypeOf ex Is InvalidOperationException OrElse TypeOf ex Is ExternalException
      Return PixelGameEngine.RCode.NoFile
    End Try

    Width = bmp.Width
    Height = bmp.Height
    m_pixelColData = New Pixel(Width * Height - 1) {}

    For x = 0 To Width - 1
      For y = 0 To Height - 1
        Dim c = bmp.GetPixel(x, y)
        SetPixel(x, y, New Pixel(c.R, c.G, c.B, c.A))
      Next
    Next

    bmp.Dispose()

    Return PixelGameEngine.RCode.Ok

  End Function

  Private Delegate Function DecodeFunction(data As Byte(), ByRef width As Integer, ByRef height As Integer) As Byte()

  ''' <summary>Loads a PNG through libpng, like olcPixelGameEngine 1.24 does on Linux. Other image formats are not supported there.</summary>
  Private Function LoadFromFileLinux(imageFile As String, pack As ResourcePack) As PixelGameEngine.RCode
    Return LoadFromFileWith(imageFile, pack, AddressOf DecodeWithLibPng)
  End Function

  Private Shared Function DecodeWithLibPng(data As Byte(), ByRef width As Integer, ByRef height As Integer) As Byte()
    Try
      Return LibPng.DecodeRgba(data, width, height)
    Catch ex As Exception When TypeOf ex Is DllNotFoundException OrElse TypeOf ex Is EntryPointNotFoundException
      Return Nothing
    End Try
  End Function

  ''' <summary>Reads the file (or the resource pack's copy of it) and decodes it into RGBA pixels with the given decoder.</summary>
  Private Function LoadFromFileWith(imageFile As String, pack As ResourcePack, decode As DecodeFunction) As PixelGameEngine.RCode

    Dim bytes As Byte()
    Try
      If pack IsNot Nothing Then
        bytes = pack.GetFileBuffer(imageFile).vMemory.ToArray()
      Else
        If Not File.Exists(imageFile) Then Return PixelGameEngine.RCode.NoFile
        bytes = File.ReadAllBytes(imageFile)
      End If
    Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is KeyNotFoundException OrElse TypeOf ex Is InvalidOperationException
      Return PixelGameEngine.RCode.NoFile
    End Try

    Dim w As Integer, h As Integer
    Dim rgba = decode(bytes, w, h)

    If rgba Is Nothing Then
      Width = 0
      Height = 0
      m_pixelColData = Nothing
      Return PixelGameEngine.RCode.Fail
    End If

    Width = w
    Height = h
    m_pixelColData = New Pixel(Width * Height - 1) {}
    For y = 0 To Height - 1
      For x = 0 To Width - 1
        Dim i = (y * Width + x) * 4
        SetPixel(x, y, New Pixel(rgba(i), rgba(i + 1), rgba(i + 2), rgba(i + 3)))
      Next
    Next

    Return PixelGameEngine.RCode.Ok

  End Function

  Public Sub SetSampleMode(Optional mode As Mode = Mode.Normal)
    m_modeSample = mode
  End Sub

  Public Function SetPixel(x As Integer, y As Integer, p As Pixel) As Boolean
    If x >= 0 AndAlso x < Width AndAlso y >= 0 AndAlso y < Height Then
      m_pixelColData(y * Width + x) = p
      Return True
    Else
      Return False
    End If
  End Function

  Public Function SetPixel(pos As Vi2d, p As Pixel) As Boolean
    Return SetPixel(pos.x, pos.y, p)
  End Function

  Public Function GetPixel(pos As Vi2d) As Pixel
    Return GetPixel(pos.x, pos.y)
  End Function

  Public Function GetPixel(x As Integer, y As Integer) As Pixel
    If m_modeSample = Mode.Normal Then
      If x >= 0 AndAlso x < Width AndAlso y >= 0 AndAlso y < Height Then
        Dim p = m_pixelColData(y * Width + x)
        Return p
      Else
        Return New Pixel(0, 0, 0, 0)
      End If
    ElseIf m_modeSample = Mode.Periodic Then
      Dim p = m_pixelColData(Math.Abs(y Mod Height) * Width + Math.Abs(x Mod Width))
      Return p
    Else
      Return m_pixelColData(Math.Max(0, Math.Min(y, Height - 1)) * Width + Math.Max(0, Math.Min(x, Width - 1)))
    End If
  End Function

  ''' <summary>The part of the sprite at <paramref name="pos"/>, <paramref name="size"/> big, to draw with <see cref="PixelGameEngine.DrawSprite(Vf2d, SpritePatch)"/>.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX001")>
  Public Function Patch(pos As Vi2d, size As Vi2d) As SpritePatch
    Dim w = CSng(Width), h = CSng(Height)
    Return Patch(New Vf2d(pos.x / w, (pos.y + size.y) / h), New Vf2d(pos.x / w, pos.y / h),
                 New Vf2d((pos.x + size.x) / w, pos.y / h), New Vf2d((pos.x + size.x) / w, (pos.y + size.y) / h))
  End Function

  ''' <summary>A patch from four corners in texture coordinates: bottom left, top left, top right, bottom right.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX001")>
  Public Function Patch(pBL As Vf2d, pTL As Vf2d, pTR As Vf2d, pBR As Vf2d) As SpritePatch
    Return New SpritePatch With {.Sprite = Me, .Coords = {pBL, pTL, pTR, pBR}}
  End Function

  ''' <summary>The whole sprite as a patch.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX001")>
  Public Shared Widening Operator CType(sprite As Sprite) As SpritePatch
    Return sprite.Patch(New Vi2d(0, 0), New Vi2d(sprite.Width, sprite.Height))
  End Operator

  ''' <summary>The width and height of the sprite.</summary>
  Public ReadOnly Property Size As Vi2d
    Get
      Return New Vi2d(Width, Height)
    End Get
  End Property

  ''' <summary>Gives the sprite a new size. Its pixels are replaced by opaque black ones.</summary>
  Public Sub SetSize(w As Integer, h As Integer)
    Width = w
    Height = h
    m_pixelColData = New Pixel(Width * Height - 1) {}
    For i = 0 To Width * Height - 1
      m_pixelColData(i) = New Pixel(&H0, &H0, &H0, &HFF)
    Next
  End Sub

  ''' <summary>A new sprite with the same pixels and sample mode.</summary>
  Public Function Duplicate() As Sprite
    Dim copy As New Sprite(Width, Height)
    If m_pixelColData IsNot Nothing Then Array.Copy(m_pixelColData, copy.m_pixelColData, m_pixelColData.Length)
    copy.m_modeSample = m_modeSample
    Return copy
  End Function

  ''' <summary>A new sprite with a copy of one part of this one.</summary>
  Public Function Duplicate(pos As Vi2d, size As Vi2d) As Sprite
    Dim copy As New Sprite(size.x, size.y)
    For y = 0 To size.y - 1
      For x = 0 To size.x - 1
        copy.SetPixel(x, y, GetPixel(pos.x + x, pos.y + y))
      Next
    Next
    Return copy
  End Function

  Public Function Sample(uv As Vf2d) As Pixel
    Return Sample(uv.x, uv.y)
  End Function

  Public Function SampleBL(uv As Vf2d) As Pixel
    Return SampleBL(uv.x, uv.y)
  End Function

  Public Function Sample(x As Single, y As Single) As Pixel
    Dim sx = Math.Min(CInt(Fix(x * Width)), Width - 1)
    Dim sy = Math.Min(CInt(Fix(y * Height)), Height - 1)
    Return GetPixel(sx, sy)
  End Function

  Public Function SampleBL(u As Single, v As Single) As Pixel

    u = u * Width - 0.5F
    v = v * Height - 0.5F
    Dim x = CInt(Math.Floor(u))
    Dim y = CInt(Math.Floor(v))
    Dim uRatio = u - x
    Dim vRatio = v - y
    Dim uOpposite = 1.0F - uRatio
    Dim vOpposite = 1.0F - vRatio

    Dim p1 = GetPixel(Math.Max(x, 0), Math.Max(y, 0))
    Dim p2 = GetPixel(Math.Min(x + 1, Width - 1), Math.Max(y, 0))
    Dim p3 = GetPixel(Math.Max(x, 0), Math.Min(y + 1, Height - 1))
    Dim p4 = GetPixel(Math.Min(x + 1, Width - 1), Math.Min(y + 1, Height - 1))

    Return New Pixel(CByte(Fix((p1.R * uOpposite + p2.R * uRatio) * vOpposite + (p3.R * uOpposite + p4.R * uRatio) * vRatio)),
                     CByte(Fix((p1.G * uOpposite + p2.G * uRatio) * vOpposite + (p3.G * uOpposite + p4.G * uRatio) * vRatio)),
                     CByte(Fix((p1.B * uOpposite + p2.B * uRatio) * vOpposite + (p3.B * uOpposite + p4.B * uRatio) * vRatio)))

  End Function

  Public ReadOnly Property GetData() As Pixel()
    Get
      Return m_pixelColData
    End Get
  End Property

End Class

''' <summary>The part of libpng's simplified API (libpng 1.6 or later) used to decode PNG images on Linux. It avoids the setjmp/longjmp error handling of the classic API, which cannot cross a P/Invoke boundary.</summary>
Friend Module LibPng

  Private Const PNG_IMAGE_VERSION As Integer = 1
  Private Const PNG_FORMAT_RGBA As Integer = 3

  ' png_image is 104 bytes on 64-bit platforms. libpng keeps the address of the struct it was given
  ' between calls, so it lives in one block of native memory instead of being marshaled as a copy.
  Private Const ImageSize As Integer = 104
  Private Const OffsetVersion As Integer = 8
  Private Const OffsetWidth As Integer = 12
  Private Const OffsetHeight As Integer = 16
  Private Const OffsetFormat As Integer = 20
  Private Const OffsetFlags As Integer = 24
  Private Const PNG_IMAGE_FLAG_16BIT_sRGB As Integer = 4 ' treat 16-bit data as already sRGB, so it is only reduced to 8 bits like png_set_strip_16

  Private Declare Function png_image_begin_read_from_memory Lib "libpng16.so.16" (image As IntPtr, memory As Byte(), size As UIntPtr) As Integer
  Private Declare Function png_image_finish_read Lib "libpng16.so.16" (image As IntPtr, background As IntPtr, buffer As Byte(), rowStride As Integer, colormap As IntPtr) As Integer
  Private Declare Sub png_image_free Lib "libpng16.so.16" (image As IntPtr)

  ''' <summary>Decodes a PNG into 8-bit RGBA. Returns Nothing if the data is not a valid PNG.</summary>
  Friend Function DecodeRgba(data As Byte(), ByRef width As Integer, ByRef height As Integer) As Byte()

    Dim image = Marshal.AllocHGlobal(ImageSize)
    Try
      For i = 0 To ImageSize - 1
        Marshal.WriteByte(image, i, 0)
      Next
      Marshal.WriteInt32(image, OffsetVersion, PNG_IMAGE_VERSION)

      If png_image_begin_read_from_memory(image, data, CType(data.Length, UIntPtr)) = 0 Then
        png_image_free(image)
        Return Nothing
      End If

      Try
        Dim w = Marshal.ReadInt32(image, OffsetWidth)
        Dim h = Marshal.ReadInt32(image, OffsetHeight)
        If w <= 0 OrElse h <= 0 OrElse CLng(w) * h > Integer.MaxValue \ 4 Then Return Nothing
        Marshal.WriteInt32(image, OffsetFormat, PNG_FORMAT_RGBA)
        Marshal.WriteInt32(image, OffsetFlags, PNG_IMAGE_FLAG_16BIT_sRGB)
        Dim buffer = New Byte(w * h * 4 - 1) {}
        If png_image_finish_read(image, IntPtr.Zero, buffer, 0, IntPtr.Zero) = 0 Then Return Nothing
        width = w
        height = h
        Return buffer
      Finally
        png_image_free(image)
      End Try
    Finally
      Marshal.FreeHGlobal(image)
    End Try

  End Function

End Module
