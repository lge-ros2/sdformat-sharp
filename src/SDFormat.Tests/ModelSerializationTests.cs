// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Focused ToElement() tests for model / joint / joint axis / light / frame / geometry.

using System.Linq;
using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public class ModelSerializationTests
    {
        private static string Text(Element parent, string name) =>
            parent.FindElement(name)?.Value?.GetAsString() ?? "<missing>";

        private static Root LoadModel(string modelXml)
        {
            var root = new Root();
            var errors = root.LoadSdfString($"<sdf version='1.12'>{modelXml}</sdf>");
            Assert.Empty(errors);
            return root;
        }

        // ---- JointAxis -------------------------------------------------------------------------------

        [Fact]
        public void JointAxis_DefaultLimitsAreWrittenAsInfinity()
        {
            var elem = new JointAxis().ToElement();
            var limit = elem.FindElement("limit")!;
            Assert.Equal("-inf", Text(limit, "lower"));
            Assert.Equal("inf", Text(limit, "upper"));
            Assert.Equal("inf", Text(limit, "effort"));
            Assert.Equal("inf", Text(limit, "velocity"));

            var reloaded = new JointAxis();
            reloaded.Load(elem);
            Assert.True(double.IsNegativeInfinity(reloaded.Lower));
            Assert.True(double.IsPositiveInfinity(reloaded.Upper));
            Assert.True(double.IsPositiveInfinity(reloaded.Effort));
            Assert.True(double.IsPositiveInfinity(reloaded.MaxVelocity));
        }

        [Fact]
        public void JointAxis_WritesXyzDynamicsAndLimitWithoutMimicByDefault()
        {
            var elem = new JointAxis { Xyz = new Vector3d(0, 1, 0), XyzExpressedIn = "base", Damping = 0.5, Stiffness = 5e7 }
                .ToElement();
            Assert.Equal("axis", elem.Name);
            Assert.Equal("0 1 0", Text(elem, "xyz"));
            Assert.Equal("base", elem.FindElement("xyz")!.GetAttribute("expressed_in")!.GetAsString());
            Assert.Equal("0.5", Text(elem.FindElement("dynamics")!, "damping"));
            Assert.Equal("50000000", Text(elem.FindElement("limit")!, "stiffness"));
            Assert.Null(elem.FindElement("mimic"));
        }

        [Fact]
        public void JointAxis_Index1IsAxis2_AndMimicRoundTrips()
        {
            var axis = new JointAxis { Mimic = new MimicConstraint("leader", "axis2", -2.0, 0.5, 0.25) };
            var elem = axis.ToElement(1);
            Assert.Equal("axis2", elem.Name);

            var mimic = elem.FindElement("mimic")!;
            Assert.Equal("leader", mimic.GetAttribute("joint")!.GetAsString());
            Assert.Equal("axis2", mimic.GetAttribute("axis")!.GetAsString());

            var reloaded = new JointAxis();
            reloaded.Load(elem);
            Assert.NotNull(reloaded.Mimic);
            Assert.Equal("leader", reloaded.Mimic!.Joint);
            Assert.Equal("axis2", reloaded.Mimic.Axis);
            Assert.Equal(-2.0, reloaded.Mimic.Multiplier);
            Assert.Equal(0.5, reloaded.Mimic.Offset);
            Assert.Equal(0.25, reloaded.Mimic.Reference);
        }

        // ---- Joint -----------------------------------------------------------------------------------

        [Fact]
        public void Joint_WritesAxis2OnlyWhenSet()
        {
            var joint = new Joint { Name = "j", Type = JointType.Universal, ParentName = "a", ChildName = "b", Axis = new JointAxis() };
            Assert.Null(joint.ToElement().FindElement("axis2"));

            joint.Axis2 = new JointAxis { Xyz = new Vector3d(1, 0, 0) };
            var elem = joint.ToElement();
            Assert.Equal("universal", elem.GetAttribute("type")!.GetAsString());
            Assert.Equal("1 0 0", Text(elem.FindElement("axis2")!, "xyz"));
            Assert.Equal("a", Text(elem, "parent"));
            Assert.Equal("b", Text(elem, "child"));
        }

        [Fact]
        public void Joint_OptionalParametersAreOmittedWhenUnset()
        {
            var elem = new Joint { Name = "j", Type = JointType.Fixed, ParentName = "a", ChildName = "b" }.ToElement();
            foreach (var name in new[] { "screw_thread_pitch", "thread_pitch", "gearbox_ratio",
                         "gearbox_reference_body", "physics", "provide_feedback", "axis", "axis2", "pose", "sensor" })
                Assert.Null(elem.FindElement(name));
        }

        [Fact]
        public void Joint_ScrewAndGearboxParametersAreWritten()
        {
            var screw = new Joint { Name = "s", Type = JointType.Screw, ParentName = "a", ChildName = "b", ScrewThreadPitch = -0.125 }
                .ToElement();
            Assert.Equal("-0.125", Text(screw, "screw_thread_pitch"));
            Assert.Null(screw.FindElement("gearbox_ratio"));

            var gearbox = new Joint
            {
                Name = "g", Type = JointType.Gearbox, ParentName = "a", ChildName = "b",
                GearboxRatio = 2.5, GearboxReferenceBody = "ref",
            }.ToElement();
            Assert.Equal("2.5", Text(gearbox, "gearbox_ratio"));
            Assert.Equal("ref", Text(gearbox, "gearbox_reference_body"));
            Assert.Null(gearbox.FindElement("screw_thread_pitch"));
        }

        [Fact]
        public void Joint_PoseRelativeToIsKeptEvenForZeroPose()
        {
            var elem = new Joint { Name = "j", Type = JointType.Fixed, ParentName = "a", ChildName = "b", PoseRelativeTo = "a" }
                .ToElement();
            Assert.Equal("a", elem.FindElement("pose")!.GetAttribute("relative_to")!.GetAsString());
        }

        [Fact]
        public void JointPhysics_WritesOnlyNonDefaultParameters()
        {
            var empty = new JointPhysics().ToElement();
            Assert.Equal("physics", empty.Name);
            Assert.Empty(empty.Children);

            var elem = new JointPhysics { OdeCfm = 0.01, OdeLimitErp = 0.4, SimbodyMustBeLoopJoint = true }.ToElement();
            var ode = elem.FindElement("ode")!;
            Assert.Equal("0.01", Text(ode, "cfm"));
            Assert.Null(ode.FindElement("erp"));
            Assert.Equal("0.4", Text(ode.FindElement("limit")!, "erp"));
            Assert.Null(ode.FindElement("suspension"));
            Assert.Equal("true", Text(elem.FindElement("simbody")!, "must_be_loop_joint"));

            var joint = new Joint { Name = "j", Type = JointType.Revolute, ParentName = "a", ChildName = "b", PhysicsSettings = new JointPhysics() };
            Assert.NotNull(joint.ToElement().FindElement("physics"));
        }

        // ---- Model / Frame ---------------------------------------------------------------------------

        [Fact]
        public void Model_AlwaysWritesFlags_AndAttributesOnlyWhenSet()
        {
            var plain = new Model { Name = "m" }.ToElement();
            Assert.Equal("false", Text(plain, "static"));
            Assert.Equal("false", Text(plain, "self_collide"));
            Assert.Equal("true", Text(plain, "allow_auto_disable"));
            Assert.Equal("false", Text(plain, "enable_wind"));
            Assert.False(plain.HasAttribute("canonical_link"));
            Assert.False(plain.HasAttribute("placement_frame"));
            Assert.Null(plain.FindElement("pose"));

            var model = new Model
            {
                Name = "m", Static = true, SelfCollide = true, AllowAutoDisable = false, EnableWind = true,
                CanonicalLinkName = "base", PlacementFrameName = "f",
            };
            var elem = model.ToElement();
            Assert.Equal("true", Text(elem, "static"));
            Assert.Equal("false", Text(elem, "allow_auto_disable"));
            Assert.Equal("base", elem.GetAttribute("canonical_link")!.GetAsString());
            Assert.Equal("f", elem.GetAttribute("placement_frame")!.GetAsString());
        }

        [Fact]
        public void Model_FlagsSurviveSerializeAndLoad()
        {
            var original = new Model { Name = "m", Static = true, AllowAutoDisable = false, EnableWind = true, PlacementFrameName = "f" };
            original.Links.Add(new Link { Name = "f" });
            var xml = original.ToElement().ToString();

            var reloaded = LoadModel(xml).StandaloneModel!;
            Assert.True(reloaded.Static);
            Assert.False(reloaded.SelfCollide);
            Assert.False(reloaded.AllowAutoDisable);
            Assert.True(reloaded.EnableWind);
            Assert.Equal("f", reloaded.PlacementFrameName);
        }

        [Fact]
        public void Frame_WritesAttachedToOnlyWhenSet()
        {
            Assert.False(new Frame { Name = "f" }.ToElement().HasAttribute("attached_to"));
            var elem = new Frame { Name = "f", AttachedTo = "link", PoseRelativeTo = "other" }.ToElement();
            Assert.Equal("link", elem.GetAttribute("attached_to")!.GetAsString());
            Assert.Equal("other", elem.FindElement("pose")!.GetAttribute("relative_to")!.GetAsString());
        }

        // ---- Light -----------------------------------------------------------------------------------

        [Fact]
        public void Light_WritesAllParametersAndRoundTrips()
        {
            var light = new Light
            {
                Name = "l", Type = LightType.Spot, CastShadows = true, LightOn = false, Visualize = true,
                Intensity = 2.5, Direction = new Vector3d(0, 1, 0), Diffuse = new Color(0.5f, 0.25f, 0.125f, 1f),
                Specular = new Color(0.25f, 0.5f, 0.75f, 0.5f), AttenuationRange = 30, ConstantAttenuationFactor = 0.5,
                LinearAttenuationFactor = 0.1, QuadraticAttenuationFactor = 0.01,
                SpotInnerAngle = new Angle(0.3), SpotOuterAngle = new Angle(0.9), SpotFalloff = 1.5,
            };
            var elem = light.ToElement();
            Assert.Equal("spot", elem.GetAttribute("type")!.GetAsString());
            Assert.Equal("false", Text(elem, "light_on"));
            Assert.Equal("0.3", Text(elem.FindElement("spot")!, "inner_angle"));
            Assert.Equal("30", Text(elem.FindElement("attenuation")!, "range"));

            var reloaded = new Light();
            reloaded.Load(elem);
            Assert.Equal(LightType.Spot, reloaded.Type);
            Assert.True(reloaded.CastShadows);
            Assert.False(reloaded.LightOn);
            Assert.True(reloaded.Visualize);
            Assert.Equal(2.5, reloaded.Intensity);
            Assert.Equal(new Vector3d(0, 1, 0), reloaded.Direction);
            Assert.Equal(light.Diffuse, reloaded.Diffuse);
            Assert.Equal(light.Specular, reloaded.Specular);
            Assert.Equal(30, reloaded.AttenuationRange);
            Assert.Equal(0.5, reloaded.ConstantAttenuationFactor);
            Assert.Equal(0.1, reloaded.LinearAttenuationFactor);
            Assert.Equal(0.01, reloaded.QuadraticAttenuationFactor);
            Assert.Equal(0.3, reloaded.SpotInnerAngle.Radians);
            Assert.Equal(0.9, reloaded.SpotOuterAngle.Radians);
            Assert.Equal(1.5, reloaded.SpotFalloff);
        }

        // ---- Geometry --------------------------------------------------------------------------------

        private static Geometry ReloadGeometry(Geometry geometry)
        {
            var reloaded = new Geometry();
            reloaded.Load(geometry.ToElement());
            return reloaded;
        }

        [Fact]
        public void Geometry_EmptyWritesEmptyElement()
        {
            var elem = new Geometry().ToElement();
            Assert.NotNull(elem.FindElement("empty"));
            Assert.Equal(GeometryType.Empty, ReloadGeometry(new Geometry()).Type);
        }

        [Fact]
        public void Mesh_ConvexDecompositionRoundTrips()
        {
            var mesh = new Mesh
            {
                Uri = "file://m.obj", OptimizationStr = "convex_decomposition", Scale = new Vector3d(2, 2, 2),
                ConvexDecomp = new ConvexDecomposition { MaxConvexHulls = 24, VoxelResolution = 300000 },
            };
            var elem = mesh.ToElement();
            Assert.Equal("convex_decomposition", elem.GetAttribute("optimization")!.GetAsString());
            var cd = elem.FindElement("convex_decomposition")!;
            Assert.Equal("24", Text(cd, "max_convex_hulls"));
            Assert.Equal("300000", Text(cd, "voxel_resolution"));
            Assert.Null(elem.FindElement("submesh"));

            var reloaded = new Mesh();
            reloaded.Load(elem);
            Assert.Equal("convex_decomposition", reloaded.OptimizationStr);
            Assert.Equal(24u, reloaded.ConvexDecomp!.MaxConvexHulls);
            Assert.Equal(300000u, reloaded.ConvexDecomp.VoxelResolution);
            Assert.Equal(new Vector3d(2, 2, 2), reloaded.Scale);
        }

        [Fact]
        public void Mesh_WithoutOptimizationOrDecompositionWritesNeither()
        {
            var elem = new Mesh { Uri = "file://m.dae" }.ToElement();
            Assert.False(elem.HasAttribute("optimization"));
            Assert.Null(elem.FindElement("convex_decomposition"));
            Assert.Equal("1 1 1", Text(elem, "scale"));
        }

        [Fact]
        public void Mesh_SubmeshWrittenWithCenter()
        {
            var elem = new Mesh { Uri = "u", Submesh = "handle", CenterSubmesh = true }.ToElement();
            var submesh = elem.FindElement("submesh")!;
            Assert.Equal("handle", Text(submesh, "name"));
            Assert.Equal("true", Text(submesh, "center"));
        }

        [Fact]
        public void Heightmap_TexturesBlendsAndFlagsRoundTrip()
        {
            var heightmap = new Heightmap
            {
                Uri = "h.png", Size = new Vector3d(129, 129, 15), Position = new Vector3d(1, 2, 3),
                UseTerrainPaging = true, Sampling = 4,
            };
            heightmap.Textures.Add(new Heightmap.Texture { Diffuse = "d1", Normal = "n1", Size = 12.5 });
            heightmap.Textures.Add(new Heightmap.Texture { Diffuse = "d2", Normal = "n2", Size = 7 });
            heightmap.Blends.Add(new Heightmap.Blend { MinHeight = 2.5, FadeDistance = 5 });

            var reloaded = new Heightmap();
            reloaded.Load(heightmap.ToElement());
            Assert.Equal("h.png", reloaded.Uri);
            Assert.Equal(new Vector3d(129, 129, 15), reloaded.Size);
            Assert.Equal(new Vector3d(1, 2, 3), reloaded.Position);
            Assert.True(reloaded.UseTerrainPaging);
            Assert.Equal(4u, reloaded.Sampling);
            Assert.Equal(2, reloaded.Textures.Count);
            Assert.Equal("n2", reloaded.Textures[1].Normal);
            Assert.Equal(12.5, reloaded.Textures[0].Size);
            Assert.Single(reloaded.Blends);
            Assert.Equal(2.5, reloaded.Blends[0].MinHeight);
            Assert.Equal(5, reloaded.Blends[0].FadeDistance);
        }

        [Fact]
        public void Polyline_PointsAndHeightRoundTrip()
        {
            var geometry = new Geometry { Type = GeometryType.Polyline };
            var polyline = new Polyline { Height = 2.5 };
            polyline.Points.Add(new Vector2d(0, 0));
            polyline.Points.Add(new Vector2d(1, 0.5));
            geometry.PolylineShape.Add(polyline);

            var reloaded = ReloadGeometry(geometry);
            Assert.Equal(GeometryType.Polyline, reloaded.Type);
            Assert.Equal(2.5, reloaded.PolylineShape.Single().Height);
            Assert.Equal(new[] { new Vector2d(0, 0), new Vector2d(1, 0.5) }, reloaded.PolylineShape.Single().Points);
        }

        [Fact]
        public void Shapes_RoundTripThroughGeometry()
        {
            var cylinder = ReloadGeometry(new Geometry
            {
                Type = GeometryType.Cylinder, CylinderShape = new Cylinder { Radius = 0.15, Length = 0.7 },
            });
            Assert.Equal(0.15, cylinder.CylinderShape!.Radius);
            Assert.Equal(0.7, cylinder.CylinderShape.Length);

            var plane = ReloadGeometry(new Geometry
            {
                Type = GeometryType.Plane, PlaneShape = new Plane { Normal = new Vector3d(0, 1, 0), Size = new Vector2d(3, 4) },
            });
            Assert.Equal(new Vector3d(0, 1, 0), plane.PlaneShape!.Normal);
            Assert.Equal(new Vector2d(3, 4), plane.PlaneShape.Size);

            var image = ReloadGeometry(new Geometry
            {
                Type = GeometryType.Image,
                ImageShapeData = new ImageShape { Uri = "i.png", Scale = 0.25, Threshold = 180, Height = 3, Granularity = 2 },
            });
            Assert.Equal(0.25, image.ImageShapeData!.Scale);
            Assert.Equal(180, image.ImageShapeData.Threshold);
            Assert.Equal(2, image.ImageShapeData.Granularity);
        }
    }
}
