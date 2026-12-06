---
name: Auto Hidden Object Finder
overview: Add a local "find by words" step to the existing hog-object-extract tool (Grounding DINO finds and names objects, SAM cuts exact masks), run it on the garden and pandora sets, and make found objects stay in the scene as a gray exact-shape mask with an adaptive tick.
todos:
  - id: install-deps
    content: Add transformers to requirements-sam.txt and install the SAM requirements into the tool .venv
    status: completed
  - id: find-text
    content: "Create find_text.py: lazy Grounding DINO TextFinder with tiled detection, NMS and naming helpers"
    status: completed
  - id: detector-find
    content: "Add Detector.find_by_words: boxes to SAM masks, clean, filter, dedupe, label-based names"
    status: completed
  - id: cli-gui
    content: Add extract --find to the CLI and a words entry plus Find Objects button to the GUI, saved in the project file
    status: completed
  - id: py-tests-docs
    content: Add tests/test_find_text.py with fake finder and SAM, and a README section
    status: completed
  - id: run-levels
    content: Run the finder on garden and pandora, review overlays, tune words and threshold, export and sync RevealSet assets
    status: completed
  - id: found-shader
    content: Add RevealFoundMask.shader and register it in HuntShaderBuildInclude
    status: completed
  - id: found-fx
    content: "Change HuntFindFx for reveal objects: gray exact-shape mask plus adaptive centered tick, and check PlayHost skips found views"
    status: completed
  - id: unity-test
    content: Add an EditMode test for tick placement and size clamps, then run the Python and Unity tests
    status: completed
isProject: false
---

# Auto-find hidden objects and mark them when found

## What already works (no change)

- Tap matching: [RevealLevelBuilder.cs](/Users/sid/Tech/NixinStudio/GameStudio/HOGGame/HiddenMosaic/Assets/Game/Unity/RevealLevelBuilder.cs) builds a `PolygonCollider2D` per object from `objects.json`; [RevealHitShape.cs](/Users/sid/Tech/NixinStudio/GameStudio/HOGGame/HiddenMosaic/Assets/Game/Unity/RevealHitShape.cs) tests the tap against the exact outline.
- Export: [io_json.py](/Users/sid/Tech/NixinStudio/GameStudio/NixinStudioUnityCore/tools/hog-object-extract/hog_object_extract/io_json.py) writes outlines plus an RGBA cutout icon placed back exactly over the object. The `objects.json` format stays as is.
- SAM engine: [segment_sam.py](/Users/sid/Tech/NixinStudio/GameStudio/NixinStudioUnityCore/tools/hog-object-extract/hog_object_extract/segment_sam.py) already accepts a box prompt. It is just not installed in the tool's `.venv` yet.

## Part 1: automatic finder (Python, NixinStudioUnityCore)

```mermaid
flowchart LR
    Words["Word list per set"] --> Dino[GroundingDINO]
    Day[day.png] --> Dino
    Dino -->|"label, score, box"| Sam["SAM box prompt"]
    Day --> Sam
    Sam --> Filter["Clean, dedupe, name"]
    Filter --> Gui["GUI candidates"]
    Filter --> Cli["CLI export"]
    Gui --> Json["objects.json and icons"]
    Cli --> Json
```

- New `hog_object_extract/find_text.py`:
  - `TextFinder` lazy-loads `IDEA-Research/grounding-dino-base` through `transformers` (not gated, about 0.9 GB, cached next to the SAM checkpoints). Importing the module never imports torch, same as `segment_sam.py`.
  - Detection runs on the full image plus overlapping tiles, merged with NMS, so small objects (garden butterflies, the beetle) are not lost.
  - Pure helpers `make_tiles`, `nms`, `unique_names` stay torch-free for tests.
- [detect.py](/Users/sid/Tech/NixinStudio/GameStudio/NixinStudioUnityCore/tools/hog-object-extract/hog_object_extract/detect.py): add `Detector.find_by_words(hog, words, params, progress)`.
  - Each box goes to `SamSegmenter.segment([], box)`, then `clean_mask`.
  - Drop masks that are too big or too small, duplicates (mask IoU), and anything already covered by an existing object.
  - Names come from the label: `butterfly_01`, `butterfly_02`, `beetle_01`.
