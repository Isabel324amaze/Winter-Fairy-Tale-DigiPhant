# Winter Fairy Tale environment guide, v1.18

These are development notes for the scene generator and its successive prototypes. The original environment used Unity 6000.6.10f1, URP 17.6 and `Assets/WinterFairyTale/Scenes/WinterFairyTale_Environment.unity`. The submitted performance uses the Royal Rider scene and the editor version identified in the project-root DIGIPHANT_SETUP.md. The earlier counts, station order and controls below belong to the versions in which they were recorded.

## 1. Directory guide

| Path | Purpose |
|---|---|
| Editor/ | Procedural geometry, placement, lighting and preview capture under Tools > Winter Fairy Tale. |
| Editor/WFT_Builder_Coaster.cs | Builds rails, supports, stations, boss stops and the placeholder train from JSON. Writes clearance and dynamics checks. |
| TrackData/CoasterTrack.json | Route design data. Replace this file to change the demo route. |
| Scripts/CoasterTrack.cs | Runtime centreline, frame, speed and sections. Use Evaluate(s, out pos, out rot) to move a vehicle along the track. |
| Scripts/ReservedZone.cs | Editor-only gizmos marking planned space. |
| Shaders/ | GradientSky provides the sky, stars and crescent moon. SoftParticle renders unlit snow, sparks and mist. |
| Generated/ | Rebuilt meshes, materials and prefabs. A rebuild replaces hand edits here. |
| Previews/ | The initial set of twelve views, expanded in later versions. |
| Tools/coaster_demo_track.py | Rewrites the demo JSON from lines, arcs, spirals and loops. |
| Tools/coaster_analyze.py | Checks speed, g loads and stalls outside Unity. |

Scripts originally generated the scenery, textures and shaders. The later imported characters, ride and Snow Ridge assets are described below.

## 2. Site layout

Distances are in metres. Positive Z points north towards the castle.

| Area | Layout |
|---|---|
| Plaza and palace villa | Centre (0, 1.55, -132). The 15 × 11 m villa has a downstairs kitchen, an upstairs bedroom, four pink turrets, a portico and a small dome. The initial station follows a rose carpet from the foot of the stairs through an open front door. |
| Snow forest | Trees surround the middle of the site. Placement leaves 9 m beside the track and protects the camera and statue views. |
| Pond, bridge and statue | Pond centre (15, 0, 15), bridge (4, 0, -32), statue at x -21, z -22. The track skirts the pond. A pearl base supports a pink silk column, scalloped basin, hanging pearl chains, crystal drop and gold star. |
| Round court | (-78, 1.9, 62). Later builds put encounters at track stops. |
| Castle | (0, 17, 180), scale 1.3. The track climbs between the main steps, passes through the gate and ends in the courtyard. |
| Horizon | Mountains, distant trees, fog and a gradient night sky beyond a 165 m radius. |

## 3. Coaster track

The original hand-drawn route starts by the kitchen boss, follows the carpet through the portico, turns west and spirals around the villa to the 30 m lift crest. A drop, banked bend and airtime hill lead to station two. A launch and loop lead to station three. A launch, turning camelback, straight acceleration and second loop lead to station four. A powered turn aligns the train with the 33-degree castle stairs. The centreline clears every tread by at least 1.1 m. The buffers sit about 2 m before the main tower. The ride is one-way.

On the castle approach, absolute node heights (`relativeY: false`) follow the constructed base. Two-metre side platforms fit the 7.3 m gateway. After resizing the castle, update CY, CSC, CZ and TRACK_Y in coaster_demo_track.py and recheck the steps and buffers.

The initial four boss stops were at approximately 0, 385, 532 and 699 m. The exit and villa lift occupy the first 225 m. The last 76 m lead into the castle. The kitchen has a low east boarding ledge and the boss waits west of the track. Outdoor stations have 6 m circular stages with gold star paving. Each has a Boss_X_Reserved marker. Magnetic gold launch fins restart the train. Set placeholderTrain to false to hide the initial three-coach blockout.

### Editing the track

