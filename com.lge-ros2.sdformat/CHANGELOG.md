# Changelog

## [16.1.0] — 2026-12-10

Synced with upstream [`sdformat16_16.1.0`](https://github.com/gazebosim/sdformat/releases/tag/sdformat16_16.1.0).
SDF spec is unchanged (**1.12**); upstream made no changes under `sdf/`.

### Changed
- `Contact.CategoryBitmask` is now `ushort?` and is `null` when `<category_bitmask>` is absent (was `0xFFFF`). Matches upstream `std::optional<uint16_t>` (gazebosim/sdformat#1630).
- `Root.ToElement()` always declares the spec version of the DOM (`SdfDocument.DefaultVersion`, 1.12), as upstream does.
- Sensor type `gpu_ray` maps to `SensorType.GpuLidar` (was `Lidar`), as upstream does. `TypeStr` is `gpu_lidar`.

### Added
- **Complete serialization.** `ToElement()` now writes every field `Load()` reads, following the element names and write conditions of upstream libsdformat 16.1.0 `ToElement()`, for:
  - Link (inertial incl. fluid added mass and auto-inertia, velocity decay, battery, audio source/sink, particle emitters, projectors), Collision, Visual, Surface (contact, bitmasks, ODE/Bullet friction and contact, torsional, bounce, soft contact), Material (colors, script, shader, PBR metal/specular).
  - Model (static, self_collide, allow_auto_disable, enable_wind, canonical_link, placement_frame, grippers), Joint (screw/gearbox parameters, physics, sensors), JointAxis (limit, dynamics, mimic), Light (all types), Frame, every geometry (mesh with submesh/convex decomposition, heightmap with textures/blends, polyline, image, empty).
  - Sensor (pose, always_on, update_rate, visualize, topic, frame_id, enable_metrics, plugins) and every sensor block: camera (image, clip, depth, noise, distortion, lens with intrinsics/projection, save, visibility mask, segmentation/box type, trigger), lidar, IMU, force/torque, altimeter, air pressure/speed, magnetometer, navsat (gazebosim/sdformat#1585), contact, sonar, logical camera, wireless transceivers; Noise with all parameters.
  - World (gravity, magnetic field, wind, audio, spherical coordinates, atmosphere, scene with sky/fog, gui with camera, physics profiles and engines, roads, populations, states), Actor (skin, animations, script, trajectories, waypoints), State, Gripper, Plugin.
  - Sensors and other types that upstream does not convert yet (contact, sonar, logical camera, wireless) are still written, so the round trip stays lossless.
- `Element` helpers for serializers: `AddValueElement(...)`, `SetAttributeValue(...)`, `Element.FormatDouble(...)` (culture-invariant; bool as `true`/`false`; `inf`/`-inf`). `Param.UIntValue`.
- New DOM members that `Load()` now fills: `CameraSensor.Has*` flags (depth camera, segmentation/box type, lens intrinsics/projection/custom function), `Sky.CubemapUri`, `Gui.Camera`, `Gripper.GraspCheckDetachSteps`, `Population.HasBoxRegion`/`HasCylinderRegion`.
- Tests: `RoundTripTests` runs every sample SDF under `examples/data` through Load → `ToElement()` → `ToString()` → Load and compares the DOMs field by field (per-area hooks in `RoundTripTests.<Area>.cs`); `examples/data/roundtrip/{link,model,sensors,world}.sdf` set non-default values for every serialized field. Focused tests in `{Link,Model,Sensor,World}SerializationTests` and `Sdformat16_1Tests`. 141 tests in total.

### Fixed
- `Element.ToString()` did not escape `&`, `<`, `>`, `'` and `"` in values and attributes.
- `Vector2d`/`Vector3d`/`Quaterniond`/`Pose3d`/`Color`/... formatted and parsed with the current culture, so a comma-decimal locale wrote `1,5` and failed to read `1.5`. They are culture-invariant now.
- Unsigned values above `int.MaxValue` (e.g. the default `visibility_flags` / `visibility_mask` 4294967295, `collide_without_contact_bitmask`) were read as 0.
- Camera and lidar `<noise>` written in the spec form (`<type>` child element) lost its type.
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
- GitHub Actions (`build.yml`): build + tests + examples, Unity package validation (`.meta`, GUIDs, asmdef, version consistency), and a release on a version tag (`16.1.0`, no `v` prefix) that publishes the CHANGELOG notes and the `npm pack` tarball and pushes `upm/<version>`.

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
