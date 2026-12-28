# Faces: facial expressions of the cutscenes

## Purpose

In a cutscene a person has two clips: the body (`nate`) and the face (`nate_face`, see
[animation-clips.md](animation-clips.md)). The face clip moves no bone. It animates about 90 named controls
(jaw, eyelids, brows, lip corners...), which a facial rig turns into the position of the head's vertices.
Vanta reads the rigs of `packs.rpf` and plays the expressions in the Scenes section.

## Where in Vanta

| Path (`src/Vanta.Games.GTA6/Integration/Face/`) | Role |
|---|---|
| `FaceLayout.cs` | Which control fills which input |
| `FaceFormulas.cs` | Controls to shape strengths |
| `FaceShapes.cs` | Shape strengths to point offsets |
| `FacePoints.cs`, `Resources/face-points.bin` | Point to vertex, eyelid pairs |
| `FaceLibrary.cs` | Finds the records in the archive index; the rig of a head |
| `FaceFollowers.cs` | Teeth, tongue, eyeballs, beard, brows and lashes |
| `FaceAnimation.cs`, `MeshVertices.cs` | Plays a face clip on a head mesh |

## The chain

1. **Clip**: tracks of kind `0x364d3bdb`; the bone field is the joaat of the control name (`face_jaw`, `face_l_eyelid`,
   `face_r_eyelid`, `face_l_eye`...). The value type is float; a pair such as `face_jaw` uses the first two of the four slots.
   All zero is the neutral face.
2. **Card** (PSO of 700 to 900 bytes): u32 0x30 is the card's hash, 0x20 its control layout. The wardrobe of a story
   character holds the hash of its card. Ambient people have none.
3. **Layout** (raw object): id at 0x10; from 0x18 up to three blocks of 0x80 bytes with the list of (control, kind), the
   input indices and one type byte per control (2 = a pair, two inputs).
4. **Formulas** (record of 160 bytes, plus a buffer): inputs at u32 14 / 2, outputs at u32 16 / 2, buffer id at u32 18 and 19.
   The buffer has a 176-byte header (id at u32 8 and 9), then half-float constants and the program. The program has streams
   that advance phase by phase: every step reads what the earlier phases wrote. Operations: 2 output, 3 add, 4 subtract,
   5 multiply, 6 divide, 8 negate, 9 min, 10 max, 11 sine. Outputs are clamped to 0..1.
5. **Shapes** (record of 12,160 bytes, plus a buffer): one linear matrix from the strengths to 5,154 points (x, y, z in
   metres), split in low-rank blocks, with an order of inputs at the start and of outputs at the end.
   Steps: 60 order, 54 stretch, 46 and 47 matrix, 53 join, 67 set and 68 add to the result.
6. **Vertices**: every human head has the same mesh of 8,983 vertices in its own vertex order. The texture coordinates are
   the same in all, so the table goes by the rank of a vertex's (u, v) among the 6,795 different ones.
   The offsets apply in the rest pose, before the bones.

In a scene every person has an own copy of the meshes an expression changes, since several can wear one model. Only the
faces in the camera's view and at least about 2% of the picture high are worked out, 30 times a second at most.

## Which shapes belong to which head

Nothing readable names them. Vanta closes both eyes with every set of shapes of the head's layout and keeps the one whose
upper and lower eyelids meet on that head. The right one leaves about 0.3 mm, another person's typically 1.9 mm. Above
0.9 mm (1.6 mm for a head with a card) the face is left still and the report says so.

## Evidence

- **Verified**: 123 of 123 heads with a clear best fit agree with the layout of their card, and lie in the same file order.
- **Verified**: of the 7,684 face clips of the story archive, at least 7,590 play on a character with a rig.
- **Observed**: the chin turns round the bone `FB_Jaw`, so the lower teeth and the tongue take that turn.
- **Estimated**: an eye turns 30 degrees with its control at 1, from how far the eyelids go along. The files state no angle.

## Limits

- The movements of the tongue, wrinkle maps and pupils are not read.
- An exported animated GLB has the body only.
- Hair of the head stays still; beard, brows and lashes follow the skin.