1. Edit nodes in TrackData/CoasterTrack.json. Use x/z for horizontal position, y for elevation and relativeY for height above terrain. A node's tag describes the next section: station, lift, launch, brake, stop, loop, or empty for free rolling.
2. Use speed for launch or brake exit speed in m/s. Zero uses the file default. Set label for the stop name and boss for coal, candle, ghost or giant. noPlatform and noRoof control station structures. bossOffset and bossAlong position a boss without a stage. stageSide is 1 for right, -1 for left and 0 for none. With autoBank disabled, positive bank leans right.
3. Set closed, launchSpeed, liftSpeed and supportSpacing at file level. Rebuild with **Tools > Winter Fairy Tale > Build Environment Scene**. The corridor, flattened ground, supports, platforms, markers and cameras follow the route.
4. Read the coaster lines in WFT_BUILD_LOG.txt for length, crest, speed, vertical and lateral acceleration, ground and track clearance, and stalls. The target vertical range was about -1.5 to 5 g. Run Tools/coaster_analyze.py for an independent JSON check.
5. To reproduce a teammate's drawing, edit the geometric elements in Tools/coaster_demo_track.py and regenerate the JSON.

The original demo measured about 786 m, a 31.9 m crest, a peak of 23 m/s (83 km/h), vertical loads from -1.1 to 4.8 g and 4.1 m minimum distance between track sections. The lateral offset in the loops increased side loads. Use the current build log for new measurements.

### 3.5. Pastel Dream, Dream Y2K and Storybook

The Y2K treatment drew on a visual reference about using AI and Blender for millennial-era landscapes. The custom WFT_Iridescent shader shifts between mint, lavender and pink with viewing angle and adds studio reflections and sharp highlights. It appears on rails, spires, crystals and suspended pearls. The dream variant also uses it on roofs, supports, the track spine and lake. _Dream_Y2K_FX supplies bubbles, pearls and four-point sparkles. Global_Volume_DreamY2K supplies grain, slight chromatic aberration, tinted shadows and highlights, and a magenta vignette.

Select a style under **Tools > Winter Fairy Tale > Look** or use look=pastel, look=dream or look=storybook. Pastel Dream uses SoftSatin wrap lighting, lavender shadows, pink rim light and rose gold. WFT_Glass supplies transparent spires and ornaments. Pearl rails, a pale blue lake, pink-to-blue cloud layers, white pearls, soap bubbles, warm low light and thin mist finish the look. Dream Y2K uses a pearl-to-magenta sky, iridescent metal and mint pines. Storybook retains the v1.4 twilight treatment. Disable the Y2K volume and FX objects to preview the image locally. Adjust BuildDreamVolume, BuildDreamFX and Iri for permanent edits. The original effect budget was about 360 particles and 36 pearl spheres.

### 3.6–3.8. Castle, forest and fountain

Towers have stepped bases, gold bands, corbels, galleries, octagonal lantern rooms, onion spires, finials and gold window tracery. Two projecting turrets hang from the main tower. The walls carry rails. In Pastel Dream the central crystal becomes a rose-gold octagonal tower. Pink clouds surround the hill, with a warm halo behind it. The other looks retain the crystal spires. Use BuildTower, BuildGrandTower, BuildSpireTower, ArchWindow, Pinnacle and BuildCloudSea.

The procedural castle is the default. The optional ExternalModels/castle.fbx has a single mesh of about 450,000 triangles, without textures. It scales to 52 m wide, roughly 59×, on the existing base. The track was built through the procedural gate; check wall intersections after switching. Choose Castle > Imported FBX or Procedural, or use castle=fbx or castle=procedural. If the model is missing the builder uses the procedural castle. Import excludes the embedded camera, lights, animation and materials. ExternalCastleWidth and ExternalCastleYaw control alignment. M_CastleExternal uses the height gradient _TopTint/_TopStart/_TopEnd/_TopAmount in Pastel and cream Lit material otherwise. Verify the external model's source, licence and attribution before public distribution.

BuildGate creates an actual arch with inner surfaces, two open doors, a threshold, lanterns and warm light. The smaller luminous tower window is visible through it. CoasterGround uses CastleBaseTop for the two elliptical platforms and stairs. The supports land on individual steps, and clearance checks include the castle segment. This feature applies to the procedural castle.

Pastel vegetation includes CloudPineMesh snow pillows, branching pink and white CottonCandyTreeMesh crowns, scalloped three-tier OpalTreeMesh crowns and crystal drops below flowering trees. _ShadowLift softens shadows; _Glitter supplies mint, lavender and pink glints and fades with distance. Distant pines omit glitter. Saturation changed from 14 to 7, contrast from 20 to 16 and shadow strength from 0.7 to 0.6. Tall trees clear the first 32 m of Cam01. Pearls clear the castle silhouette and two patches of sparks sit in the forest.

