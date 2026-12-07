# Third-party notices

The project's original code is licensed under MIT. Third-party software and assets retain their own licenses.

## 抓大鹅 · 烘焙模型

- Quaternius 的 [Ultimate Food Pack](https://quaternius.com/packs/ultimatefood.html)，CC0 1.0。吐司片和巧克力两份 FBX 源文件放在 `Assets/Resources/BakeryBasket/Models/`，随包保留[作者许可](Assets/Resources/BakeryBasket/Models/License.txt)。其余模型、场内比例、配色、篮子和拾取效果由本项目实现。
- 文件名、上游来源和校验值见[原型记录](docs/bakery-basket-prototype.md#烘焙素材)。

## Lobby icons

- The compact lobby and display controls use `lucide-static@1.17.0`, with original SVG geometry and the project's green stroke color.
- The complete ISC license, including the package's notice for Feather-derived icons, is retained in [the lobby asset license](docs/design/lobby-v2/lobby-ui-v2-assets/LICENSE). Source URLs, exported PNG hashes and resource mappings are recorded in [the asset map](docs/design/lobby-v2/asset-map.json).
- The Switch-style fallback controller is original project artwork and is also used for the idiom game's compact icon. User-supplied Zuma and Happy Ball lobby images are retained unchanged; this icon notice does not change the rights of those game assets.


## Aircraft Fire 2.5 (20 · 飞机大战, development preview)

- Source: the user-provided local `Aircraft+Fire_2.5_APKPure.apk`, package `czh.aircraftwar`, version code 11. APK SHA-256: `052519b7cd43722a99eb079a349fb85b2218234c7e77594a8125e2a1160ed142`. This APK is the local reference for gameplay recovery and artwork/audio extraction; it is not included in the repository.
- Included under `Assets/Resources/AircraftFire/`: restored gameplay atlas frames, the standalone enemy projectile, the actual application icon, title artwork, and five original gameplay MP3s. Atlas rotation and trimming are restored; standalone image and audio bytes are retained. Exact source entries and output hashes are recorded in [the asset manifest](docs/aircraft-fire-assets.json); the reproducible importer and recovered behavior are described in [the reference record](docs/aircraft-fire-reference.md).
- The APK's artwork and audio retain their original rights; the repository's MIT license does not apply to these assets. This local reference does not establish an open-source license or redistribution authorization for those materials. The new C# implementation and compact lobby aircraft icon are local project work.
- No original native binary, DEX, advertising/purchase SDK, online account or leaderboard integration, notification service, recommendation link, or unrelated menu asset is imported.


## Sokoban archived design and content sources

- Kenney Sokoban: [official page](https://kenney.nl/assets/sokoban), [author's OpenGameArt upload](https://opengameart.org/content/sokoban-100-tiles). CC0, Kenney Vleugels. Original PNG sizes, spritesheets, tilesheets, vector files and license are retained in `ThirdParty/Sokoban/kenney-sokoban/`. The UI prototype references these local images.
- Kenney Interface Sounds: [official page](https://kenney.nl/assets/interface-sounds), [author's upload](https://opengameart.org/content/interface-sounds). 100 OGG files, CC0, Kenney Vleugels; retained with the original license in `ThirdParty/Sokoban/kenney-interface-sounds/`. Not played by the UI prototype.
- Both asset folders contain `source-manifest.json` with download URLs, archive SHA-256 and hashes of retained files. The original archives contain promotional links that are not imported; retained resource bytes are unchanged.
- [Google DeepMind Boxoban levels](https://github.com/google-deepmind/boxoban-levels), commit `78011d8c86ad423bfb2e1005012393b4c3c24409`, Apache-2.0: `unfiltered/test/000.txt` is archived unchanged in `Data/Sokoban/boxoban/`, with both upstream license files and README including the requested author citation. No upstream game implementation is copied. Derived candidate lists and solution witnesses are explicitly marked as local verification outputs in `Data/Sokoban/verification/`.
- These full source archives remain outside `Assets/`. The player now bundles the selected resources and verified campaign described in the Sokoban production sections below; the complete source archives are not bundled. The two prototype maps are original layouts retained as tutorials 001 and 008. Microban is researched but not imported.

## Chromium Dino runtime and design reference assets

- Source: [Chromium](https://chromium.googlesource.com/chromium/src/+/64574fa0f2daa1b48f2703a072687272000178ce/), revision `64574fa0f2daa1b48f2703a072687272000178ce`, retrieved on 2026-10-27.
- The two original sprite sheets and three sound files under `docs/superpowers/specs/assets/chrome-dino/` remain the source references. The layout illustration uses excerpts from the unmodified sprite sheet.
- Bundled runtime assets: `Assets/Resources/Dino/Sprites.png` is the unchanged 2× sprite sheet; `Audio/Jump.ogg`, `Audio/Hit.ogg` and `Audio/Score.ogg` are unchanged copies of `button-press.mp3`, `hit.mp3` and `score-reached.mp3`. The original audio files contain Ogg/Vorbis data despite their upstream `.mp3` extension; only names and extensions changed, with no re-encoding. The 1× sprite sheet is retained as a design reference and is not bundled as a Dino runtime resource.
- License: Chromium BSD-style license, Copyright 2015 The Chromium Authors. Its complete notice, conditions and disclaimer are reproduced in [LICENSE.chromium](docs/superpowers/specs/assets/chrome-dino/LICENSE.chromium) and bundled unchanged in [Assets/Resources/Dino/LICENSE.txt](Assets/Resources/Dino/LICENSE.txt). The game exposes the complete text through Dino → 玩法说明 → 素材与许可.
- Exact upstream paths and hashes are recorded in [source-manifest.json](docs/superpowers/specs/assets/chrome-dino/source-manifest.json); runtime mappings, hashes and import settings are documented in [the Dino asset record](docs/dino-assets.md).
- These assets retain their upstream terms and are not relicensed by the project's MIT license. This project does not claim Google endorsement.

## Chromium Dino source reference archive

- Source: [Chromium revision 3df8d372a3f9d5c38a89d0bc496cc44c85af1feb](https://chromium.googlesource.com/chromium/src/+/3df8d372a3f9d5c38a89d0bc496cc44c85af1feb/), retrieved on 2026-10-28.
- The original TypeScript game files and `neterror.css` are archived under `docs/chromium-dino-reference/source/` for configuration and behavior research. They are documentation references and are not compiled into the Unity player.
- Original copyright headers and the complete BSD-style [LICENSE](docs/chromium-dino-reference/source/LICENSE) are retained unchanged. These files retain their upstream terms and are not relicensed under MIT.
- Exact upstream paths, decoded byte counts and SHA-256 hashes are recorded in [manifest.json](docs/chromium-dino-reference/manifest.json). Extracted parameters and unit conversions are documented in [the configuration reference](docs/dino-chromium-config.md).

## Chromium Dino rule adaptations

- Dino's C# speed, jump, obstacle-generation and collision-box logic under `Assets/Scripts/Core/Dino/` adapts the pinned Chromium normal-mode rules listed above. The original Chromium copyright notices and BSD-style terms apply to the adapted portions; the full unchanged license is bundled in `Assets/Resources/Dino/LICENSE.txt` and displayed through Dino → 玩法说明 → 素材与许可.
- Unity integration, touch ownership, responsive layout, persistence, continuous collision stopping and holiday decorations are project code. Fixed 60 Hz simulation deliberately makes acceleration independent of the display refresh rate; the source reference archive records the original callback-based behavior.
- These adapted portions are not relicensed under the project's MIT license.

## Offline idiom dictionary

- `hefengbao/jingmo-data`, commit `dc3ed0bc8877512d8ac0b2b93cf6b2420237ec72`, files `api/chinese_idiom_v5_1.json` through `_5.json`: MIT, Copyright 2024 贺丰宝. The independent data repository's license applies; no GPL-licensed jingmo app code is imported.
- `pwxcoo/chinese-xinhua`, commit `fe6d6c2e8baa82187f4c96bbe042e43f96c05666`, file `data/idiom.json`: MIT, Copyright 2018 PWXCOO. Its README describes the data as collected from the web; this notice does not assert independent verification of every upstream text's rights.
- Exact source URLs, SHA256 values and original license URLs are pinned in `Data/Idioms/source-manifest.json`. The importer preserves both license texts in its generated `licenses/` directory and keeps field-level source references.
- The player bundles 42,851 eligible four-character idioms in `Assets/Resources/Idioms/`, with a compressed catalog and 168 detail chunks. Both original MIT license texts are retained in `Assets/Resources/Idioms/licenses/`; resource hashes and the dictionary version are recorded in `Assets/Resources/Idioms/manifest.json`. Full cleaning audit artifacts remain local and are not bundled.

## Noto Sans CJK SC

- Source: https://github.com/notofonts/noto-cjk/tree/main/Sans/OTF/SimplifiedChinese
- File: `Assets/Resources/Fonts/NotoSansCJKsc-Regular.otf`
- License: SIL Open Font License 1.1, reproduced in `Assets/Resources/Fonts/OFL.txt`.
- Copyright notices and the reserved font names are preserved in that license file. The font is bundled unchanged.

## Unity packages

Unity Editor, player runtime, UGUI, IDE integration and testing packages retain the terms and notices distributed with Unity and each package. Resolved versions are recorded in `Packages/packages-lock.json` after Unity imports the project.

`com.unity.nuget.newtonsoft-json` 3.2.2 packages Newtonsoft.Json 13.0.2 (MIT, James Newton-King). The package's included LICENSE/Third Party Notices apply. The standalone persistence tests reference the matching NuGet version.

The 2048 gameplay, UI layout and synthesized sound generation are original. No implementation or artwork from another 2048 game is included. Other games and source reference archives retain the specific provenance, authorship and licenses recorded in this document.

## User-supplied jump assets

- Source archive: `跳一跳素材.zip`, supplied by the project owner on 2026-10-26.
- The project owner explicitly confirmed that free redistribution permission has already been obtained for these materials.
- Included unchanged: `Assets/Resources/Jump/Audio/{scale_intro,scale_loop,start,success,pop,fall}.mp3` and `Assets/Resources/Jump/Preview/{platform,pawn}.png` (original archive paths `sound/` and `img/boxs/box/box0.png`, `img/tyt/juese.png`).
- These assets retain their original rights; the repository's MIT license applies to original code and does not relicense these supplied assets. The archive did not include a separate license text or author attribution.
- The 3D meshes, rendering shader, gameplay and integration are original. The reference repository `dee1024/jump-jump-game` was inspected locally, and no code or assets from that repository are bundled.

## User-supplied tile assets (旸了个旸)

- Source archive: `yang_le_ge_yang_all_in_one.zip`, supplied by the project owner on 2026-10-26.
- Included unchanged: `Assets/Resources/Sheep/Tiles/block_1.png` through `block_16.png` and `block_bg.png`, from the archive's `all_in_one/block/theme0/` directory. Only these 17 required tile images are bundled.
- The enclosed `IP免费授权.pdf` excludes game uses and its term has expired. It is **not** the authorization basis for this use. After that restriction was specifically explained, the project owner separately confirmed authorization covering game development and distribution with the installation package: “已明确获得游戏开发的授权，进行完整开发工作” (2026-10-26).
- These images retain their original rights and are not relicensed under the repository's MIT license. The separate authorization confirmation is specific to this project; this notice does not grant independent reuse rights to others. No email template, personal information, or unrelated asset collections from the archive are bundled.
- The displayed game name is 旸了个旸. Game rules, level generator, interface layout, storage, and synthesized audio are original code; no third-party game implementation is copied.

## Project owner app logo

`Assets/Branding/XY_logo.png` is the unchanged `XY_logo.png` supplied by the project owner on 2026-10-26 for the app icon and launch branding. It is used as supplied; Unity produces the platform-specific icon sizes. The repository's code license does not independently grant rights to the project's visual identity.

## Zuma-Deluxe-HD code and original Zuma content

- Fixed upstream: [GalaxyShad/Zuma-Deluxe-HD at 28001e0e5061341d502116586626150027242cce](https://github.com/GalaxyShad/Zuma-Deluxe-HD/tree/28001e0e5061341d502116586626150027242cce). The HD presentation credits GalaxyShad and s4lat; the original game and content credit PopCap.
- The C# rules, source layout/cut rectangles and offline importer are derived from the MIT-licensed source. Its complete copyright and permission notice is reproduced below.
- Upstream expressly excludes `content` assets from the code license: original Zuma images, fonts, sound effects and module music belong to **PopCap Games / Electronic Arts**. These are **not MIT assets**. The project owner authorized this local implementation using the original assets. A separate public redistribution grant has not been supplied or established; this notice is not one. Public distribution of a package containing these resources requires the corresponding rights.
- Included image categories: the four original PNG atlases (`menu`, `frog`, `gameobjects`, `gameinterface`), 18 JPG map backgrounds, the eight referenced PNG overlays, 18 original map thumbnails decoded to RGB PNG and nine PNG bitmap font atlases. The original decoded pixel regions and top-left cut coordinates are retained exactly, without resampling or replacement artwork. Twenty-nine images retain their source file bytes. Twenty-eight non-block-aligned images receive only right/bottom padding to multiples of four so Unity actually serializes ETC2 rather than falling back to RGB/RGBA: ten alpha textures use transparent padding; eighteen JPEG thumbnails become lossless RGB PNG with replicated edge rows. This avoids a second lossy JPEG encode. Per-file manifest fields record original dimensions, pixel hashes, alpha mode and padding extents; source file hashes remain recorded separately. Font metrics are converted to JSON from the matching TXT files. The unused `cancun10` outline blocks are omitted; `cancun12` has 154 kerning keys but 153 values, so the unpaired last key is discarded instead of performing the upstream out-of-bounds read.
- Included audio categories: all 38 original sound effects and eight musical segments decoded from `content/music/zuma.mo3`. Twenty-seven effect OGG files are unchanged. The eleven effects encoded by Xiphophorus libVorbis I 20010615 (Vorbis 1.0 RC1) cannot be decoded by Unity 6000.3.27f1 FSBTool; the importer decodes those exact originals to 16-bit PCM WAV using oggdec/libvorbis, preserving channel count, sample rate and sample count. Their original OGG hashes and decoded PCM hashes are recorded in `audioConversions`; Unity performs the subsequent Vorbis compression, with no replacement sound or additional lossy intermediary. Original order IDs `0,24,28,32,34,36,38,39` select subsongs, not time offsets. Load-screen and main-menu segments split into their actual intro and repeat portions (restart orders 26 and 30); music metadata records source hash, decoder version and sample-accurate loop extent.
- `Assets/Resources/Zuma/manifest.json` records every shipped file hash, source-relative path/hash, source commit, stable map IDs, original source rectangles and the two source rectangles whose unavailable bottom pixels need clipping. `scripts/import-zuma-assets.py --source <checkout>` reproduces the whitelist; `--validate` checks the delivered resources. No desktop executable, BASS, SDL, Expat, MO3 runtime decoder, unused maps, reference screenshots or generated concept images are bundled.
- Offline conversion uses libopenmpt (OpenMPT Project Developers and Contributors, BSD-3-Clause) and oggenc/oggdec/libvorbis (Xiph.Org, BSD-style licenses). These are developer tools only and are not distributed in the application. Converted audio retains the original music's rights.

### Upstream source license

```text
MIT License

Copyright (c) 2023 GalaxyShad

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Authorized watermelon game assets (06 · 合成大西瓜)

- Source: [idootop/watermelon](https://github.com/idootop/watermelon), commit `8af7d8892c0218206a579d4b5717facab2d26d6e`, imported on 2026-10-27.
- The project owner explicitly confirmed authorization to use the materials for this game's development and distribution. This confirmation is the authorization basis for the bundled assets; it does not grant independent reuse rights to other parties.
- Included unchanged: `Assets/Resources/Watermelon/Fruit/1.png` through `11.png`, `Emoji/1.png` through `11.png`, and `Campus/1.png` through `10.png`. Fruit and emoji keep their source numbering under `assets/images/friuts/` and `qq/`; campus slots 1–10 now contain source `assets/images/985/2.png` through `11.png`, respectively. The Ocean University of China image is no longer bundled. The original misspelling `friuts` is preserved in the provenance record.
- Included audio: `Audio/Drop.mp3`, `Merge.mp3`, `Win.mp3`, and `Lose.mp3`, copied without re-encoding from source `assets/audio/fall.mp3`, `boom2.mp3`, `cheer.mp3`, and `boom1.mp3`, respectively. File hashes, dimensions and theme order are recorded in [the asset manifest](docs/watermelon-assets.md).
- The source repository's code is licensed under AGPL-3.0. Its README attributes some images and audio to 微伞 (Wesane) and other Internet sources. No Dart/Flutter implementation code is copied or bundled; the C# rules, Unity Physics2D integration, interface and persistence implementation are original.
- These images and audio retain their original rights. The project's MIT code license does not relicense them. Only 32 images and 4 audio files from this source are bundled; the source app, QR code, unrelated themes and other assets are excluded.

## Sun Yat-sen University emblem

- Source: [Sun Yat-sen University's official introduction page, university emblem section](https://www.sysu.edu.cn/xxg/zdjj1.htm), [original PNG](https://www.sysu.edu.cn/__local/C/8E/79/6236A91AEAFBB9F7F2C23A9F836_97F1F3B5_178FF.png?e=.png), retrieved on 2026-10-27 at the project owner's request.
- Bundled unchanged as `Assets/Resources/Watermelon/Campus/11.png`: 229×229 pixels, 96,511 bytes, SHA-256 `61b24c100d11ada4738623ceb9855a027dee199223b959c506f2f5d2be003f4f`. No cropping, resizing, recoloring or re-encoding was performed; Unity uses the existing circular mask.
- The emblem retains its original rights and is not relicensed under the project's MIT code license. The earlier authorization for assets from `idootop/watermelon` does not cover this separately sourced image; this record documents provenance, not an independent redistribution license.

## Sudoku Exchange puzzle data

- Source: https://github.com/grantm/sudoku-exchange-puzzle-bank at commit `d8c8ebaee0c08c412cfba96af1923dfa61c83317`.
- License: Unlicense, reproduced in `ThirdParty/Sudoku/LICENSE.txt`.
- Bundled file: `Assets/Resources/Sudoku/puzzles.txt`, a selection of 2,000 standard 9×9 puzzles with locally computed answers and difficulty labels. Import provenance and verification are documented in `docs/sudoku-content.md`.
- Only puzzle data is reused. The Sudoku rules, solver, hint explanations, interface and persistence code are original. No Sudoku Exchange web application code, QQWing or HoDoKu code is bundled.

## Sokoban graphics and feedback audio (推箱子)

- Graphics: [Kenney Sokoban](https://kenney.nl/assets/sokoban), by Kenney Vleugels, CC0. The archived source and its unchanged license are in `ThirdParty/Sokoban/kenney-sokoban/`. Archive SHA-256: `d8cc8af649a5e21d87a9f30a8a616fe2c0e94e68c80cdfe0df8ca72ec0f208ac`.
- Included unchanged in `Assets/Resources/Sokoban/Sprites/`: wall `block_06`, normal crate `crate_02`, occupied-goal crate `crate_05`, and four outlined player directions `player_05`, `player_08`, `player_17`, `player_20`, all from the source's `PNG/Default size/` directory. Only these seven PNGs are bundled.
- Audio: [Kenney Interface Sounds](https://kenney.nl/assets/interface-sounds), by Kenney, CC0. The archived source and its unchanged license are in `ThirdParty/Sokoban/kenney-interface-sounds/`. Archive SHA-256: `f2193d072726d6758a5f7871b2dcc54dcce0d5c35c6f0a62f92549b327c81232`.
- Included unchanged in `Assets/Resources/Sokoban/Audio/`: `tick_001.ogg` as `move.ogg`, `click_001.ogg` as `push.ogg`, `confirmation_001.ogg` as `goal.ogg`, and `confirmation_002.ogg` as `complete.ogg`. These four clips are 0.023–0.539 seconds long. Both original Kenney licenses are included in the released `Licenses/` directory.

## Google DeepMind Boxoban level data

- Source: [google-deepmind/boxoban-levels](https://github.com/google-deepmind/boxoban-levels), fixed commit `78011d8c86ad423bfb2e1005012393b4c3c24409`, source file `unfiltered/test/000.txt`. The complete original 1,000-level file and both original license files are archived in `Data/Sokoban/boxoban/`.
- License: Apache-2.0. The selected 100 maps in `Assets/Resources/Sokoban/campaign.json` retain their exact source rows and source IDs. Their derived solution witnesses and the original eight tutorial maps are identified separately in the release manifest. The source dataset labels are not presented as a human difficulty grade.
- Both original Apache license texts and the unchanged upstream README with its complete author/BibTeX citation are included in `Assets/Resources/Sokoban/Licenses/`. The canonical attribution is “An investigation of Model-free planning: boxoban levels,” Arthur Guez and coauthors, 2018; the upstream citation includes all authors.
- Only level data is reused. The game rules, UI, persistence and verification tooling are original. Third-party media and Boxoban data retain their own licenses and are not relicensed by the repository's MIT license. Per-file hashes, map hashes, exact selected-source mappings and production-rule replay evidence are in `Assets/Resources/Sokoban/manifest.json`, `verification-report.json` and `Data/Sokoban/campaign/README.md`.

## Gold Miner artwork and synthesized audio (13 · 黄金矿工)

- The 59 production PNG files under `Assets/Resources/GoldMiner/` were drawn for this project with image generation, under the user's direction and approved visual style. They are preserved byte-for-byte from the project art delivery.
- File provenance, dimensions, alpha information, SHA-256 and authored sprite rectangles are recorded in the versioned `docs/gold-miner/production-assets-v1.json`, `production-assets-v2-additions.json`, `production-assets-v3-caught.json` and `production-assets-v4-reel.json` manifests; UI reference screenshots are excluded from the application.
- The ten short sound cues are generated by the project's original `GoldMinerSoundSynthesis` / `GoldMinerAudio` code. Parameters and event mapping are recorded in `docs/gold-miner/audio-cues-v1.json`. No audio sample license is required for an external recording because this module contains no imported recording.
- The Gold Miner gameplay, level generator, planner, UI and persistence code were implemented in C# for this repository. The original supplied archive remains a research reference; its scripts and MP3 files are not bundled in this implementation.

## Flappy Bird graphics

- Source: [Flappy bird by Peleila](https://opengameart.org/content/flappy-bird), retrieved 2026-10-28; [original atlas](https://opengameart.org/sites/default/files/default.png). The author lists several license choices; this project selects [CC0-1.0](https://creativecommons.org/publicdomain/zero/1.0/), preserving attribution “By Peleila”.
- `Assets/ArtSources/FlappyBird/Peleila.png` is the unchanged 794×1123 source PNG, SHA-256 `6468487709449dda2e31f1e49731a0ce4a4166c5f2e3a4d640b02ba97741279d`. Unity slices the orange bird's two facing-right poses, pipe cap and ground; `Assets/Resources/FlappyBird/Atlas.spriteatlas` packs only these four sprites into a 256×256 runtime texture, preserving pixels without rotation or scaling. The original stays outside Resources. Exact source rectangles and provenance are recorded in `docs/flappy-bird-assets.json`.
- The gameplay, interface, sky/cloud/hill geometry and three short synthesized sound cues are original. No Flappy Bird executable, original proprietary game art, advertisements or third-party gameplay code is included. The in-game help retains author attribution.

## Microsoft Fluent Emoji 3D assets (连连看)

- Source: [microsoft/fluentui-emoji](https://github.com/microsoft/fluentui-emoji), fixed commit `1ffb34c752ecf5d402f04cfb4b392c77f57c54bc`, retrieved on 2026-10-28. Copyright (c) Microsoft Corporation.
- License: MIT. The complete unchanged upstream license is included in [Assets/Resources/LinkMatch/Licenses/Fluent-Emoji-MIT.txt](Assets/Resources/LinkMatch/Licenses/Fluent-Emoji-MIT.txt). Preserve this copyright and license when redistributing the assets.
- Included unchanged under `Assets/Resources/LinkMatch/Sprites/`: 48 original 256×256 RGBA PNG files, totaling **1,699,094 source bytes**. Stable IDs 0–11 retain the original twelve fruits (**375,824 bytes**); IDs 12–23 add food, 24–35 animals, and 36–47 nature and objects (**1,323,270 additional bytes**), in the manifest order. This is not the imported texture memory or APK size. No cropping, recoloring or re-encoding of the source PNGs was performed; the original twelve IDs, PNG bytes and importer GUIDs are unchanged.
- [Assets/Resources/LinkMatch/manifest.json](Assets/Resources/LinkMatch/manifest.json) records each stable asset ID, upstream path and fixed-commit URL, dimensions, byte count and SHA-256, plus the original license hash. The prototype retains the historical twelve-image provenance under `docs/prototypes/link-match/assets/` and the full 48-image ordered source manifest at `docs/prototypes/link-match-density/manifest.json`; new prototype images are referenced from that sibling directory. The full upstream collection is not bundled.
- Only the listed artwork is reused. Tile backgrounds, selection borders, connecting paths, rules, UGUI integration and persistence are implemented locally; no upstream game implementation is imported. Runtime assets load offline, and existing Watermelon images, level ordering and GUIDs are unchanged.


## Source campaign in native Gold Miner

- Sources: [solo, 4399 230816](https://www.4399.com/flash/230816.htm) and [duo, 4399 232532](https://www.4399.com/flash/232532.htm). The standalone classic HTML5 game and its Android runtime have been removed. The native game retains the 30 solo layouts and 30 cooperative levels, source rule data, and the required source artwork under `Assets/Resources/GoldMiner/Source/`.
- Original data and artwork retain their creators' rights, including the solo game's FunnyGames/Fabrique attribution; the repository's MIT license does not relicense them. Input hashes, object counts and migration evidence are recorded in the source campaign manifest and the native Gold Miner migration documentation. The new C# host and migration adapters are local integration code.

## Zhaoyun Adou (23 · 赵云与阿斗)

- Source: [4399 game 262277](https://www.4399.com/flash/262277.htm), public HTML5 client retrieved on 2026-11-01. The 308 input paths, lengths and SHA-256 hashes are pinned in [upstream-lock.json](ThirdParty/ZhaoyunAdouContent/upstream-lock.json); the original gameplay bundle SHA-256 is `249945e2ac02d62f259336b049751de805d913c252169111cbda2c684eaebf0e`.
- The original game code, artwork, animation and audio remain attributable to their respective creators and publishers. The repository's code license does not relicense these materials. This is the published client, not the author's editable Laya project. Original archives and generated game packages are local build inputs/outputs and are not added to Git.
- The existing Laya and Spine JavaScript runtimes are retained locally. The complete Spine Runtimes License Agreement and Esoteric Software LLC copyright notice remain unchanged at the start of the bundled `libs/spine-core-3.7.js`.
- The large hall logo is the user-supplied 72×72 image, preserved unchanged. The compact spear-and-shield line icon is original project artwork matching the lobby style; see [artwork provenance](docs/zhaoyun-adou-lobby-art.md). The Android host and readable offline adapters are integration code; they remove platform advertising, network and authorization paths, adapt local persistence and lifecycle, and replace reachable missing images using existing game assets. No 4399 page wrapper or platform SDK is bundled. Exact transformations and boundaries are documented in [the adaptation record](ThirdParty/ZhaoyunAdouContent/ADAPTATION.md).
## Level Devil / 只有一道门 2.1

- Fixed release: [4399 game 243372](https://www.4399.com/flash/243372.htm), retrieved 2026-11-01. The original JavaScript SHA-256 is `5af62be64b44d294acec64c695ad1afe933856d581749992b98924e4cff7217f`. Source file identities are retained in `ThirdParty/LevelDevil/source-manifest.json`.
- Original gameplay code, levels, graphics, fonts, animation and audio remain attributable to their original creators, including Unept and the Haxe/OpenFL/Stencyl runtime contributors. This repository's MIT license does not relicense the original game materials. Existing upstream notices in the source are retained.
- The original `lib/default.pak` and 19 MP3 files are retained byte for byte. Local integration patches remove platform SDKs, advertising/telemetry and external navigation, and adapt input, lifecycle and persistence for the Android collection. Poki SDK files and research fixtures are not included in the production game package.
- `Assets/Resources/LevelDevil/Logo.png` is the user-supplied 72×72 yellow game logo, preserved unchanged (SHA-256 `1c5a296e47ca21413919f479df696b5373fd34f769c6f5e87c65d9d786a06b58`). The small green line door icon is original project artwork matching the existing lobby style; see [artwork provenance](docs/level-devil-lobby-art.md).
- Android uses the device's system WebView and AndroidX WebKit 1.18.0; iOS uses the system WKWebView. AndroidX is distributed under the Apache License 2.0; the WebView browser engine is supplied by the device and is not bundled in this APK.

## Cut the Rope (21 · 割绳子)

- Source: [4399 割绳子 H5 版](https://www.4399.com/flash/142014_2.htm), retrieved on 2026-11-01. The source package identifies game version 1.1.4 and contains 17 boxes with 25 ordinary levels each. Original game code, characters, artwork, fonts and audio remain attributable to their respective creators and publishers, including ZeptoLab and Famobi. The repository's code license does not relicense these materials or grant independent redistribution rights.
- The offline integration retains the original game rules and ordinary level data. It converts the available 2x DDS and AVIF images to PNG for mobile WebView compatibility and retains the original AAC audio. Advertising, platform SDKs, analytics, external links, purchases and unavailable introductory/ending media are excluded from the offline build. Research provenance is recorded in [the download report](docs/research/2026-11-01-cut-the-rope-download.md); the content builder records source and generated file hashes.
- `ThirdParty/CutTheRopeRuntime/`, the Unity launcher and lobby integration are local host code. `scripts/cut-the-rope/` and `ThirdParty/CutTheRopeContent/` contain the reproducible conversion and offline integration logic. `ThirdParty/CutTheRopeContent/source/cut-the-rope-4399-142014.zip` preserves the exact original downloaded snapshot and manifest for offline reproduction; it is not an open-source relicensing of the game. Generated game packages remain local build artifacts, excluded from source control. The compact lobby icon uses the existing Lucide license; the large lobby logo is the user's supplied image, unchanged, as documented in [lobby artwork provenance](docs/cut-the-rope-lobby-art.md).

## Bomb It / Q版泡泡堂初代 and Ruffle

- Original game: [4399 game 3881](https://www.4399.com/flash/3881.htm). The fixed SWF URL, retrieval date, size and SHA-256 are retained in [source-manifest.json](ThirdParty/BombItContent/source-manifest.json). Original game code, characters, levels, graphics and audio retain their original creators' rights; this repository's MIT license does not relicense them. The original snapshot is a reproducible build input, not an editable authoring project.
- Only the sanitized SWF is bundled: the FWAd_AS2 advertising classes, registrations and export symbols are removed, and the SWF network flag is cleared. The 4399 loader, platform wrappers and advertising resources are excluded. The mobile controls, Unity launchers and platform adapters are local integration code. See [integration and validation](docs/bomb-it.md).
- Ruffle [v0.7.1](https://github.com/ruffle-rs/ruffle/releases/tag/v0.7.1) is distributed under MIT OR Apache-2.0. Both original licenses are retained under [ThirdParty/Ruffle](ThirdParty/Ruffle/) and bundled alongside the runtime. The fixed upstream archive and all retained files have pinned hashes; source maps and development metadata are not shipped. Android and iOS reuse their system WebView engines.
- The large lobby logo is bitmap 425 extracted unchanged from the original SWF and retains the original game's rights. The small green bomb outline is original project artwork, with editable SVG in `docs/design/lobby-v2/additional-icons/svg/bomb-it.svg`.

## Mojiang (34 · 四川麻将)

- Mojiang's game and bundled resources use the MIT license. The official web build is pinned to commit `21027e0a5019985e1b4744d788ec455b97a26912` and includes the original game, artwork, animation and audio. [Upstream license](https://github.com/huacnlee/mahjong/blob/21027e0a5019985e1b4744d788ec455b97a26912/LICENSE).
- The bundled Native Shell browser runtime uses Apache-2.0. The distribution includes the original notices and license texts for both projects. The native hosts and compact lobby icon are local integration work. [Provenance, license and content hashes](ThirdParty/Mojiang/README.md).

## chinese-poetry corpus (飞花令)

- Source is [chinese-poetry/chinese-poetry](https://github.com/chinese-poetry/chinese-poetry/tree/b8594f81a89752241442f2ce267d6f66f96704ee), pinned to commit `b8594f81a89752241442f2ce267d6f66f96704ee`. The upstream MIT license and its 2016 JackeyGao copyright notice are reproduced in [Chinese-Poetry-MIT.txt](Assets/Resources/Feihualing/Licenses/Chinese-Poetry-MIT.txt).
- The app bundles selected Tang verse, Song verse and Song lyrics from the two anthologies and the locked shards. The catalog contains authors, titles or tune names, adopted classical text, and locally produced game indexes and thematic evidence. [Content provenance and reproduction](Data/Feihualing/README.md).
