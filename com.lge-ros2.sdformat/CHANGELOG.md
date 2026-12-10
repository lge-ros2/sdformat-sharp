# Changelog

## [16.1.0] — 2026-12-10

Synced with upstream [`sdformat16_16.1.0`](https://github.com/gazebosim/sdformat/releases/tag/sdformat16_16.1.0).
SDF spec is unchanged (**1.12**); upstream made no changes under `sdf/`.

### Changed
- `Contact.CategoryBitmask` is now `ushort?` and is `null` when `<category_bitmask>` is absent (was `0xFFFF`). Matches upstream `std::optional<uint16_t>` (gazebosim/sdformat#1630).
- `Root.ToElement()` always declares the spec version of the DOM (`SdfDocument.DefaultVersion`, 1.12), as upstream does.
- Sensor type `gpu_ray` maps to `SensorType.GpuLidar` (was `Lidar`), as upstream does. `TypeStr` is `gpu_lidar`.
- **Number text is the same on Mono (Unity) and .NET.** Mono prints 15 significant digits by default and its `"R"`
  is not the shortest form, so Unity wrote e.g. `1.57079265357554` where .NET wrote `1.5707926535755432`. All
  values now go through `SDFormat.Math.NumberFormat.Format` (shortest of G15/G16/G17 that round-trips; float from
  G6..G9) and `NumberFormat.TryParse` (overflow → ±inf, `-0` keeps its sign, `inf`/`nan`). `-0` is written as `0`,
  `1e-6` as `1E-06`, bool as `true`/`false`.
- **Pose output is stable.** `Pose3d` keeps the rpy it was parsed or built from and prints it unchanged; operations
  that produce a new rotation (`*`, `Inverse()`, `Rotation` setter, quaternion constructor) print `ToEuler()`.
  Serializing a loaded file twice now gives identical text (73 of 672 CLOiSim files differed before).
  `Pose3d.Parse` requires exactly 6 finite values (more were silently ignored); a `<pose>` with another count is a
  `ParameterError` (upstream rejects it too) instead of a silent zero pose.
- `Quaterniond.ToEuler()` follows gz-math, including the gimbal-lock branch. At pitch exactly ±π/2 it returned
  angles of a different rotation, so serializing such a pose changed it (CLOiSim `CLOiD_hmc_v1` `left_arm_link_1`).
- **Parser** (`SdfParser`) reads with `XmlTextReader` instead of `System.Xml.Linq`. Every error carries the file path
  (`<data-string>` for strings) and line, also when loaded through `Root.Load` (`FilePath` was empty), and elements
  get an upstream-style `XmlPath`. Error codes and messages follow upstream: malformed XML is `FileRead`/`StringRead`
  (was `XmlError`/`ParsingError`), a missing `version` is `AttributeMissing`, a non-SDF root is `ParsingError`.
  `SdfError.ToString()` uses upstream's `Error Code N: [path:file:Lline]: Msg: ...` form. Undeclared namespace
  prefixes, a BOM, UTF-16 and declared encodings are accepted; `ParseFile` and `Root.Load` accept a model directory
  (via `model.config`).
- An SDF version that cannot be converted to 1.12 loads nothing (it used to load the DOM anyway), as upstream.
- `Root` keeps one standalone model/light/actor and reports `ElementIncorrectType` for more; duplicate world names
  are `DuplicateName`.
- **Include** resolution follows upstream `findFile`/`getModelFilePath`: URI path map (by URI prefix, insertion
  order), current directory, plain path, `SDF_PATH`, then `FindFileCallback`. A model directory is resolved through
  `model.config` (highest supported `<sdf>` version, `manifest.xml` fallback); `model.sdf` no longer wins over it.
  The included top-level entity is model > actor > light. `merge="true"` adds the `_merged__<name>__model__` proxy
  frame and retargets `__model__` references, as upstream. Sibling name collisions report `DuplicateName`; include
  cycles report `ElementInvalid`. An identity `<pose>` override now replaces the model's pose (`Include.HasPose`).
  `ParserConfig.AddUriPath` splits on the path separator and keeps only existing directories.
- **Converter** matches upstream `Converter.cc` in move/add/map/rename/unflatten details. Failing upstream
  `SDF_ASSERT`s become `ConversionError`s; an unsupported version leaves the tree untouched. Unflatten treats a name
  as inside a model only when it starts with `<model>::` (upstream's bare prefix check nests `wheel_left` into
  `wheel`).
- `Physics.IsDefault` defaults to `false` (spec and upstream); `World.PhysicsDefault` falls back to the first
  profile. `ParserConfig.CalculateInertialConfiguration` defaults to `SaveCalculation`;
  `DeprecatedElementsPolicy` follows `WarningsPolicy` unless set. `PrintConfig.SetRotationSnapToDegrees` validates
  like upstream.
- Builder APIs reject duplicates as upstream (`Actor.AddLink/AddJoint` returned true); `Model.*ByName` resolve
  nested `a::b` names.
- `Root.Clone()` copies through `ToElement()`, so roots built in code and edits after loading are cloned.

### Added
- **SDF 1.3 input** (`sdf/1.4/1_3.convert`).
- **Spec check while parsing**, as libsdformat's `readXml`: elements and attributes that the SDF 1.12 spec does not
  define, and deprecated ones, are reported through `ParserConfig.UnrecognizedElementsPolicy` / `WarningsPolicy` /
  `DeprecatedElementsPolicy` (`Err` → error, `Warn` → `SdfParser.Warnings` / `Root.Warnings`, `Log` → dropped).
  Namespaced names (`gz:x`) and `<plugin>` contents are not checked; unknown content stays in the tree. The default
  (`Warn`) adds no errors. The spec table `Runtime/SdfSpec.cs` is generated from upstream `sdf/1.12` by
  `tools/SpecGen/specgen.py`. New `SdfParser(ParserConfig)`; `Root.Load`/`LoadSdfString` pass their config on.
- **`PrintConfig` takes effect**: `Element.ToString(prefix, PrintConfig)` and `SdfDocument.ToXmlString(PrintConfig)`
  write poses in degrees (`degrees='true'`), snap rotations to degree multiples within a tolerance, and limit numbers
  to `OutPrecision` significant digits (`%g`-style, identical on Mono and .NET). The default output is unchanged.
  `PreserveIncludes` writes `Element.IncludeElement` when set.
- `<pose degrees="true">` and `rotation_format="quat_xyzw"` (SDF 1.9+) are honored; the pose is normalized to radians
  rpy on load, so every reader sees the right value, and written without those attributes.
- `SemanticPose` resolves poses through a pose-relative-to graph (`PoseRelativeToGraph`, `Model/World.BuildPoseRelativeToGraph`)
  for links, joints, frames, nested models and placement frames, with upstream's errors for missing frames and cycles.
- `Material.ScriptUris` (every `<script><uri>`; `ScriptUri` is the first), `GuiCamera.RawPose`/`PoseRelativeTo`,
  `World.ActorByName/LightByName/FrameByName/JointByName` and matching `Add*`/`Clear*`, `Link.LightByName`,
  `Pose3d.Euler`/`TryParse`, `Clone()` on `ParserConfig`/`OutputConfig`/`PrintConfig`.
- **Complete serialization.** `ToElement()` now writes every field `Load()` reads, following the element names and write conditions of upstream libsdformat 16.1.0 `ToElement()`, for:
  - Link (inertial incl. fluid added mass and auto-inertia, velocity decay, battery, audio source/sink, particle emitters, projectors), Collision, Visual, Surface (contact, bitmasks, ODE/Bullet friction and contact, torsional, bounce, soft contact), Material (colors, script, shader, PBR metal/specular).
  - Model (static, self_collide, allow_auto_disable, enable_wind, canonical_link, placement_frame, grippers), Joint (screw/gearbox parameters, physics, sensors), JointAxis (limit, dynamics, mimic), Light (all types), Frame, every geometry (mesh with submesh/convex decomposition, heightmap with textures/blends, polyline, image, empty).
  - Sensor (pose, always_on, update_rate, visualize, topic, frame_id, enable_metrics, plugins) and every sensor block: camera (image, clip, depth, noise, distortion, lens with intrinsics/projection, save, visibility mask, segmentation/box type, trigger), lidar, IMU, force/torque, altimeter, air pressure/speed, magnetometer, navsat (gazebosim/sdformat#1585), contact, sonar, logical camera, wireless transceivers; Noise with all parameters.
  - World (gravity, magnetic field, wind, audio, spherical coordinates, atmosphere, scene with sky/fog, gui with camera, physics profiles and engines, roads, populations, states), Actor (skin, animations, script, trajectories, waypoints), State, Gripper, Plugin.
  - Sensors and other types that upstream does not convert yet (contact, sonar, logical camera, wireless) are still written, so the round trip stays lossless.
- `Element` helpers for serializers: `AddValueElement(...)`, `SetAttributeValue(...)`, `Element.FormatDouble(...)` (culture-invariant; bool as `true`/`false`; `inf`/`-inf`). `Param.UIntValue`.
- New DOM members that `Load()` now fills: `CameraSensor.Has*` flags (depth camera, segmentation/box type, lens intrinsics/projection/custom function), `Sky.CubemapUri`, `Gui.Camera`, `Gripper.GraspCheckDetachSteps`, `Population.HasBoxRegion`/`HasCylinderRegion`.
- Tests (2360 in total):
  - `RoundTripTests` runs every sample SDF under `examples/data` through Load → `ToElement()` → `ToString()` → Load and compares the DOMs field by field (per-area hooks in `RoundTripTests.<Area>.cs`); `SerializationIdempotenceTests` requires byte-identical text on a second serialization. `examples/data/roundtrip/*.sdf` set non-default values for every serialized field.
  - Converter: every rule of upstream's `.convert` files (1.3 → 1.8) step by step, the ported `Converter_TEST.cc`, unflatten error paths, chains, and old-version documents compared with the same content written in 1.12 (`examples/data/converter/`). `Converter.cs` 100% line coverage.
  - Pose and math: Euler ↔ quaternion incl. gimbal lock, authored-rpy preservation, `degrees`/`rotation_format`, `NumberFormat`, cultures (de-DE, tr-TR, ...), Vector/Quaternion/Color/Angle/... members.
  - Include resolution, parser error paths, `Root`/`SdfDocument`, builder APIs, `SemanticPose`, configs.
  - `CloisimSampleTests` on CLOiSim-style samples (`examples/data/cloisim/`); `RealDataTests` loads a whole resource tree when `SDFORMAT_REALDATA_DIRS` is set.

### Fixed
- `Element.ToString()` did not escape `&`, `<`, `>`, `'` and `"` in values and attributes.
- `Vector2d`/`Vector3d`/`Quaterniond`/`Pose3d`/`Color`/... formatted and parsed with the current culture, so a comma-decimal locale wrote `1,5` and failed to read `1.5`. They are culture-invariant now.
- Unsigned values above `int.MaxValue` (e.g. the default `visibility_flags` / `visibility_mask` 4294967295, `collide_without_contact_bitmask`) were read as 0.
- Camera and lidar `<noise>` written in the spec form (`<type>` child element) lost its type (since 16.0.1-hotfix.2), which turned noise off.
- `type='gps'` sensors did not load their `<gps>` block, so `NavSat` (position/velocity noise) was missing; it is now read from `<navsat>` or `<gps>` as upstream and written as `<navsat>`. `TypeStr` stays `gps`.
- `<pose relative_to='frame'/>` without text lost its `relative_to` (models, links, joints, frames, visuals, collisions, lights, sensors, includes, ...).
- `<gui><camera><pose>` was dropped.
- `Vector2d`/`Vector3d`/`Color.Parse` split only on space and tab (a value across lines became zero) and accepted thousands separators (`1,000` → 1000).
- `Quaterniond.RotateVector` scaled by |q|² for a non-unit quaternion, which also broke `Pose3d.Inverse()` and `*` for such rotations.
- `World.Load` did not pass its `ParserConfig` to its models, so includes inside a `<model>` of a world were never resolved.
- Material read only `normal_map_objectspace`/`normal_map_tangentspace`; it now also reads the spec names `normal_map_object_space`/`normal_map_tangent_space`.
- `Trajectory` read `tension` only as a child element; the spec makes it an attribute (both are read now).
- State `sim_time`/`wall_time`/`real_time` in the spec's "sec nsec" form were read as 0.
- The `Plugin(filename, name, xmlContent)` constructor ignored `xmlContent`.

Found by the round-trip test:
- `Light.ToElement()` and `Joint.ToElement()` did not write `<pose>`.
- `Model`, `Link`, `Visual` and `Collision` dropped `<pose relative_to=...>` when the pose itself was zero.
- `Geometry.ToElement()` wrote `<polyline>` and `<image>` geometry as empty `<geometry/>`.
- `World` and `Model` dropped `<include>` elements whose URI could not be resolved. A resolved include is still written through the contents it added (new `Include.IsResolved`).

### Build
- `src/SDFormat` compiles `Runtime/` directly instead of through per-file symlinks. A stale non-symlink copy of `Include.cs` meant the tests had been running against old `<include merge>` handling (child element instead of attribute).
- `src/SDFormat` also targets `netstandard2.1` with C# 9 and no implicit usings, the level Unity compiles the package with; warnings are errors.
- `tools/RuntimeParity/run.sh` runs the `netstandard2.1` build on Mono and on .NET 8 and requires byte-identical output (checked locally with Mono 6.12 and Unity 6000.6's Mono 6.13).
- GitHub Actions (`build.yml`): build + tests + examples, Mono vs .NET runtime parity, Unity package validation (`.meta`, GUIDs, asmdef, version consistency), and a release on a version tag (`16.1.0`, no `v` prefix) that publishes the CHANGELOG notes and the `npm pack` tarball and pushes `upm/<version>`.

### Package
- Author is now `LG Electronics`, matching the other LG Electronics Unity packages; `documentationUrl` points to this repository.

### Docs
- README: version / SDF spec badges and a versioning table; UPM install by `upm/<version>` tag.

## [16.0.1] — 2026-04-09

### Added

#### Core
- Initial Unity package release — pure C#, no native dependencies.
- Full SDF 1.12 DOM: Root, World, Model, Link, Joint, Visual, Collision, Sensor, Light, Frame, Actor, Plugin.
- `SdfParser` — XML to Element tree via `System.Xml.Linq` with line/file/path tracking.
- `SdfDocument` — high-level document wrapper with SDF version preservation.
- Round-trip support: Load → Modify → `ToElement()` → XML serialization.
- Programmatic model building — construct Root/Model/Link/Joint/Sensor hierarchies entirely in code.
- Structured error reporting via `SdfError` with error code, message, file path, and line number.
- `ParserConfig` — URI path mapping, enforcement policies, auto-inertia configuration.

#### Geometry (10 shapes)
- Box, Sphere, Cylinder, Capsule, Cone, Ellipsoid, Plane, Mesh, Heightmap, Polyline.

#### Sensors (26 types)
- Camera family: Camera, DepthCamera, RgbdCamera, ThermalCamera, SegmentationCamera, BoundingBoxCamera, WideAngleCamera, Multicamera, LogicalCamera.
- Motion: IMU (6-DOF with noise), Lidar, GpuLidar.
- Navigation: GPS/NavSat, Altimeter, Magnetometer, AirPressure, AirSpeed.
- Interaction: ForceTorque, Contact, Sonar.
- Wireless: WirelessReceiver, WirelessTransmitter, RFID, RfidTag.
- Per-axis Gaussian/quantized noise and bias models.
- Camera distortion (K1–K3, P1–P2), lens intrinsics, and triggered-camera support.

#### Joints (9 types)
- Revolute, Revolute2, Prismatic, Fixed, Ball, Continuous, Screw, Universal, Gearbox.
- Dual-axis support with limits, damping, friction, spring stiffness/dissipation.
- Mimic constraints (multiplier, offset, reference joint).

#### Materials & Rendering
- Blinn-Phong: ambient, diffuse, specular, emissive colors, shininess, double-sided, lighting toggle.
- PBR metallic and specular workflows (albedo, normal, roughness, metalness, emission, AO, lightmap).
- Render-order control and material script/URI references.

#### Physics & Surface
- `Surface` — ODE, Bullet, and Torsional friction models; contact bitmasks; Poisson's ratio; elastic modulus.
- Per-link gravity, wind, velocity decay; per-model self-collision and auto-disable.
- Joint stop stiffness/dissipation, spring-loaded joints, effort/velocity limits.

#### World Environment
- `Atmosphere`, `Scene`, `Sky`, `Fog`, `Gui`, `SphericalCoordinates`, `Physics` engine config.

#### Math Utilities
- `Vector2d`, `Vector3d`, `Quaterniond`, `Pose3d`, `Color`, `Angle`, `Temperature` — all double-precision with parsing helpers.

#### Unity Integration
- `SdfUnityBridge` — coordinate conversion (SDF right-hand Z-up ↔ Unity left-hand Y-up), `ToUnity()`/`ToSdf()` extensions, `ApplyPose()`.
- `SdfSpawner` — spawn entire SDF hierarchy as GameObjects with MeshRenderers, BoxCollider/SphereCollider/CapsuleCollider, Rigidbodies, Lights.
- `SdfImporter` — ScriptedImporter for `.sdf` files; produces `SdfAsset` with quick metadata extraction.
- Two importable samples: Parse World, Build Model.

#### Access Patterns
- Index-based (`LinkByIndex`), name-based (`ModelByName`), existence checks (`LinkNameExists`), and bulk clear operations on all collections.