The fountain combines pearl, silk, a scalloped basin and iridescent water. Twelve strands hang below the basin, with eight shorter strands on the column. A smaller crystal drop, necklace and gold star complete the top. All looks keep floating pearls clear of the statue. Generated materials are marked dirty before saving so their rim, glitter and iridescent settings persist.

### 3.9. Collectible diamonds

Early builds placed brilliant-cut pink-white gems, with one ice-blue stone in every group of four, about 1.4 m from track centre and 1 m above the rails. Five gems at 2 m intervals form each arc. Arcs recur every 17 m, alternating sides with both sides used every third group. The historical reward scheme used one point for a small diamond and ten for a rose bonus near the lift crest, loop tops, 6 m after launches, and the castle climb. That build reported 268 gems and 358 points. Stations have a 6 m exclusion zone. The builder also checks the ground, buildings and adjacent track.

WFT_Diamond.shader models refraction, dispersion and bright studio reflections, with a four-point sparkle and a pink halo. Placement uses its own random seed in WFT_Builder_Diamonds.cs. A CollectibleDiamond has a trigger and a spinning, bobbing Gem child that rises and disappears on collection. Call DiamondCollection.CollectAlongTrack(previousS, currentS) each frame, or fit DiamondCollector, a coach-sized collider and a kinematic Rigidbody. Read Collected, Score, Total, MaxScore or All; subscribe to OnCollected and call ResetAll() for a new ride. DiamondSparkleFX suppresses collected gems. Cam13_Coaster_Diamonds_POV faces a straight group with gems on both sides.

### 3.10. Villa interior

PalaceHouse_Interior sits inside the hollow exterior. The walls clear the interior by 2 cm and the corner towers form alcoves. The kitchen has a four-colour terrazzo floor, walnut cabinetry, glossy lavender doors, gold handles, plum backsplash, stove and sink. An L-shaped island, four coloured stools, three pendant globes, flowers and a cloud ceiling finish the room. A rose carpet connects the entrance to 22 straight stairs, each 0.2 m high and 0.24 m deep. Cream treads, warm graduated risers, lavender stringers, gold rails and a pearl landing surround the stairwell.

The upstairs bedroom has a low 4.4 × 3.6 m elephant bed, lavender star quilt, moon-and-stars headboard, striped balloon lights and two plum steps. The lounge includes a circular sofa, tea table, flowers and a lavender rug. Windows glow softly; one warm point light on each level reaches 8.5 m. Interior materials M_In_* use separate settings, including _Speckle and _Chip1 through _Chip4. SoftSatin responds to local point lights.

Cam14 shows the kitchen, Cam15 the two-floor cutaway, Cam16 the bedroom, Cam17 the entrance and Cam25 the track section through the hall. SupportKeepOut can shift a support up to 2 m to clear doors, portico steps and plaza arch columns. Update it when door dimensions change. Stair sizes are in WFT_Builder_Interior.cs.

### 3.11. Boss stations in the original demo

| Station | Difficulty / HP | Encounter and companion |
|---|---|---|
| Kitchen, coal | 1 / 60 | A 1.3 m soot ball with short legs, narrowed eyes, an ember crack and gold sparks. Its sleeping companion rests its paws on the lap bar. |
| Candle | 2 / 120 | A 2.4 m flame sits in melting cream and pink wax. Its small yellow teardrop form wears a wax collar. |
| Ghost | 3 / 200 | A 5.4 m translucent pink-purple figure with a luminous skeleton, pointed chin, layered plum hair and ribbons. Low spectral fire surrounds the feet and tapers into the hair, shoulders, ribbons and chest. WFT_GhostVeil and WFT_GhostFire provide the effects. Its seated form wears two cloud buns. |
| Giant | 4 / 320 | A 7.5 m coral crystal giant holds a glowing orb in purple hands. Eight flame ribbons curl behind its icy crown. Its small companion has fiery hair and purple gloves. |

