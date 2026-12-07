' Port of olcUTIL_Palette v1.00: interpolated color palettes, sampled continuously or by index.



''' <summary>
''' Interpolated color palettes (a port of olcUTIL_Palette). A palette is a list of colors at positions between 0 and 1; it is
''' sampled either continuously, <see cref="Sample"/>, which blends between the two nearest colors, or by index from a table
''' of 256 colors, <see cref="Index"/>, which is much faster.
''' </summary>
''' <example>
''' <code>
''' Dim pal As New Palette(Palette.Stock.Spectrum)
''' pal.Clear()
''' pal.SetColour(0.0, New Pixel(0, 0, 0))
''' pal.SetColour(0.5, New Pixel(200, 240, 255))
''' pal.SetColour(1.0, New Pixel(0, 0, 0))
''' Dim smooth As Pixel = pal.Sample(0.2)
''' Dim fast As Pixel = pal.Index(10)
''' </code>
''' </example>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public NotInheritable Class Palette

  ''' <summary>Palettes that are ready made.</summary>
  Public Enum Stock
    ''' <summary>No colors: everything samples as black.</summary>
    Empty
    ''' <summary>Black to white.</summary>
    Greyscale
    ''' <summary>Cyan through black to yellow.</summary>
    ColdHot
    ''' <summary>Red, yellow, green, cyan, blue, magenta and back to red.</summary>
    Spectrum
  End Enum

  Private Structure Milestone
    Public Position As Double
    Public Color As Pixel

    Public Sub New(position As Double, color As Pixel)
      Me.Position = position
      Me.Color = color
    End Sub
  End Structure

  Private ReadOnly m_colors As New List(Of Milestone)
  Private ReadOnly m_indexed(255) As Pixel

  ''' <summary>Makes an empty palette, or one of the ready made ones.</summary>
  Public Sub New(Optional kind As Stock = Stock.Empty)
    Select Case kind
      Case Stock.Greyscale
        m_colors.Add(New Milestone(0.0, Presets.Black))
        m_colors.Add(New Milestone(1.0, Presets.White))
      Case Stock.ColdHot
        m_colors.Add(New Milestone(0.0, Presets.Cyan))
        m_colors.Add(New Milestone(0.5, Presets.Black))
        m_colors.Add(New Milestone(1.0, Presets.Yellow))
      Case Stock.Spectrum
        m_colors.Add(New Milestone(0.0 / 6.0, Presets.Red))
        m_colors.Add(New Milestone(1.0 / 6.0, Presets.Yellow))
        m_colors.Add(New Milestone(2.0 / 6.0, Presets.Green))
        m_colors.Add(New Milestone(3.0 / 6.0, Presets.Cyan))
        m_colors.Add(New Milestone(4.0 / 6.0, Presets.Blue))
        m_colors.Add(New Milestone(5.0 / 6.0, Presets.Magenta))
        m_colors.Add(New Milestone(6.0 / 6.0, Presets.Red))
      Case Else
        Clear()
    End Select
    ReconstructIndex()
  End Sub

  ''' <summary>The number of colors set in the palette.</summary>
  Public ReadOnly Property Count As Integer
    Get
      Return m_colors.Count
    End Get
  End Property

  ''' <summary>
  ''' The color at a position from 0 to 1 (values outside are held to it), blended between the colors on either side of it.
  ''' Black when the palette is empty; before the first color and after the last, that color.
  ''' </summary>
  Public Function Sample(t As Double) As Pixel
    If m_colors.Count = 0 Then Return Pixel.Empty
    If m_colors.Count = 1 Then Return m_colors(0).Color

    Dim i = Math.Min(Math.Max(t, 0.0), 1.0)

    ' The first color at or after the position
    Dim hi = 0
    While hi < m_colors.Count AndAlso i > m_colors(hi).Position
      hi += 1
    End While

    ' Before the first color, or past the last one (a palette that stops short of 1): that color alone
    If hi = 0 Then Return m_colors(0).Color
    If hi = m_colors.Count Then Return m_colors(hi - 1).Color

    Dim before = m_colors(hi - 1)
    Dim after = m_colors(hi)
    Return Pixel.Lerp(before.Color, after.Color, CSng((i - before.Position) / (after.Position - before.Position)))
  End Function

  ''' <summary>The color at an index of 0 to 255 in the table made from the palette: not smooth, but very fast.</summary>
  Public Function Index(position As Byte) As Pixel
    Return m_indexed(position)
  End Function

  ''' <summary>Takes every color out, so the palette is black.</summary>
  Public Sub Clear()
    m_colors.Clear()
    For i = 0 To 255
      m_indexed(i) = Pixel.Empty
    Next
  End Sub

  ''' <summary>Sets the color at a position from 0 to 1 (values outside are held to it), replacing the one that is already there.</summary>
  Public Sub SetColour(position As Double, color As Pixel)
    Dim p = Math.Min(Math.Max(position, 0.0), 1.0)

    Dim found = m_colors.FindIndex(Function(m) m.Position = p)
    If found >= 0 Then
      m_colors(found) = New Milestone(p, color)
    Else
      m_colors.Add(New Milestone(p, color))
      m_colors.Sort(Function(a, b) a.Position.CompareTo(b.Position))
    End If

    ReconstructIndex()
  End Sub

  ''' <summary>American spelling of <see cref="SetColour"/>.</summary>
  Public Sub SetColor(position As Double, color As Pixel)
    SetColour(position, color)
  End Sub

  Private Sub ReconstructIndex()
    For i = 0 To 255
      m_indexed(i) = Sample(i / 255.0)
    Next
  End Sub

End Class
