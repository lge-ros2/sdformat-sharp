// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Round-trip description of the world area: world components, physics, states, roads, populations,
// actors and plugins. Every field World/Actor.ToElement() writes is listed here.

using System.Linq;
using System.Text;
using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public partial class RoundTripTests
    {
        static partial void DescribeWorld(StringBuilder sb, World world, string indent)
        {
            var i = indent + "  ";

            sb.AppendLine($"{i}gravity {Num(world.Gravity)} magnetic_field {Num(world.MagneticField)} " +
                          $"wind {Num(world.WindLinearVelocity)} audio {world.AudioDevice}");

            var sph = world.SphericalCoordinatesInfo;
            if (sph != null)
                sb.AppendLine($"{i}spherical_coordinates {sph.Surface} {sph.WorldFrameOrientation} " +
                              $"lat={Num(sph.LatitudeDeg)} lon={Num(sph.LongitudeDeg)} " +
                              $"elev={Num(sph.ElevationM)} heading={Num(sph.HeadingDeg)}");

            var atmosphere = world.AtmosphereInfo;
            if (atmosphere != null)
                sb.AppendLine($"{i}atmosphere {atmosphere.Type} temperature={Num(atmosphere.Temperature.Kelvin)} " +
                              $"gradient={Num(atmosphere.TemperatureGradient)} pressure={Num(atmosphere.Pressure)}");

            var scene = world.SceneInfo;
            if (scene != null)
            {
                sb.AppendLine($"{i}scene ambient={Num(scene.Ambient)} background={Num(scene.Background)} " +
                              $"grid={scene.Grid} origin_visual={scene.OriginVisual} shadows={scene.Shadows}");
                var sky = scene.SkySettings;
                if (sky != null)
                    sb.AppendLine($"{i}  sky time={Num(sky.Time)} sunrise={Num(sky.Sunrise)} sunset={Num(sky.Sunset)} " +
                                  $"cubemap={sky.CubemapUri} clouds speed={Num(sky.CloudSpeed)} " +
                                  $"direction={Num(sky.CloudDirection.Radians)} humidity={Num(sky.CloudHumidity)} " +
                                  $"mean_size={Num(sky.CloudMeanSize)} ambient={Num(sky.CloudAmbient)}");
                var fog = scene.FogSettings;
                if (fog != null)
                    sb.AppendLine($"{i}  fog color={Num(fog.FogColor)} type={fog.FogType} start={Num(fog.Start)} " +
                                  $"end={Num(fog.End)} density={Num(fog.Density)}");
            }

            var gui = world.GuiInfo;
            if (gui != null)
            {
                sb.AppendLine($"{i}gui fullscreen={gui.Fullscreen}");
                var camera = gui.Camera;
                if (camera != null)
                {
                    sb.AppendLine($"{i}  camera {camera.Name} view_controller={camera.ViewController} " +
                                  $"projection_type={camera.ProjectionType}");
                    var track = camera.TrackVisual;
                    if (track != null)
                        sb.AppendLine($"{i}    track_visual {track.Name} min_dist={Num(track.MinDist)} " +
                                      $"max_dist={Num(track.MaxDist)} static={track.Static} " +
                                      $"use_model_frame={track.UseModelFrame} xyz={Num(track.Xyz)} " +
                                      $"inherit_yaw={track.InheritYaw}");
                }
                foreach (var plugin in gui.Plugins)
                    sb.AppendLine($"{i}  {WorldPluginLine(plugin)}");
            }

            foreach (var p in world.PhysicsProfiles)
                DescribeWorldPhysics(sb, p, i);

            foreach (var road in world.Roads)
            {
                sb.AppendLine($"{i}road {road.Name} width={Num(road.Width)} " +
                              $"points=[{string.Join("; ", road.Points.Select(pt => Num(pt)))}] material={road.RoadMaterial != null}");
            }

            foreach (var pop in world.Populations)
            {
                sb.AppendLine($"{i}population {pop.Name} model={pop.ModelName} count={pop.ModelCount} " +
                              $"distribution={pop.Distribution} rows={pop.GridRows} cols={pop.GridCols} " +
                              $"step={Num(pop.GridStep)} pose=[{Num(pop.RawPose)}]@{pop.PoseRelativeTo}");
                sb.AppendLine($"{i}  box={pop.HasBoxRegion} {Num(pop.BoxSize)} " +
                              $"cylinder={pop.HasCylinderRegion} r={Num(pop.CylinderRadius)} l={Num(pop.CylinderLength)}");
            }

            foreach (var state in world.States)
                DescribeWorldState(sb, state, i);

            foreach (var plugin in world.Plugins)
                sb.AppendLine($"{i}{WorldPluginLine(plugin)}");

            // The shared description prints uri/name/merge; the rest of an unresolved include goes here.
            foreach (var inc in world.Includes)
            {
                sb.AppendLine($"{i}include-detail {inc.Uri} static={(inc.Static.HasValue ? inc.Static.Value.ToString() : "-")} " +
                              $"placement_frame={inc.PlacementFrame ?? "-"} pose=[{Num(inc.RawPose)}]@{inc.PoseRelativeTo}");
                foreach (var plugin in inc.Plugins)
                    sb.AppendLine($"{i}  {WorldPluginLine(plugin)}");
            }
        }

        static partial void DescribeActor(StringBuilder sb, Actor actor, string indent)
        {
            var i = indent + "  ";
            sb.AppendLine($"{i}skin {actor.SkinFilename} scale={Num(actor.SkinScale)}");
            foreach (var a in actor.Animations)
                sb.AppendLine($"{i}animation {a.Name} {a.Filename} scale={Num(a.Scale)} interpolate_x={a.InterpolateX}");
            sb.AppendLine($"{i}script loop={actor.ScriptLoop} delay_start={Num(actor.ScriptDelayStart)} " +
                          $"auto_start={actor.ScriptAutoStart}");
            foreach (var t in actor.Trajectories)
            {
                sb.AppendLine($"{i}  trajectory id={t.Id} type={t.Type} tension={Num(t.Tension)}");
                foreach (var w in t.Waypoints)
                    sb.AppendLine($"{i}    waypoint time={Num(w.Time)} pose=[{Num(w.Pose)}]");
            }
            sb.AppendLine($"{i}links=[{string.Join(", ", actor.Links.Select(l => l.Name))}] " +
                          $"joints=[{string.Join(", ", actor.Joints.Select(j => j.Name))}]");
            foreach (var plugin in actor.Plugins)
                sb.AppendLine($"{i}{WorldPluginLine(plugin)}");
        }

        // ---- helpers (names are specific to this file: the other areas add their own partials) ----------

        private static string WorldPluginLine(Plugin plugin) =>
            $"plugin {plugin.Name} {plugin.Filename} " +
            $"[{string.Join("|", plugin.Contents.Select(c => c.ToString().Replace("\r", "").Replace("\n", "")))}]";

        private static void DescribeWorldPhysics(StringBuilder sb, Physics p, string i)
        {
            sb.AppendLine($"{i}physics {p.Name} default={p.IsDefault} type={p.EngineType} " +
                          $"max_step_size={Num(p.MaxStepSize)} real_time_factor={Num(p.RealTimeFactor)} " +
                          $"real_time_update_rate={Num(p.RealTimeUpdateRate)} max_contacts={p.MaxContacts}");

            var ode = p.Ode;
            if (ode != null)
                sb.AppendLine($"{i}  ode solver={ode.SolverType} iters={ode.SolverIters} sor={Num(ode.SolverSor)} " +
                              $"precon_iters={Num(ode.SolverPreconIters)} island_threads={ode.SolverIslandThreads} " +
                              $"cfm={Num(ode.ConstraintsCfm)} erp={Num(ode.ConstraintsErp)} " +
                              $"max_correcting_vel={Num(ode.ConstraintsContactMaxCorrectingVel)} " +
                              $"surface_layer={Num(ode.ConstraintsContactSurfaceLayer)}");

            var bullet = p.BulletEngine;
            if (bullet != null)
                sb.AppendLine($"{i}  bullet solver={bullet.SolverType} iters={bullet.SolverIters} sor={Num(bullet.SolverSor)} " +
                              $"min_step_size={Num(bullet.SolverMinStepSize)} cfm={Num(bullet.ConstraintsCfm)} " +
                              $"erp={Num(bullet.ConstraintsErp)} surface_layer={Num(bullet.ConstraintsContactSurfaceLayer)} " +
                              $"split_impulse={bullet.ConstraintsSplitImpulse} " +
                              $"split_threshold={Num(bullet.ConstraintsSplitImpulsePenetrationThreshold)}");

            var simbody = p.SimbodyEngine;
            if (simbody != null)
                sb.AppendLine($"{i}  simbody accuracy={Num(simbody.Accuracy)} " +
                              $"max_transient_velocity={Num(simbody.MaxTransientVelocity)} " +
                              $"stiffness={Num(simbody.ContactStiffness)} dissipation={Num(simbody.ContactDissipation)} " +
                              $"plastic_coef={Num(simbody.ContactPlasticCoefRestitution)} " +
                              $"plastic_vel={Num(simbody.ContactPlasticImpactVelocity)} " +
                              $"static_friction={Num(simbody.ContactStaticFriction)} " +
                              $"dynamic_friction={Num(simbody.ContactDynamicFriction)} " +
                              $"viscous_friction={Num(simbody.ContactViscousFriction)} " +
                              $"capture_vel={Num(simbody.ContactOverrideImpactCaptureVelocity)} " +
                              $"stiction_vel={Num(simbody.ContactOverrideStictionTransitionVelocity)}");

            var dart = p.DartEngine;
            if (dart != null)
                sb.AppendLine($"{i}  dart solver={dart.Solver} collision_detector={dart.CollisionDetector}");
        }

        private static void DescribeWorldState(StringBuilder sb, State state, string i)
        {
            sb.AppendLine($"{i}state world_name={state.WorldName} sim_time={Num(state.SimTime)} " +
                          $"wall_time={Num(state.WallTime)} real_time={Num(state.RealTime)} iterations={state.Iterations}");
            foreach (var inserted in state.Insertions)
                sb.AppendLine($"{i}  insertion {inserted.Name} " +
                              $"{inserted.GetAttribute("name")?.GetAsString()}");
            foreach (var deleted in state.Deletions)
                sb.AppendLine($"{i}  deletion {deleted}");
            foreach (var model in state.ModelStates)
                DescribeWorldModelState(sb, model, i + "  ");
            foreach (var light in state.LightStates)
                sb.AppendLine($"{i}  light_state {light.Name} {Pose(light)}");
        }

        private static void DescribeWorldModelState(StringBuilder sb, ModelState model, string i)
        {
            sb.AppendLine($"{i}model_state {model.Name} {Pose(model)} scale={Num(model.Scale)}");
            foreach (var joint in model.JointStates)
                sb.AppendLine($"{i}  joint_state {joint.Name} angles=[{string.Join(", ", joint.Angles.Select(a => Num(a)))}]");
            foreach (var link in model.LinkStates)
            {
                sb.AppendLine($"{i}  link_state {link.Name} {Pose(link)} velocity=[{Num(link.Velocity)}] " +
                              $"acceleration=[{Num(link.Acceleration)}] wrench=[{Num(link.Wrench)}]");
                foreach (var collision in link.CollisionStates)
                    sb.AppendLine($"{i}    collision_state {collision.Name} {Pose(collision)}");
            }
            foreach (var frame in model.FrameStates)
                sb.AppendLine($"{i}  frame_state {frame.Name} attached_to={frame.AttachedTo} {Pose(frame)}");
            foreach (var nested in model.ModelStates)
                DescribeWorldModelState(sb, nested, i + "  ");
        }
    }
}
