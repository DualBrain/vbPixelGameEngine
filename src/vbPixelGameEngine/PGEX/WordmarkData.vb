' The vbPixelGameEngine wordmark, as on the web loading screen (docs/logo.svg): the platform badges, the "vb" disc, "PixelGameEngine" in pixel letters and the three blocks.
' It is stored as a run-length string (one picture pixel is two units of the SVG) and unpacked into a Sprite on demand; the background is transparent.

Friend Module WordmarkData

  Friend Const Width As Integer = 240
  Friend Const Height As Integer = 62

  ' Colors as RRGGBB, in the order the letters a, b, c ... refer to
  Private Const Palette As String = "7FE0FF,4FD1FF,FF5FA2,FF9F1C,4ADE80,B794F6,2FB6EE,1D8CC2,C9D1D9,FFC36B,F08A00,C96A00,8B5CF6,6D3FD6,0F4C8A,E8ECF4,2468A2,FFFFFF"

  ' Each row is runs of a letter (a color, or . for transparent) and a count, rows separated by |
  Private Const Data As String =
    ".240|.240|.240|.240|.240|.240|.240|.240|.240|.240|.207a2.31|.31b45.4c33.4d15.4e21.4f33.11a5.30|.30b1" &
    ".45b1.2c1.33c1.2d1.15d1.2e1.21e1.2f1.33f1.8a9.28|.29b1.46b1.1c1.34c1.1d1.16d1.1e1.22e1.1f1.34f1.7g1a" &
    "9h1.27|.29b1.3i1.3i1.3i1.13i1.20b1.1c1.3i1.7i1.22c1.1d1.3i4.4i1.4d1.1e1.3i1.3i1.7i1.6e1.1f1.22i3.3i4" &
    ".2f1.7g3a5h3.27|.29b1.3i1.3i1.17i1.20b1.1c1.3i1.30c1.1d1.3i1.3i1.8d1.1e1.3i1.3i1.7i1.6e1.1f1.21i1.3i" &
    "1.1i1.6f1.7g5a2h4.27|.29b1.3i1.3i1.2i2.3i1.1i2.3i4.2i3.2i1.3i1.2i4.2b1.1c1.3i1.6i2.3i1.1i2.2i1.3i1.1" &
    "i1.3i1.2c1.1d1.3i1.3i1.2i2.4d1.1e1.3i1.3i1.2i3.2i4.3e1.1f1.3i2.1i1.3i3.3i3.2i1.3i1.1i1.6f1.7g6h5.27|" &
    ".29b1.3i1.1i1.1i1.3i1.3i2.2i1.1i1.3i1.1i1.3i1.1i1.3i1.1i1.6b1.1c1.3i1.7i1.3i2.2i1.1i1.3i1.2i1.1i1.3c" &
    "1.1d1.3i4.4i1.4d1.1e1.3i1.1i1.1i1.1i1.3i1.1i1.3i1.2e1.1f1.3i1.1i1.1i1.5i1.1i1.3i1.1i1.3i1.2i3.3f1.7g" &
    "6h5.27|.29b1.3i1.1i1.1i1.3i1.3i1.3i1.1i1.3i1.1i1.3i1.1i1.1i1.1i1.2i3.3b1.1c1.3i1.7i1.3i1.3i1.1i1.3i1" &
    ".3i1.4c1.1d1.3i1.7i1.4d1.1e1.3i1.1i1.1i1.1i5.1i1.3i1.2e1.1f1.3i1.1i1.1i1.2i4.1i1.5i1.3i1.5i1.2f1.7g6" &
    "h5.27|.29b1.3i2.1i2.3i1.3i1.3i1.1i1.3i1.1i1.3i1.1i1.1i1.1i1.5i1.2b1.1c1.3i1.7i1.3i1.3i1.1i1.2i2.2i1." &
    "1i1.3c1.1d1.3i1.7i1.4d1.1e1.3i2.1i2.1i1.5i1.3i1.2e1.1f1.3i1.1i1.1i1.1i1.3i1.1i1.3i1.1i1.3i1.5i1.2f1." &
    "7j1g5h4f2.26|.29b1.3i1.3i1.2i3.2i1.3i1.2i4.2i3.3i1.1i1.2i4.3b1.1c1.3i5.2i3.2i1.3i1.2i2.1i1.1i1.3i1.2" &
    "c1.1d1.3i1.6i3.3d1.1e1.3i1.3i1.2i3.2i4.3e1.1f1.3i1.1i1.1i1.2i4.2i3.3i3.2i4.3f1.5j5g3h2f6.24|.29b1.46" &
    "b1.1c1.34c1.1d1.16d1.1e1.22e1.1f1.34f1.3j9g1h1f8.23|.29b1.46b1.1c1.34c1.1d1.16d1.1e1.22e1.1f1.34f1.2" &
    "k1j9l1m1f8n1.22|.30b1.45b1.2c1.33c1.2d1.15d1.2e1.21e1.2f1.33f1.2k3j5l3m2f6n2.22|.31b45.4c33.4d15.4e2" &
    "1.4f33.3k5j1l5m4f2n4.22|.197k5l6m5n5.22|.197k5l6m5n5.22|.197k5l6m5n5.22|.198k4l5.2m4n4.23|.200k2l3.5" &
    "m3n3.24|.202l1.9m1n1.26|.240|.26o6.208|.25o9.7b8.8p2.32p4.8c6.40d10.30p2.49|.23q1o11.6b8.8p2.32p4.8c" &
    "6.40d10.30p2.49|.23q2o11.5b2.6b2.42p2.6c2.6c2.38d2.89|.22q4o4r1o5.5b2.6b2.42p2.6c2.6c2.38d2.89|.22q5" &
    "o3r1o6.4b2.6b2.4p4.6p2.6p2.4p6.8p2.6c2.12p6.4p4.2p2.6p6.4d2.10p2.2p4.6p8.4p4.6p2.2p4.6p6.23|.21q3r1q" &
    "3r1o1r4o3.4b2.6b2.4p4.6p2.6p2.4p6.8p2.6c2.12p6.4p4.2p2.6p6.4d2.10p2.2p4.6p8.4p4.6p2.2p4.6p6.23|.21q3" &
    "r1q3r1o1r1o3r1o2.4b8.8p2.8p2.2p2.4p2.6p2.6p2.6c2.2c6.10p2.2p2.2p2.2p2.2p2.6p2.2d8.4p4.4p2.2p2.6p2.6p" &
    "2.6p4.4p2.2p2.6p2.21|.21q3r1q3r1q1r1o3r1o2.4b8.8p2.8p2.2p2.4p2.6p2.6p2.6c2.2c6.10p2.2p2.2p2.2p2.2p2." &
    "6p2.2d8.4p4.4p2.2p2.6p2.6p2.6p4.4p2.2p2.6p2.21|.21q4r1q1r1q2r1o3r1o2.4b2.14p2.10p2.6p10.6p2.6c2.6c2." &
    "4p8.2p2.2p2.2p2.2p10.2d2.10p2.6p2.2p2.6p2.6p2.6p2.6p2.2p10.21|.22q4r1q3r4o3.4b2.14p2.10p2.6p10.6p2.6" &
    "c2.6c2.4p8.2p2.2p2.2p2.2p10.2d2.10p2.6p2.2p2.6p2.6p2.6p2.6p2.2p10.21|.22q11o3.5b2.14p2.8p2.2p2.4p2.1" &
    "4p2.6c2.6c2.2p2.6p2.2p2.2p2.2p2.2p2.10d2.10p2.6p2.2p2.6p2.6p2.6p2.6p2.2p2.29|.23q11o2.5b2.14p2.8p2.2" &
    "p2.4p2.14p2.6c2.6c2.2p2.6p2.2p2.2p2.2p2.2p2.10d2.10p2.6p2.2p2.6p2.6p2.6p2.6p2.2p2.29|.23q12.6b2.12p6" &
    ".4p2.6p2.4p6.6p6.6c8.4p8.2p2.2p2.2p2.4p6.4d10.2p2.6p2.4p8.4p6.4p2.6p2.4p6.23|.25q9.7b2.12p6.4p2.6p2." &
    "4p6.6p6.6c8.4p8.2p2.2p2.2p2.4p6.4d10.2p2.6p2.4p8.4p6.4p2.6p2.4p6.23|.26q6.149p2.57|.181p2.57|.175p6." &
    "59|.175p6.59|.240|.240|.240|.240|.240|.240|.240|.240|.240|.240|.240"

  Friend Function Render() As Sprite
    Dim colors = Palette.Split(","c)
    Dim sprite As New Sprite(Width, Height)
    For i = 0 To Width * Height - 1
      sprite.SetPixel(i Mod Width, i \ Width, Pixel.Blank)
    Next
    Dim y = 0
    For Each row In Data.Split("|"c)
      Dim x = 0
      Dim i = 0
      While i < row.Length
        Dim letter = row(i)
        i += 1
        Dim n = 0
        While i < row.Length AndAlso Char.IsDigit(row(i))
          n = n * 10 + (AscW(row(i)) - 48)
          i += 1
        End While
        If letter <> "."c Then
          Dim c = Convert.ToInt32(colors(AscW(letter) - AscW("a"c)), 16)
          Dim p As New Pixel(CByte((c >> 16) And 255), CByte((c >> 8) And 255), CByte(c And 255), CByte(255))
          For k = 0 To n - 1
            sprite.SetPixel(x + k, y, p)
          Next
        End If
        x += n
      End While
      y += 1
    Next
    Return sprite
  End Function

End Module
