// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Round-trip descriptions for the link / collision / visual / surface / material area. Every field that
// Link, AudioSource, Collision, Visual, Surface (and its parts), Material and Pbr write in ToElement() is
// listed here.

using System.Collections.Generic;
using System.Linq;
using System.Text;
using SDFormat;
using SDFormat.Math;

namespace SDFormat.Tests
{
    public partial class RoundTripTests
    {
        static partial void DescribeLink(StringBuilder sb, Link link, string indent)
        {
            var i = indent + "  ";
            sb.AppendLine($"{i}link-flags gravity={link.EnableGravity} wind={link.EnableWind} " +
                $"kinematic={link.Kinematic} self_collide={link.SelfCollide} must_be_base={link.MustBeBaseLink} " +
                $"decay_linear={Num(link.VelocityDecayLinear)} decay_angular={Num(link.VelocityDecayAngular)}");

            var inertial = link.Inertial;
            sb.AppendLine($"{i}inertial auto={link.AutoInertia} density={(link.Density.HasValue ? Num(link.Density.Value) : "none")} " +
                $"mass={Num(inertial.Mass)} pose=[{Num(inertial.Pose)}] " +
                $"ixx={Num(inertial.Ixx)} iyy={Num(inertial.Iyy)} izz={Num(inertial.Izz)} " +
                $"ixy={Num(inertial.Ixy)} ixz={Num(inertial.Ixz)} iyz={Num(inertial.Iyz)}");
            sb.AppendLine($"{i}auto-inertia-params {LinkFlatten(link.AutoInertiaParams)}");
            sb.AppendLine($"{i}fluid-added-mass " +
                (link.FluidAddedMass == null ? "none" : string.Join(" ", link.FluidAddedMass.Select(v => Num(v)))));

            sb.AppendLine($"{i}battery name={link.BatteryName} voltage={Num(link.BatteryVoltage)}");
            sb.AppendLine($"{i}audio-sink {link.HasAudioSink}");
            foreach (var a in link.AudioSources)
            {
                sb.AppendLine($"{i}audio-source uri={a.Uri} pitch={Num(a.Pitch)} gain={Num(a.Gain)} loop={a.Loop} " +
                    $"inner={Num(a.InnerAngle)} outer={Num(a.OuterAngle)} falloff={Num(a.Falloff)} " +
                    $"contacts=[{string.Join(",", a.ContactSurfaces)}]");
            }

            foreach (var e in link.ParticleEmitters)
                sb.AppendLine($"{i}particle-emitter {LinkFlatten(e)}");
            foreach (var p in link.Projectors)
                sb.AppendLine($"{i}projector {LinkFlatten(p)}");
        }

        static partial void DescribeVisual(StringBuilder sb, Visual visual, string indent)
        {
            var i = indent + "  ";
            sb.AppendLine($"{i}visual-flags cast_shadows={visual.CastShadows} transparency={Num(visual.Transparency)} " +
                $"visibility_flags={visual.VisibilityFlags} has_laser_retro={visual.HasLaserRetro} " +
                $"laser_retro={Num(visual.LaserRetro)} meta_layer={visual.MetaLayer}");
            foreach (var plugin in visual.Plugins)
            {
                sb.AppendLine($"{i}plugin {plugin.Name} {plugin.Filename} " +
                    string.Join(" ", plugin.Contents.Select(c => LinkFlatten(c))));
            }
            LinkDescribeMaterial(sb, visual.MaterialInfo, i);
        }

        static partial void DescribeCollision(StringBuilder sb, Collision collision, string indent)
        {
            var i = indent + "  ";
            sb.AppendLine($"{i}collision-flags density={Num(collision.Density)} laser_retro={Num(collision.LaserRetro)} " +
                $"max_contacts={collision.MaxContacts}");
            sb.AppendLine($"{i}auto-inertia-params {LinkFlatten(collision.AutoInertiaParams)}");
            LinkDescribeSurface(sb, collision.SurfaceInfo, i);
        }

        // ---- Surface -------------------------------------------------------------------------------------

