// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Round-trip descriptions for the model / joint / light / geometry area. Every field that
// Model, Joint, JointAxis, JointPhysics, Light and the geometry shapes write in ToElement() is listed here.

using System.Linq;
using System.Text;
using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public partial class RoundTripTests
    {
        static partial void DescribeModel(StringBuilder sb, Model model, string indent)
        {
            sb.AppendLine($"{indent}  model-flags static={model.Static} self_collide={model.SelfCollide} " +
                $"allow_auto_disable={model.AllowAutoDisable} enable_wind={model.EnableWind} " +
                $"canonical_link={model.CanonicalLinkName} placement_frame={model.PlacementFrameName}");
            foreach (var g in model.Grippers)
                sb.AppendLine($"{indent}  gripper {g.Name} palm={g.PalmLink} links={string.Join(",", g.GripperLinks)} " +
                    $"grasp_check={g.GraspCheckMinContactCount}/{g.GraspCheckAttachSteps}/{g.GraspCheckDetachSteps}");
        }

        static partial void DescribeJoint(StringBuilder sb, Joint joint, string indent)
        {
            var i = indent + "  ";
            DescribeAxis(sb, "axis", joint.Axis, i);
            DescribeAxis(sb, "axis2", joint.Axis2, i);
            sb.AppendLine($"{i}joint-params screw_thread_pitch={Num(joint.ScrewThreadPitch)} " +
                $"thread_pitch={Num(joint.ThreadPitch)} gearbox_ratio={Num(joint.GearboxRatio)} " +
                $"gearbox_reference_body={joint.GearboxReferenceBody} provide_feedback={joint.ProvideFeedback}");

            var p = joint.PhysicsSettings;
            if (p == null)
            {
                sb.AppendLine($"{i}physics none");
            }
            else
            {
                sb.AppendLine($"{i}physics provide_feedback={p.ProvideFeedback} " +
                    $"simbody_loop={p.SimbodyMustBeLoopJoint} cfm_damping={p.OdeCfmDamping} " +
                    $"implicit_spring_damper={p.OdeImplicitSpringDamper} fudge={Num(p.OdeFudgeFactor)} " +
                    $"cfm={Num(p.OdeCfm)} erp={Num(p.OdeErp)} bounce={Num(p.OdeBounce)} " +
                    $"max_force={Num(p.OdeMaxForce)} velocity={Num(p.OdeVelocity)} " +
                    $"limit_cfm={Num(p.OdeLimitCfm)} limit_erp={Num(p.OdeLimitErp)} " +
                    $"suspension_cfm={Num(p.OdeSuspensionCfm)} suspension_erp={Num(p.OdeSuspensionErp)}");
            }

            foreach (var s in joint.Sensors)
                sb.AppendLine($"{i}joint-sensor {s.Name} {s.Type}");
        }

        private static void DescribeAxis(StringBuilder sb, string label, JointAxis? a, string indent)
        {
            if (a == null)
                return;
            sb.AppendLine($"{indent}{label}-detail expressed_in={a.XyzExpressedIn} " +
                $"damping={Num(a.Damping)} friction={Num(a.Friction)} " +
                $"spring_reference={Num(a.SpringReference)} spring_stiffness={Num(a.SpringStiffness)} " +
                $"lower={Num(a.Lower)} upper={Num(a.Upper)} effort={Num(a.Effort)} " +
                $"velocity={Num(a.MaxVelocity)} stiffness={Num(a.Stiffness)} dissipation={Num(a.Dissipation)}");
            if (a.Mimic != null)
                sb.AppendLine($"{indent}{label}-mimic joint={a.Mimic.Joint} axis={a.Mimic.Axis} " +
                    $"multiplier={Num(a.Mimic.Multiplier)} offset={Num(a.Mimic.Offset)} reference={Num(a.Mimic.Reference)}");
        }

        static partial void DescribeLight(StringBuilder sb, Light light, string indent)
        {
            sb.AppendLine($"{indent}  light-params cast_shadows={light.CastShadows} light_on={light.LightOn} " +
                $"visualize={light.Visualize} intensity={Num(light.Intensity)} direction={Num(light.Direction)} " +
                $"diffuse={Num(light.Diffuse)} specular={Num(light.Specular)}");
            sb.AppendLine($"{indent}  light-attenuation range={Num(light.AttenuationRange)} " +
                $"constant={Num(light.ConstantAttenuationFactor)} linear={Num(light.LinearAttenuationFactor)} " +
                $"quadratic={Num(light.QuadraticAttenuationFactor)}");
            sb.AppendLine($"{indent}  light-spot inner={Num(light.SpotInnerAngle.Radians)} " +
                $"outer={Num(light.SpotOuterAngle.Radians)} falloff={Num(light.SpotFalloff)}");
        }

        static partial void DescribeGeometry(StringBuilder sb, Geometry geometry, string indent)
        {
            var i = indent + "  ";
            switch (geometry.Type)
            {
                case GeometryType.Box when geometry.BoxShape != null:
                    sb.AppendLine($"{i}box size={Num(geometry.BoxShape.Size)}");
                    break;
                case GeometryType.Sphere when geometry.SphereShape != null:
                    sb.AppendLine($"{i}sphere radius={Num(geometry.SphereShape.Radius)}");
                    break;
                case GeometryType.Cylinder when geometry.CylinderShape != null:
                    sb.AppendLine($"{i}cylinder radius={Num(geometry.CylinderShape.Radius)} length={Num(geometry.CylinderShape.Length)}");
                    break;
                case GeometryType.Capsule when geometry.CapsuleShape != null:
                    sb.AppendLine($"{i}capsule radius={Num(geometry.CapsuleShape.Radius)} length={Num(geometry.CapsuleShape.Length)}");
                    break;
                case GeometryType.Cone when geometry.ConeShape != null:
                    sb.AppendLine($"{i}cone radius={Num(geometry.ConeShape.Radius)} length={Num(geometry.ConeShape.Length)}");
                    break;
                case GeometryType.Ellipsoid when geometry.EllipsoidShape != null:
                    sb.AppendLine($"{i}ellipsoid radii={Num(geometry.EllipsoidShape.Radii)}");
                    break;
                case GeometryType.Plane when geometry.PlaneShape != null:
                    sb.AppendLine($"{i}plane normal={Num(geometry.PlaneShape.Normal)} " +
                        $"size={Num(geometry.PlaneShape.Size.X)} {Num(geometry.PlaneShape.Size.Y)}");
                    break;
                case GeometryType.Mesh when geometry.MeshShape != null:
                {
                    var m = geometry.MeshShape;
                    sb.AppendLine($"{i}mesh uri={m.Uri} submesh={m.Submesh} center={m.CenterSubmesh} " +
                        $"scale={Num(m.Scale)} optimization={m.OptimizationStr}");
                    if (m.ConvexDecomp != null)
                        sb.AppendLine($"{i}  convex_decomposition max_hulls={m.ConvexDecomp.MaxConvexHulls} " +
                            $"voxel_resolution={m.ConvexDecomp.VoxelResolution}");
                    break;
                }
                case GeometryType.Heightmap when geometry.HeightmapShape != null:
                {
                    var h = geometry.HeightmapShape;
                    sb.AppendLine($"{i}heightmap uri={h.Uri} size={Num(h.Size)} pos={Num(h.Position)} " +
                        $"use_terrain_paging={h.UseTerrainPaging} sampling={h.Sampling}");
                    foreach (var t in h.Textures)
                        sb.AppendLine($"{i}  texture diffuse={t.Diffuse} normal={t.Normal} size={Num(t.Size)}");
                    foreach (var b in h.Blends)
                        sb.AppendLine($"{i}  blend min_height={Num(b.MinHeight)} fade_dist={Num(b.FadeDistance)}");
                    break;
                }
                case GeometryType.Polyline:
                    foreach (var p in geometry.PolylineShape)
                        sb.AppendLine($"{i}polyline height={Num(p.Height)} points=" +
                            string.Join(";", p.Points.Select(v => $"{Num(v.X)} {Num(v.Y)}")));
                    break;
                case GeometryType.Image when geometry.ImageShapeData != null:
                {
                    var im = geometry.ImageShapeData;
                    sb.AppendLine($"{i}image uri={im.Uri} scale={Num(im.Scale)} threshold={im.Threshold} " +
                        $"height={Num(im.Height)} granularity={im.Granularity}");
                    break;
                }
            }
        }
    }
}