- [cli.py](/Users/sid/Tech/NixinStudio/GameStudio/NixinStudioUnityCore/tools/hog-object-extract/hog_object_extract/cli.py): `extract --find "butterfly, beetle, frog" [--find-threshold 0.3]` accepts every result and exports. It forces the SAM engine.
- [gui.py](/Users/sid/Tech/NixinStudio/GameStudio/NixinStudioUnityCore/tools/hog-object-extract/hog_object_extract/gui.py): a words entry and a "Find Objects" button next to "Auto Detect All". Results arrive as dashed candidates, so the existing accept, discard, hint and brush tools handle the rare miss. The words are saved in the `.hog.json` project file.
- [requirements-sam.txt](/Users/sid/Tech/NixinStudio/GameStudio/NixinStudioUnityCore/tools/hog-object-extract/requirements-sam.txt): add `transformers`. Install it into the existing `.venv` (torch has Python 3.14 arm64 wheels).
- Tests: `tests/test_find_text.py` with a fake finder and fake SAM (tiling, NMS, naming, filtering, CLI path). README gets a "Find by words" section.
- Mask quality: SAM model stays selectable. Start with `vit_b`; switch the find path to `vit_h` if the garden edges are not clean enough for target icons.

## Part 2: produce the two levels

- Run the CLI on `garden` and `pandora`, then check the debug overlay in `tools/hog-object-extract/out/debug/` and tune words and threshold.
  - Garden starting words: butterfly, beetle, frog, dragonfly, snail, water lily, thistle.
  - Pandora starting words: dragon, phoenix, owl, bird, rhinoceros, horse, big cat, snake, jellyfish, starfish, octopus, fish, mushroom.
- Link the new `objects.json` files with the existing menu `Nixin Studio/Hidden Mosaic/Sync Reveal Set Assets` ([RevealSetAssetMenu.cs](/Users/sid/Tech/NixinStudio/GameStudio/HOGGame/HiddenMosaic/Assets/Game/Unity/Editor/RevealSetAssetMenu.cs)). No hand-edited asset YAML.
- Garden needs at least 6 objects and pandora at least 9 (`targetsPerWave * waves`).

## Part 3: found marker (Unity, HOGGame/HiddenMosaic)

- [HuntFindFx.cs](/Users/sid/Tech/NixinStudio/GameStudio/HOGGame/HiddenMosaic/Assets/Game/Unity/HuntFindFx.cs): when the view has a `RevealHitShape`, replace the float-away with a mark-found path. Mosaic levels keep the current effect.
  - Gray mask: the cutout sprite stays in place and switches to a new shader `Assets/Game/Unity/Shaders/RevealFoundMask.shader` (flat gray with the sprite's alpha, modelled on `MosaicSpriteReveal.shader`).
  - Tick: a child `SpriteRenderer` with a procedurally drawn tick sprite (built once, cached), centered on the object's bounding box. Its size is about 60% of the smaller box side, clamped to a minimum and maximum so tiny insects still get a readable tick.
  - A short scale pop on find, then it settles. The collider stays disabled, as today.
  - Rect-only objects (no cutout icon) get the tick only.
- The marker lives on the day layer, so it shows through the scanner where the object is.
- [HuntShaderBuildInclude.cs](/Users/sid/Tech/NixinStudio/GameStudio/HOGGame/HiddenMosaic/Assets/Game/Unity/Editor/HuntShaderBuildInclude.cs): add the new shader to `ShaderPaths` so it is not stripped on Android.
- [PlayHost.cs](/Users/sid/Tech/NixinStudio/GameStudio/HOGGame/HiddenMosaic/Assets/Game/Unity/PlayHost.cs): found views now stay active, so confirm the hint lookup (`FindViewByName`) and the pick loop skip them. Clear `view.Hunt` on find if needed.
- Test: an EditMode test next to `RevealOutlineTests.cs` checking that the tick is centered and that its size scales with the object and respects the clamps.

## Risks

- Grounding DINO can miss camouflaged or very stylized objects on painted art. That is why GUI results are candidates and the overlay is checked for both levels before linking.
- The first run downloads models from huggingface.co and dl.fbaipublicfiles.com, which needs unrestricted network access for that command.