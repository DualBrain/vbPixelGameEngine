Imports System.IO
Imports System.Drawing

Public Class Sprite

  Private m_pixelColData As Pixel()
  Private m_modeSample As Mode = Mode.Normal

  Public Enum Mode
    Normal
    Periodic
  End Enum

  Public Property Width As Integer
  Public Property Height As Integer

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
        BitConverter.TryWriteBytes(bytes.AsSpan(8 + i * 4, 4), m_pixelColData(i).N)
      Next
      File.WriteAllBytes(imageFile, bytes)
    Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is NotSupportedException
      Return PixelGameEngine.RCode.Fail
    End Try

    Return PixelGameEngine.RCode.Ok

  End Function

  Public Function LoadFromFile(imageFile As String, Optional pack As ResourcePack = Nothing) As PixelGameEngine.RCode

    If String.IsNullOrWhiteSpace(imageFile) Then Return PixelGameEngine.RCode.Ok

    Dim bmp As Bitmap = Nothing

    If OperatingSystem.IsWindowsVersionAtLeast(7) Then ' IsOSPlatform(Windows) Then
      Try
        If pack IsNot Nothing Then
          ' Load sprite from input stream
          Dim rb = pack.GetFileBuffer(imageFile)
          Dim ms = New MemoryStream(rb.vMemory.ToArray())
          'bmp = DirectCast(Bitmap.FromStream(ms), Bitmap)
          bmp = DirectCast(Bitmap.FromStream(ms), Bitmap)
        Else
          ' Load sprite from file
          bmp = DirectCast(Bitmap.FromFile(imageFile), Bitmap)
        End If
      Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is OutOfMemoryException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is KeyNotFoundException OrElse TypeOf ex Is InvalidOperationException
        Return PixelGameEngine.RCode.NoFile
      End Try
    End If

    If bmp Is Nothing Then Return PixelGameEngine.RCode.NoFile
    If OperatingSystem.IsWindowsVersionAtLeast(7) Then
      Width = bmp.Width
      Height = bmp.Height
    End If
    m_pixelColData = New Pixel(Width * Height - 1) {}

    For x = 0 To Width - 1
      For y = 0 To Height - 1
        Dim c = Drawing.Color.Black
        If OperatingSystem.IsWindowsVersionAtLeast(7) Then
          c = bmp.GetPixel(x, y)
        End If
        SetPixel(x, y, New Pixel(c.R, c.G, c.B, c.A))
      Next
    Next

    If OperatingSystem.IsWindowsVersionAtLeast(7) Then
      bmp.Dispose()
    End If

    Return PixelGameEngine.RCode.Ok

  End Function

  Public Sub SetSampleMode(Optional mode As Mode = Mode.Normal)
    m_modeSample = mode
  End Sub

  Public Function SetPixel(x As Integer, y As Integer, p As Pixel) As Boolean
    If x >= 0 AndAlso x < Width AndAlso y >= 0 AndAlso y < Height Then
      If OperatingSystem.IsLinux Then Dim t = p.R : p.R = p.B : p.B = t
      m_pixelColData(y * Width + x) = p
      Return True
    Else
      Return False
    End If
  End Function

  Public Function GetPixel(x As Integer, y As Integer) As Pixel
    If m_modeSample = Mode.Normal Then
      If x >= 0 AndAlso x < Width AndAlso y >= 0 AndAlso y < Height Then
        Dim p = m_pixelColData(y * Width + x)
        If OperatingSystem.IsLinux Then Dim t = p.R : p.R = p.B : p.B = t
        Return p
      Else
        Return New Pixel(0, 0, 0, &HFF)
      End If
    Else
      Dim p = m_pixelColData(Math.Abs(y Mod Height) * Width + Math.Abs(x Mod Width))
      If OperatingSystem.IsLinux Then Dim t = p.R : p.R = p.B : p.B = t
      Return p
    End If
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
