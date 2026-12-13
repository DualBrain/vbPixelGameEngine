''' <summary>How a decal is blended with what is behind it (olcPixelGameEngine's DecalMode).</summary>
Public Enum DecalMode
  ''' <summary>The usual: the decal's alpha says how much of it shows.</summary>
  Normal
  ''' <summary>The decal's colors are added to what is behind (light, glows).</summary>
  Additive
  ''' <summary>What is behind is multiplied by the decal's colors (shadows, tinted glass).</summary>
  Multiplicative
  ''' <summary>What is behind is scaled by the decal's alpha (cuts a hole where the alpha is 0).</summary>
  Stencil
  ''' <summary>The opposite of Normal: the decal shows where its alpha is low.</summary>
  Illuminate
  ''' <summary>Only the outline of the decal's shape, as lines.</summary>
  Wireframe
End Enum

''' <summary>How the vertices of a decal make triangles (olcPixelGameEngine's DecalStructure).</summary>
Public Enum DecalStructure
  ''' <summary>Lines from each vertex to the next.</summary>
  Line
  ''' <summary>A fan: every triangle shares the first vertex.</summary>
  Fan
  ''' <summary>A strip: every vertex makes a triangle with the two before it.</summary>
  Strip
  ''' <summary>A list: each three vertices are a triangle of their own.</summary>
  List
End Enum

''' <summary>Which triangles a 3D renderer leaves out, by the direction their vertices wind. Reserved for GPU renderers; the software path draws everything.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX003")>
Public Enum CullMode As Byte
  None = 0
  CW = 1
  CCW = 2
End Enum

''' <summary>One corner of a <see cref="GPUTask"/>.</summary>
Public Structure GPUVertex
  ''' <summary>Position in clip space: -1 to 1 across the screen, +1 at the top (for 2D decals; the engine works this out from pixels).</summary>
  Public X, Y, Z As Single
  ''' <summary>The texture's perspective factor. Texture coordinates are given already multiplied by it, and it is 1 unless a decal is warped.</summary>
  Public W As Single
  ''' <summary>Texture coordinates, 0 to 1 across the decal's picture (times W).</summary>
  Public U, V As Single
  Public Color As Pixel

  Public Sub New(x As Single, y As Single, z As Single, w As Single, u As Single, v As Single, color As Pixel)
    Me.X = x : Me.Y = y : Me.Z = z : Me.W = w : Me.U = u : Me.V = v : Me.Color = color
  End Sub
End Structure

''' <summary>
''' One piece of drawing for a layer: vertices that make triangles (or lines) with a picture on them. Every decal call of the
''' engine makes one, and they are drawn in order, over the layer's pixels. A renderer that can draw them on a GPU is given them
''' as they are; otherwise the engine draws them itself (see <see cref="PixelGameEngine"/>'s layers).
''' </summary>
Public NotInheritable Class GPUTask
  Public ReadOnly Vertices As New List(Of GPUVertex)
  ''' <summary>The picture; Nothing for plain colors.</summary>
  Public Decal As Decal
  Public Layout As DecalStructure = DecalStructure.Fan
  Public Mode As DecalMode = DecalMode.Normal
  ''' <summary>A color every vertex's color is multiplied by.</summary>
  Public Tint As Pixel = Presets.White

  ' Hardware 3D (see PixelGameEngine.DrawMesh3D). A task with a model view matrix is a 3D one: its vertices are in model space (X, Y, Z;
  ' W is ignored and taken as 1; U and V are plain texture coordinates, not multiplied by anything), they are moved by ModelView, then
  ' by Projection, and drawn with the depth buffer and face culling below. Matrices are 16 numbers, column by column, as OpenGL takes them.

  ''' <summary>The model view matrix of a 3D task (16 numbers, column by column), or Nothing for a 2D task.</summary>
  Public ModelView As Single()
  ''' <summary>The projection matrix that was set when a 3D task was queued (16 numbers, column by column); Nothing is the identity.</summary>
  Public Projection As Single()
  ''' <summary>True to depth test (and write depth) while drawing a 3D task.</summary>
  Public Depth As Boolean
  ''' <summary>Which faces of a 3D task are left out: <see cref="CullMode.CW"/> shows only clockwise triangles, <see cref="CullMode.CCW"/> only counterclockwise ones.</summary>
  Public Cull As CullMode = CullMode.None

  ''' <summary>True for a 3D task (one with a model view matrix).</summary>
  Public ReadOnly Property Is3D As Boolean
    Get
      Return ModelView IsNot Nothing
    End Get
  End Property

  ' Pieces the engine makes are kept when a frame is done with them and used again, so a program that draws thousands of decals a frame does
  ' not make thousands of objects (and their vertex lists) for the garbage collector. A piece is only ever taken back from a layer by the
  ' engine, and only one the engine made: one a program or a renderer made and put in a layer is left alone. Each thread has its own
  ' stock, since an engine makes and finishes its pieces on its own thread.
  <ThreadStatic> Private Shared t_stock As Stack(Of GPUTask)
  Private m_pooled As Boolean
  Private Const MaxStock As Integer = 16384
  Private Const MaxKeptVertices As Integer = 256

  ''' <summary>A blank piece for the engine to fill in: a kept one if there is one.</summary>
  Friend Shared Function Rent() As GPUTask
    Dim stock = t_stock
    If stock IsNot Nothing AndAlso stock.Count > 0 Then Return stock.Pop()
    Return New GPUTask With {.m_pooled = True}
  End Function

  ''' <summary>Takes back the pieces in a layer's list, which the frame is finished with, and empties the list.</summary>
  Friend Shared Sub Recycle(tasks As List(Of GPUTask))
    If tasks.Count > 0 Then
      Dim stock = t_stock
      If stock Is Nothing Then
        stock = New Stack(Of GPUTask)
        t_stock = stock
      End If
      For Each task In tasks
        If Not task.m_pooled OrElse stock.Count >= MaxStock OrElse task.Vertices.Capacity > MaxKeptVertices Then Continue For
        task.Vertices.Clear()
        task.Decal = Nothing
        task.Layout = DecalStructure.Fan
        task.Mode = DecalMode.Normal
        task.Tint = Presets.White
        task.ModelView = Nothing
        task.Projection = Nothing
        task.Depth = False
        task.Cull = CullMode.None
        stock.Push(task)
      Next
    End If
    tasks.Clear()
  End Sub
End Class

''' <summary>
''' Optional: a renderer that draws 3D <see cref="GPUTask"/>s (those with <see cref="GPUTask.Is3D"/>) itself, with a depth buffer. The
''' engine hands 3D tasks to an <see cref="IDecalRenderer"/> only when it has this too; otherwise it draws the frame in software.
''' </summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX003")>
Public Interface IHardware3DRenderer
End Interface

''' <summary>
''' A picture ready to be drawn as a decal: a <see cref="Sprite"/> and how it is read (smoothed or blocky, clamped or repeating).
''' Change the sprite's pixels and call <see cref="Update"/> to have the decal follow.
''' </summary>
Public Class Decal

  Private m_sprite As Sprite

  Public Sub New(sprite As Sprite, Optional filter As Boolean = False, Optional clamp As Boolean = True)
    Me.Filter = filter
    Me.Clamp = clamp
    m_sprite = sprite
    Update()
  End Sub

  ''' <summary>The sprite the decal shows.</summary>
  Public ReadOnly Property Sprite As Sprite
    Get
      Return m_sprite
    End Get
  End Property

  Public ReadOnly Property Width As Integer
  Public ReadOnly Property Height As Integer

  ''' <summary>True to blend between neighboring pixels (smooth), False to show them as blocks.</summary>
  Public ReadOnly Property Filter As Boolean

  ''' <summary>True to use the edge pixels beyond the picture, False to repeat the picture.</summary>
  Public ReadOnly Property Clamp As Boolean

  ''' <summary>The size of one pixel in texture coordinates (1 / the sprite's size).</summary>
  Public ReadOnly Property UVScale As Vf2d

  ''' <summary>For the renderer that draws the decal (a texture it keeps for it, for one). The engine never touches it.</summary>
  Public Property RendererData As Object

  ''' <summary>Changes by one each <see cref="Update"/>; a GPU renderer compares it to know when to send the pixels again.</summary>
  Public ReadOnly Property Version As Integer

  ''' <summary>The part of the decal at <paramref name="pos"/>, <paramref name="size"/> big (in its pixels), to draw with <see cref="PixelGameEngine.DrawDecal(Vf2d, DecalPatch)"/>.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX001")>
  Public Function Patch(pos As Vi2d, size As Vi2d) As DecalPatch
    Dim w = CSng(Width), h = CSng(Height)
    Return Patch(New Vf2d(pos.x / w, (pos.y + size.y) / h), New Vf2d(pos.x / w, pos.y / h),
                 New Vf2d((pos.x + size.x) / w, pos.y / h), New Vf2d((pos.x + size.x) / w, (pos.y + size.y) / h))
  End Function

  ''' <summary>A patch from four corners in texture coordinates: bottom left, top left, top right, bottom right.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX001")>
  Public Function Patch(pBL As Vf2d, pTL As Vf2d, pTR As Vf2d, pBR As Vf2d) As DecalPatch
    Return New DecalPatch With {.Decal = Me, .Coords = {pBL, pTL, pTR, pBR}}
  End Function

  ''' <summary>Tells the decal that the sprite's pixels (or size) changed.</summary>
  Public Sub Update()
    If m_sprite Is Nothing Then Return
    _Width = m_sprite.Width
    _Height = m_sprite.Height
    _UVScale = New Vf2d(1.0F / _Width, 1.0F / _Height)
    _Version += 1
    Threading.Interlocked.Increment(s_updateCount)
  End Sub

  Private Shared s_updateCount As Integer

  ''' <summary>How many times a decal has been made or updated in this process (see <see cref="DrawMetrics.DecalUpdates"/>).</summary>
  Friend Shared ReadOnly Property UpdateCount As Integer
    Get
      Return Threading.Volatile.Read(s_updateCount)
    End Get
  End Property

  ''' <summary>Reads the pixels back into the sprite. Nothing to do here: the software path reads the sprite itself.</summary>
  Public Sub UpdateSprite()
  End Sub

  Private Function Wrap(i As Integer, size As Integer) As Integer
    If Clamp Then
      Return If(i < 0, 0, If(i >= size, size - 1, i))
    End If
    Dim m = i Mod size
    Return If(m < 0, m + size, m)
  End Function

  ''' <summary>The color at texture coordinates (u, v): 0 to 1 across the picture.</summary>
  Public Function Sample(u As Single, v As Single) As Pixel
    If m_sprite Is Nothing OrElse _Width = 0 OrElse _Height = 0 Then Return Presets.White
    If Single.IsNaN(u) OrElse Single.IsNaN(v) Then Return New Pixel(0, 0, 0, 0)
    ' Far outside the picture only matters as far as wrapping; keep the numbers in range
    u = Math.Clamp(u, -1.0E+6F, 1.0E+6F)
    v = Math.Clamp(v, -1.0E+6F, 1.0E+6F)
    Dim data = m_sprite.GetData()
    If Not Filter Then
      Dim x = Wrap(CInt(Math.Floor(u * _Width)), _Width)
      Dim y = Wrap(CInt(Math.Floor(v * _Height)), _Height)
      Return data(y * _Width + x)
    End If

    Dim fx = u * _Width - 0.5F
    Dim fy = v * _Height - 0.5F
    Dim x0 = CInt(Math.Floor(fx)), y0 = CInt(Math.Floor(fy))
    Dim tx = fx - x0, ty = fy - y0
    Dim xa = Wrap(x0, _Width), xb = Wrap(x0 + 1, _Width)
    Dim ya = Wrap(y0, _Height), yb = Wrap(y0 + 1, _Height)
    Dim p00 = data(ya * _Width + xa), p10 = data(ya * _Width + xb)
    Dim p01 = data(yb * _Width + xa), p11 = data(yb * _Width + xb)
    Dim w00 = (1 - tx) * (1 - ty), w10 = tx * (1 - ty), w01 = (1 - tx) * ty, w11 = tx * ty
    Return New Pixel(Mixed(p00.R * w00 + p10.R * w10 + p01.R * w01 + p11.R * w11),
                     Mixed(p00.G * w00 + p10.G * w10 + p01.G * w01 + p11.G * w11),
                     Mixed(p00.B * w00 + p10.B * w10 + p01.B * w01 + p11.B * w11),
                     Mixed(p00.A * w00 + p10.A * w10 + p01.A * w01 + p11.A * w11))
  End Function

  ' A half rounds up (CInt would send it to the even number, so every odd value of a picture drawn plain would come out one too bright)
  Private Shared Function Mixed(v As Single) As Byte
    Dim i = CInt(Fix(v + 0.5F))
    Return CByte(If(i < 0, 0, If(i > 255, 255, i)))
  End Function

End Class

''' <summary>A part of a sprite given by four corners in texture coordinates (0 to 1): bottom left, top left, top right, bottom right. Made by <see cref="Sprite.Patch(Vi2d, Vi2d)"/>.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX001")>
Public Structure SpritePatch
  Public Sprite As Sprite
  Public Coords() As Vf2d
End Structure

''' <summary>A part of a decal given by four corners in texture coordinates (0 to 1): bottom left, top left, top right, bottom right. Made by <see cref="Decal.Patch(Vi2d, Vi2d)"/>.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX001")>
Public Structure DecalPatch
  Public Decal As Decal
  Public Coords() As Vf2d

  <System.Diagnostics.CodeAnalysis.Experimental("PGEX001")>
  Public Shared Widening Operator CType(decal As Decal) As DecalPatch
    Return decal.Patch(New Vi2d(0, 0), New Vi2d(decal.Width, decal.Height))
  End Operator
End Structure

''' <summary>A <see cref="Sprite"/> and a <see cref="Decal"/> of it kept together, so one picture can be drawn either way.</summary>
Public Class Renderable

  Public Sub New()
  End Sub

  Friend Sub New(sprite As Sprite)
    m_sprite = sprite
    m_decal = New Decal(sprite)
  End Sub

  Private m_sprite As Sprite
  Private m_decal As Decal

  ''' <summary>Loads an image file (or one from a resource pack).</summary>
  Public Function Load(file As String, Optional pack As ResourcePack = Nothing, Optional filter As Boolean = False, Optional clamp As Boolean = True) As PixelGameEngine.RCode
    Dim s As New Sprite()
    If s.LoadFromFile(file, pack) <> PixelGameEngine.RCode.Ok Then Return PixelGameEngine.RCode.Fail
    m_sprite = s
    m_decal = New Decal(s, filter, clamp)
    Return PixelGameEngine.RCode.Ok
  End Function

  ''' <summary>Makes an empty picture of a size.</summary>
  Public Sub Create(width As Integer, height As Integer, Optional filter As Boolean = False, Optional clamp As Boolean = True)
    m_sprite = New Sprite(width, height)
    m_decal = New Decal(m_sprite, filter, clamp)
  End Sub

  Public Function Decal() As Decal
    Return m_decal
  End Function

  Public Function Sprite() As Sprite
    Return m_sprite
  End Function

End Class

''' <summary>
''' A layer: a picture the size of the screen that is drawn behind the one before it (layer 0 is the front and always shows),
''' with decals drawn over it. <see cref="PixelGameEngine.CreateLayer"/> makes them, <see cref="PixelGameEngine.GetLayers"/> lists them.
''' </summary>
Public Class LayerDesc
  ''' <summary>Where in the layer's picture the screen's top left corner reads, as a fraction of the picture (0 to 1).</summary>
  Public Offset As New Vf2d(0, 0)
  ''' <summary>How much of the layer's picture the screen shows (1 is all of it, 0.5 is the half magnified).</summary>
  Public Scale As New Vf2d(1, 1)
  Public Show As Boolean
  ''' <summary>True when the layer's pixels changed and a GPU renderer must send them again.</summary>
  Public Update As Boolean
  Public DrawTarget As Renderable
  ''' <summary>For the renderer that draws the layer (a texture it keeps for the layer's picture, for one). The engine never touches it.</summary>
  Public RendererData As Object
  ''' <summary>The decals and other pieces of drawing waiting for the end of the frame.</summary>
  Public ReadOnly Tasks As New List(Of GPUTask)
  Public Tint As Pixel = Presets.White
  ''' <summary>When set, this is called instead of drawing the layer (for a program that draws it by itself).</summary>
  Public Hook As Action
End Class
