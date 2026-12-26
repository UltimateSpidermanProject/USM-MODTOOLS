# USM Mod Tool

*[Versión en español](README.es.md)*

A tool to **view, export and import the models of Ultimate Spider-Man (PC, 2005)**, with their bones and textures.
It works on the files of the original game (`USM.exe`): no other program or patch is needed to see the changes.

- Exports any model to `.glb` (opens in Blender) with its skeleton, weights and textures.
- Imports your `.glb` in place of a game model, matches it to the game's bones and installs it.
- Gives you a template with the bones of any character, to build a model from scratch.
- Plays the game's animations, also on your model before you install it.
- Shows the textures, saves them as PNG and replaces them.
- Draws the characters with the game's shader (shading and ink outline), which you can turn off.
- Keeps the original files and puts them back with one button.
- Light and dark mode, English and Spanish.

![The import window with the example dummy](example/window.png)

> This project **contains nothing from the game**: you need your own installed copy. Do not share it with game models or packs inside.

## Install

1. Download the `.zip` from *Releases* and extract it anywhere.
2. Open `UsmModTool.exe` (Windows 10 or 11; nothing else to install).
3. **Game folder…** → choose your game's `USM.exe`.

If the game is in `Program Files`, run the tool as administrator, or Windows will not let it save.

## In five minutes

1. The list has every model in the game. Search for a character, for example `ultimate_spiderman000`. Click a column title to sort; the box above shows only the models with bones.
2. **Export model…** and open the file in Blender (*File → Import → glTF 2.0*).
3. Change it. Leave the bones where they are.
4. *File → Export → glTF 2.0*, format **glb**.
5. Back in the tool, with the same character selected, **Import model…**. A window shows the result; if it looks right, **Install in the game**.
6. Start the game. To go back: **Restore originals**.

The game must be closed while you install.

## The viewer

- **Drag** to turn, **wheel** to zoom, **right button** to move.
- **Animations** are on the right, with a search box: the character's own and the ones it shares with others. *Rest pose* goes back to the T. In the import window they play on your model, which is the best way to find bad weights.
- **Game shaders**: on, the character has the tint, shading and shine of the game. Off, a plain light that shows the shape better. **Outline** turns the ink line on or off. The lights of each level are not included.
- **Textures**: the model's, or all in the pack. **Save as PNG…**, edit it, then **Replace…**: it changes in every pack that uses it. To change only colours you do not need Blender.

---

# Making a new model

The game moves **its own skeleton**, with its own animations. That cannot change: what you do is dress that skeleton with another mesh.
So what matters is that every part of your model is attached to the right bone.

There are three ways, from the easiest to the one that looks best.

### A. Your model has no bones

Import it as it is. The tool scales it to the original and copies the weights of the closest points.
It must be **in the same pose as the original** (arms open in a T, facing forward). It works for models with similar proportions.

### B. Your model already has another skeleton

Mixamo, Unreal, Valve/Source, Rigify and common Blender names are recognised. The import window has a table:
on the left, the bones of your model; on the right, the game bone each one moves with. Fix what needs fixing.

- `(its parent's)` means that the bone follows its parent. It is the right choice for hair, capes, weapons and face bones.
- If the joints are somewhere else (another pose, another height), the tool moves the model to the game's pose.
- **Save table…** keeps it for next time. It is plain text:

```
# bone of your model = bone of the game
mixamorig:Hips = PELVIS
mixamorig:LeftArm = L_UPPERARM
hair_01 =
```

### C. From scratch, with the game's skeleton (recommended)

1. Choose the character you will replace and press **Export bones only…**. You get a `.glb` with the exact skeleton and a dummy as a guide.
   The `example` folder has one ready, with Spider-Man's bones.
2. Import it in Blender. You will see an armature and the dummy: each piece of the dummy belongs to a single bone, so you can see what each one moves.
3. Put your mesh on top. Fit **the mesh to the bones**, not the bones to the mesh.
4. Parent it (next section), delete the dummy and export.

## Parenting the mesh to the bones in Blender

1. Select your mesh and apply its transforms: `Ctrl+A` → *All Transforms*.
2. With the mesh selected, `Shift`+click the armature (the armature goes last).
3. `Ctrl+P` → **With Automatic Weights**. Blender makes one vertex group per bone, named after the bone.
4. Try it in *Pose Mode*: turn an arm, a leg, the head. `Alt+R` puts them back.
5. Fix what bends badly in *Weight Paint*: armpits, hips, fingers.

Rigid parts (a helmet, a backpack) look better with **one bone at weight 1**: select their vertices and assign them to that bone's group.
You can also leave the object as a direct child of the bone (`Ctrl+P` → *Bone*).

### Weight rules

| Rule | Why |
|---|---|
| Vertex groups have the same names as the bones | That is how they are matched |
| Up to **4 bones per vertex** | The game takes no more. If there are more, the 4 strongest stay |
| No vertex without weight | Those stick to the pelvis, and the tool says how many there are |
| Do not rename, delete or move bones | The game's skeleton does not change: if you move them, the tool bends the mesh to put them back |
| New bones have no animation | They are allowed, but follow their parent |

The game also limits the bones per piece (20). The tool takes care of it by cutting the mesh into parts.

## The bones

`L_` is the **character's** left and `R_` the right. In Blender the character faces you in front view (`Numpad 1`), so its left is on your right.

