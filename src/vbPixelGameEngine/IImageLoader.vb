''' <summary>
''' Decodes image files for <see cref="Sprite"/>. By default sprites are loaded with what the system offers (GDI+ on Windows,
''' libpng on Linux); set <see cref="Sprite.ImageLoader"/> to use another decoder, or to load images where the system offers none
''' (a web browser, for one). It follows olcPixelGameEngine's <c>olc::Sprite::loader</c>.
''' </summary>
Public Interface IImageLoader

  ''' <summary>
  ''' Decodes the bytes of an image file into 8-bit RGBA pixels, row by row from the top: <paramref name="width"/> * <paramref name="height"/> * 4
  ''' bytes. Returns Nothing when the data cannot be decoded.
  ''' </summary>
  Function Decode(data As Byte(), ByRef width As Integer, ByRef height As Integer) As Byte()

End Interface
