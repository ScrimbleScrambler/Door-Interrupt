# Door Interrupt

Client-side BepInEx 5 plugin for SPT 4.1.6 / EFT 0.16.9.5.40743.

Press the interact key again while a door is still opening or closing and the
swing reverses immediately instead of being ignored until the animation ends.

- Works on `Door` and `SlidingDoor` (including normal hinged doors).
- Reverses from the door's current angle, so there is no snap back to the start.
- Only normal open/close swings are reversed. Lock, unlock and breach
  animations are left exactly as vanilla.
- Purely client-side; no server or profile changes.

## Requirements

- SPT 4.1.6 (EFT 0.16.9.5.40743), or a build using the same EFT version.
- BepInEx 5, which is already included with SPT.

No other mods or external dependencies are required. This is a client-only
plugin, so there is no matching server mod or server-side GUID.

## Installation

1. Close SPT and the game.
2. Download the release archive.
3. Extract the archive directly into your SPT root folder, the folder that
   contains `EscapeFromTarkov.exe`.
4. Confirm the file exists at
   `BepInEx\plugins\DoorInterrupt\DoorInterrupt.dll`.
5. Start the game.

The archive already uses the correct SPT folder layout, so no files need to be
moved after extraction.

## Usage

1. Interact with a door to start opening or closing it.
2. While the door is still moving, look at it and press the interact key again.
3. The door reverses direction from its current position. Pressing interact
   while it is opening closes it, and pressing interact while it is closing
   opens it.

The normal interaction prompt changes to `OpenDoor` or `CloseDoor` while the
door can be reversed.

## Configuration

Config file: `BepInEx\config\com.screamingtillmyheadhurts.doorinterrupt.cfg`
(F12 in game also opens the config menu).

| Section | Key | Default | Meaning |
| --- | --- | --- | --- |
| General | Enabled | `true` | Enable mid-swing door reversal. |
| Debug | Verbose log | `false` | Log each reversal. |

## How it works

Vanilla marks the door as `EDoorState.Interacting` for the whole open/close
animation and then removes it from the interaction raycast, so pressing interact
again does nothing. The plugin:

1. Keeps the door targetable while it is `Interacting`.
2. Offers the opposite action (`CloseDoor` while opening, `OpenDoor` while
   closing) in the interaction list.
3. Re-arms the door's in-flight interaction from its current angle. The door's
   existing coroutine keeps running, so it smoothly animates back instead of a
   second coroutine fighting over the state.

## Forge metadata

- GUID: `com.screamingtillmyheadhurts.doorinterrupt`
- Mod name: `ScreamingTillMyHeadHurts-DoorInterrupt`
- Version: `1.0.0`
- Source: https://github.com/ScrimbleScrambler/Door-Interrupt/tree/main

## Build

```
dotnet build DoorInterrupt.csproj -c Release
```

The project deploys `DoorInterrupt.dll` into this folder automatically. Building
from source is not required to use the mod.
