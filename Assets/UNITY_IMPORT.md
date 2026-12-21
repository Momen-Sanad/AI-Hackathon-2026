# THOTH & MA'AT: Researcher, Unity import

About 15.3k triangles, 1 skinned mesh, 2 materials, 1 palette texture, 52 bones, max 3 influences per vertex.
Height 1.80 m (with hair), feet at the origin, T-pose.

## 1. Import
1. Create `Assets/Characters/Researcher/`.
2. Drag in `Researcher.fbx` and `Researcher_Palette.png`.
3. Select the PNG: Filter Mode = Point, Compression = None, Generate Mip Maps = off, then Apply.

## 2. Model tab
Scale Factor = 1, Import BlendShapes = on, Normals = Import. Apply.
If the rig shows a -90 degree X rotation, turn on Bake Axis Conversion.

## 3. Humanoid Avatar (Rig tab)
1. Animation Type = Humanoid, Avatar Definition = Create From This Model, then Apply.
2. Click Configure. Check that all assigned circles are green.
3. Confirm the optional bones are mapped: UpperChest, both Shoulders, Toes, and fingers.
   Bone names match Unity's (e.g. LeftUpperArm, RightIndexProximal). Jaw and eyes stay empty.
4. If Unity warns about the pose: Pose > Enforce T-Pose. Apply, then Done.

## 4. Materials tab
1. Click Extract Materials and choose the character folder.
2. On M_Matte and M_Gold, set the Base Map (Albedo) to Researcher_Palette.
3. M_Matte: Metallic 0, Smoothness 0.2. M_Gold: Metallic 0.75, Smoothness 0.65.
4. If they look pink (URP/HDRP), change the shader to the pipeline's Lit shader.

## 5. Third-person setup
1. Put the model under an empty `Player` object.
2. Add a CharacterController to `Player`: Height 1.8, Radius 0.25, Center (0, 0.9, 0).
3. On the model's Animator, assign an Animator Controller with Humanoid idle/walk/run clips
   (for example from Mixamo or Unity's Starter Assets).
4. Follow the player with a Cinemachine third-person camera, targeting about 1.5 m high.

## Facial expressions (blendshapes, 0 to 100)
    var face = GetComponentInChildren<SkinnedMeshRenderer>();
    int blink = face.sharedMesh.GetBlendShapeIndex("Blink");  // also Smile, BrowRaise, Concern
    if (blink >= 0) face.SetBlendShapeWeight(blink, 100f);
If the index is -1, check the exact name in the SkinnedMeshRenderer's BlendShapes list.

## Regenerating the model
Blender 4.x (built with 4.5 LTS):
    blender --background --python generate_character.py -- ./output
Running it from Blender's Text Editor clears the current scene first.

## Limits
- No animation clips, LODs or cloth physics.
- Sash tails follow the hips and right thigh and may clip in deep crouches or wide strides.
- Not yet tested inside Unity.
