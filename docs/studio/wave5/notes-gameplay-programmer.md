# Wave 5: gameplay-programmer notes

## Town ground surfaces on the town material library (HANDOFF open item)

`Assets/SNOW/Scripts/Town.cs` only. The new helper `Town.Ground(go, surfaceId, hex)` calls `TownMaterials.Get(surfaceId, null, hex)` and, if that returns a material, sets it as the piece's `sharedMaterial`. It runs at build time only, and Get caches one material per surface and tint.

| Piece (Town.Build) | v1 hex | Surface |
|---|---|---|
| Sand ground slab | #f0d9a4 | M_Sand_Beach |
| Block sidewalks (RBox per block) | #e9e4d8 | M_Sidewalk_Concrete |
| E-W and N-S roads | #4a4f5e | M_Asphalt_Street |
| Park lawn | #88d66e | M_Grass_Dry (the surface tint #7f9450 applies once baked) |
| Park cross paths (plaza/fountain) | #ecd9a8 | M_Sidewalk_Pavers |
| Pier deck | #b07d4f | M_Wood_Boardwalk |

Left as they were: the lane dashes (flat decal strips), the water, the pier posts, and the building door steps.
Not used, because Town.cs builds no matching geometry: M_Curb (each sidewalk block is one rounded box with no separate kerb mesh), M_Asphalt_Lot (no lots or depot yard), and a separate pier-entry pad.

When a surface is not baked, Get returns null and the piece keeps exactly the material its `Shapes.Box`/`RBox` call gave it. The brief's literal `Get(...) ?? Shapes.Mat(hex)` would have changed that fallback: `Box` uses smoothness 0.1 and `Mat(hex)` defaults to 0.3. Unity's `??` also skips the Object null check. So the code swaps the material afterwards instead.
