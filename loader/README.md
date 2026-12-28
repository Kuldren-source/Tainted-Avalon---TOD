# The mod loader

`loader.zip` is [BepInEx](https://github.com/BepInEx/BepInEx) 6.0.0-be.794 for IL2CPP games, with its .NET runtime. BepInEx is LGPL-2.1 and its source is at that link.

One file is changed, `BepInEx/core/Cpp2IL.Core.dll` from [Cpp2IL](https://github.com/SamboyCoding/Cpp2IL) (MIT). The stock one can't read this version of the game, so properties with neither a getter nor a setter are now skipped. The change is made by `loader-patch/patch-source.cs`.
