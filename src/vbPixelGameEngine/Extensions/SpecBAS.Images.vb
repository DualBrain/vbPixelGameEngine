Imports System
Imports System.IO
Imports System.IO.Compression

' SpecBAS's LOAD for pictures: GRAPHIC NEW id LOAD "file", WINDOW NEW id, x, y, w, h LOAD "file", and PALETTE COPY / GRAPHIC REMAP, which
' work with the palette a picture file carries.
'
' SpecBAS pictures are palette indexed, so an 8-bit (or 4-bit) indexed PNG or BMP is read here directly: its pixels stay palette indexes and its
' palette is kept, for PALETTE COPY to install on the screen. That is why this does not go through Sprite (which decodes to RGBA and drops the
' palette). Anything else (a true color PNG, a GIF, a JPEG) is loaded with Sprite and each pixel is matched to the nearest color of the
' current palette. Pictures are looked up by file name in an "assets" folder beside the program.
Partial Public Class SpecBAS

  Private Class IndexedImage
    Friend W As Integer
    Friend H As Integer
    Friend Idx As Byte()
    Friend Pal As Pixel()
  End Class

  ''' <summary>Where LOAD looks for a file: the "assets" folder beside the program, matching the name without its path or case.</summary>
  Public Shared AssetFolder As String = Path.Combine(AppContext.BaseDirectory, "assets")

  Public Shared Function FindAsset(name As String) As String
    If String.IsNullOrWhiteSpace(name) Then Return Nothing
    Dim leaf = name.Replace("\"c, "/"c)
    leaf = leaf.Substring(leaf.LastIndexOf("/"c) + 1)
    leaf = leaf.Substring(leaf.LastIndexOf(":"c) + 1)
    If File.Exists(name) Then Return name
    If Not Directory.Exists(AssetFolder) Then Return Nothing
    For Each f In Directory.EnumerateFiles(AssetFolder)
      If String.Equals(Path.GetFileName(f), leaf, StringComparison.OrdinalIgnoreCase) Then Return f
    Next
    Return Nothing
  End Function

  ''' <summary>Reads an indexed PNG or BMP (with a palette, 8 bits or less per pixel, no interlacing), or Nothing for any other kind of file.</summary>
  Private Shared Function ReadIndexed(data As Byte()) As IndexedImage
    Try
      If data.Length > 8 AndAlso data(0) = &H89 AndAlso data(1) = &H50 AndAlso data(2) = &H4E AndAlso data(3) = &H47 Then Return ReadPng(data)
      If data.Length > 54 AndAlso data(0) = AscW("B"c) AndAlso data(1) = AscW("M"c) Then Return ReadBmp(data)
    Catch ex As Exception When TypeOf ex Is InvalidDataException OrElse TypeOf ex Is IndexOutOfRangeException OrElse TypeOf ex Is ArgumentException
      Return Nothing
    End Try
    Return Nothing
  End Function

  Private Shared Function BigEndian(d As Byte(), p As Integer) As Integer
    Return (CInt(d(p)) << 24) Or (CInt(d(p + 1)) << 16) Or (CInt(d(p + 2)) << 8) Or d(p + 3)
  End Function

  Private Shared Function ReadPng(data As Byte()) As IndexedImage
    Dim pos = 8
    Dim w, h, depth, colorType, interlace As Integer
    Dim pal As Byte() = Nothing
    Dim idat As New MemoryStream()
    While pos + 8 <= data.Length
      Dim length = BigEndian(data, pos)
      Dim type = System.Text.Encoding.ASCII.GetString(data, pos + 4, 4)
      Dim start = pos + 8
      Select Case type
        Case "IHDR"
          w = BigEndian(data, start) : h = BigEndian(data, start + 4)
          depth = data(start + 8) : colorType = data(start + 9) : interlace = data(start + 12)
        Case "PLTE" : pal = data.AsSpan(start, length).ToArray()
        Case "IDAT" : idat.Write(data, start, length)
      End Select
      If type = "IEND" Then Exit While
      pos = start + length + 4
    End While
    If w <= 0 OrElse h <= 0 OrElse interlace <> 0 OrElse depth > 8 Then Return Nothing
    If Not (colorType = 3 AndAlso pal IsNot Nothing) AndAlso colorType <> 0 Then Return Nothing

    idat.Position = 0
    Dim rowBytes = (w * depth + 7) \ 8
    Dim raw(h * (rowBytes + 1) - 1) As Byte
    Using z As New ZLibStream(idat, CompressionMode.Decompress)
      Dim got = 0
      While got < raw.Length
        Dim n = z.Read(raw, got, raw.Length - got)
        If n <= 0 Then Exit While
        got += n
      End While
      If got < raw.Length Then Return Nothing
    End Using

    ' undo the row filters (one byte per pixel at most, so the "left" neighbor is the previous byte)
    Dim rows(h * rowBytes - 1) As Byte
    For y = 0 To h - 1
      Dim filter = raw(y * (rowBytes + 1))
      For x = 0 To rowBytes - 1
        Dim v = CInt(raw(y * (rowBytes + 1) + 1 + x))
        Dim a = If(x > 0, CInt(rows(y * rowBytes + x - 1)), 0)
        Dim b = If(y > 0, CInt(rows((y - 1) * rowBytes + x)), 0)
        Dim c = If(x > 0 AndAlso y > 0, CInt(rows((y - 1) * rowBytes + x - 1)), 0)
        Select Case filter
          Case 1 : v += a
          Case 2 : v += b
          Case 3 : v += (a + b) \ 2
          Case 4
            Dim p = a + b - c
            Dim pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c)
            v += If(pa <= pb AndAlso pa <= pc, a, If(pb <= pc, b, c))
        End Select
        rows(y * rowBytes + x) = CByte(v And 255)
      Next
    Next

    Dim img As New IndexedImage With {.W = w, .H = h, .Idx = New Byte(w * h - 1) {}}
    Dim mask = (1 << depth) - 1
    For y = 0 To h - 1
      For x = 0 To w - 1
        Dim bit = x * depth
        Dim b = rows(y * rowBytes + (bit >> 3))
        img.Idx(y * w + x) = CByte((b >> (8 - depth - (bit And 7))) And mask)
      Next
    Next
    Dim count = 1 << depth
    ReDim img.Pal(255)
    For i = 0 To 255
      If colorType = 3 Then
        If i * 3 + 2 < pal.Length Then img.Pal(i) = New Pixel(pal(i * 3), pal(i * 3 + 1), pal(i * 3 + 2)) Else img.Pal(i) = New Pixel(0, 0, 0)
      Else
        Dim gray = CByte(If(i < count, i * 255 \ (count - 1), 0))
        img.Pal(i) = New Pixel(gray, gray, gray)
      End If
    Next
    Return img
  End Function

  Private Shared Function ReadBmp(d As Byte()) As IndexedImage
    Dim offset = BitConverter.ToInt32(d, 10)
    Dim dib = BitConverter.ToInt32(d, 14)
    Dim w = BitConverter.ToInt32(d, 18), h = BitConverter.ToInt32(d, 22)
    Dim bpp = BitConverter.ToInt16(d, 28)
    Dim compression = BitConverter.ToInt32(d, 30)
    If compression <> 0 OrElse (bpp <> 8 AndAlso bpp <> 4) OrElse w <= 0 OrElse h = 0 Then Return Nothing
    Dim used = BitConverter.ToInt32(d, 46)
    If used <= 0 OrElse used > (1 << bpp) Then used = 1 << bpp
    Dim topDown = h < 0
    h = Math.Abs(h)
    Dim img As New IndexedImage With {.W = w, .H = h, .Idx = New Byte(w * h - 1) {}}
    ReDim img.Pal(255)
    For i = 0 To 255
      If i < used Then
        Dim p = 14 + dib + i * 4
        img.Pal(i) = New Pixel(d(p + 2), d(p + 1), d(p))
      Else
        img.Pal(i) = New Pixel(0, 0, 0)
      End If
    Next
    Dim stride = ((w * bpp + 31) \ 32) * 4
    For y = 0 To h - 1
      Dim srcRow = offset + (If(topDown, y, h - 1 - y)) * stride
      For x = 0 To w - 1
        If bpp = 8 Then
          img.Idx(y * w + x) = d(srcRow + x)
        Else
          Dim b = d(srcRow + (x >> 1))
          img.Idx(y * w + x) = CByte(If((x And 1) = 0, b >> 4, b And 15))
        End If
      Next
    Next
    Return img
  End Function

  ''' <summary>Loads a file that is not an indexed picture with Sprite and matches every pixel to the nearest color of the current palette.</summary>
  Private Shared Function QuantizeFile(path As String, trans As Integer) As IndexedImage
    Dim sp As New Sprite(path)
    If sp.Width <= 0 OrElse sp.Height <= 0 Then Return Nothing
    Dim img As New IndexedImage With {.W = sp.Width, .H = sp.Height, .Idx = New Byte(sp.Width * sp.Height - 1) {}}
    Dim cache As New Dictionary(Of Integer, Byte)
    For y = 0 To sp.Height - 1
      For x = 0 To sp.Width - 1
        Dim c = sp.GetPixel(x, y)
        If c.A < 128 AndAlso trans >= 0 Then
          img.Idx(y * sp.Width + x) = CByte(trans)
          Continue For
        End If
        Dim key = (CInt(c.R) << 16) Or (CInt(c.G) << 8) Or c.B
        Dim best As Byte
        If Not cache.TryGetValue(key, best) Then
          Dim bd = Integer.MaxValue
          For i = 0 To 255
            Dim dr = CInt(Palette(i).R) - c.R, dg = CInt(Palette(i).G) - c.G, db = CInt(Palette(i).B) - c.B
            Dim dist = dr * dr + dg * dg + db * db
            If dist < bd Then bd = dist : best = CByte(i)
          Next
          cache(key) = best
        End If
        img.Idx(y * sp.Width + x) = best
      Next
    Next
    Return img
  End Function

  ''' <summary>Makes a picture surface from a file, or Nothing when the file is not there or cannot be read.</summary>
  Private Shared Function LoadSurface(fileName As String, trans As Double) As Surface
    If Not m_indexed Then INDEXED()
    Dim path = FindAsset(fileName)
    If path Is Nothing Then Return Nothing
    Dim t = If(trans >= 0, Wrap(CInt(trans)), -1)
    Dim img = ReadIndexed(File.ReadAllBytes(path))
    If img Is Nothing Then img = QuantizeFile(path, t)
    If img Is Nothing Then Return Nothing
    Dim s = NewSurface(img.W, img.H, 0)
    For i = 0 To img.Idx.Length - 1
      s.Idx(i) = img.Idx(i)
    Next
    Dim pix = s.Sprite.GetData()
    For i = 0 To img.Idx.Length - 1
      pix(i) = Palette(img.Idx(i))
    Next
    s.Trans = t
    s.ImgPal = img.Pal
    s.OwnPal = m_trueColor
    Return s
  End Function

  ''' <summary>FONT NEW id, w, h, mode LOAD "file": a font whose characters are cut from a picture, w by h each, left to right and top to bottom, from character 32 (the space).
  ''' The color at the top left corner of the picture is the one left see-through. A font of mode 1 keeps the colors of the picture. Returns the font's number (0 when the file could not be loaded).</summary>
  Public Shared Function FONTNEWLOAD(w As Double, h As Double, mode As Double, fileName As String) As Double
    Dim path = FindAsset(fileName)
    If path Is Nothing Then Return 0
    Dim img = ReadIndexed(File.ReadAllBytes(path))
    If img Is Nothing Then img = QuantizeFile(path, -1)
    If img Is Nothing Then Return 0
    Dim id = CInt(FONTNEW(w, h, mode, img.Idx(0)))
    Dim f = m_fonts(id - 1)
    f.Pal = img.Pal
    Dim cols = Math.Max(1, img.W \ f.W)
    For k = 0 To 223
      Dim cx = (k Mod cols) * f.W, cy = (k \ cols) * f.H
      If cy + f.H > img.H Then Exit For
      For row = 0 To f.H - 1
        For col = 0 To f.W - 1
          f.Data((32 + k) * f.W * f.H + row * f.W + col) = CByte(img.Idx((cy + row) * img.W + cx + col) And 255)
        Next
      Next
    Next
    Return id
  End Function

  ''' <summary>LOAD "/palettes/name" PALETTE: the colors of a palette file that SpecBAS keeps. Only pico8 is known here (the 16 colors of the PICO-8 console); the rest of the palette stays as it was.</summary>
  Public Shared Sub LOADPALETTE(name As String)
    Dim hex() As String
    Select Case System.IO.Path.GetFileNameWithoutExtension(name).ToLowerInvariant()
      Case "pico8"
        hex = {"000000", "1D2B53", "7E2553", "008751", "AB5236", "5F574F", "C2C3C7", "FFF1E8", "FF004D", "FFA300", "FFEC27", "00E436", "29ADFF", "83769C", "FF77A8", "FFCCAA"}
      Case Else
        Return
    End Select
    For i = 0 To hex.Length - 1
      Dim v = Convert.ToInt32(hex(i), 16)
      SetEntry(i, New Pixel(CByte((v >> 16) And 255), CByte((v >> 8) And 255), CByte(v And 255)))
    Next
  End Sub

  ''' <summary>GRAPHIC NEW id LOAD "file" [TRANSPARENT c]: a picture from a file. Returns its number (0 when the file could not be loaded).</summary>
  Public Shared Function GRAPHICLOAD(fileName As String, trans As Double) As Double
    Dim s = LoadSurface(fileName, trans)
    If s Is Nothing Then Return 0
    Dim id = m_nextGraphic : m_nextGraphic += 1
    m_graphics(id) = s
    Return id
  End Function

  ''' <summary>WINDOW NEW id, x, y, w, h [TRANS c] LOAD "file": a window holding the picture; a width or height of 0 takes the picture's size, and a window of another size holds the picture at its top left corner.</summary>
  Public Shared Function WINDOWNEWLOAD(x As Double, y As Double, w As Double, h As Double, trans As Double, fileName As String) As Double
    Dim s = LoadSurface(fileName, trans)
    If s Is Nothing Then Return 0
    If w >= 1 AndAlso h >= 1 AndAlso (CInt(w) <> s.W OrElse CInt(h) <> s.H) Then
      ' a window of another size holds the picture at its top left corner (cut off if it is bigger); what the picture does not cover is the see-through color
      Dim fit = NewSurface(CInt(w), CInt(h), If(trans >= 0, CInt(trans), 0))
      fit.Trans = s.Trans
      For py = 0 To Math.Min(fit.H, s.H) - 1
        For px = 0 To Math.Min(fit.W, s.W) - 1
          fit.Idx(py * fit.W + px) = s.Idx(py * s.W + px)
          fit.Sprite.GetData()(py * fit.W + px) = s.Sprite.GetData()(py * s.W + px)
        Next
      Next
      fit.ImgPal = s.ImgPal : fit.OwnPal = s.OwnPal
      s = fit
    End If
    Dim id = m_nextWindow : m_nextWindow += 1
    s.X = CInt(Fix(x)) : s.Y = CInt(Fix(y))
    m_windows(id) = s
    Return id
  End Function

  ''' <summary>PALETTE COPY id, first, count TO to: the screen palette takes entries of the palette a loaded picture carries.</summary>
  Public Shared Sub PALETTECOPY(id As Double, first As Double, count As Double, toFirst As Double)
    Dim g = GraphicOf(id)
    If g Is Nothing Then g = WindowOf(id)
    If g Is Nothing OrElse g.ImgPal Is Nothing Then Return
    For i = 0 To CInt(count) - 1
      Dim from = CInt(first) + i
      If from < 0 OrElse from > 255 Then Continue For
      SetEntry(CInt(toFirst) + i, g.ImgPal(from))
    Next
  End Sub

  ''' <summary>GRAPHIC REMAP id: the picture's pixels are matched to the nearest colors of the screen palette, so it shows in the colors it was made in.</summary>
  Public Shared Sub GRAPHICREMAP(id As Double)
    Dim g = GraphicOf(id)
    If g Is Nothing OrElse g.ImgPal Is Nothing Then Return
    Dim map(255) As Short
    For i = 0 To 255
      Dim c = g.ImgPal(i)
      Dim bd = Integer.MaxValue
      For j = 0 To 255
        Dim dr = CInt(Palette(j).R) - c.R, dg = CInt(Palette(j).G) - c.G, db = CInt(Palette(j).B) - c.B
        Dim dist = dr * dr + dg * dg + db * db
        If dist < bd Then bd = dist : map(i) = CShort(j)
      Next
    Next
    Dim pix = g.Sprite.GetData()
    For i = 0 To g.Idx.Length - 1
      If g.Idx(i) >= 0 Then
        g.Idx(i) = map(g.Idx(i))
        pix(i) = Palette(g.Idx(i))
      End If
    Next
    If g.Trans >= 0 Then g.Trans = map(g.Trans)
    g.ImgPal = Nothing
  End Sub

End Class