BossPartMotion produces bobbing, breathing, rotation and noisy flame motion. Taunt starts inside 30 m. Defeat shrinks the large form, then reveals the companion. BossActor exposes Taunt, Hit, Defeat, ResetBoss, SeatCute and OnDefeated, along with difficulty, health and station bounds. BossDirector reads a train Transform and trainFrontOffset or accepts ReportTrainS every frame. Use NextStop, HitCurrent, DefeatCurrent, seats and autoDefeatAfter to coordinate stops.

CoasterPreviewRide supplies the fallback train. In Play use **Boss preview ride** or B to run a trip with five-second stops. It yields to the DigiPhant train. The companion's origin is its seat point, about 1 m tall and at most 0.58 m wide, with the lap bar 0.32 m ahead and 0.35 m above. The three-coach fallback reserves row one for the elephant and Seat_1 through Seat_4 for companions.

WFT_Builder_Bosses and the Coal, Candle, Ghost and Giant builder files generate individual prefabs. Cam18–21 show the stops. Add boss-sheet to render the boss, taunt and companion views. Tools/wft_playtest.sh writes results to WFT_PLAYTEST_LOG.txt and saves Play_*.png. It checks taunts, ordered stops, defeat, seat assignment, animated parts, diamond collection and arrival. The original four boss models totalled about 50,000 triangles and 160 moving parts. Glass and emissive parts skip shadow casting.

### 3.12. Castle birthday hall

The elephant thinks its friends forgot its birthday. The four fires represent a warm meal, a birthday blessing, friendship around the campfire and a wish carried skyward. They reunite in a four-colour birthday candle. The hall appears for the Pastel procedural castle.

BuildGrandTower opens a genuine 4.68 m wide doorway at world y 38.06. The gold frame follows the arch and the window moves up. Threshold slabs and two steps leave 2 m to the buffers. Castle_PartyHall has eight inward-facing walls, lavender panelling, blush plaster, cream pilasters, gold trim and four-colour terrazzo. A gold-ribbed dome has 28 stars and a skylight. The back window places coral below, candle gold left, icy cyan right and ghost violet above. A rose aisle echoes the villa carpet. The single-sided hall shell stays visible at all distances.

Castle_BirthdayCake stands 8.6 m tall including the flame. A pearl and gold stand carries three tiers with pink fluting, lilac garlands, roses, iced snowflakes, dripping cream and pearl borders. Roses, strawberries and a wax candle crown the top. WFT_CandleFlame shades the teardrop coral, gold, cyan and violet from bottom to top. A bright core and additive halo accompany four sparks. Shader time gives a gentle sway and four-percent breathing scale. UV2 stores offsets from the root to preserve animation in static batches. Four Glow sections are the fallback. Four light ribbons rise from the companions' cushion colours and wind up the candle.

Castle_PartyProps supplies a fireplace with dinner, the cake, rising wish orbs, a crystal campfire, musical notes and a gramophone. A gold circle crosses the friends' cushions. A rose elephant cushion, four macaron cushions, six gifts, bunting, balloons and two open doors complete the hall. WarmLight_PartyHall is the twelfth point light, with a 10 m range and intensity 3.4. _ShadowLift is 1 for props and 0.55 for high walls and dome. Glow values account for gamma conversion and Neutral tone mapping. Peak flame channels near 1.7 preserve colour. Cam22 shows the reveal, Cam23 the hall and Cam24 the final candle against the window. Play_Final_party.png looks over the passengers. WFT_Builder_PartyHall.cs generates the materials and three prefabs, about 53,000 triangles in this version.

### 3.13. DigiPhant riders, controls and integration

The historical integration kept the team's base files in Assets/DigiPhant, Assets/Elephant, DigiPhantStarter/Tracking and their Royal Rider scene. Builder code installs the extracted coach under Zone7_RollerCoaster/Train_DigiPhant. The elephant in circus costume sits in front with its arms on the bar, driven by DigiPhantCostumeRig and ElephantSeatedIdle. Row two holds the top-hat and crown giraffes; GiraffeSeatedIdle animates both and RoyalCapeMotion handles the cape. The third coach seats coal and candle in Seat_1 and Seat_2. The fourth seats ghost and giant in Seat_3 and Seat_4 in this historical configuration.

