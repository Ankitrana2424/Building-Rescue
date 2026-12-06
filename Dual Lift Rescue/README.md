# Dual Lift Rescue

A 10-mission rescue campaign in Unity 6000.0.68f1, built with editable 3D blockout geometry. Towers grow from 6 to 10 floors, with larger groups and more hazardous stops.

## Play

1. Open `Assets/Dual Lift Rescue/Rescue Mission.unity`.
2. Select **Portrait (1080 × 1920)** in Unity's Game view and press **Play**.
3. Drag vertically with one finger or the left mouse button, then release to snap to a landing. On a keyboard, tap **W / ↑** or **S / ↓** to step. **Esc / P** pauses or resumes, and **R** retries.
4. Pick up residents and deliver them to the rooftop on the blue side and the ground exit on the orange side. Empty a full cabin at its exit, then return for anyone waiting.

The lifts share one position. Blue rises exactly as orange descends. The timer starts on your first input. The **Missions** and **Upgrades** buttons are available before dispatch and on the results screen.

## Heat and progression

- The tower heats up once the mission starts. Fire jumps to the next floor above in the same shaft every **13 seconds on Level 1**, accelerating to **6.5 seconds on Level 10**. The next landing smokes and cracks during its final three seconds before ignition. The roof and ground exits stay usable.
- A resident who remains in a burning room starts taking heat damage after **12.5 seconds** of active fire, even while the lift is elsewhere. A cabin stopped on fire takes damage after **0.65 seconds**, along with its riders and any unboarded residents at that landing. Spread fires deal less direct cabin damage and still endanger waiting residents. Passing through at speed is safe for the cabin. A cabin or person reaching zero health fails the dispatch. Pause freezes escalation and retry resets it.
- A clear earns one star and unlocks the next mission. Earn a second star by finishing with the mission's bonus time left, and another by keeping both cabins and everyone at or above 80% health. The first clear is worth **100 credits**, and each new bonus star is worth **35**.
- Capacity goes **2 → 3 → 4 seats**. Speed goes **1.00× → 1.24× → 1.48×**. Door motors reduce each open/close from **0.22s → 0.16s → 0.10s**. Shielding reduces cabin and rider heat intake to **75% → 50%** of base. Residents outside a cabin receive no shielding.
- Upgrade tiers cost **100** and **210** credits. Upgrades apply to both cabins. Credits, upgrades, best stars and unlocks save locally via Unity PlayerPrefs.

## Edit or build

Mission layouts and timers are defined in `MissionCatalog.cs`. After changing floors, pickups, or hazard placements, run **Tools > Dual Lift Rescue > Generate Campaign** to regenerate the ten scenes and register them in the build scene list. The generator replaces the generated scene files.

Use an installed **WebGL** build profile for a web build and **Android** for a Play Store build. Android also needs the SDK, NDK, and OpenJDK Unity modules. The Editor supports testing the same gameplay with keyboard, mouse, or simulated touch.
