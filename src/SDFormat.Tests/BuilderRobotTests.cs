// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Robots and worlds assembled entirely through the programmatic API, serialized with ToElement() and loaded back:
// the loaded DOM has to equal the built one, and serializing it again has to give the same text.

using System.Linq;
using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public class BuilderRobotTests
    {
        private static Pose3d P(double x, double y, double z, double roll = 0, double pitch = 0, double yaw = 0) =>
            new Pose3d(x, y, z, roll, pitch, yaw);

        private static Geometry BoxGeometry(double x, double y, double z) =>
            new Geometry { Type = GeometryType.Box, BoxShape = new Box { Size = new Vector3d(x, y, z) } };

        private static Geometry CylinderGeometry(double radius, double length) =>
            new Geometry { Type = GeometryType.Cylinder, CylinderShape = new Cylinder { Radius = radius, Length = length } };

        private static Geometry SphereGeometry(double radius) =>
            new Geometry { Type = GeometryType.Sphere, SphereShape = new Sphere { Radius = radius } };

        private static Link BuildBase()
        {
            var link = new Link { Name = "base", RawPose = P(0, 0, 0.1), EnableGravity = true, SelfCollide = true };
            link.Inertial.Mass = 12.5;
            link.Inertial.Pose = P(0.01, 0, 0.02);
            link.Inertial.Ixx = 0.25;
            link.Inertial.Iyy = 0.4;
            link.Inertial.Izz = 0.55;
            link.Inertial.Ixy = 0.01;

            Assert.True(link.AddVisual(new Visual
            {
                Name = "body",
                Geom = BoxGeometry(0.4, 0.3, 0.1),
                Transparency = 0.25f,
                CastShadows = false,
                MaterialInfo = new Material { Diffuse = new Color(0.7f, 0.1f, 0.1f, 1f) },
            }));
            Assert.True(link.AddCollision(new Collision
            {
                Name = "body_collision",
                Geom = BoxGeometry(0.4, 0.3, 0.1),
                MaxContacts = 4,
            }));

            var camera = new Sensor { Name = "front_camera", Type = SensorType.Camera, UpdateRate = 30, AlwaysOn = true, Topic = "/cam" };
            camera.RawPose = P(0.25, 0, 0.3, 0, 0.2, 0);
            camera.Camera = new CameraSensor
            {
                HorizontalFov = 1.3,
                ImageWidth = 800,
                ImageHeight = 600,
                NearClip = 0.2,
                FarClip = 50,
                ImageNoise = new Noise { Type = NoiseType.Gaussian, Mean = 0.01, StdDev = 0.02 },
            };
            Assert.True(link.AddSensor(camera));

            var lidar = new Sensor { Name = "laser", Type = SensorType.GpuLidar, UpdateRate = 10 };
            lidar.RawPose = P(0, 0, 0.4);
            lidar.Lidar = new LidarSensor
            {
                HorizontalScanSamples = 360,
                HorizontalScanMinAngle = new Angle(-1.5),
                HorizontalScanMaxAngle = new Angle(1.5),
                RangeMin = 0.1,
                RangeMax = 30,
                RangeNoise = new Noise { Type = NoiseType.Gaussian, StdDev = 0.01 },
            };
            Assert.True(link.AddSensor(lidar));

            var gps = new Sensor { Name = "gps", Type = SensorType.NavSat, UpdateRate = 5 };
            gps.NavSat = new NavSatSensor
            {
                HorizontalPositionNoise = new Noise { Type = NoiseType.Gaussian, StdDev = 0.5 },
                VerticalPositionNoise = new Noise { Type = NoiseType.Gaussian, StdDev = 1.5 },
            };
            Assert.True(link.AddSensor(gps));

            Assert.True(link.AddLight(new Light { Name = "headlight", Type = LightType.Spot, RawPose = P(0.3, 0, 0.2) }));
            return link;
        }

        private static Link BuildWheel(string name, double y)
        {
            var link = new Link { Name = name, RawPose = P(0, y, 0, -1.5707963267948966, 0, 0), PoseRelativeTo = "base" };
            link.Inertial.Mass = 1.5;
            link.Inertial.Ixx = link.Inertial.Iyy = 0.01;
            link.Inertial.Izz = 0.02;
            link.AddVisual(new Visual { Name = "v", Geom = CylinderGeometry(0.1, 0.05) });
            link.AddCollision(new Collision { Name = "c", Geom = CylinderGeometry(0.1, 0.05) });
            return link;
        }

        private static Joint BuildWheelJoint(string name, string child)
        {
            var joint = new Joint { Name = name, Type = JointType.Continuous, ParentName = "base", ChildName = child };
            joint.Axis = new JointAxis { Xyz = Vector3d.UnitZ, Damping = 0.1, Friction = 0.05, Effort = 20, MaxVelocity = 10 };
            return joint;
        }

        private static Model BuildRobot()
        {
            var model = new Model
            {
                Name = "robot",
                RawPose = P(1, 2, 0, 0, 0, 0.5),
                CanonicalLinkName = "base",
                SelfCollide = true,
                AllowAutoDisable = false,
                EnableWind = true,
            };
            Assert.True(model.AddLink(BuildBase()));
            Assert.True(model.AddLink(BuildWheel("left_wheel", 0.2)));
            Assert.True(model.AddLink(BuildWheel("right_wheel", -0.2)));
            Assert.True(model.AddJoint(BuildWheelJoint("left_joint", "left_wheel")));
            Assert.True(model.AddJoint(BuildWheelJoint("right_joint", "right_wheel")));
            Assert.True(model.AddFrame(new Frame { Name = "tool", AttachedTo = "base", RawPose = P(0.5, 0, 0.1) }));

            var arm = new Model { Name = "arm", RawPose = P(0, 0, 0.3), PoseRelativeTo = "base" };
            var upper = new Link { Name = "upper" };
            upper.Inertial.Mass = 1;
            upper.Inertial.Ixx = upper.Inertial.Iyy = upper.Inertial.Izz = 0.001;
            upper.AddVisual(new Visual { Name = "v", Geom = SphereGeometry(0.05) });
            arm.AddLink(upper);
            model.AddModel(arm);

            var shoulder = new Joint { Name = "shoulder", Type = JointType.Revolute, ParentName = "base", ChildName = "arm::upper" };
            shoulder.Axis = new JointAxis { Xyz = Vector3d.UnitY, Lower = -1.0, Upper = 2.0, Effort = 30, MaxVelocity = 3 };
            model.AddJoint(shoulder);

            model.AddPlugin(new Plugin("libdrive.so", "drive", "<max_speed>2.5</max_speed>"));
            return model;
        }

        private static string Serialize(Root root) => root.ToElement().ToString();

        private static Root Reload(string xml)
        {
            var root = new Root();
            var errors = root.LoadSdfString(xml);
            Assert.True(errors.Count == 0, string.Join("; ", errors.Select(e => e.ToString())) + "\n" + xml);
            return root;
        }

        // ---- Model ----

        [Fact]
        public void Robot_SerializesAndReloadsToTheSameDom()
        {
            var built = new Root { StandaloneModel = BuildRobot() };

            var xml = Serialize(built);
            var loaded = Reload(xml).StandaloneModel!;

            Assert.Equal("robot", loaded.Name);
            Assert.Equal(P(1, 2, 0, 0, 0, 0.5), loaded.RawPose);
            Assert.Equal("base", loaded.CanonicalLinkName);
            Assert.True(loaded.SelfCollide);
            Assert.False(loaded.AllowAutoDisable);
            Assert.True(loaded.EnableWind);
            Assert.Equal(new[] { "base", "left_wheel", "right_wheel" }, loaded.Links.Select(l => l.Name));
            Assert.Equal(new[] { "left_joint", "right_joint", "shoulder" }, loaded.Joints.Select(j => j.Name));
            Assert.Equal(new[] { "tool" }, loaded.Frames.Select(f => f.Name));
            Assert.Equal(new[] { "arm" }, loaded.Models.Select(m => m.Name));
            Assert.Equal("drive", Assert.Single(loaded.Plugins).Name);
        }

        [Fact]
        public void Robot_Serialization_IsIdempotent()
        {
            var built = new Root { StandaloneModel = BuildRobot() };

            var first = Serialize(built);
            var second = Serialize(Reload(first));
            var third = Serialize(Reload(second));

            Assert.Equal(first, second);
            Assert.Equal(second, third);
        }

        [Fact]
        public void Robot_LinkDetails_SurviveTheRoundTrip()
        {
            var loaded = Reload(Serialize(new Root { StandaloneModel = BuildRobot() })).StandaloneModel!;
            var baseLink = loaded.LinkByName("base")!;

            Assert.Equal(12.5, baseLink.Inertial.Mass);
            Assert.Equal(0.25, baseLink.Inertial.Ixx);
            Assert.Equal(0.01, baseLink.Inertial.Ixy);
            Assert.Equal(P(0.01, 0, 0.02), baseLink.Inertial.Pose);
            Assert.True(baseLink.SelfCollide);
            Assert.True(baseLink.EnableGravity);
            Assert.Equal(P(0, 0, 0.1), baseLink.RawPose);

            var visual = baseLink.VisualByName("body")!;
            Assert.Equal(GeometryType.Box, visual.Geom.Type);
            Assert.Equal(0.4, visual.Geom.BoxShape!.Size.X);
            Assert.Equal(0.1, visual.Geom.BoxShape.Size.Z);
            Assert.Equal(0.25f, visual.Transparency);
            Assert.False(visual.CastShadows);
            Assert.Equal(0.7f, visual.MaterialInfo!.Diffuse.R);

            var collision = baseLink.CollisionByName("body_collision")!;
            Assert.Equal(GeometryType.Box, collision.Geom.Type);
            Assert.Equal(4, collision.MaxContacts);

            var wheel = loaded.LinkByName("left_wheel")!;
            Assert.Equal("base", wheel.PoseRelativeTo);
            Assert.Equal(0.2, wheel.RawPose.Position.Y);
            Assert.Equal(GeometryType.Cylinder, wheel.VisualByName("v")!.Geom.Type);
            Assert.Equal(0.1, wheel.VisualByName("v")!.Geom.CylinderShape!.Radius);
            Assert.Equal(0.05, wheel.CollisionByName("c")!.Geom.CylinderShape!.Length);
        }

        [Fact]
        public void Robot_SensorsAndLights_SurviveTheRoundTrip()
        {
            var loaded = Reload(Serialize(new Root { StandaloneModel = BuildRobot() })).StandaloneModel!;
            var baseLink = loaded.LinkByName("base")!;

            Assert.Equal(new[] { "front_camera", "laser", "gps" }, baseLink.Sensors.Select(s => s.Name));
            var camera = baseLink.SensorByName("front_camera")!;
            Assert.Equal(SensorType.Camera, camera.Type);
            Assert.Equal(30, camera.UpdateRate);
            Assert.True(camera.AlwaysOn);
            Assert.Equal("/cam", camera.Topic);
            Assert.Equal(P(0.25, 0, 0.3, 0, 0.2, 0), camera.RawPose);
            Assert.Equal(800u, camera.Camera!.ImageWidth);
            Assert.Equal(1.3, camera.Camera.HorizontalFov);
            Assert.Equal(NoiseType.Gaussian, camera.Camera.ImageNoise.Type);
            Assert.Equal(0.02, camera.Camera.ImageNoise.StdDev);

            var lidar = baseLink.SensorByName("laser")!;
            Assert.Equal(SensorType.GpuLidar, lidar.Type);
            Assert.Equal(360u, lidar.Lidar!.HorizontalScanSamples);
            Assert.Equal(30, lidar.Lidar.RangeMax);
            Assert.Equal(0.01, lidar.Lidar.RangeNoise.StdDev);

            var gps = baseLink.SensorByName("gps")!;
            Assert.Equal(0.5, gps.NavSat!.HorizontalPositionNoise.StdDev);
            Assert.Equal(1.5, gps.NavSat.VerticalPositionNoise.StdDev);

            var light = Assert.Single(baseLink.Lights);
            Assert.Equal("headlight", light.Name);
            Assert.Equal(LightType.Spot, light.Type);
            Assert.Equal(P(0.3, 0, 0.2), light.RawPose);
        }

        [Fact]
        public void Robot_JointsFramesAndNestedModels_SurviveTheRoundTrip()
        {
            var loaded = Reload(Serialize(new Root { StandaloneModel = BuildRobot() })).StandaloneModel!;

            var left = loaded.JointByName("left_joint")!;
            Assert.Equal(JointType.Continuous, left.Type);
            Assert.Equal("base", left.ParentName);
            Assert.Equal("left_wheel", left.ChildName);
            Assert.Equal(0.1, left.Axis!.Damping);
            Assert.Equal(0.05, left.Axis.Friction);
            Assert.Equal(20, left.Axis.Effort);

            var shoulder = loaded.JointByName("shoulder")!;
            Assert.Equal(JointType.Revolute, shoulder.Type);
            Assert.Equal("arm::upper", shoulder.ChildName);
            Assert.Equal(-1.0, shoulder.Axis!.Lower);
            Assert.Equal(2.0, shoulder.Axis.Upper);

            var tool = loaded.FrameByName("tool")!;
            Assert.Equal("base", tool.AttachedTo);
            Assert.Equal(P(0.5, 0, 0.1), tool.RawPose);

            var arm = loaded.ModelByName("arm")!;
            Assert.Equal("base", arm.PoseRelativeTo);
            Assert.NotNull(loaded.LinkByName("arm::upper"));
            Assert.Equal(1.0, loaded.LinkByName("arm::upper")!.Inertial.Mass);

            var plugin = loaded.Plugins[0];
            Assert.Equal("libdrive.so", plugin.Filename);
            Assert.Single(plugin.Contents);
            Assert.Equal("max_speed", plugin.Contents[0].Name);
        }

        [Fact]
        public void Robot_PoseGraph_OfTheBuiltAndTheReloadedModelAgree()
        {
            var built = BuildRobot();
            var reloaded = Reload(Serialize(new Root { StandaloneModel = built })).StandaloneModel!;

            var builtGraph = built.BuildPoseRelativeToGraph(out var builtErrors);
            var reloadedGraph = reloaded.BuildPoseRelativeToGraph(out var reloadedErrors);

            Assert.Empty(builtErrors);
            Assert.Empty(reloadedErrors);
            Assert.Equal(builtGraph.FrameNames.OrderBy(n => n), reloadedGraph.FrameNames.OrderBy(n => n));
            foreach (var name in builtGraph.FrameNames)
            {
                Assert.Empty(builtGraph.ResolvePoseRelativeToRoot(name, out var a));
                Assert.Empty(reloadedGraph.ResolvePoseRelativeToRoot(name, out var b));
                Assert.InRange(System.Math.Abs(a.Position.X - b.Position.X), 0, 1e-9);
                Assert.InRange(System.Math.Abs(a.Position.Y - b.Position.Y), 0, 1e-9);
                Assert.InRange(System.Math.Abs(a.Position.Z - b.Position.Z), 0, 1e-9);
            }
        }

        [Fact]
        public void Robot_DuplicatesAddedAfterwards_DoNotChangeTheSerialization()
        {
            var model = BuildRobot();
            var before = Serialize(new Root { StandaloneModel = model });

            Assert.False(model.AddLink(new Link { Name = "base" }));
            Assert.False(model.AddJoint(new Joint { Name = "shoulder" }));
            Assert.False(model.AddFrame(new Frame { Name = "tool" }));
            Assert.False(model.AddModel(new Model { Name = "arm" }));
            Assert.False(model.AddLink(new Link { Name = "arm::upper" }));
            Assert.False(model.LinkByName("base")!.AddVisual(new Visual { Name = "body" }));
            Assert.False(model.LinkByName("base")!.AddSensor(new Sensor { Name = "gps" }));

            Assert.Equal(before, Serialize(new Root { StandaloneModel = model }));
        }

        [Fact]
        public void Robot_Cleared_SerializesWithoutTheClearedParts()
        {
            var model = BuildRobot();
            model.ClearJoints();
            model.ClearFrames();
            model.ClearModels();
            model.ClearPlugins();
            model.LinkByName("base")!.ClearSensors();
            model.LinkByName("base")!.ClearLights();

            var loaded = Reload(Serialize(new Root { StandaloneModel = model })).StandaloneModel!;

            Assert.Equal(3, loaded.LinkCount);
            Assert.Equal(0, loaded.JointCount);
            Assert.Equal(0, loaded.FrameCount);
            Assert.Equal(0, loaded.ModelCount);
            Assert.Empty(loaded.Plugins);
            Assert.Equal(0, loaded.LinkByName("base")!.SensorCount);
            Assert.Equal(0, loaded.LinkByName("base")!.LightCount);
        }

        // ---- World ----

        private static World BuildWorld()
        {
            var world = new World { Name = "lab", Gravity = new Vector3d(0, 0, -3.7) };
            world.WindLinearVelocity = new Vector3d(1, 0, 0);
            Assert.True(world.AddPhysics(new Physics { Name = "fast", IsDefault = true, EngineType = "dart", MaxStepSize = 0.002 }));
            Assert.True(world.AddPhysics(new Physics { Name = "slow", IsDefault = false, MaxStepSize = 0.01 }));
            Assert.True(world.AddModel(BuildRobot()));

            var crate = new Model { Name = "crate", RawPose = P(3, 0, 0.5), Static = true };
            var crateLink = new Link { Name = "box" };
            crateLink.AddCollision(new Collision { Name = "c", Geom = BoxGeometry(1, 1, 1) });
            crateLink.AddVisual(new Visual { Name = "v", Geom = BoxGeometry(1, 1, 1) });
            crate.AddLink(crateLink);
            Assert.True(world.AddModel(crate));

            Assert.True(world.AddLight(new Light { Name = "sun", Type = LightType.Directional, CastShadows = true }));
            Assert.True(world.AddFrame(new Frame { Name = "dock", RawPose = P(-2, 0, 0, 0, 0, 3.14159) }));
            Assert.True(world.AddFrame(new Frame { Name = "dock_marker", PoseRelativeTo = "dock", RawPose = P(0, 0.5, 0) }));
            Assert.True(world.AddJoint(new Joint
            {
                Name = "weld", Type = JointType.Fixed, ParentName = "world", ChildName = "crate::box",
            }));

            var actor = new Actor { Name = "walker", SkinFilename = "walk.dae", SkinScale = 0.5, RawPose = P(0, 5, 0) };
            actor.AddAnimation(new Animation { Name = "walk", Filename = "walk.dae", Scale = 1.0 });
            var trajectory = new Trajectory { Id = 0, Type = "walk" };
            trajectory.Waypoints.Add(new Waypoint { Time = 0, Pose = P(0, 5, 0) });
            trajectory.Waypoints.Add(new Waypoint { Time = 4, Pose = P(4, 5, 0) });
            actor.AddTrajectory(trajectory);
            Assert.True(world.AddActor(actor));

            world.AddPlugin(new Plugin("libworld.so", "wp"));
            return world;
        }

        [Fact]
        public void World_SerializesAndReloadsToTheSameDom()
        {
            var root = new Root();
            Assert.Empty(root.AddWorld(BuildWorld()));

            var loaded = Reload(Serialize(root)).Worlds[0];

            Assert.Equal("lab", loaded.Name);
            Assert.Equal(-3.7, loaded.Gravity.Z);
            Assert.Equal(1, loaded.WindLinearVelocity.X);
            Assert.Equal(new[] { "robot", "crate" }, loaded.Models.Select(m => m.Name));
            Assert.True(loaded.ModelByName("crate")!.Static);
            Assert.NotNull(loaded.ModelByName("robot::arm"));
            Assert.NotNull(loaded.ModelByName("robot")!.LinkByName("arm::upper"));
            Assert.Equal(new[] { "fast", "slow" }, loaded.PhysicsProfiles.Select(p => p.Name));
            Assert.Equal("fast", loaded.PhysicsDefault!.Name);
            Assert.Equal("dart", loaded.PhysicsDefault.EngineType);
            Assert.Equal("sun", Assert.Single(loaded.Lights).Name);
            Assert.Equal(LightType.Directional, loaded.LightByIndex(0)!.Type);
            Assert.Equal(new[] { "dock", "dock_marker" }, loaded.Frames.Select(f => f.Name));
            Assert.Equal("dock", loaded.FrameByName("dock_marker")!.PoseRelativeTo);
            var weld = loaded.JointByName("weld")!;
            Assert.Equal("world", weld.ParentName);
            Assert.Equal("crate::box", weld.ChildName);
            Assert.Equal("libworld.so", Assert.Single(loaded.Plugins).Filename);

            var actor = loaded.ActorByName("walker")!;
            Assert.Equal("walk.dae", actor.SkinFilename);
            Assert.Equal(0.5, actor.SkinScale);
            Assert.True(actor.AnimationNameExists("walk"));
            Assert.Equal(2, actor.TrajectoryByIndex(0)!.Waypoints.Count);
            Assert.Equal(4, actor.TrajectoryByIndex(0)!.Waypoints[1].Pose.Position.X);
        }

        [Fact]
        public void World_Serialization_IsIdempotent()
        {
            var root = new Root();
            root.AddWorld(BuildWorld());

            var first = Serialize(root);
            var second = Serialize(Reload(first));

            Assert.Equal(first, second);
        }

        [Fact]
        public void World_PoseGraph_ResolvesTheBuiltAndTheReloadedWorldAlike()
        {
            var built = BuildWorld();
            var root = new Root();
            root.AddWorld(built);
            var reloaded = Reload(Serialize(root)).Worlds[0];

            var builtGraph = built.BuildPoseRelativeToGraph(out var builtErrors);
            var reloadedGraph = reloaded.BuildPoseRelativeToGraph(out var reloadedErrors);

            Assert.Empty(builtErrors);
            Assert.Empty(reloadedErrors);
            Assert.Empty(built.ValidatePoseRelativeToGraph());
            Assert.Empty(reloaded.ValidatePoseRelativeToGraph());
            foreach (var name in new[] { "robot", "robot::base", "robot::arm::upper", "crate::box", "dock_marker", "weld" })
            {
                Assert.Empty(builtGraph.ResolvePoseRelativeToRoot(name, out var a));
                Assert.Empty(reloadedGraph.ResolvePoseRelativeToRoot(name, out var b));
                Assert.InRange(System.Math.Abs(a.Position.X - b.Position.X), 0, 1e-9);
                Assert.InRange(System.Math.Abs(a.Position.Y - b.Position.Y), 0, 1e-9);
                Assert.InRange(System.Math.Abs(a.Position.Z - b.Position.Z), 0, 1e-9);
            }
            // The robot sits at (1,2,0) with a yaw of 0.5; its base link is 0.1 up.
            Assert.Empty(builtGraph.ResolvePoseRelativeToRoot("robot::base", out var basePose));
            Assert.Equal(1.0, basePose.Position.X, 9);
            Assert.Equal(2.0, basePose.Position.Y, 9);
            Assert.Equal(0.1, basePose.Position.Z, 9);
        }

        [Fact]
        public void Root_WithTwoBuiltWorlds_RejectsTheDuplicateAndKeepsTheFirst()
        {
            var root = new Root();
            var first = new World { Name = "w" };
            first.AddModel(new Model { Name = "only_in_first" });
            Assert.Empty(root.AddWorld(first));
            var errors = root.AddWorld(new World { Name = "w" });

            Assert.Single(errors);
            Assert.Equal(1, root.WorldCount);

            var loaded = Reload(Serialize(root));
            Assert.Equal(1, loaded.WorldCount);
            Assert.True(loaded.WorldByName("w")!.ModelNameExists("only_in_first"));
        }

        // ---- Clone ----

        [Fact]
        public void Root_Clone_OfALoadedRoot_IsADeepCopy()
        {
            var original = Reload(Serialize(new Root { StandaloneModel = BuildRobot() }));

            var clone = original.Clone();

            Assert.NotSame(original, clone);
            Assert.NotSame(original.StandaloneModel, clone.StandaloneModel);
            Assert.Equal(Serialize(original), Serialize(clone));

            // Mutating the clone does not touch the original.
            clone.StandaloneModel!.Name = "renamed";
            clone.StandaloneModel.LinkByName("base")!.RawPose = P(9, 9, 9);
            clone.StandaloneModel.ClearJoints();
            Assert.Equal("robot", original.StandaloneModel!.Name);
            Assert.Equal(P(0, 0, 0.1), original.StandaloneModel.LinkByName("base")!.RawPose);
            Assert.Equal(3, original.StandaloneModel.JointCount);
        }

        [Fact]
        public void Root_Clone_OfALoadedWorld_KeepsEverythingInTheWorld()
        {
            var root = new Root();
            root.AddWorld(BuildWorld());
            var original = Reload(Serialize(root));

            var clone = original.Clone();

            Assert.Equal(original.WorldCount, clone.WorldCount);
            Assert.NotSame(original.Worlds[0], clone.Worlds[0]);
            Assert.Equal(Serialize(original), Serialize(clone));
            clone.Worlds[0].ClearModels();
            Assert.Equal(2, original.Worlds[0].ModelCount);
        }

        [Fact]
        public void Root_Clone_CopiesTheVersion()
        {
            var original = Reload("<sdf version='1.12'><model name='m'><link name='l'/></model></sdf>");
            original.Version = "1.12";
            Assert.Equal("1.12", original.Clone().Version);
        }

        [Fact]
        public void Element_Clone_IsDeep()
        {
            var original = Reload(Serialize(new Root { StandaloneModel = BuildRobot() })).ToElement();

            var clone = original.Clone();

            Assert.Equal(original.ToString(), clone.ToString());
            Assert.NotSame(original, clone);
            var cloneModel = clone.FindElement("model")!;
            cloneModel.SetAttributeValue("name", "other");
            Assert.Equal("robot", original.FindElement("model")!.GetAttribute("name")!.GetAsString());
        }

        [Fact]
        public void Model_ToElement_ThenLoad_IsACopy()
        {
            // The DOM classes have no Clone(): ToElement() followed by Load() is the deep copy.
            var original = BuildRobot();
            var copy = new Model();
            var errors = copy.Load(original.ToElement());

            Assert.Empty(errors);
            Assert.NotSame(original, copy);
            Assert.NotSame(original.LinkByName("base"), copy.LinkByName("base"));
            Assert.Equal(original.LinkCount, copy.LinkCount);

            copy.LinkByName("base")!.RawPose = P(7, 7, 7);
            copy.ClearLinks();
            Assert.Equal(P(0, 0, 0.1), original.LinkByName("base")!.RawPose);
            Assert.Equal(3, original.LinkCount);
        }
    }
}
