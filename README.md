# SDFormat-Sharp

[![build](https://github.com/lge-ros2/sdformat-sharp/actions/workflows/build.yml/badge.svg)](https://github.com/lge-ros2/sdformat-sharp/actions/workflows/build.yml)
[![Version](https://img.shields.io/badge/version-16.1.0-blue)](com.lge-ros2.sdformat/CHANGELOG.md)
[![SDF Spec](https://img.shields.io/badge/SDF_spec-1.12-orange)](http://sdformat.org/spec?ver=1.12)
[![SDF Input](https://img.shields.io/badge/SDF_input-1.3_~_1.12-yellow)](com.lge-ros2.sdformat/Runtime/Converter.cs)
[![libsdformat](https://img.shields.io/badge/libsdformat-16.1.0-informational)](https://github.com/gazebosim/sdformat/releases/tag/sdformat16_16.1.0)
[![Gazebo](https://img.shields.io/badge/Gazebo-Jetty_(LTS)-informational)](https://gazebosim.org/docs/jetty/)
[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4)](https://dotnet.microsoft.com/)
[![Unity](https://img.shields.io/badge/Unity-2022.3%2B-black?logo=unity)](com.lge-ros2.sdformat/README.md)
[![Dependencies](https://img.shields.io/badge/dependencies-none-brightgreen)](#features)
[![License](https://img.shields.io/badge/license-Apache--2.0-green)](LICENSE)

A pure C# port of [libsdformat](https://github.com/gazebosim/sdformat) — the
**SDF (Simulation Description Format)** parser and DOM library used by
[Gazebo](https://gazebosim.org) for robot simulation.

## Versioning

The package version follows the upstream **libsdformat** release it is ported
from, not the SDF specification version.

| sdformat-sharp | Ported from | Target SDF spec | Accepted input | Gazebo |
|---|---|---|---|---|
| 16.1.0 | [`sdformat16_16.1.0`](https://github.com/gazebosim/sdformat/releases/tag/sdformat16_16.1.0) | 1.12 | 1.3 – 1.12 (auto-converted) | Jetty |
| 16.0.1 | [`sdformat16_16.0.1`](https://github.com/gazebosim/sdformat/releases/tag/sdformat16_16.0.1) | 1.12 | 1.4 – 1.12 (from hotfix.2) | Jetty |

Older files are upgraded to the target spec by `Converter` one version-step at
a time; `SdfDocument.DefaultVersion` is the spec version written on output.

## Features

- **Full SDF DOM** — `Root`, `World`, `Model`, `Link`, `Joint`, `Visual`,
  `Collision`, `Sensor`, `Light`, `Frame`, `Actor`, and more.
- **Geometry types** — `Box`, `Sphere`, `Cylinder`, `Capsule`, `Cone`,
  `Ellipsoid`, `Plane`, `Mesh`, `Heightmap`, `Polyline`.
- **Sensor types** — Camera, IMU, Lidar, ForceTorque, GPS/NavSat, Altimeter,
  Air Pressure, Air Speed, Magnetometer, and more.
- **XML parsing** — Built-in parser using `System.Xml.Linq`; no native dependencies.
- **Math types** — Self-contained `Vector3d`, `Quaterniond`, `Pose3d`, `Color`,
  `Angle`, `Inertial`, etc.
- **Round-trip** — Load from file/string → DOM → `ToElement()` → XML string, lossless for every field the
  DOM reads; checked on every sample SDF by `RoundTripTests`.
- **.NET 8.0** — Modern C# with nullable reference types.

## Quick Start

```csharp
using SDFormat;

// Load an SDF file
var root = new Root();
var errors = root.Load("my_robot.sdf");

foreach (var error in errors)
    Console.WriteLine(error);

// Access the DOM
for (int i = 0; i < root.WorldCount; i++)
{
    var world = root.WorldByIndex(i)!;
    Console.WriteLine($"World: {world.Name}");

    for (int j = 0; j < world.ModelCount; j++)
    {
        var model = world.ModelByIndex(j)!;
        Console.WriteLine($"  Model: {model.Name}, Links: {model.LinkCount}");
    }
}

// Or load a standalone model
var root2 = new Root();
root2.LoadSdfString(@"
<sdf version='1.12'>
  <model name='box_robot'>
    <link name='body'>
      <visual name='visual'>
        <geometry><box><size>1 1 1</size></box></geometry>
      </visual>
      <collision name='collision'>
        <geometry><box><size>1 1 1</size></box></geometry>
      </collision>
    </link>
  </model>
</sdf>");

var model = root2.StandaloneModel!;
Console.WriteLine($"Model: {model.Name}");
Console.WriteLine($"  Link: {model.Links[0].Name}");
Console.WriteLine($"  Box size: {model.Links[0].Visuals[0].Geom.BoxShape!.Size}");
```

## Project Structure

```
com.lge-ros2.sdformat/Runtime/
├── Enums/           # ErrorCode, JointType, GeometryType, SensorType, LightType, ...
├── Math/            # Vector2d, Vector3d, Quaterniond, Pose3d, Color, Angle, Inertial, ...
├── Geometry/        # Box, Sphere, Cylinder, Capsule, Cone, Ellipsoid, Plane, Mesh, ...
├── Sensors/         # Sensor, CameraSensor, ImuSensor, LidarSensor, ...
├── Element.cs       # Core SDF element tree node
├── Param.cs         # SDF parameter (attribute/value)
├── Root.cs          # Root entry point (top-level SDF container)
├── World.cs         # World container
├── Model.cs         # Model (robot/object)
├── Link.cs          # Link (rigid body)
├── Joint.cs         # Joint (connection between links)
├── JointAxis.cs     # Joint axis parameters + MimicConstraint
├── Visual.cs        # Visual appearance
├── Collision.cs     # Collision geometry
├── Light.cs         # Light source
├── Frame.cs         # Explicit frame
├── Material.cs      # Material + PBR properties
├── Surface.cs       # Contact + Friction (ODE, Bullet, Torsional)
├── Noise.cs         # Noise model
├── Plugin.cs        # SDF plugin element
├── SdfParser.cs     # XML → Element tree parser
├── SdfDocument.cs   # SDF document (SDFImpl equivalent)
├── SdfError.cs      # Error class
├── SemanticPose.cs  # Pose resolution through the pose-relative-to graph
├── Config.cs        # ParserConfig, OutputConfig, PrintConfig
└── WorldComponents.cs  # Atmosphere, Scene, Gui, Physics, Actor, ...
```

## Building

The sources live in the Unity package, `com.lge-ros2.sdformat/Runtime/`.
`src/SDFormat/SDFormat.csproj` compiles them from there (except `Runtime/Unity/`, which needs UnityEngine)
for two targets:

| Target | Purpose |
|---|---|
| `net8.0` | Tests and examples |
| `netstandard2.1`, C# 9, no implicit usings | The language level Unity compiles the package with: if it builds, Unity can compile it |

```bash
dotnet build src/SDFormat              # both targets, warnings are errors
dotnet test  src/SDFormat.Tests
dotnet run --project examples -- 0     # all examples
tools/RuntimeParity/run.sh             # same output on Mono (Unity's runtime) and .NET 8
```

Unity runs the package on Mono, whose number formatting and parsing differ from .NET 8 (15-digit default
`double` text, non-shortest `"R"`, overflow on `1e400`, ...). Number text therefore goes through
`SDFormat.Math.NumberFormat`, and `tools/RuntimeParity/run.sh` runs the `netstandard2.1` build on Mono and on .NET 8
over every sample and a set of formatting probes, and requires byte-identical output. `MONO=<path>` picks another
Mono, e.g. Unity's `Editor/Data/MonoBleedingEdge/bin/mono`.

`RealDataTests` loads a whole resource tree (e.g. CLOiSim's) when `SDFORMAT_REALDATA_DIRS` lists its directories
(`:`-separated); it is skipped otherwise:

```bash
SDFORMAT_REALDATA_DIRS=/path/to/resources dotnet test src/SDFormat.Tests --filter "FullyQualifiedName~RealData"
```

## CI and releases

[`.github/workflows/build.yml`](.github/workflows/build.yml) runs on every push and pull request:

- **dotnet** — builds both targets, runs the unit tests and all examples.
- **runtime-parity** — `tools/RuntimeParity/run.sh` on Mono vs .NET 8.
- **package** — checks the Unity package without Unity: every asset has a `.meta`, no orphan `.meta`,
  unique GUIDs, valid `.asmdef`, and the same version in `package.json`, `SDFormat.csproj` and `CHANGELOG.md`.

To release, bump the version in `package.json` and `SDFormat.csproj`, add a `## [x.y.z]` section to
`CHANGELOG.md`, then push a tag named the bare version, without a `v` prefix (e.g. `16.1.0`). The release job
publishes a GitHub release with the CHANGELOG section as notes and the `npm pack` tarball attached, and pushes
`upm/<version>` for UPM.

## Differences from libsdformat

- **XML strictness.** Parsing uses .NET's XML reader, which is stricter than tinyxml2. Documents with a second
  root element, a bare `&` or a duplicated attribute are rejected (`FileRead` / `StringRead`), while libsdformat
  accepts them. Undeclared namespace prefixes (`gz:tag`), unknown named entities and a DOCTYPE are accepted as in
  libsdformat.
- **Resolved includes are written expanded.** `ToElement()` writes the contents of a resolved `<include>` in place
  (the model, actor or light it added); an unresolved include is written back as `<include>`.
  `OutputConfig.ToElementUseIncludeTag` is stored but has no effect (libsdformat's default `true` writes resolved
  includes back as `<include>`), so `Model.Uri` and the include list do not survive a round trip.
- **Converter unflattening** (1.7 → 1.8) treats a name as part of a nested model only when it starts with
  `<model>::`. libsdformat compares the bare model name as a prefix, which nests e.g. `wheel_left` into `wheel`.
  Conditions where libsdformat asserts are reported as `ConversionError` instead.
- **Spec check** follows libsdformat's element/attribute check against the SDF 1.12 description (generated into
  `Runtime/SdfSpec.cs` by `tools/SpecGen/specgen.py`), but not its checks for missing required elements/attributes
  or attribute value types. Warnings (`EnforcementPolicy.Warn`, the default) are returned in `Root.Warnings` /
  `SdfParser.Warnings` instead of being printed.
- **Load-time DOM validation** is partial: `Model.Load` / `World.Load` do not report libsdformat's structural
  errors such as `ModelWithoutLink` or a joint whose child link does not exist; `SemanticPose` /
  `PoseRelativeToGraph` resolve poses on request.

## Mapping from C++ to C#

| C++ (libsdformat) | C# (SDFormat-Sharp) |
|---|---|
| `sdf::Root` | `SDFormat.Root` |
| `sdf::World` | `SDFormat.World` |
| `sdf::Model` | `SDFormat.Model` |
| `sdf::Link` | `SDFormat.Link` |
| `sdf::Joint` | `SDFormat.Joint` |
| `sdf::Visual` | `SDFormat.Visual` |
| `sdf::Collision` | `SDFormat.Collision` |
| `sdf::Sensor` | `SDFormat.Sensor` |
| `sdf::Light` | `SDFormat.Light` |
| `sdf::Geometry` | `SDFormat.Geometry` |
| `sdf::Element` | `SDFormat.Element` |
| `sdf::Param` | `SDFormat.Param` |
| `sdf::Error` | `SDFormat.SdfError` |
| `sdf::SDF` | `SDFormat.SdfDocument` |
| `std::vector<sdf::Error>` | `List<SdfError>` |
| `sdf::ElementPtr` | `Element?` |
| `gz::math::Vector3d` | `SDFormat.Math.Vector3d` |
| `gz::math::Pose3d` | `SDFormat.Math.Pose3d` |
| `gz::math::Quaterniond` | `SDFormat.Math.Quaterniond` |
| `gz::math::Color` | `SDFormat.Math.Color` |

## License

Apache-2.0 — Same as the original libsdformat. See [LICENSE](LICENSE) and [NOTICE](NOTICE).