At scale 0.44 the four coaches measure 5.1 × 1.44 m on a 1.1 m gauge. WFT_SeatFrame compensates for nonuniform pivot scale; companion scale is 0.98. The giraffe envelope reaches 2.12 m and the elephant 1.96 m above the rail centre. A 2.3 m wide villa doorway with 2.85 m overhead clearance leaves around 0.43 m on each side. The builder sweeps ten bounds along the route every 0.5 m. It samples 45 giraffe poses, lateral reach from -0.56 to 0.89 m and fore-aft reach from -0.47 to 0.75 m. The sweep removed loop legs that intersected riders or rails, including a leg near s=493 m. A run reported 14 loop legs, minimum clearance 0.12 m at station four, 0.15 m at the door and at least 0.25 m at other supports.

The earlier panel offered Solo or 3 players, Keyboard test, Camera gestures, Start Christmas Rap, Manual drive, front/rear camera and Reset coaster position. Arrow keys selected directions; 1 selected fist and 2 selected the love sign. In that prototype a match advanced one tenth of a segment. At a stop the train waited for a taunt of at least one second. The next correct cue defeated the boss without advancing the prompt. Repeating it after seating restarted the train. Manual mode waited four seconds; F or Beat boss completed the current encounter. The train stopped at the hall and music continued.

DigiPhant_RailView duplicates the centreline and marks stops at bosses 2, 3 and 4 and the castle. Four sections of ten steps yield 40 cues. The first section measured about 399 m, followed by steps of roughly 14.6, 16.3 and 7.6 m. Nine stopping positions fell inside loops, two inverted. WFT_Builder_DigiPhant.cs places and wires the train after PlaceBosses, then calls FinishDigiPhantTrain after cameras. DigiPhantTrackBridge reports the front position, picks up gems, slows railMaxSpeed and calls StopMotion. It temporarily zeroes cruise and lift speed at stops on 5.5%, 7.1% and 19.1% grades. Tick executes at -50, and DigiPhantTrackBridgeLate calls PostTick at +50 so a matched station cue registers in the same frame. CoasterTrack incorporates SampledLength, ConstrainDistance and smoothed tangents.

Save permanent component changes in the generator. Set Active Input Handling to Both and restart Unity for legacy keyboard testing. For a teammate update, preserve metadata and merge additions to CoasterTrack.cs with its existing GUID. Keep generated scenery, scripts, editors, track data, settings and packages. Run digiphant-extract for the riders prefab, notes and three inspection images. Rebuild with Tools/wft_build.sh "look=pastel castle=procedural" and check Tools/wft_playtest.sh for RESULT: PASS.

The historical simulated rhythm test fed AcceptPacket, began with 1.5 seconds of wrong input, and checked 40 gestures, ordered boss stops, four seats, 258 diamonds, castle arrival and console errors. The second run used Manual drive. Captures include Play_Boss*, Play_Final_friends, Play_Final_party, ride-camera and inverted-loop views. Full idle and cape motion run in Play. The original interactive play-test required a focused Game view.

“Christmas Rap” by Kevin MacLeod (incompetech.com) is licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Keep the attribution with public presentations. The imported train and riders had 966 renderers, roughly 1.95 million triangles and 545 skinned meshes (189 elephant costume, 356 giraffe). The skinned subset accounted for about 1.79 million triangles. The wider scene had about 2.9 million LOD0 triangles. Profile on the target machine; small buttons and stitches are candidates for disabling shadow casting.

The African elephant low poly pack supplies the rig and clips. Its README shipped without a separate licence file; check the Asset Store terms before redistributing source assets. The submission restores shared assets from the pinned starter. Recheck the model cards for the Google MediaPipe models before release. The team supplied the giraffe FBX, felt elephant and coaches.

### 3.14. Snow Ridge

The alternate WinterFairyTale_SnowRidge scene uses Generated_SnowRidge and Previews/SnowRidge. Select Scene > Snow Ridge or Classic, or scene=snowridge / scene=classic in a request. The Blender exporter in BlenderModels/SnowRidge reads the Phanny Natural Snow Ridge scene and emits ExternalModels/SnowRidge. Use Blender background mode with --factory-startup, --disable-autoexec and the exporter script.

firs.wftm contains eight spruce varieties with three LODs. Each original tree used about 4,000 clusters of 24 faces. Oriented octahedra and ellipsoid normals retain their shape at approximately 33,000 triangles in the first LOD. Voxel reconstruction produces 4,000 and 1,000 triangle lower levels. firlod.py processes the trees; 405 instances use GPU instancing. hoarfrost.wftm contains five two-LOD frost trees, grass.wftm contains 28 patches without shadows, ridge.wftm stores baked vertex colours, terrain_color.png projects across -270 to 270 m, and lake_color.png colours the lake. snowridge.json stores placement, cameras, lights, sRGB colours and track guides.

