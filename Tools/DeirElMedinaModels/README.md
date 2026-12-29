# The models of the village

These scripts make the models in `Assets/_project/Assets/3d/DeirElMedina` with Blender 4.5: shape, painted picture and FBX.
Nothing in them comes from another pack.

    blender -b --factory-startup -P houses.py -- A B C D

Each script takes the names of the parts to make, and writes an FBX, its picture and a preview to `out/` beside it.
`Halfa Grass`, `Papyrus Column` and so on are the file names; the short names stand in the script.

| Script | Makes |
|---|---|
| `lib.py` | Shapes, materials, baking and export. The others use it. |
| `houses.py` | Whitewashed houses with red doors. |
| `plants.py` | Palms, acacia, tamarisk and grass. |
| `donkey.py` | Donkeys with water jars or grain. |
| `hills.py` | The Theban hills with tombs, chapels, dunes and rocks. |
| `temple.py` | Pylon, shrine, gate, columns, obelisk, stela, statues, guard tower, stalls, tents, jars, boats and papyrus. |
| `props.py` | The bank of the lake with lotus, oil lamps, cloth, mats, crates, sacks, and the storehouse, door, scroll table, road mark and garden plot of the lessons. |

In Unity a model has no material of its own: `Materials` holds one for each, with the picture from `Textures`.

The signs on the stones are real hieroglyphs in no order. They decorate, and say nothing.
