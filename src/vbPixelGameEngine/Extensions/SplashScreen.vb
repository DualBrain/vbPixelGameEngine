' Inspired by olcPGEX_SplashScreen v1.00 (a logo that holds, shakes and then bursts apart into its pixels before the program starts).
'
' It hooks the engine's frames... after OnUserCreate it makes the logo, and each frame
' until it is done it draws the logo's pixels as decals and takes the frame over, so the program's OnUserUpdate does not run for those
' few seconds. Make one as a field of the program's engine class and that is all:
'
'   Private ReadOnly m_splash As New SplashScreen                                     ' the engine's own wordmark
'   Private ReadOnly m_splash As New SplashScreen(mySprite, "My Studio")              ' or any picture, with a line of text under it
'
' Leave the extension out and nothing is shown.

''' <summary>A splash screen: about five seconds of a logo before the program's own updates begin.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public Class SplashScreen
  Inherits PgeExtension

  ' One pixel of the logo, flying
  Private Structure Particle
    Public X As Integer
    Public Y As Integer
    Public Position As Vf2d
    Public Velocity As Vf2d
  End Structure

  Private ReadOnly m_logo As New Renderable
  Private ReadOnly m_custom As Sprite
  Private ReadOnly m_credit As String
  Private ReadOnly m_random As Random
  Private m_boom() As Particle
  Private m_width As Integer
  Private m_height As Integer
  Private m_scale As Vf2d
  Private m_particleTime As Single
  Private m_aspect As Single
  Private m_complete As Boolean

  ''' <summary>The program's name, shown under the logo (Nothing or empty for none), as on the web loading screen. Set it before the program starts.</summary>
  Public Property Title As String

  ''' <summary>True to show a progress bar under the logo that fill over the length of the splash. Set it before the program starts.</summary>
  Public Property ShowProgress As Boolean

  ''' <summary>The engine's own wordmark, with no line of text.</summary>
  Public Sub New()
    Me.New(Nothing, Nothing, Nothing)
  End Sub

  ''' <param name="seed">A seed for the bursting, to make it the same every time (for tests); Nothing for a different burst each run.</param>
  Public Sub New(seed As Integer?)
    Me.New(Nothing, Nothing, seed)
  End Sub

  ''' <summary>Your own logo (Nothing for the engine's wordmark): any picture (fully transparent pixels are left out), and a line of text under it (Nothing or empty for none).</summary>
  Public Sub New(logo As Sprite, credit As String)
    Me.New(logo, credit, Nothing)
  End Sub

  Public Sub New(logo As Sprite, credit As String, seed As Integer?)
    MyBase.New(True)
    m_custom = logo
    m_credit = credit
    m_random = If(seed.HasValue, New Random(seed.Value), New Random())
  End Sub

  ''' <summary>The vbPixelGameEngine logo (the three blocks of the window icon) as a picture <paramref name="size"/> pixels square, with a transparent background.</summary>
  Public Shared Function EngineLogo(Optional size As Integer = 96) As Sprite
    Dim bytes = EngineIcon.Render(size)
    Dim sprite As New Sprite(size, size)
    For y = 0 To size - 1
      For x = 0 To size - 1
        Dim o = (y * size + x) * 4
        sprite.SetPixel(x, y, New Pixel(bytes(o), bytes(o + 1), bytes(o + 2), bytes(o + 3)))
      Next
    Next
    Return sprite
  End Function

  ''' <summary>The vbPixelGameEngine wordmark as on the web loading screen (platform badges, "vb" disc, "PixelGameEngine" and the three blocks), 240 x 62 pixels with a transparent background.</summary>
  Public Shared Function EngineWordmark() As Sprite
    Return WordmarkData.Render()
  End Function

  ''' <summary>True once the splash has finished and the program's own updates are running.</summary>
  Public ReadOnly Property IsComplete As Boolean
    Get
      Return m_complete
    End Get
  End Property

  Private Function HasExtras() As Boolean
    Return ShowProgress OrElse Not String.IsNullOrEmpty(Title)
  End Function

  ' Where the logo's top left rests, in the 250-unit space; moved up to make room for the title and bar when they are shown
  Private Function Home() As Vf2d
    Dim lift = If(HasExtras(), 35.0F * 250.0F / Pge.ScreenWidth, 0.0F)
    Return New Vf2d((250 - m_width) / 2.0F, (250 - m_height) / 2.0F / m_aspect - lift)
  End Function

  ' The title and progress bar under the logo, fading out over the last half second
  Private Sub DrawExtras(home As Vf2d)
    Dim alpha = Math.Min(1.0F, Math.Max((5.0F - m_particleTime) / 0.5F, 0.0F)) * 255.0F
    Dim progress = Math.Min(1.0F, m_particleTime / 5.0F)
    Dim logoWidth = m_width * m_scale.x * 2.0F
    Dim y = m_scale.y * home.y * 2.0F + m_height * m_scale.y * 2.0F + 14.0F
    Dim two As New Vf2d(2.0F, 2.0F)

    If Not String.IsNullOrEmpty(Title) Then
      Dim size = Pge.GetTextSizeProp(Title)
      Pge.DrawStringPropDecal(New Vf2d(Pge.ScreenWidth / 2.0F - size.x, y), Title.ToUpperInvariant(), New Pixel(232.0F, 236.0F, 244.0F, alpha), two)
      y += size.y * 2.0F + 12.0F
    End If

    If ShowProgress Then
      Dim w = Math.Min(Pge.ScreenWidth * 0.7F, logoWidth)
      Dim x = (Pge.ScreenWidth - w) / 2.0F
      Pge.FillRectDecal(New Vf2d(x, y), New Vf2d(w, 10.0F), New Pixel(58.0F, 66.0F, 86.0F, alpha))
      Pge.FillRectDecal(New Vf2d(x + 2.0F, y + 2.0F), New Vf2d(w - 4.0F, 6.0F), New Pixel(11.0F, 15.0F, 26.0F, alpha))
      Dim fill = (w - 8.0F) * progress
      If fill >= 1.0F Then
        Dim left As New Pixel(79.0F, 209.0F, 255.0F, alpha)
        Dim right = New Pixel(CSng(79 + (255 - 79) * progress), CSng(209 + (95 - 209) * progress), CSng(255 + (162 - 255) * progress), alpha)
        Pge.GradientFillRectDecal(New Vf2d(x + 4.0F, y + 4.0F), New Vf2d(fill, 2.0F), left, left, right, right)
      End If
    End If
  End Sub

  ' A random amount centered on zero
  Private Function Jitter(range As Single) As Single
    Return CSng(m_random.NextDouble()) * range - range / 2.0F
  End Function

  Protected Overrides Sub OnAfterUserCreate()
    Dim picture = If(m_custom, WordmarkData.Render())
    m_logo.Create(picture.Width, picture.Height)
    For y = 0 To picture.Height - 1
      For x = 0 To picture.Width - 1
        m_logo.Sprite().SetPixel(x, y, picture.GetPixel(x, y))
      Next
    Next
    m_logo.Decal().Update()
    m_width = m_logo.Sprite().Width
    m_height = m_logo.Sprite().Height

    m_scale = New Vf2d(Pge.ScreenWidth / 500.0F, Pge.ScreenWidth / 500.0F)
    m_aspect = Pge.ScreenWidth / CSng(Pge.ScreenHeight)
    Dim start = Home()

    Dim list As New List(Of Particle)
    For y = 0 To m_height - 1
      For x = 0 To m_width - 1
        If m_logo.Sprite().GetPixel(x, y).A = 0 Then Continue For
        list.Add(New Particle With {.X = x, .Y = y, .Position = start + New Vf2d(x, y), .Velocity = New Vf2d(Jitter(10.0F), Jitter(10.0F))})
      Next
    Next
    m_boom = list.ToArray()
  End Sub

  Protected Overrides Function OnBeforeUserUpdate(ByRef elapsedTime As Single) As Boolean
    If m_complete Then Return False

    m_particleTime += elapsedTime
    Dim alpha = Math.Min(1.0F, Math.Max(4.0F - m_particleTime, 0.0F))
    Dim tint As New Pixel(255.0F, 255.0F, 255.0F, alpha * 255.0F)
    Dim one As New Vf2d(1, 1)
    Dim scale = m_scale * 2.0F
    Dim home = Me.Home()

    For i = 0 To m_boom.Length - 1
      If m_particleTime < 1.0F Then
        ' Holds still
      ElseIf m_particleTime < 2.0F Then
        m_boom(i).Position = home + New Vf2d(m_boom(i).X, m_boom(i).Y) + New Vf2d(Jitter(0.5F), Jitter(0.5F))
      ElseIf m_particleTime < 5.0F Then
        m_boom(i).Position += m_boom(i).Velocity * elapsedTime * 20.0F
      Else
        m_complete = True
      End If
      Pge.DrawPartialDecal(m_scale * m_boom(i).Position * 2.0F, m_logo.Decal(), New Vf2d(m_boom(i).X, m_boom(i).Y), one, scale, tint)
    Next

    If HasExtras() Then DrawExtras(home)

    If Not String.IsNullOrEmpty(m_credit) Then
      Dim size = Pge.GetTextSizeProp(m_credit)
      Pge.DrawStringPropDecal(New Vf2d(Pge.ScreenWidth \ 2 - size.x / 2.0F, Pge.ScreenHeight - size.y * 3.0F), m_credit, New Pixel(255.0F, 255.0F, 255.0F, 127.5F), New Vf2d(1.0F, 2.0F))
    End If
    Return True
  End Function

End Class