WFT_Builder_SnowRidge.cs replaces the generated trees and skips crowns within 0.6 m of the train. _BaseMap and _MapRect project the terrain textures; _VColAmount colours the ridge. The Snow Ridge JSON retains the original departure and castle alignment. A 25 m hill and a tunnel replace loop one; a camelback replaces loop two. Gaussian smoothing removes bends below 2 m radius, deviating at most 0.65 m from the Blender route. Powered climbing brings the crest speed to about 6 m/s and a trim brake targets 9 m/s before the tunnel. The track uses champagne rails, a violet spine, mulberry sleepers at 1 m intervals and rosewood paired trestles with X braces. Tunnel supports use the local floor. Low peach sun, lavender ambient and valley fog echo Blender. Eight tunnel lanterns use emissive materials within the twelve-light budget.

Cam27 shows the sunset valley, Cam28 the mine-tunnel entrance and Cam29 the onboard view. After editing Blender, export the assets, run Tools/snowridge_track.py, analyze TrackData/CoasterTrack_SnowRidge.json, then rebuild with look=pastel castle=procedural scene=snowridge.

### 3.15. Five-stage story layout

LevelsOn generates these stages for Snow Ridge with Pastel. The environment exposes track sections, lighting states, FX channels, walking paths and marks. The game handles water hits, maze gestures, grabbing, jigsaw, redemption, scoring and music. Each build writes STAGE_HOOKS.md and JSON. Look up marks with StageMark.Get(name) and paths with GameObject.Find(name).GetComponent<StagePath>(). The progression here is coal, the campfire giant, the ghost and the candle.

| Stage | Environment and integration |
|---|---|
| Kitchen fire | Four burners, smoke and coal embers have independent StageFX. KitchenFight.SetProgress fades them and Victory extinguishes them. Cam30 frames the coal, stove, two spray arcs and three cue positions. L1_FrontDoor_Open leads to the waiting train seen from Cam31. Use L1_KitchenFight, L1_Mark_*, L1_Icon_* and L1_Path_SprayCoal/SprayStove/VictoryWalk. The first ride section uses a short straight lift. |
| Forest closure | Station_ForestDrop has a TRACK CLOSED sign directing players to walk to the next station. The original 7 × 7 grid used 8 m cells, entrance west of (0,1), exit north of (6,6), first campfire at (1,1), four hiding places and a rendezvous. ForestMaze.Neighbor supplies connections. SkipWalk transfers the train across the hidden section; autoSkipWalk can be disabled for gameplay integration. Walking consumes no train cues. Use L2_ForestMaze, L2_Mark_Hide_1..4, Meet, Pickup and the WalkIn/LeadOut paths. |
| Mist forest revision | The blocked track behind Station_MistDrop has real rails and supports and skirts the south and east edges. Station_ForestPickup faces north at x=119.5; its west platform and steps face the forest exit. Isabel's forest uses 9 × 10 cells of 2.9 m, 14.5–20 m spruces, saplings, logs, boxes and rocks. WFT_Builder_Levels_MistMaze and DigiPhant/ForestCanopy build it. L2_MazeLayout enables playInWorld and BossBattle.WorldView uses the main camera. MistZoneFog varies with camera position. Cut4_Forest handles boarding by seat events. Marks include MistEntrance, MistExit and Pickup; paths include WalkIn, ThroughMist and ToPickup. |
| Ghost mine | The December 7 revision hollows out L3_CaveMountain between the south CRYSTAL MINE entrance and north cliff exit. Two left spirals each descend 7.5 m with at least 1.2 m rock between levels. The ghost asks for three amethysts. L3_OreHall_Showcase runs station three at 0.55 scale on the sloped mine face. After the handoff a chain lift takes the train back out. TerrainUnderMine and LevelsCutUnderMine remove buried terrain and grass. CoasterGround returns the tunnel floor. Log checks cover sky rays, 2 m exterior rock, 1 m minimum between bores, the ore face, passenger sightlines and train clearance. |
| Castle jigsaw | PartyHallMood.SetMood(0) darkens the hall via PropertyBlock. In this earlier staging the candle began at -40 degrees on the cake, slid along L4_Path_CandleSlide at -54 degrees, and landed at L4_Mark_CandleLanding. L4_Mark_PuzzlePanel sat 2.2 m in front of the rider. Puzzle_CakePhoto.png came from the same cake render. SetMood(1, 3) reveals the hall in three seconds. |
| Celebration | L5_GiftVendingMachine supplies a glass cabinet, UI mark, outlet, pickup and giving positions. L5_Path_CakeLoop uses clearance to set its radius. The result panel exposes diamonds, time and total score. Reserved space replaces the earlier cushions and display gifts. |

