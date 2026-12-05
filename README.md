# Door Interrupt

Client-side BepInEx 5 plugin for SPT / EFT 0.16.9.5.40743.

Press the interact key again while a door is still opening or closing and the
swing reverses immediately instead of being ignored until the animation ends.

- Works on `Door` and `SlidingDoor` (including normal hinged doors).
- Reverses from the door's current angle, so there is no snap back to the start.
- Only normal open/close swings are reversed. Lock, unlock and breach
  animations are left exactly as vanilla.
- Purely client-side; no server or profile changes.

How it works

Vanilla marks the door as `EDoorState.Interacting` for the whole open/close
animation and then removes it from the interaction raycast, so pressing interact
again does nothing. The plugin:

1. Keeps the door targetable while it is `Interacting`.
2. Offers the opposite action (`CloseDoor` while opening, `OpenDoor` while
   closing) in the interaction list.
3. Re-arms the door's in-flight interaction from its current angle. The door's
   existing coroutine keeps running, so it smoothly animates back instead of a
   second coroutine fighting over the state.

