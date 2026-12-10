// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// SemanticPose and the pose-relative-to graph. The model/world fixtures and the expected numbers are ported from
// libsdformat's test/integration/frame.cc (DOMFrame.LoadModelFramesRelativeTo, ...RelativeToJoint,
// LoadWorldFramesRelativeTo, the Invalid* cases) and test/sdf/placement_frame.sdf.

using System.Linq;
using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public class SemanticPoseTests
    {
        private const double HalfPi = System.Math.PI / 2;

        private static Root Load(string body)
        {
            var root = new Root();
            var errors = root.LoadSdfString($"<sdf version='1.9'>{body}</sdf>");
            Assert.True(errors.Count == 0, string.Join("; ", errors.Select(e => e.ToString())));
            return root;
        }

        private static Model LoadModel(string modelXml) => Load(modelXml).StandaloneModel!;

        private static World LoadWorld(string worldXml) => Load(worldXml).Worlds[0];

        private static void AssertPose(Pose3d expected, Pose3d actual, double eps = 1e-9)
        {
            Assert.InRange(actual.Position.X, expected.Position.X - eps, expected.Position.X + eps);
            Assert.InRange(actual.Position.Y, expected.Position.Y - eps, expected.Position.Y + eps);
            Assert.InRange(actual.Position.Z, expected.Position.Z - eps, expected.Position.Z + eps);
            var q = expected.Rotation;
            var r = actual.Rotation;
            var dot = q.W * r.W + q.X * r.X + q.Y * r.Y + q.Z * r.Z;
            Assert.True(System.Math.Abs(System.Math.Abs(dot) - 1.0) < eps,
                $"rotation differs: expected {q}, actual {r}");
        }

        private static Pose3d Resolve(SemanticPose pose, string resolveTo = "")
        {
            var errors = pose.Resolve(out var result, resolveTo);
            Assert.True(errors.Count == 0, string.Join("; ", errors.Select(e => e.ToString())));
            return result;
        }

        private static Pose3d P(double x, double y, double z, double roll = 0, double pitch = 0, double yaw = 0) =>
            new Pose3d(x, y, z, roll, pitch, yaw);

        // ---- model_frame_relative_to.sdf ----

        private const string ModelFrames = @"
<model name='model_frame_relative_to'>
  <link name='L'><pose>1 0 0 0 0 0</pose></link>
  <frame name='F0'><pose>0 1 0 0 0 0</pose></frame>
  <frame name='F1' attached_to='L'><pose>0 0 1 0 0 0</pose></frame>
  <frame name='F2' attached_to='L'><pose relative_to=''>0 0 2 0 0 0</pose></frame>
  <frame name='F3'><pose relative_to='L'>0 0 3 0 0 0</pose></frame>
  <frame name='F4'><pose relative_to='F3'/></frame>
</model>";

        [Fact]
        public void ModelFrames_ResolveToTheirOwnRelativeToFrame_GiveTheRawPose()
        {
            var model = LoadModel(ModelFrames);
            var graph = model.BuildPoseRelativeToGraph(out var errors);
            Assert.Empty(errors);

            AssertPose(P(0, 1, 0), Resolve(graph.SemanticPoseOf("F0"), "__model__"));
            AssertPose(P(0, 1, 0), Resolve(graph.SemanticPoseOf("F0")));
            AssertPose(P(0, 0, 1), Resolve(graph.SemanticPoseOf("F1"), "L"));
            AssertPose(P(0, 0, 2), Resolve(graph.SemanticPoseOf("F2"), "L"));
            AssertPose(P(0, 0, 3), Resolve(graph.SemanticPoseOf("F3"), "L"));
            AssertPose(Pose3d.Zero, Resolve(graph.SemanticPoseOf("F4"), "F3"));
        }

        [Fact]
        public void ModelFrames_ResolveToTheModelFrame()
        {
            var model = LoadModel(ModelFrames);
            var graph = model.BuildPoseRelativeToGraph(out _);

            AssertPose(P(1, 0, 0), Resolve(graph.SemanticPoseOf("L"), "__model__"));
            AssertPose(P(0, 1, 0), Resolve(graph.SemanticPoseOf("F0"), "__model__"));
            AssertPose(P(1, 0, 1), Resolve(graph.SemanticPoseOf("F1"), "__model__"));
            AssertPose(P(1, 0, 1), Resolve(graph.SemanticPoseOf("F1")));
            AssertPose(P(1, 0, 2), Resolve(graph.SemanticPoseOf("F2"), "__model__"));
            AssertPose(P(1, 0, 3), Resolve(graph.SemanticPoseOf("F3"), "__model__"));
            AssertPose(P(1, 0, 3), Resolve(graph.SemanticPoseOf("F4"), "__model__"));
            AssertPose(P(1, 0, 3), Resolve(graph.SemanticPoseOf("F4")));
        }

        [Fact]
        public void ModelFrames_ResolveToAnotherEntity()
        {
            var model = LoadModel(ModelFrames);
            var graph = model.BuildPoseRelativeToGraph(out _);

            // F0 sits at (0,1,0) in the model, L at (1,0,0): F0 in L is (-1,1,0).
            AssertPose(P(-1, 1, 0), Resolve(graph.SemanticPoseOf("F0"), "L"));
            // The link in F0 is the inverse.
            AssertPose(P(1, -1, 0), Resolve(graph.SemanticPoseOf("L"), "F0"));
            AssertPose(Pose3d.Zero, Resolve(graph.SemanticPoseOf("F3"), "F4"));
        }

        // ---- model_frame_relative_to_joint.sdf ----

        private const string ModelJoint = @"
<model name='model_frame_relative_to_joint'>
  <link name='P'>
    <pose>1 0 0 0 0 0</pose>
    <collision name='P1'><pose>0 0 10 0 0 0</pose><geometry><sphere><radius>0.5</radius></sphere></geometry></collision>
    <visual name='vP1'><pose>0 0 10 0 0 0</pose><geometry><sphere><radius>0.5</radius></sphere></geometry></visual>
  </link>
  <link name='C'>
    <pose>2 0 0 0 1.5707963267948966 0</pose>
    <collision name='P'><pose relative_to='P'>0 0 12 0 0 0</pose><geometry><sphere><radius>0.5</radius></sphere></geometry></collision>
    <collision name='J'><pose relative_to='J'>0 0 13 0 0 0</pose><geometry><sphere><radius>0.5</radius></sphere></geometry></collision>
    <visual name='vF3'><pose relative_to='F3'>0 0 14 0 0 0</pose><geometry><sphere><radius>0.5</radius></sphere></geometry></visual>
  </link>
  <joint name='J' type='fixed'>
    <pose>0 3 0 0 -1.5707963267948966 0</pose>
    <parent>P</parent>
    <child>C</child>
  </joint>
  <frame name='F1'><pose relative_to='P'>0 0 1 0 0 0</pose></frame>
  <frame name='F2'><pose relative_to='C'>0 0 2 0 0 0</pose></frame>
  <frame name='F3'><pose relative_to='J'>0 0 3 0 1.5707963267948966 0</pose></frame>
  <frame name='F4'><pose relative_to='F3'>0 0 4 0 -1.5707963267948966 0</pose></frame>
</model>";

        [Fact]
        public void ModelJoint_EntitiesResolveToTheModelFrame()
        {
            var graph = LoadModel(ModelJoint).BuildPoseRelativeToGraph(out var errors);
            Assert.Empty(errors);

            AssertPose(P(1, 0, 0), Resolve(graph.SemanticPoseOf("P"), "__model__"));
            AssertPose(P(1, 0, 1), Resolve(graph.SemanticPoseOf("F1"), "__model__"));
            AssertPose(P(2, 0, 0, 0, HalfPi, 0), Resolve(graph.SemanticPoseOf("C"), "__model__"));
            AssertPose(P(4, 0, 0, 0, HalfPi, 0), Resolve(graph.SemanticPoseOf("F2"), "__model__"));
            AssertPose(P(2, 3, 0), Resolve(graph.SemanticPoseOf("J"), "__model__"));
            AssertPose(P(2, 3, 3, 0, HalfPi, 0), Resolve(graph.SemanticPoseOf("F3"), "__model__"));
            AssertPose(P(6, 3, 3), Resolve(graph.SemanticPoseOf("F4"), "__model__"));
        }

        [Fact]
        public void ModelJoint_DefaultResolveToDiffersByKind()
        {
            var graph = LoadModel(ModelJoint).BuildPoseRelativeToGraph(out _);

            // Links and frames resolve to the model frame by default ...
            Assert.Equal("__model__", graph.SemanticPoseOf("P").DefaultResolveTo);
            Assert.Equal("__model__", graph.SemanticPoseOf("F1").DefaultResolveTo);
            AssertPose(P(1, 0, 1), Resolve(graph.SemanticPoseOf("F1")));
            AssertPose(P(2, 3, 3, 0, HalfPi, 0), Resolve(graph.SemanticPoseOf("F3")));
            AssertPose(P(6, 3, 3), Resolve(graph.SemanticPoseOf("F4")));
            // ... a joint to its child link.
            Assert.Equal("C", graph.SemanticPoseOf("J").DefaultResolveTo);
            AssertPose(P(0, 3, 0, 0, -HalfPi, 0), Resolve(graph.SemanticPoseOf("J")));
        }

        [Fact]
        public void ModelJoint_EntitiesResolveToTheirRelativeToFrame_GiveTheRawPose()
        {
            var graph = LoadModel(ModelJoint).BuildPoseRelativeToGraph(out _);

            AssertPose(P(1, 0, 0), Resolve(graph.SemanticPoseOf("P"), "__model__"));
            AssertPose(P(2, 0, 0, 0, HalfPi, 0), Resolve(graph.SemanticPoseOf("C"), "__model__"));
            AssertPose(P(0, 3, 0, 0, -HalfPi, 0), Resolve(graph.SemanticPoseOf("J"), "C"));
            AssertPose(P(0, 0, 1), Resolve(graph.SemanticPoseOf("F1"), "P"));
            AssertPose(P(0, 0, 2), Resolve(graph.SemanticPoseOf("F2"), "C"));
            AssertPose(P(0, 0, 3, 0, HalfPi, 0), Resolve(graph.SemanticPoseOf("F3"), "J"));
            AssertPose(P(0, 0, 4, 0, -HalfPi, 0), Resolve(graph.SemanticPoseOf("F4"), "F3"));
        }

        [Fact]
        public void ModelJoint_PoseOfCollisionsAndVisualsFollowTheirRelativeTo()
        {
            var model = LoadModel(ModelJoint);
            var graph = model.BuildPoseRelativeToGraph(out _);
            var c = model.LinkByName("C")!;
            var p = model.LinkByName("P")!;

            // A collision of P without relative_to is relative to P itself.
            var p1 = p.CollisionByName("P1")!;
            var p1Pose = graph.SemanticPoseOf(p1.RawPose, p1.PoseRelativeTo, "P");
            AssertPose(P(0, 0, 10), Resolve(p1Pose));
            AssertPose(P(1, 0, 10), Resolve(p1Pose, "__model__"));

            // The collision "P" of link C is relative_to link P, but defaults to resolving to its parent link C.
            var cp = c.CollisionByName("P")!;
            Assert.Equal("P", cp.PoseRelativeTo);
            var cpPose = graph.SemanticPoseOf(cp.RawPose, cp.PoseRelativeTo, "C");
            AssertPose(P(1, 0, 12), Resolve(cpPose, "__model__"));
            // Resolved to its parent link C, the same pose is the model-frame pose seen from C.
            var cInModel = Resolve(graph.SemanticPoseOf("C"), "__model__");
            AssertPose(cInModel.Inverse() * P(1, 0, 12), Resolve(cpPose));

            // The collision relative_to the joint J.
            var cj = c.CollisionByName("J")!;
            var cjPose = graph.SemanticPoseOf(cj.RawPose, cj.PoseRelativeTo, "C");
            Assert.Equal("J", cj.PoseRelativeTo);
            // J is at (2,3,0) with identity rotation in the model; 13 along z.
            AssertPose(P(2, 3, 13), Resolve(cjPose, "__model__"));

            // A visual relative_to the frame F3 (defined after the link).
            var vf3 = c.VisualByName("vF3")!;
            var vf3Pose = graph.SemanticPoseOf(vf3.RawPose, vf3.PoseRelativeTo, "C");
            // F3 is at (2,3,3) with pitch 90: z of F3 points along +x of the model.
            AssertPose(P(2 + 14, 3, 3, 0, HalfPi, 0), Resolve(vf3Pose, "__model__"));
        }

        [Fact]
        public void UnnamedSemanticPose_WithoutRelativeTo_UsesTheParentAsRelativeAndDefault()
        {
            var graph = LoadModel(ModelJoint).BuildPoseRelativeToGraph(out _);
            var pose = graph.SemanticPoseOf(P(0, 0, 5), "", "P");

            Assert.Equal("P", pose.DefaultResolveTo);
            Assert.Equal(string.Empty, pose.RelativeTo);
            Assert.Equal(string.Empty, pose.Name);
            Assert.Same(graph, pose.Graph);
            AssertPose(P(0, 0, 5), Resolve(pose));
            AssertPose(P(1, 0, 5), Resolve(pose, "__model__"));
            // F1 is at (1,0,1) in the model.
            AssertPose(P(0, 0, 4), Resolve(pose, "F1"));
        }

        [Fact]
        public void SemanticPose_ResolveToUnknownFrame_ReportsPoseRelativeToInvalid()
        {
            var graph = LoadModel(ModelJoint).BuildPoseRelativeToGraph(out _);

            var errors = graph.SemanticPoseOf("F1").Resolve(out var pose, "nope");

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.PoseRelativeToInvalid, error.Code);
            Assert.Contains("unable to find unique frame with name [nope]", error.Message);
            Assert.Equal(Pose3d.Zero, pose);
        }

        [Fact]
        public void SemanticPose_OfAnUnknownName_ReportsPoseRelativeToInvalid()
        {
            var graph = LoadModel(ModelJoint).BuildPoseRelativeToGraph(out _);

            var errors = graph.SemanticPoseOf("ghost").Resolve(out _, "__model__");

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.PoseRelativeToInvalid, error.Code);
            Assert.Contains("[ghost]", error.Message);
        }

        // ---- the scope, names and nested models ----

        private const string NestedModels = @"
