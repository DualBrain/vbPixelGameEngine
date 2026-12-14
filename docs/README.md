# vbPixelGameEngine API Documentation

vbPixelGameEngine is a VB.NET port of the olcPixelGameEngine, a fast and simple 2D graphics framework for rapid prototyping and game development.

## Overview

The engine provides a pixel-perfect, retro-style graphics API with hardware acceleration support. It's designed for simplicity and performance, allowing developers to focus on game logic rather than low-level graphics programming.

## Key Features

- **Pixel-based Graphics**: Direct pixel manipulation with 32-bit color support
- **Hardware Accelerated**: Direct3D 11 and OpenGL backends (with GDI and XRender as fallbacks), chosen automatically or by you
- **Cross-platform**: Supports Windows and Linux
- **Simple API**: Easy to learn and use for rapid prototyping
- **Extensible**: Supports extensions for additional functionality

## Install

```powershell
dotnet add package vbPixelGameEngine
```

## Getting Started

To create a game with vbPixelGameEngine:

1. Create a class that inherits from `PixelGameEngine`
2. Override `OnUserCreate()` for initialization
3. Override `OnUserUpdate(fElapsedTime)` for game loop
4. Call `Construct()` and `Start()`

```vb
Friend Class MyGame
    Inherits PixelGameEngine

    Friend Sub New()
        AppName = "My Game"
    End Sub

    Protected Overrides Function OnUserCreate() As Boolean
        ' Initialize game state
        Return True
    End Function

    Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
        ' Game logic and rendering
        Draw(10, 10, Pixel.White)
        Return True
    End Function
End Class

Sub Main()
    Dim game As New MyGame()
    If game.Construct(800, 600, 1, 1) Then
        game.Start()
    End If
End Sub
```

## API Reference

- [PixelGameEngine Class](PixelGameEngine.md) - Main engine class
- [Pixel Structure](Pixel.md) - Color and pixel data
- [Sprite Class](Sprite.md) - Image handling
- [Vi2d Structure](Vi2d.md) - Integer 2D vector
- [Vf2d Structure](Vf2d.md) - Float 2D vector
- [ResourcePack Class](ResourcePack.md) - Resource management
- [Decals and Layers](Decals.md) - Rotated, scaled and warped pictures, blend modes, and layers
- [Fonts](Fonts.md) - The DOS fonts, fonts made from a picture, and TrueType fonts
- [Extensions](Extensions.md) - Additional functionality (experimental, may change)
- [Backends](Backends.md) - Choosing a window and graphics backend, and writing your own
- [Examples](Examples.md) - Sample code and usage patterns

## Trimming and native AOT

The library is marked trimmable and AOT compatible (`IsTrimmable`, `IsAotCompatible`), so a game can be published trimmed or as a single native executable (`dotnet publish -r win-x64 -p:PublishAot=true`) and the parts it does not use, such as backends, extensions and audio decoders, are dropped. It uses no reflection over its own types, and its native calls are plain declarations. This was checked by publishing a sample with the whole library kept (about 4.3 MB) and with only what the sample uses (about 2.6 MB): neither gives a trim or AOT warning, and the executables run. Keep in mind that Visual Basic's analyzers for these warnings do not exist, so the check is the publish itself; run it after adding code that uses reflection.

## License

vbPixelGameEngine is licensed under the MIT license (see `LICENSE`); some portions may fall under the OLC-3 license as derived work of olcPixelGameEngine.