        private static void LinkDescribeSurface(StringBuilder sb, Surface? surface, string indent)
        {
            if (surface == null)
            {
                sb.AppendLine($"{indent}surface none");
                return;
            }

            sb.AppendLine($"{indent}surface");
            var i = indent + "  ";

            var b = surface.BounceInfo;
            sb.AppendLine(b == null
                ? $"{i}bounce none"
                : $"{i}bounce restitution={Num(b.RestitutionCoefficient)} threshold={Num(b.Threshold)}");

            var f = surface.FrictionInfo;
            if (f == null)
            {
                sb.AppendLine($"{i}friction none");
            }
            else
            {
                sb.AppendLine($"{i}friction");
                var o = f.Ode;
                sb.AppendLine(o == null
                    ? $"{i}  ode none"
                    : $"{i}  ode mu={Num(o.Mu)} mu2={Num(o.Mu2)} fdir1={Num(o.Fdir1)} slip1={Num(o.Slip1)} slip2={Num(o.Slip2)}");
                var bu = f.Bullet;
                sb.AppendLine(bu == null
                    ? $"{i}  bullet none"
                    : $"{i}  bullet friction={Num(bu.Friction)} friction2={Num(bu.Friction2)} fdir1={Num(bu.Fdir1)} " +
                      $"rolling={Num(bu.RollingFriction)}");
                var t = f.TorsionalFriction;
                sb.AppendLine(t == null
                    ? $"{i}  torsional none"
                    : $"{i}  torsional coefficient={Num(t.Coefficient)} use_patch_radius={t.UsePatchRadius} " +
                      $"patch_radius={Num(t.PatchRadius)} surface_radius={Num(t.SurfaceRadius)} ode_slip={Num(t.OdeSlip)}");
            }

            var c = surface.ContactInfo;
            if (c == null)
            {
                sb.AppendLine($"{i}contact none");
            }
            else
            {
                sb.AppendLine($"{i}contact collide_bitmask={c.CollideBitmask} " +
                    $"category_bitmask={(c.CategoryBitmask.HasValue ? c.CategoryBitmask.Value.ToString() : "none")} " +
                    $"collide_without_contact={c.CollideWithoutContact} cwc_bitmask={c.CollideWithoutContactBitmask} " +
                    $"poissons_ratio={Num(c.PoissonsRatio)} elastic_modulus={Num(c.ElasticModulus)}");
                var o = c.OdeParams;
                sb.AppendLine(o == null
                    ? $"{i}  ode none"
                    : $"{i}  ode soft_cfm={Num(o.SoftCfm)} soft_erp={Num(o.SoftErp)} kp={Num(o.Kp)} kd={Num(o.Kd)} " +
                      $"max_vel={Num(o.MaxVel)} min_depth={Num(o.MinDepth)}");
                var bu = c.BulletParams;
                sb.AppendLine(bu == null
                    ? $"{i}  bullet none"
                    : $"{i}  bullet soft_cfm={Num(bu.SoftCfm)} soft_erp={Num(bu.SoftErp)} kp={Num(bu.Kp)} kd={Num(bu.Kd)} " +
                      $"split_impulse={bu.SplitImpulse} threshold={Num(bu.SplitImpulsePenetrationThreshold)}");
            }

            var s = surface.SoftContact;
            sb.AppendLine(s == null
                ? $"{i}soft_contact none"
                : $"{i}soft_contact dart bone_attachment={Num(s.BoneAttachment)} stiffness={Num(s.Stiffness)} " +
                  $"damping={Num(s.Damping)} flesh_mass_fraction={Num(s.FleshMassFraction)}");
        }

        // ---- Material ------------------------------------------------------------------------------------

        private static void LinkDescribeMaterial(StringBuilder sb, Material? m, string indent)
        {
            if (m == null)
            {
                sb.AppendLine($"{indent}material none");
                return;
            }

            sb.AppendLine($"{indent}material ambient={Num(m.Ambient)} diffuse={Num(m.Diffuse)} " +
                $"specular={Num(m.Specular)} emissive={Num(m.Emissive)} shininess={Num(m.Shininess)} " +
                $"render_order={Num(m.RenderOrder)} lighting={m.Lighting} double_sided={m.DoubleSided}");
            sb.AppendLine($"{indent}  script uri={m.ScriptUri} name={m.ScriptName}");
            sb.AppendLine($"{indent}  shader {m.Shader} normal_map={m.NormalMap}");

            if (m.PbrMaterial == null)
            {
                sb.AppendLine($"{indent}  pbr none");
                return;
            }

            sb.AppendLine($"{indent}  pbr");
            foreach (var type in new[] { PbrWorkflowType.Metal, PbrWorkflowType.Specular })
            {
                var w = m.PbrMaterial.GetWorkflow(type);
                if (w == null)
                {
                    sb.AppendLine($"{indent}    {type} none");
                    continue;
                }
                sb.AppendLine($"{indent}    {type} albedo={w.AlbedoMap} normal={w.NormalMap} normal_type={w.NormalMapType} " +
                    $"environment={w.EnvironmentMap} ao={w.AmbientOcclusionMap} emissive={w.EmissiveMap} " +
                    $"light={w.LightMap} uv_set={w.LightMapTexCoordSet}");
                if (type == PbrWorkflowType.Metal)
                {
                    sb.AppendLine($"{indent}      roughness_map={w.RoughnessMap} roughness={Num(w.Roughness)} " +
                        $"metalness_map={w.MetalnessMap} metalness={Num(w.Metalness)}");
                }
                else
                {
                    sb.AppendLine($"{indent}      specular_map={w.SpecularMap} glossiness_map={w.GlossinessMap} " +
                        $"glossiness={Num(w.Glossiness)}");
                }
            }
        }

        // ---- Raw elements --------------------------------------------------------------------------------

        /// <summary>Attributes, values and children of a raw element as one line, for raw-element comparisons.</summary>
        private static string LinkFlatten(Element? e)
        {
            if (e == null)
                return "none";
            var sb = new StringBuilder();
            LinkFlatten(sb, e);
            return sb.ToString();
        }

        private static void LinkFlatten(StringBuilder sb, Element e)
        {
            sb.Append(e.Name);
            foreach (var a in e.Attributes.Where(a => a.IsSet))
                sb.Append($" @{a.Key}={a.GetAsString()}");
            var value = e.Value != null && e.Value.IsSet ? e.Value.GetAsString().Trim() : "";
            if (value.Length > 0)
                sb.Append($"={value}");
            if (e.Children.Count > 0)
            {
                sb.Append('{');
                foreach (var child in e.Children)
                {
                    LinkFlatten(sb, child);
                    sb.Append(';');
                }
                sb.Append('}');
            }
        }
    }
}
