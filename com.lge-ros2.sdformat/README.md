# SDFormat — Unity Package

[![Version](https://img.shields.io/badge/version-16.1.0-blue)](CHANGELOG.md)
[![SDF Spec](https://img.shields.io/badge/SDF_spec-1.12-orange)](http://sdformat.org/spec?ver=1.12)
[![SDF Input](https://img.shields.io/badge/SDF_input-1.3_~_1.12-yellow)](Runtime/Converter.cs)
[![libsdformat](https://img.shields.io/badge/libsdformat-16.1.0-informational)](https://github.com/gazebosim/sdformat/releases/tag/sdformat16_16.1.0)
[![Unity](https://img.shields.io/badge/Unity-2022.3%2B-black?logo=unity)](#requirements)
[![License](https://img.shields.io/badge/license-Apache--2.0-green)](LICENSE)

A pure C# **SDF (Simulation Description Format)** parser and DOM library for Unity.  
Parse, inspect, modify, and build SDF robot / world descriptions — no native plugins required.

## Features

- **Parse** `.sdf` files or XML strings into a strongly-typed DOM (Root → World → Model → Link → Visual / Collision / Sensor / Joint …)
- **Build** models entirely from code using the DOM classes
- **Serialize** back to SDF XML via `ToElement().ToString()`
- **Unity bridge** — convert SDF coordinate system (right-hand Z-up) to Unity (left-hand Y-up)
- **Auto-spawn** — `SdfSpawner.Spawn(root)` creates a full GameObject hierarchy with primitives, colliders, rigidbodies, and lights
- **Editor importer** — `.sdf` files dropped in Assets are recognized and can be assigned to `TextAsset` fields

## Requirements

| Requirement | Minimum |
|---|---|
| Unity | **2022.3 LTS** or newer |
| .NET | .NET Standard 2.1 / .NET Framework (Mono) — both work |
| Dependencies | **None** (pure C#, uses only `System.Xml.Linq`) |

## Version & Spec

| Item | Value |
|---|---|
| Package version | **16.1.0** (tracks upstream libsdformat) |
| Ported from | [`sdformat16_16.1.0`](https://github.com/gazebosim/sdformat/releases/tag/sdformat16_16.1.0) |
| Target SDF spec | **1.12** (`SdfDocument.DefaultVersion`) |
| Accepted input | SDF 1.3 – 1.12, auto-converted to 1.12 |
| Gazebo counterpart | Jetty (LTS) |

## Installation

### Option A — Local folder (recommended for development)

1. Copy or symlink the `com.lge-ros2.sdformat` folder into your project's `Packages/` directory:

```
YourUnityProject/
  Packages/
    com.lge-ros2.sdformat/   ← this folder
```

2. Unity will detect it automatically.

### Option B — Git URL

In Unity, go to **Window → Package Manager → + → Add package from git URL…** and enter a release tag:

```
https://github.com/lge-ros2/sdformat-sharp.git?path=/com.lge-ros2.sdformat#upm/16.1.0
```

or add it to `Packages/manifest.json`:

```json
"com.lge-ros2.sdformat": "https://github.com/lge-ros2/sdformat-sharp.git?path=/com.lge-ros2.sdformat#upm/16.1.0"
```

Every release tag (e.g. `16.1.0`) pushes a matching `upm/16.1.0` tag. Without `#upm/…` the package follows `main`.

### Option C — Tarball

Download `com.lge-ros2.sdformat-<version>.tgz` from the
[release page](https://github.com/lge-ros2/sdformat-sharp/releases), or build it locally:

```bash
npm pack ./com.lge-ros2.sdformat   # produces com.lge-ros2.sdformat-16.1.0.tgz
```

Then **Window → Package Manager → + → Add package from tarball…**

## Quick Start

### Parse an SDF file

```csharp
using SDFormat;

var root = new Root();
var errors = root.LoadSdfString(mySdfXml);

for (int w = 0; w < root.WorldCount; w++)
{
    var world = root.WorldByIndex(w);
    Debug.Log($"World '{world.Name}' has {world.ModelCount} models");
}
```

### Spawn into Unity scene

```csharp
using SDFormat;
using SDFormat.Unity;

var root = new Root();
root.LoadSdfString(sdfXml);
SdfSpawner.Spawn(root);   // creates GameObjects with primitives & colliders
```

### Build a model from code

```csharp
using SDFormat;
using SDFormat.Math;

var model = new Model { Name = "my_box" };
var link = new Link { Name = "body" };
var vis = new Visual { Name = "vis" };
vis.Geom.Type = GeometryType.Box;
vis.Geom.BoxShape = new Box { Size = new Vector3d(1, 1, 1) };
link.AddVisual(vis);
model.AddLink(link);

string xml = model.ToElement().ToString("");
```

### Coordinate conversion

```csharp
using SDFormat.Unity;
using SDFormat.Math;

Vector3d sdfPos = new Vector3d(1, 2, 3);
UnityEngine.Vector3 unityPos = sdfPos.ToUnity(); // (1, 3, 2)

transform.ApplyPose(somePose3d);
Pose3d back = transform.ToPose3d();
```

## Assembly Definitions

| Assembly | Description |
|---|---|
| `lge-ros2.SDFormat` | Core parser & DOM — no Unity dependency, `noEngineReferences: true` |
| `lge-ros2.SDFormat.Unity` | Bridge, spawner — references `UnityEngine` |
| `lge-ros2.SDFormat.Editor` | `.sdf` importer — Editor-only |

## Samples

Import via **Package Manager → SDFormat → Samples**:

- **Parse World** — Load `world.sdf`, log structure, spawn GameObjects
- **Build Model** — Construct a diff-drive robot from code, serialize & spawn

## License

Apache-2.0 — see [LICENSE](LICENSE).
