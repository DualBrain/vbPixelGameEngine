# vbPixelGameEngine

A fast, simple pixel drawing framework for Visual Basic, a port of [olcPixelGameEngine](https://github.com/OneLoneCoder/olcPixelGameEngine).

```vb
Imports VbPixelGameEngine

Friend Class MyGame
  Inherits PixelGameEngine

  Friend Sub New()
    AppName = "My Game"
  End Sub

  Protected Overrides Function OnUserCreate() As Boolean
    Return True
  End Function

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    Clear(Presets.Black)
    FillCircle(GetMouseX(), GetMouseY(), 10, Presets.Yellow)
    Return Not GetKey(Key.ESCAPE).Pressed
  End Function
End Class

Module Program
  Sub Main()
    Dim game As New MyGame
    If game.Construct(320, 200, 3, 3) Then game.Start()
  End Sub
End Module
```

- Windows (Direct3D 11, OpenGL, GDI) and Linux (OpenGL, X11); the backend is chosen automatically, or by you.
- Sprites, decals and layers, text (the built-in font, the CGA, EGA and VGA DOS fonts, fonts made from an image, and TrueType), sound, input, a console, and extensions for cameras, geometry, GUI and more.
- Trimmable and native AOT compatible.
- Everything under the extensions, and a few 2.x features (patches, hardware 3D, manual rendering), are marked `Experimental` (`PGEX001` to `PGEX004`) and may change. Add the IDs you use to `NoWarn` to accept them.

Documentation and samples: https://github.com/DualBrain/vbPixelGameEngine

Licensed under the MIT license; some portions may fall under the OLC-3 license as derived work of olcPixelGameEngine.
