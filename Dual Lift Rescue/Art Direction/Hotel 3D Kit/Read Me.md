# Dual Lift Rescue — Art Deco Hotel

Open `Hotel - Art Deco Modular Kit.blend` in Blender 4.5. It opens on the assembled four-floor scene. Use the scene selector to open **Hotel | Model Library** for the editable assets or **Hotel | Prop Preview** for a selection of models under studio lighting. The library contains 39 numbered model collections linked to the corresponding concept references.

The `FBX` folder contains one export per asset. Each file has an asset root at the authored pivot, with its model parts as children. The exit and guest door leaves have separate hinge pivots. The lift door leaves are separate sliding parts. Blender uses meters and −Y as the cutaway front. The FBX exporter converts to −Z forward / Y up.

## Stack the Hotel

- Place the lobby at Z=0. Stack guest floors every 3 m. The upper landing uses a guest floor and the blue exit door. Add the roof cap above that landing.
- The tracks are centered at X=−0.85 m and +0.85 m. Use the same 3 m track segment at each landing.
- The ground exit is asset 08, the blue top exit is asset 09, and the two cabs are assets 10 and 11. Fit asset 39 beneath the cab's arched transom if the doors will be animated.
- The intact, lightly cracked, and severely damaged wall inserts share an origin. Assets 23 and 40 keep the cart and linens separate; 24 and 25 keep the trolley and suitcase separate.
- The numbered exports omit 22, 29, and 30 by request. The preview scene is an art assembly; gameplay triggers, physics and animations belong in the game.

The meshes use shared flat-color materials, flat facets and a UV layer. No source image textures are needed. `Mesh Audit.csv` lists triangle counts and the budget for every reference.
