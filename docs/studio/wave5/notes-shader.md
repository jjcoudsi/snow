# Wave 5 shader note: object-space triplanar

- `SNOW/Triplanar Lit` gains `_ObjectSpace` (`[Toggle(_OBJECTSPACE)]`, `shader_feature_local _OBJECTSPACE`, ForwardLit only). Property is in the shared UnityPerMaterial CBUFFER (HLSLINCLUDE), so every pass has the same layout; SRP Batcher unaffected.
- Object space: vertex shader outputs positionOS x object scale (column lengths of unity_ObjectToWorld) and normalOS; frag projects/blends with those (tileM stays metres), whiteout normal map runs in OS and is converted with TransformObjectToWorldNormal. Texture now travels with the part.
- `town_materials.json` slot field `objectSpace` (bool, default false). `TownMaterials.Get(surface, tint, fallback, objectSpace)` caches a separate material per surface+tint+os (clone of the baked one with keyword enabled). Old 3-arg Get kept.
- Int_MotelRoom `Door` slot now M_Wood_Door, objectSpace true. Wardrobe doors: add `"objectSpace": true` to their slot.
- Baker resets `_ObjectSpace` 0 / keyword off on baked bases. CPU cost: spawn only.
- Unverified without the editor: compile on D3D11/Metal. DepthNormals uses the vertex world normal (unchanged).
