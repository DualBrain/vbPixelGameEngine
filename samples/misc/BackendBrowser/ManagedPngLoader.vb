Imports System.IO
Imports System.IO.Compression
Imports VbPixelGameEngine

' A web browser offers a program neither GDI+ nor libpng, so this decodes PNG files in managed code, using only what .NET
' itself has (ZLibStream for the compressed data). It handles every color type and bit depth except interlaced (Adam7)
' images, which are refused. Plug it in with Sprite.ImageLoader = New ManagedPngLoader.

''' <summary>Decodes PNG files without any native library.</summary>
Friend NotInheritable Class ManagedPngLoader
  Implements IImageLoader

  Private Shared ReadOnly Signature As Byte() = {&H89, &H50, &H4E, &H47, &HD, &HA, &H1A, &HA}

  Public Function Decode(data As Byte(), ByRef width As Integer, ByRef height As Integer) As Byte() Implements IImageLoader.Decode
    Try
      Return DecodePng(data, width, height)
    Catch ex As Exception When TypeOf ex Is InvalidDataException OrElse TypeOf ex Is IndexOutOfRangeException OrElse TypeOf ex Is EndOfStreamException OrElse TypeOf ex Is OverflowException
      Return Nothing
    End Try
  End Function

  Private Shared Function BigEndian(data As Byte(), offset As Integer) As Integer
    Return (CInt(data(offset)) << 24) Or (CInt(data(offset + 1)) << 16) Or (CInt(data(offset + 2)) << 8) Or data(offset + 3)
  End Function

  Private Shared Function DecodePng(data As Byte(), ByRef width As Integer, ByRef height As Integer) As Byte()

    If data.Length < 8 Then Return Nothing
    For i = 0 To 7
      If data(i) <> Signature(i) Then Return Nothing
    Next

    Dim depth, colorType, interlace As Integer
    Dim palette As Byte() = Nothing
    Dim transparency As Byte() = Nothing
    Dim compressed As New MemoryStream
    Dim w, h As Integer

    ' The chunks: length, four letter type, data, checksum
    Dim pos = 8
    While pos + 8 <= data.Length
      Dim length = BigEndian(data, pos)
      Dim type = System.Text.Encoding.ASCII.GetString(data, pos + 4, 4)
      Dim start = pos + 8
      If length < 0 OrElse start + length > data.Length Then Return Nothing
      Select Case type
        Case "IHDR"
          w = BigEndian(data, start)
          h = BigEndian(data, start + 4)
          depth = data(start + 8)
          colorType = data(start + 9)
          interlace = data(start + 12)
        Case "PLTE" : palette = data.AsSpan(start, length).ToArray()
        Case "tRNS" : transparency = data.AsSpan(start, length).ToArray()
        Case "IDAT" : compressed.Write(data, start, length)
      End Select
      If type = "IEND" Then Exit While
      pos = start + length + 4
    End While

    If w <= 0 OrElse h <= 0 OrElse interlace <> 0 Then Return Nothing
    Dim channels As Integer
    Select Case colorType
      Case 0, 3 : channels = 1
      Case 2 : channels = 3
      Case 4 : channels = 2
      Case 6 : channels = 4
      Case Else : Return Nothing
    End Select
    If colorType = 3 AndAlso palette Is Nothing Then Return Nothing

    Dim bitsPerPixel = channels * depth
    Dim stride = (w * bitsPerPixel + 7) \ 8
    Dim bytesPerPixel = Math.Max(1, bitsPerPixel \ 8)

    ' The pixel rows, each led by a filter type byte
    Dim raw(h * (stride + 1) - 1) As Byte
    compressed.Position = 0
    Using inflater As New ZLibStream(compressed, CompressionMode.Decompress)
      inflater.ReadExactly(raw, 0, raw.Length)
    End Using

    Dim rgba(w * h * 4 - 1) As Byte
    Dim prior(stride - 1) As Byte
    Dim line(stride - 1) As Byte
    Dim maxValue = (1 << Math.Min(depth, 16)) - 1

    For y = 0 To h - 1

      Dim rowStart = y * (stride + 1)
      Array.Copy(raw, rowStart + 1, line, 0, stride)
      Unfilter(raw(rowStart), line, prior, bytesPerPixel)

      For x = 0 To w - 1
        Dim o = (y * w + x) * 4
        Select Case colorType
          Case 0 ' gray
            Dim v = Sample(line, x, depth)
            Dim g = Scale(v, depth)
            rgba(o) = g : rgba(o + 1) = g : rgba(o + 2) = g
            rgba(o + 3) = If(transparency IsNot Nothing AndAlso transparency.Length >= 2 AndAlso v = ((CInt(transparency(0)) << 8) Or transparency(1)), CByte(0), CByte(255))
          Case 2 ' RGB
            Dim r = Sample(line, x * 3, depth)
            Dim g = Sample(line, x * 3 + 1, depth)
            Dim b = Sample(line, x * 3 + 2, depth)
            rgba(o) = Scale(r, depth) : rgba(o + 1) = Scale(g, depth) : rgba(o + 2) = Scale(b, depth)
            Dim clear = transparency IsNot Nothing AndAlso transparency.Length >= 6 AndAlso
                        r = ((CInt(transparency(0)) << 8) Or transparency(1)) AndAlso
                        g = ((CInt(transparency(2)) << 8) Or transparency(3)) AndAlso
                        b = ((CInt(transparency(4)) << 8) Or transparency(5))
            rgba(o + 3) = If(clear, CByte(0), CByte(255))
          Case 3 ' palette
            Dim index = Sample(line, x, depth)
            If index * 3 + 2 >= palette.Length Then Return Nothing
            rgba(o) = palette(index * 3) : rgba(o + 1) = palette(index * 3 + 1) : rgba(o + 2) = palette(index * 3 + 2)
            rgba(o + 3) = If(transparency IsNot Nothing AndAlso index < transparency.Length, transparency(index), CByte(255))
          Case 4 ' gray with alpha
            Dim g = Scale(Sample(line, x * 2, depth), depth)
            rgba(o) = g : rgba(o + 1) = g : rgba(o + 2) = g
            rgba(o + 3) = Scale(Sample(line, x * 2 + 1, depth), depth)
          Case 6 ' RGBA
            rgba(o) = Scale(Sample(line, x * 4, depth), depth)
            rgba(o + 1) = Scale(Sample(line, x * 4 + 1, depth), depth)
            rgba(o + 2) = Scale(Sample(line, x * 4 + 2, depth), depth)
            rgba(o + 3) = Scale(Sample(line, x * 4 + 3, depth), depth)
        End Select
      Next

      Array.Copy(line, prior, stride)

    Next

    width = w
    height = h
    Return rgba

  End Function

  ''' <summary>The sample at an index in a row, as stored (1, 2, 4, 8 or 16 bits).</summary>
  Private Shared Function Sample(line As Byte(), index As Integer, depth As Integer) As Integer
    Select Case depth
      Case 8 : Return line(index)
      Case 16 : Return (CInt(line(index * 2)) << 8) Or line(index * 2 + 1)
      Case Else
        Dim bit = index * depth
        Dim shift = 8 - depth - (bit And 7)
        Return (line(bit >> 3) >> shift) And ((1 << depth) - 1)
    End Select
  End Function

  ''' <summary>A sample as an 8 bit value.</summary>
  Private Shared Function Scale(value As Integer, depth As Integer) As Byte
    Select Case depth
      Case 8 : Return CByte(value)
      Case 16 : Return CByte(value >> 8)
      Case Else : Return CByte(value * 255 \ ((1 << depth) - 1))
    End Select
  End Function

  ''' <summary>Undoes a row's filter in place; <paramref name="prior"/> is the previous row, already unfiltered.</summary>
  Private Shared Sub Unfilter(filter As Byte, line As Byte(), prior As Byte(), bytesPerPixel As Integer)
    For i = 0 To line.Length - 1
      Dim a = If(i >= bytesPerPixel, CInt(line(i - bytesPerPixel)), 0)
      Dim b = CInt(prior(i))
      Dim c = If(i >= bytesPerPixel, CInt(prior(i - bytesPerPixel)), 0)
      Dim predicted As Integer
      Select Case filter
        Case 0 : predicted = 0
        Case 1 : predicted = a
        Case 2 : predicted = b
        Case 3 : predicted = (a + b) \ 2
        Case 4
          Dim p = a + b - c
          Dim pa = Math.Abs(p - a)
          Dim pb = Math.Abs(p - b)
          Dim pc = Math.Abs(p - c)
          predicted = If(pa <= pb AndAlso pa <= pc, a, If(pb <= pc, b, c))
        Case Else : Throw New InvalidDataException("Unknown PNG filter")
      End Select
      line(i) = CByte((line(i) + predicted) And &HFF)
    Next
  End Sub

End Class
