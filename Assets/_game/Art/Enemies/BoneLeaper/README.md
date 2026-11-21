# BoneLeaper art

Generated with the built-in image_gen tool for this project. Reference.png was
generated first; all body poses were generated using that image as their canonical
character reference. Full prompts and selected source filenames: [PROMPTS.md](PROMPTS.md).
Original generated PNG pixels/alpha are preserved; Unity import metadata defines
the sprite rectangle, bottom pivot and world scale. No external downloaded artwork.

| PNG | Purpose | Initial visible height in world units |
| --- | --- | --- |
| Reference | Canonical design and idle pose | 3.2 |
| RunA / RunB | Two-frame running loop | 3.2 |
| Prepare | Crouched preparation, without baked VFX | 2.65 |
| Fallen | Alive, knocked down | 1.2 |
| Rising | Getting up | 2.5 |
| Jump | Airborne pounce | 3.0 |
| Land | Landing pose | 2.6 |
| Attack | Close claw strike | 3.35 |
| RoarMark | Separate symbolic growl strokes | 1.5 |

The alpha bounds are imported as one sprite per PNG. PPU differs between poses
to retain their intended body scale without resizing a fallen creature to standing
height. The PNGs are not repainted/resized by authoring scripts. Point filtering,
uncompressed alpha and no mipmaps. Sprites use lower-center ground support.

RoarMarks.mat and BoneLeaperTelegraph.prefab use the separate RoarMark texture.
The effect has two stable SpriteRenderer signs for clear anticipation plus a
Particle System with short fading repeats. Both layers are independently editable;
runtime code only activates/pauses/stops the effect and follows the enemy's head.

Behaviour, state timings, spawn settings and tests:
Assets/_game/Scripts/Enemies/BoneLeaper/README.md.