```
PELVIS                       hips; everything hangs from here
├─ SPINE                     belly
│  └─ SPINE1                 ribs
│     └─ SPINE2              chest
│        ├─ NECK
│        │  └─ HEAD
│        ├─ L_CLAVICLE       shoulder
│        │  └─ L_UPPERARM
│        │     └─ L_FOREARM
│        │        ├─ L_FORE_TWIST_0 … wrist twist
│        │        └─ L_HAND
│        │           ├─ L_FINGER_0 → 01 → 02   thumb
│        │           ├─ L_FINGER_1 → 11 → 12   index
│        │           ├─ L_FINGER_2 → 21 → 22   middle
│        │           ├─ L_FINGER_3 → 31 → 32   ring
│        │           └─ L_FINGER_4 → 41 → 42   little
│        └─ R_CLAVICLE …     the same on the right side
├─ L_THIGH
│  └─ L_CALF
│     └─ L_FOOT
│        └─ L_TOE
└─ R_THIGH …
```

- Not every character has all of them: many thugs have fewer fingers. The template has the ones that exist.
- `FORE_TWIST` spreads the turn of the forearm. If your model does not use them, that is fine: use `FOREARM` and `HAND`.
- The others (`camera_root`, `shake_root`, `…_prop_hand`, `… pivot`, `bone_N`) are helpers of the game. Give them no weight.
- Some characters have bones of their own: hair, coat, tentacles.

## Materials and textures

- One Blender material = one game material. Connect the image to the *Base Color* of a *Principled BSDF*.
- If you leave an exported material alone, the game keeps using the original. If you change its image, a new one is made.
- Only colour is used. This game has no normal, roughness or metal maps.
- The image can be a PNG or JPG of any size; it is converted to the game's format. 1024 is plenty for a character.
- Character textures are opaque: there is no transparency.

## Before exporting from Blender

- Format **glTF Binary (.glb)**.
- *Transform → +Y Up*: on (the default).
- *Data → Mesh → Apply Modifiers*: on, if you use modifiers.
- *Data → Armature → Export Deformation Bones Only*: **off**.
- *Data → Skinning*: on.
- Animations are not imported; you can turn them off.

Is your model an `.fbx`, `.obj` or `.dae`? Open it in Blender and export it as `.glb`.

## Limits

- Models are **replaced**; no new characters are added to the game or its menus.
- Imported characters do not move their face in cutscenes: the game stores those expressions point by point for the original mesh.
- A character can have several meshes (`…000`, `…001`, `…002`): they are parts, or versions for other moments. Look at them in the viewer before choosing which one to change.
- Models shown in grey in the list (water, some interiors) can only be exported.
- The original characters have between 2,000 and 12,000 triangles. The tool takes more, but this is a 32-bit program from 2005: if the game closes while loading, reduce the mesh or the textures.

## Common problems

| What happens | What to do |
|---|---|
| A part stretches to the floor or the waist | Vertices without weight, or a bone matched wrongly in the table |
| The model is black or white | The material has no image connected to *Base Color* |
| Black areas on the model | It is the ink shading of the game, which depends on where each face points; the original characters have it too. Check it in the viewer with *Game shaders*. If it falls in the wrong places, look at the normals (*Shade Smooth*) |
| You see its inside | Normals point inwards: in Blender, *Edit Mode* → `Shift+N` |
| There are no animations | `usm_anim.dll` is missing next to `UsmModTool.exe`: extract the whole zip |
| The arms are twisted | The model is in another pose. Turn on *Move it to the pose…* or fit it to the bones in Blender |
| "Windows will not let it write" | Close the game, or run the tool as administrator |
| The game does not start after installing | **Restore originals**. If you copied packs by hand, use `sync` (below) |

The originals are in `Data\packs\_respaldo_UsmModTool`, inside the game folder. Do not delete it while something is installed.

## Command line

```
UsmModTool list     --game "C:\Games\USM"
UsmModTool export   --game "C:\Games\USM" --pack ULTIMATE_SPIDERMAN --mesh ultimate_spiderman000 --out spidey.glb
UsmModTool template --game "C:\Games\USM" --pack ULTIMATE_SPIDERMAN --mesh ultimate_spiderman000 --out bones.glb
UsmModTool import   --game "C:\Games\USM" --pack ULTIMATE_SPIDERMAN --mesh ultimate_spiderman000 --model new.glb --everywhere --install
UsmModTool retexture --game "C:\Games\USM" --texture us_body_high --image new.png
UsmModTool anims    --game "C:\Games\USM" --pack ULTIMATE_SPIDERMAN --mesh ultimate_spiderman000
UsmModTool restore  --game "C:\Games\USM"
UsmModTool sync     --game "C:\Games\USM"
```

`UsmModTool help` shows every option. `sync` is only needed if you copy `.PCPACK` files by hand: the game reads the size of each one from an index.

## Sharing your mod

Share your **`.glb`** and, if you made one, the bone table. Do not share `.PCPACK` files or exported models: they contain parts of the game.

## Building

With the [.NET SDK](https://dotnet.microsoft.com/download): `dotnet build src -c Release`.
`UsmModTool selftest --game FOLDER` checks the tool against every pack of your copy, without writing to it.

`usm_anim.dll` reads the animations and must be next to the program. Its sources, which come from OpenUSM, are in `src/Anim`; `compilar.sh` rebuilds it on Linux or WSL.

---

Made by fans, not related to Activision, Treyarch, Beenox or Marvel. Spider-Man and Ultimate Spider-Man are trademarks of their owners.