WFT_Builder_Levels.cs holds switches, materials, mine geometry, FreeRadius, PathClearance and CheckMark. KitchenForest handles stages one and two; MineCastle handles stages three to five, FinishLevels, cake photography, hooks and LevelsPreviewState. Runtime scripts include StageFX, KitchenFight, PartyHallMood, ClawRig, ForestMaze, StageMark and StagePath. The lavender and cream _StagePreview capsules are editor-only framing aids. The four boss objects are actual characters.

The stage layout replaces four older bridge, courtyard and statue point lights with three in the mine and one at the forest stop. Cam30–41 show kitchen combat, door and train, closure sign, maze entrance and overview, mine entrance, ore hall, ghost alcove, dark hall, reveal, gift machine and cake lap. Check character space, walking paths, claw sweep and mine sightlines. Routes can cross curbs, stairs and grass below 0.45 m. The candle of radius 0.29 m requires 0.30 m clearance on the slide. Ride tests check hidden-section transfers and ten cues per driven section (30 in this version). To revise the layout, edit WFT_Builder_Levels*.cs or Tools/snowridge_track.py, regenerate and analyze the JSON, rebuild Snow Ridge and run the playtest.

## 4. Hierarchy and editing

Zone1 through Zone7 hold the areas. Zone7_RollerCoaster owns track chunks, supports, stations, Train_DigiPhant or Train_Placeholder, DigiPhant_RailView, Coaster_Bosses, Coaster_Diamonds, CoasterTrack and BossDirector. _Lighting holds the sun, twelve point lights and volume. _Atmosphere_FX holds snow, lake sparks, mist and sky stars. _ReservedSpaces marks the four stations. _PreviewCameras includes the main Cam01 follow view, Cam10–13 for track and diamonds, Cam14–17 for the house, Cam18–21 for bosses, Cam22–24 for the party, Cam25 for the house section and Cam26 for the starting riders.

## 5. Regeneration

Build Environment Scene regenerated Generated/ and the scene in about ten seconds on the development machine. Save a separate copy before hand-editing a generated scene. Capture Previews retakes the images. WFT_Builder_Scene.cs contains HouseC, StatueC, CastleC and LakeC. BuildMaterials sets colours; BuildPalaceHouse and BuildGardenStatue construct landmarks. Without the track JSON the builder falls back to the earlier reserved loop corridor.

## 6. Performance settings

Vegetation uses LODGroup. Distant pieces, small objects and terrain skip shadow casting. URP used 290 m shadows, two cascades, a 2048 map and medium soft shadows. SSAO used After Opaque, Depth and half resolution. One directional light and twelve unshadowed point lights, each at most 10 m, met the light budget. Unused opaque/depth textures, light layers and additional-light shadows were disabled. A camera-follow snow emitter cut the particle count from about 9,000 to 2,000. About 100,000 rail triangles were split into eight 100 m chunks. Supports were combined by chunk; the v1.15 build had 105 posts and 14 loop legs.

## 7. Historical status

The environment demo delivered six areas, the one-way coaster, four animated stations, two loops, launches, villa interior, pond statue, trackside diamonds, companion forms, birthday hall, four-colour candle, 26 preview cameras and the DigiPhant rhythm integration. At that milestone the encounter used a correct gesture or four-second wait. Water attacks and health belonged to the later game. The lake used static shading, terrain used one snow material, only terrain had collision, and the environment supplied no sound effects. At the time, hardware webcam play, a focused Play-mode run, keyboard after restart, cape movement in the ride, low-end Windows frame rate, standalone behaviour and non-16:9 framing still needed testing. Consult the root setup guide for checks on the submitted showcase.