<model name='outer'>
  <pose>10 0 0 0 0 0</pose>
  <link name='base'><pose>0 1 0 0 0 0</pose></link>
  <model name='arm'>
    <pose relative_to='base'>0 0 1 0 0 0</pose>
    <link name='upper'><pose>0 0 0.5 0 0 0</pose></link>
    <joint name='elbow' type='revolute'>
      <parent>upper</parent><child>lower</child>
      <axis><xyz>0 1 0</xyz></axis>
    </joint>
    <link name='lower'><pose relative_to='upper'>0 0 0.5 0 0 0</pose></link>
    <frame name='tip' attached_to='lower'><pose>0 0 0.25 0 0 0</pose></frame>
    <model name='hand'>
      <pose relative_to='tip'>0 0.1 0 0 0 0</pose>
      <link name='palm'><pose>0 0 0.05 0 0 0</pose></link>
    </model>
  </model>
  <frame name='grasp' attached_to='arm::hand::palm'>
    <pose relative_to='arm::hand::palm'>0 0 0.1 0 0 0</pose>
  </frame>
</model>";

        [Fact]
        public void Graph_ListsFramesOfNestedModelsWithScopedNames()
        {
            var graph = LoadModel(NestedModels).BuildPoseRelativeToGraph(out var errors);

            Assert.Empty(errors);
            Assert.Equal("__model__", graph.ScopeContextName);
            foreach (var name in new[]
            {
                "__model__", "base", "arm", "arm::__model__", "arm::upper", "arm::lower", "arm::elbow", "arm::tip",
                "arm::hand", "arm::hand::__model__", "arm::hand::palm", "grasp",
            })
                Assert.True(graph.HasFrame(name), name);
            Assert.False(graph.HasFrame("upper"));
            Assert.False(graph.HasFrame("hand"));
            Assert.False(graph.HasFrame("outer"));
            Assert.Equal("__model__", graph.FrameNames[0]);
            Assert.Equal(12, graph.FrameNames.Count);
        }

        [Fact]
        public void NestedModels_ResolveThroughTheAliasEdgeOfTheNestedModelFrame()
        {
            var graph = LoadModel(NestedModels).BuildPoseRelativeToGraph(out _);

            AssertPose(P(0, 1, 0), Resolve(graph.SemanticPoseOf("base"), "__model__"));
            AssertPose(P(0, 1, 1), Resolve(graph.SemanticPoseOf("arm"), "__model__"));
            // arm::__model__ is the same frame as arm.
            AssertPose(P(0, 1, 1), Resolve(graph.SemanticPoseOf("arm::__model__"), "__model__"));
            AssertPose(Pose3d.Zero, Resolve(graph.SemanticPoseOf("arm::__model__"), "arm"));
            AssertPose(P(0, 1, 1.5), Resolve(graph.SemanticPoseOf("arm::upper"), "__model__"));
            // lower is relative to upper (a sibling in the nested scope).
            AssertPose(P(0, 1, 2), Resolve(graph.SemanticPoseOf("arm::lower"), "__model__"));
            AssertPose(P(0, 0, 0.5), Resolve(graph.SemanticPoseOf("arm::lower"), "arm::upper"));
            // The frame tip is attached to lower: its pose is relative to lower.
            AssertPose(P(0, 1, 2.25), Resolve(graph.SemanticPoseOf("arm::tip"), "__model__"));
            // The nested-nested model is placed relative to tip.
            AssertPose(P(0, 1.1, 2.25), Resolve(graph.SemanticPoseOf("arm::hand"), "__model__"));
            AssertPose(P(0, 1.1, 2.30), Resolve(graph.SemanticPoseOf("arm::hand::palm"), "__model__"));
        }

        [Fact]
        public void NestedModels_ReferencesAcrossScopesUseScopedNames()
        {
            var graph = LoadModel(NestedModels).BuildPoseRelativeToGraph(out _);

            // grasp is relative_to arm::hand::palm (0,1.1,2.30) + 0.1 along z.
            AssertPose(P(0, 1.1, 2.40), Resolve(graph.SemanticPoseOf("grasp"), "__model__"));
            AssertPose(P(0, 0, 0.1), Resolve(graph.SemanticPoseOf("grasp"), "arm::hand::palm"));
            Assert.Equal("arm::hand::palm", graph.SemanticPoseOf("grasp").RelativeTo);
        }

        [Fact]
        public void NestedModels_FramesOfTheNestedScopeUseTheirOwnScopeRootByDefault()
        {
            var graph = LoadModel(NestedModels).BuildPoseRelativeToGraph(out _);

            Assert.Equal("arm::__model__", graph.SemanticPoseOf("arm::upper").DefaultResolveTo);
            Assert.Equal("arm::lower", graph.SemanticPoseOf("arm::elbow").DefaultResolveTo);
            // Resolving a nested link to its default frame gives its pose in the nested model.
            AssertPose(P(0, 0, 0.5), Resolve(graph.SemanticPoseOf("arm::upper")));
            AssertPose(P(0, 0, 1), Resolve(graph.SemanticPoseOf("arm::lower")));
            // The model "arm" itself defaults to the root of the scope that holds it.
            Assert.Equal("__model__", graph.SemanticPoseOf("arm").DefaultResolveTo);
            AssertPose(P(0, 1, 1), Resolve(graph.SemanticPoseOf("arm")));
        }

        [Fact]
        public void NestedModels_ResolvePoseRelativeToRootAndResolvePose_OnTheGraph()
        {
            var graph = LoadModel(NestedModels).BuildPoseRelativeToGraph(out _);

            Assert.Empty(graph.ResolvePoseRelativeToRoot("arm::hand::palm", out var palm));
            AssertPose(P(0, 1.1, 2.30), palm);
            Assert.Empty(graph.ResolvePoseRelativeToRoot("__model__", out var root));
            AssertPose(Pose3d.Zero, root);

            Assert.Empty(graph.ResolvePose("arm::hand::palm", "arm::hand", out var inHand));
            AssertPose(P(0, 0, 0.05), inHand);
            // An empty target resolves to the scope root.
            Assert.Empty(graph.ResolvePose("arm::hand::palm", "", out var inRoot));
            AssertPose(P(0, 1.1, 2.30), inRoot);

            Assert.Single(graph.ResolvePoseRelativeToRoot("palm", out _));
            Assert.Single(graph.ResolvePose("palm", "arm", out _));
            Assert.Single(graph.ResolvePose("arm", "palm", out _));
        }

        [Fact]
        public void Model_Validate_AcceptsAWellFormedModel()
        {
            Assert.Empty(LoadModel(NestedModels).ValidatePoseRelativeToGraph());
            Assert.Empty(LoadModel(ModelFrames).ValidatePoseRelativeToGraph());
            Assert.Empty(LoadModel(ModelJoint).ValidatePoseRelativeToGraph());
        }

        // ---- placement frame ----

        [Fact]
        public void NestedModelWithPlacementFrame_IsPlacedByThePlacementFrameNotTheModelFrame()
        {
            // The nested model's raw pose (5,0,0) is the pose of its link "foot", which itself sits at (0,0,1) in the
            // nested model frame, so the nested model frame is at (5,0,-1).
            var model = LoadModel(@"
<model name='outer'>
  <link name='base'/>
  <model name='nested' placement_frame='foot'>
    <pose>5 0 0 0 0 0</pose>
    <link name='foot'><pose>0 0 1 0 0 0</pose></link>
    <link name='head'><pose>0 0 3 0 0 0</pose></link>
  </model>
</model>");
            var graph = model.BuildPoseRelativeToGraph(out var errors);

            Assert.Empty(errors);
            AssertPose(P(5, 0, -1), Resolve(graph.SemanticPoseOf("nested"), "__model__"));
            AssertPose(P(5, 0, 0), Resolve(graph.SemanticPoseOf("nested::foot"), "__model__"));
            AssertPose(P(5, 0, 2), Resolve(graph.SemanticPoseOf("nested::head"), "__model__"));
        }

        [Fact]
        public void WorldModelWithPlacementFrame_IsPlacedByThePlacementFrame()
        {
            var world = LoadWorld(@"
<world name='w'>
  <model name='m' placement_frame='foot'>
    <pose>1 2 3 0 0 0</pose>
    <link name='foot'><pose>0 0 0.5 0 0 0</pose></link>
  </model>
</world>");
            var graph = world.BuildPoseRelativeToGraph(out var errors);

            Assert.Empty(errors);
            AssertPose(P(1, 2, 2.5), Resolve(graph.SemanticPoseOf("m"), "world"));
            AssertPose(P(1, 2, 3), Resolve(graph.SemanticPoseOf("m::foot"), "world"));
        }

        [Fact]
        public void PlacementFrame_WithARotation_AppliesTheInverse()
        {
            var world = LoadWorld(@"
<world name='w'>
  <model name='m' placement_frame='side'>
    <pose>0 0 0 0 0 1.5707963267948966</pose>
    <link name='side'><pose>1 0 0 0 0 0</pose></link>
  </model>
</world>");
            var graph = world.BuildPoseRelativeToGraph(out _);

            // The placement frame (the link "side") ends up at the raw pose: rotated 90 degrees about z at the origin.
            AssertPose(P(0, 0, 0, 0, 0, HalfPi), Resolve(graph.SemanticPoseOf("m::side"), "world"));
            // The model frame is moved back by the link offset, so it is at (0,-1,0) with the same rotation.
            AssertPose(P(0, -1, 0, 0, 0, HalfPi), Resolve(graph.SemanticPoseOf("m"), "world"));
        }

        [Fact]
        public void PlacementFrame_ThatDoesNotExist_IsReported()
        {
            var model = new Model { Name = "m", PlacementFrameName = "ghost" };
            model.AddLink(new Link { Name = "l" });
            var world = new World { Name = "w" };
            world.AddModel(model);

            world.BuildPoseRelativeToGraph(out var worldErrors);
            model.BuildPoseRelativeToGraph(out var modelErrors);

            var error = Assert.Single(worldErrors);
            Assert.Equal(ErrorCode.PoseRelativeToInvalid, error.Code);
            Assert.Contains("[m::ghost]", error.Message);
            var modelError = Assert.Single(modelErrors);
            Assert.Contains("[ghost]", modelError.Message);
        }

        // ---- worlds: world_frame_relative_to.sdf ----

        private const string WorldFrames = @"
<world name='world_frame_relative_to'>
  <frame name='world_frame'/>
  <frame name='F0'><pose relative_to=''>1 0 0 0 0 0</pose></frame>
  <frame name='F1'><pose relative_to='F0'>2 0 0 0 0 0</pose></frame>
  <frame name='F1a' attached_to='F1'><pose relative_to='world'>4 0 0 0 0 0</pose></frame>
  <model name='M1'>
    <link name='L'/>
    <frame name='F0'><pose relative_to='L'>0 3 0 0 0 0</pose></frame>
  </model>
  <frame name='F2'><pose relative_to='M1'>3 0 0 0 0 0</pose></frame>
  <model name='M2'><pose relative_to=''>0 0 4 0 0 0</pose><link name='L'/></model>
  <model name='M3'><pose relative_to='M2'>0 0 5 0 0 0</pose><link name='L'/></model>
  <model name='M4'><pose relative_to='F1'>0 0 6 0 0 0</pose><link name='L'/></model>
</world>";

        [Fact]
        public void WorldFrames_ResolveToTheWorld()
        {
            var world = LoadWorld(WorldFrames);
            var graph = world.BuildPoseRelativeToGraph(out var errors);

            Assert.Empty(errors);
            Assert.Equal("world", graph.ScopeContextName);
            AssertPose(P(0, 0, 0), Resolve(graph.SemanticPoseOf("world_frame"), "world"));
            AssertPose(P(1, 0, 0), Resolve(graph.SemanticPoseOf("F0"), "world"));
            AssertPose(P(3, 0, 0), Resolve(graph.SemanticPoseOf("F1"), "world"));
            AssertPose(P(4, 0, 0), Resolve(graph.SemanticPoseOf("F1a"), "world"));
            AssertPose(P(3, 0, 0), Resolve(graph.SemanticPoseOf("F2"), "world"));
        }

        [Fact]
        public void WorldModels_ResolveThroughTheirRelativeToChain()
        {
            var graph = LoadWorld(WorldFrames).BuildPoseRelativeToGraph(out _);

            AssertPose(P(0, 0, 0), Resolve(graph.SemanticPoseOf("M1"), "world"));
            AssertPose(P(0, 0, 4), Resolve(graph.SemanticPoseOf("M2"), "world"));
            AssertPose(P(0, 0, 9), Resolve(graph.SemanticPoseOf("M3"), "world"));
            AssertPose(P(3, 0, 6), Resolve(graph.SemanticPoseOf("M4"), "world"));
            // The two models M1 and M2 both have a link L and M1 a frame F0 (same name as the world frame F0).
            AssertPose(P(0, 3, 0), Resolve(graph.SemanticPoseOf("M1::F0"), "world"));
            AssertPose(P(0, 0, 4), Resolve(graph.SemanticPoseOf("M2::L"), "world"));
            AssertPose(P(0, 0, 9), Resolve(graph.SemanticPoseOf("M3::L"), "world"));
        }

        [Fact]
        public void WorldFrames_DefaultToTheWorldFrame()
        {
            var graph = LoadWorld(WorldFrames).BuildPoseRelativeToGraph(out _);

            Assert.Equal("world", graph.SemanticPoseOf("F0").DefaultResolveTo);
            Assert.Equal("world", graph.SemanticPoseOf("M3").DefaultResolveTo);
            AssertPose(P(3, 0, 0), Resolve(graph.SemanticPoseOf("F1")));
            AssertPose(P(0, 0, 9), Resolve(graph.SemanticPoseOf("M3")));
            AssertPose(P(0, 0, 5), Resolve(graph.SemanticPoseOf("M3"), "M2"));
        }

        [Fact]
        public void World_WithJoint_ResolvesTheJointRelativeToItsChild()
        {
            var world = LoadWorld(@"
<world name='w'>
  <model name='a'><pose>1 0 0 0 0 0</pose><link name='l'/></model>
  <model name='b'><pose>0 2 0 0 0 0</pose><link name='l'/></model>
  <joint name='j' type='fixed'>
    <pose>0 0 0.5 0 0 0</pose>
    <parent>a::l</parent>
    <child>b::l</child>
  </joint>
</world>");
            var graph = world.BuildPoseRelativeToGraph(out var errors);

            Assert.Empty(errors);
            Assert.Equal("b::l", graph.SemanticPoseOf("j").DefaultResolveTo);
            AssertPose(P(0, 2, 0.5), Resolve(graph.SemanticPoseOf("j"), "world"));
            AssertPose(P(0, 0, 0.5), Resolve(graph.SemanticPoseOf("j")));
        }

        // ---- errors ----

        [Fact]
        public void Build_UnknownRelativeTo_ReportsAndLeavesTheEntityUnresolvable()
        {
            var model = LoadModel(@"
<model name='m'>
  <link name='l'/>
  <frame name='F'><pose relative_to='A'/></frame>
</model>");

            var graph = model.BuildPoseRelativeToGraph(out var errors);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.PoseRelativeToInvalid, error.Code);
            Assert.Contains("relative_to name[A] specified by frame with name[F] does not match a " +
                "nested model, link, joint, or frame name in model with name[m].", error.Message);
            // The frame exists but is not connected to the scope root.
            Assert.True(graph.HasFrame("F"));
            var resolveErrors = graph.ResolvePoseRelativeToRoot("F", out _);
            var resolveError = Assert.Single(resolveErrors);
            Assert.Equal(ErrorCode.PoseRelativeToGraphError, resolveError.Code);
            Assert.Contains("unable to find path to source vertex", resolveError.Message);
            Assert.Single(graph.Validate());
        }

        [Fact]
        public void Build_UnknownAttachedTo_ReportsFrameAttachedToInvalid()
        {
            var model = LoadModel(@"
<model name='m'>
  <link name='l'/>
  <frame name='F' attached_to='A'/>
</model>");

            model.BuildPoseRelativeToGraph(out var errors);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.FrameAttachedToInvalid, error.Code);
            Assert.Contains("attached_to name[A] specified by frame with name[F] does not match a", error.Message);
        }

        [Fact]
        public void Build_UnknownRelativeToOfAFrameWithAttachedTo_ReportsPoseRelativeToInvalid()
        {
            var model = LoadModel(@"
<model name='m'>
  <link name='l'/>
  <frame name='F' attached_to='l'><pose relative_to='A'/></frame>
</model>");

            model.BuildPoseRelativeToGraph(out var errors);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.PoseRelativeToInvalid, error.Code);
        }

        [Fact]
        public void Build_WorldEntityWithUnknownRelativeTo_NamesTheWorld()
        {
            var world = LoadWorld(@"
<world name='w'>
  <model name='M'><pose relative_to='A'/><link name='l'/></model>
</world>");

            world.BuildPoseRelativeToGraph(out var errors);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.PoseRelativeToInvalid, error.Code);
            Assert.Contains("relative_to name[A] specified by model with name[M] does not match a " +
                "model or frame name in world with name[w].", error.Message);
        }

        [Fact]
        public void Build_SelfReferencingRelativeTo_ReportsACycle()
        {
            var model = LoadModel(@"
<model name='m'>
  <link name='l'/>
  <frame name='cycle'><pose relative_to='cycle'/></frame>
</model>");

            var graph = model.BuildPoseRelativeToGraph(out var errors);

            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.PoseRelativeToCycle, error.Code);
            Assert.Contains("relative_to name[cycle] is identical to frame name[cycle], causing a graph cycle in model " +
                "with name[m].", error.Message);
            var resolveError = Assert.Single(graph.ResolvePoseRelativeToRoot("cycle", out _));
            Assert.Equal(ErrorCode.PoseRelativeToCycle, resolveError.Code);
            Assert.Contains("cycle detected, already visited vertex [cycle]", resolveError.Message);
        }

        [Fact]
        public void Resolve_MutualRelativeTo_ReportsACycleForEveryFrameOfTheLoop()
        {
            var model = LoadModel(@"
<model name='m'>
  <link name='l'/>
  <frame name='A'><pose relative_to='B'/></frame>
  <frame name='B'><pose relative_to='A'/></frame>
  <frame name='C'><pose relative_to='A'/></frame>
</model>");

            var graph = model.BuildPoseRelativeToGraph(out var buildErrors);

            Assert.Empty(buildErrors);
            foreach (var frame in new[] { "A", "B", "C" })
            {
                var errors = graph.ResolvePoseRelativeToRoot(frame, out var pose);
                Assert.Equal(ErrorCode.PoseRelativeToCycle, Assert.Single(errors).Code);
                Assert.Equal(Pose3d.Zero, pose);
            }
            Assert.Equal(3, graph.Validate().Count(e => e.Code == ErrorCode.PoseRelativeToCycle));
            Assert.Equal(3, model.ValidatePoseRelativeToGraph().Count);

            // The healthy frames are unaffected.
            Assert.Empty(graph.ResolvePoseRelativeToRoot("l", out _));
            Assert.Empty(graph.ResolvePoseRelativeToRoot("__model__", out _));
        }

        [Fact]
        public void Resolve_ACycleTargetIsAlsoReported()
        {
            var model = LoadModel(@"
<model name='m'>
  <link name='l'/>
  <frame name='A'><pose relative_to='B'/></frame>
  <frame name='B'><pose relative_to='A'/></frame>
</model>");
            var graph = model.BuildPoseRelativeToGraph(out _);

            var errors = graph.ResolvePose("l", "A", out var pose);

            Assert.Equal(ErrorCode.PoseRelativeToCycle, Assert.Single(errors).Code);
            Assert.Equal(Pose3d.Zero, pose);
        }

        [Fact]
        public void Build_DuplicateNamesInTheScope_AreReportedAndSkipped()
        {
            var model = new Model { Name = "m" };
            model.Links.Add(new Link { Name = "dup", RawPose = P(1, 0, 0) });
            model.Joints.Add(new Joint { Name = "dup", RawPose = P(0, 2, 0) });
            model.Frames.Add(new Frame { Name = "dup" });
            model.Models.Add(new Model { Name = "dup" });
            model.Frames.Add(new Frame { Name = "__model__" });

            var graph = model.BuildPoseRelativeToGraph(out var errors);

            Assert.Equal(4, errors.Count);
            Assert.All(errors, e => Assert.Equal(ErrorCode.DuplicateName, e.Code));
            Assert.Contains("Joint with non-unique name [dup] detected in model with name [m].", errors[0].Message);
            Assert.Contains("Frame with non-unique name [dup]", errors[1].Message);
            Assert.Contains("Frame with non-unique name [__model__]", errors[2].Message);
            Assert.Contains("Model with non-unique name [dup]", errors[3].Message);
            // The first one wins.
            AssertPose(P(1, 0, 0), Resolve(graph.SemanticPoseOf("dup"), "__model__"));
            Assert.Equal(2, graph.FrameNames.Count);
        }

        [Fact]
        public void Build_DuplicateNamesInTheWorld_AreReported()
        {
            var world = new World { Name = "w" };
            world.Models.Add(new Model { Name = "x" });
            world.Models.Add(new Model { Name = "x" });
            world.Joints.Add(new Joint { Name = "x" });
            world.Frames.Add(new Frame { Name = "x" });

            world.BuildPoseRelativeToGraph(out var errors);

            Assert.Equal(3, errors.Count);
            Assert.Contains("Model with non-unique name [x] detected in world with name [w].", errors[0].Message);
            Assert.Contains("Joint with non-unique name [x]", errors[1].Message);
            Assert.Contains("Frame with non-unique name [x]", errors[2].Message);
        }

        [Fact]
        public void Build_NestedModelErrors_NameTheNestedModel()
        {
            var model = LoadModel(@"
<model name='outer'>
  <link name='l'/>
  <model name='inner'>
    <link name='il'/>
    <frame name='F'><pose relative_to='missing'/></frame>
  </model>
</model>");

            model.BuildPoseRelativeToGraph(out var errors);

            var error = Assert.Single(errors);
            Assert.Contains("specified by frame with name[F]", error.Message);
            Assert.Contains("in model with name[inner].", error.Message);
        }

        [Fact]
        public void RelativeTo_OfANestedFrame_CannotReachOutOfItsScope()
        {
            // "l" lives in the outer scope; frames of the nested model only see their own scope.
            var model = LoadModel(@"
<model name='outer'>
  <link name='l'/>
  <model name='inner'>
    <link name='il'/>
    <frame name='F'><pose relative_to='l'/></frame>
  </model>
</model>");

            model.BuildPoseRelativeToGraph(out var errors);

            Assert.Equal(ErrorCode.PoseRelativeToInvalid, Assert.Single(errors).Code);
        }

        // ---- SemanticPose without a graph ----

        [Fact]
        public void SemanticPose_WithoutAGraph_ResolvesOnlyToItsOwnFrame()
        {
            var pose = new SemanticPose(P(1, 2, 3), "base");

            Assert.Equal(P(1, 2, 3), pose.RawPose);
            Assert.Equal("base", pose.RelativeTo);
            Assert.Equal(string.Empty, pose.DefaultResolveTo);
            Assert.Null(pose.Graph);

            Assert.Empty(pose.Resolve(out var raw));
            Assert.Equal(P(1, 2, 3), raw);
            Assert.Empty(pose.Resolve(out raw, "base"));
            Assert.Equal(P(1, 2, 3), raw);

            var errors = pose.Resolve(out var other, "elsewhere");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.PoseRelativeToGraphError, error.Code);
            Assert.Equal("SemanticPose has invalid pointer to PoseRelativeToGraph.", error.Message);
            Assert.Equal(Pose3d.Zero, other);
        }

        [Fact]
        public void SemanticPose_WithoutAGraphAndWithoutRelativeTo_UsesTheDefaultFrame()
        {
            var pose = new SemanticPose(P(1, 0, 0), "", "parent", null);

            Assert.Empty(pose.Resolve(out var raw, "parent"));
            Assert.Equal(P(1, 0, 0), raw);
            Assert.Empty(pose.Resolve(out raw));
            Assert.Equal(P(1, 0, 0), raw);
            Assert.Single(pose.Resolve(out _, "other"));
        }

        [Fact]
        public void SemanticPose_Properties_AreWritable()
        {
            var pose = new SemanticPose(Pose3d.Zero, "");
            pose.RawPose = P(4, 5, 6);
            pose.RelativeTo = "f";
            pose.DefaultResolveTo = "g";

            Assert.Equal(P(4, 5, 6), pose.RawPose);
            Assert.Equal("f", pose.RelativeTo);
            Assert.Equal("g", pose.DefaultResolveTo);
        }

        [Fact]
        public void SemanticPose_NamedConstructor_ReadsThePoseFromTheGraph()
        {
            var graph = LoadModel(ModelFrames).BuildPoseRelativeToGraph(out _);

            // The raw pose and relative_to arguments of a named SemanticPose are informational only.
            var pose = new SemanticPose("F0", P(99, 99, 99), "nonsense", "__model__", graph);

            Assert.Equal("F0", pose.Name);
            AssertPose(P(0, 1, 0), Resolve(pose));
        }

        [Fact]
        public void SemanticPoseOf_ExposesTheGraphEdge()
        {
            var graph = LoadModel(ModelFrames).BuildPoseRelativeToGraph(out _);

            var f3 = graph.SemanticPoseOf("F3");
            Assert.Equal("F3", f3.Name);
            Assert.Equal("L", f3.RelativeTo);
            Assert.Equal(P(0, 0, 3), f3.RawPose);
            // F1 has no relative_to, so its edge goes to the frame it is attached to.
            Assert.Equal("L", graph.SemanticPoseOf("F1").RelativeTo);
            // F0 hangs off the model frame.
            Assert.Equal("__model__", graph.SemanticPoseOf("F0").RelativeTo);
            // The scope root has no edge at all.
            Assert.Equal(string.Empty, graph.SemanticPoseOf("__model__").RelativeTo);
        }

        // ---- graphs of models built in code ----

        [Fact]
        public void CodeBuiltModel_ResolvesLikeALoadedOne()
        {
            var model = new Model { Name = "robot" };
            model.AddLink(new Link { Name = "base", RawPose = P(1, 0, 0) });
            model.AddLink(new Link { Name = "arm", RawPose = P(0, 0, 1), PoseRelativeTo = "base" });
            model.AddJoint(new Joint { Name = "shoulder", Type = JointType.Revolute, ParentName = "base", ChildName = "arm" });
            model.AddFrame(new Frame { Name = "tool", AttachedTo = "arm", RawPose = P(0.5, 0, 0) });
            model.AddFrame(new Frame { Name = "world_tool", PoseRelativeTo = "tool", RawPose = P(0, 0, 0.25) });

            var graph = model.BuildPoseRelativeToGraph(out var errors);

            Assert.Empty(errors);
            AssertPose(P(1, 0, 1), Resolve(graph.SemanticPoseOf("arm")));
            // The joint has no pose of its own: it sits at its child link.
            AssertPose(P(1, 0, 1), Resolve(graph.SemanticPoseOf("shoulder"), "__model__"));
            AssertPose(P(1.5, 0, 1), Resolve(graph.SemanticPoseOf("tool")));
            AssertPose(P(1.5, 0, 1.25), Resolve(graph.SemanticPoseOf("world_tool")));
            AssertPose(P(0.5, 0, 0.25), Resolve(graph.SemanticPoseOf("world_tool"), "arm"));
        }

        [Fact]
        public void CodeBuiltWorld_ResolvesModelsAndFrames()
        {
            var world = new World { Name = "w" };
            var model = new Model { Name = "m", RawPose = P(1, 2, 3) };
            model.AddLink(new Link { Name = "l", RawPose = P(0, 0, 1) });
            world.AddModel(model);
            world.AddFrame(new Frame { Name = "f", PoseRelativeTo = "m::l", RawPose = P(0, 1, 0) });

            var graph = world.BuildPoseRelativeToGraph(out var errors);

            Assert.Empty(errors);
            Assert.Empty(world.ValidatePoseRelativeToGraph());
            AssertPose(P(1, 2, 4), Resolve(graph.SemanticPoseOf("m::l"), "world"));
            AssertPose(P(0, 0, 1), Resolve(graph.SemanticPoseOf("m::l")));
            AssertPose(P(1, 3, 4), Resolve(graph.SemanticPoseOf("f"), "world"));
            AssertPose(P(0, 1, 0), Resolve(graph.SemanticPoseOf("f"), "m::l"));
        }

        [Fact]
        public void EmptyModelAndWorld_HaveOnlyTheScopeRoot()
        {
            var modelGraph = new Model().BuildPoseRelativeToGraph(out var modelErrors);
            var worldGraph = new World().BuildPoseRelativeToGraph(out var worldErrors);

            Assert.Empty(modelErrors);
            Assert.Empty(worldErrors);
            Assert.Equal(new[] { "__model__" }, modelGraph.FrameNames);
            Assert.Equal(new[] { "world" }, worldGraph.FrameNames);
            Assert.Empty(modelGraph.Validate());
            Assert.Empty(worldGraph.Validate());
            Assert.Equal("__model__", PoseRelativeToGraph.ModelFrameName);
            Assert.Equal("world", PoseRelativeToGraph.WorldFrameName);
        }

        [Fact]
        public void Graph_IsASnapshot_LaterDomEditsAreNotReflected()
        {
            var model = new Model { Name = "m" };
            model.AddLink(new Link { Name = "l", RawPose = P(1, 0, 0) });
            var graph = model.BuildPoseRelativeToGraph(out _);

            model.LinkByName("l")!.RawPose = P(5, 0, 0);
            model.AddLink(new Link { Name = "later" });

            AssertPose(P(1, 0, 0), Resolve(graph.SemanticPoseOf("l")));
            Assert.False(graph.HasFrame("later"));
            AssertPose(P(5, 0, 0), Resolve(model.BuildPoseRelativeToGraph(out _).SemanticPoseOf("l")));
        }
    }
}
