// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - Joint.hh

#nullable enable

using System.Collections.Generic;
using System.Linq;
using SDFormat.Math;

namespace SDFormat
{
    /// <summary>
    /// Description of a joint connecting two links within a model.
    /// </summary>
    public class Joint : SdfNamedPosedElement
    {
        /// <summary>Type of joint (revolute, prismatic, etc.).</summary>
        public JointType Type { get; set; } = JointType.Invalid;

        /// <summary>Name of the parent link or frame.</summary>
        public string ParentName { get; set; } = string.Empty;

        /// <summary>Name of the child link or frame.</summary>
        public string ChildName { get; set; } = string.Empty;

        /// <summary>Primary joint axis.</summary>
        public JointAxis? Axis { get; set; }

        /// <summary>Secondary joint axis (for revolute2 and universal).</summary>
        public JointAxis? Axis2 { get; set; }

        /// <summary>Screw thread pitch (for screw joints).</summary>
        public double ScrewThreadPitch { get; set; }

        /// <summary>Thread pitch (deprecated, use ScrewThreadPitch).</summary>
        public double ThreadPitch { get; set; }

        /// <summary>Gearbox ratio (for gearbox joints).</summary>
        public double GearboxRatio { get; set; }

        /// <summary>Gearbox reference body (for gearbox joints).</summary>
        public string GearboxReferenceBody { get; set; } = string.Empty;

        /// <summary>Whether to provide feedback for this joint.</summary>
        public bool ProvideFeedback { get; set; }

        /// <summary>Physics engine-specific parameters for this joint.</summary>
        public JointPhysics? PhysicsSettings { get; set; }

        /// <summary>Sensors attached to this joint.</summary>
        public List<Sensor> Sensors { get; } = new();

        /// <summary>Get the primary or secondary axis by index (0 or 1).</summary>
        public JointAxis? GetAxis(int index)
        {
            return index switch
            {
                0 => Axis,
                1 => Axis2,
                _ => null,
            };
        }

        /// <summary>Set the primary or secondary axis by index (0 or 1).</summary>
        public void SetAxis(int index, JointAxis axis)
        {
            switch (index)
            {
                case 0: Axis = axis; break;
                case 1: Axis2 = axis; break;
            }
        }

        /// <summary>Number of sensors.</summary>
        public int SensorCount => Sensors.Count;

        /// <summary>Get sensor by index.</summary>
        public Sensor? SensorByIndex(int index) =>
            index >= 0 && index < Sensors.Count ? Sensors[index] : null;

        /// <summary>Get sensor by name.</summary>
        public Sensor? SensorByName(string name) =>
            Sensors.FirstOrDefault(s => s.Name == name);

        /// <summary>Check if a sensor with the given name exists.</summary>
        public bool SensorNameExists(string name) =>
            Sensors.Any(s => s.Name == name);

        /// <summary>Add a sensor.</summary>
        public bool AddSensor(Sensor sensor)
        {
            if (SensorNameExists(sensor.Name)) return false;
            Sensors.Add(sensor);
            return true;
        }

        /// <summary>Clear all sensors.</summary>
        public void ClearSensors() => Sensors.Clear();

        /// <summary>Load from an SDF element.</summary>
        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;

            var nameAttr = sdf.GetAttribute("name");
            if (nameAttr != null) Name = nameAttr.GetAsString();

            var typeAttr = sdf.GetAttribute("type");
            if (typeAttr != null)
            {
                Type = typeAttr.GetAsString().ToLowerInvariant() switch
                {
                    "ball" => JointType.Ball,
                    "continuous" => JointType.Continuous,
                    "fixed" => JointType.Fixed,
                    "gearbox" => JointType.Gearbox,
                    "prismatic" => JointType.Prismatic,
                    "revolute" => JointType.Revolute,
                    "revolute2" => JointType.Revolute2,
                    "screw" => JointType.Screw,
                    "universal" => JointType.Universal,
                    _ => JointType.Invalid,
                };
            }

            var parent = sdf.FindElement("parent");
            if (parent?.Value != null) ParentName = parent.Value.GetAsString();

            var child = sdf.FindElement("child");
            if (child?.Value != null) ChildName = child.Value.GetAsString();

            var poseElem = sdf.FindElement("pose");
            // A <pose relative_to='frame'/> without text is a zero pose in that frame.
            if (poseElem != null)
            {
                if (poseElem.Value != null)
                    RawPose = poseElem.Value.Pose3dValue;
                var relTo = poseElem.GetAttribute("relative_to");
                if (relTo != null) PoseRelativeTo = relTo.GetAsString();
            }

            if (sdf.HasElement("axis"))
            {
                Axis = new JointAxis();
                errors.AddRange(Axis.Load(sdf.FindElement("axis")!));
            }

            if (sdf.HasElement("axis2"))
            {
                Axis2 = new JointAxis();
                errors.AddRange(Axis2.Load(sdf.FindElement("axis2")!));
            }

            // Load sensors
            var sensorElem = sdf.FindElement("sensor");
            while (sensorElem != null)
            {
                var sensor = new Sensor();
                errors.AddRange(sensor.Load(sensorElem));
                Sensors.Add(sensor);
                sensorElem = sensorElem.GetNextElement("sensor");
            }

            // Screw thread pitch
            var screwPitch = sdf.FindElement("screw_thread_pitch");
            if (screwPitch?.Value != null) ScrewThreadPitch = screwPitch.Value.DoubleValue;
            var threadPitch = sdf.FindElement("thread_pitch");
            if (threadPitch?.Value != null) ThreadPitch = threadPitch.Value.DoubleValue;

            // Gearbox parameters
            var gearboxRatio = sdf.FindElement("gearbox_ratio");
            if (gearboxRatio?.Value != null) GearboxRatio = gearboxRatio.Value.DoubleValue;
            var gearboxRefBody = sdf.FindElement("gearbox_reference_body");
            if (gearboxRefBody?.Value != null) GearboxReferenceBody = gearboxRefBody.Value.GetAsString();

            // Physics
            if (sdf.HasElement("physics"))
            {
                PhysicsSettings = new JointPhysics();
                errors.AddRange(PhysicsSettings.Load(sdf.FindElement("physics")!));
            }

            // Provide feedback (can be under <physics> or standalone)
            var provideFeedback = sdf.FindElement("provide_feedback");
            if (provideFeedback?.Value != null) ProvideFeedback = provideFeedback.Value.BoolValue;

            return errors;
        }

        /// <summary>Convert to an SDF element.</summary>
        public Element ToElement()
        {
            var elem = new Element { Name = "joint" };
            elem.AddAttribute("name", "string", "", true);
            elem.GetAttribute("name")!.SetFromString(Name);

            string typeStr = Type switch
            {
                JointType.Ball => "ball",
                JointType.Continuous => "continuous",
                JointType.Fixed => "fixed",
                JointType.Gearbox => "gearbox",
                JointType.Prismatic => "prismatic",
                JointType.Revolute => "revolute",
                JointType.Revolute2 => "revolute2",
                JointType.Screw => "screw",
                JointType.Universal => "universal",
                _ => "invalid",
            };
            elem.AddAttribute("type", "string", "", true);
            elem.GetAttribute("type")!.SetFromString(typeStr);

            InsertPoseElement(elem);

            elem.AddValueElement("parent", ParentName);
            elem.AddValueElement("child", ChildName);

            if (Axis != null)
                elem.InsertElement(Axis.ToElement(0));
            if (Axis2 != null)
                elem.InsertElement(Axis2.ToElement(1));

            foreach (var sensor in Sensors)
                elem.InsertElement(sensor.ToElement());

            // The thread pitch and gearbox parameters are always meaningful for their joint type;
            // for other types they are written only when set, so nothing Load() read is lost.
            if (Type == JointType.Screw || ScrewThreadPitch != 0.0)
                elem.AddValueElement("screw_thread_pitch", ScrewThreadPitch);
            if (ThreadPitch != 0.0)
                elem.AddValueElement("thread_pitch", ThreadPitch);

            if (Type == JointType.Gearbox || GearboxRatio != 0.0)
                elem.AddValueElement("gearbox_ratio", GearboxRatio);
            if (!string.IsNullOrEmpty(GearboxReferenceBody))
                elem.AddValueElement("gearbox_reference_body", GearboxReferenceBody);

            if (PhysicsSettings != null)
                elem.InsertElement(PhysicsSettings.ToElement());

            if (ProvideFeedback)
                elem.AddValueElement("provide_feedback", true);

            return elem;
        }
    }

    /// <summary>Physics engine-specific parameters for a joint.</summary>
    public class JointPhysics : SdfElement
    {
        /// <summary>Whether to provide feedback.</summary>
        public bool ProvideFeedback { get; set; }

        // Simbody
        /// <summary>Whether the joint must be a loop joint (Simbody).</summary>
        public bool SimbodyMustBeLoopJoint { get; set; }

        // ODE
        /// <summary>Whether to use CFM damping (ODE).</summary>
        public bool OdeCfmDamping { get; set; }

        /// <summary>Whether to use implicit spring damper (ODE).</summary>
        public bool OdeImplicitSpringDamper { get; set; }

        /// <summary>Fudge factor (ODE).</summary>
        public double OdeFudgeFactor { get; set; }

        /// <summary>CFM value (ODE).</summary>
        public double OdeCfm { get; set; }

        /// <summary>ERP value (ODE).</summary>
        public double OdeErp { get; set; } = 0.2;

        /// <summary>Bounce coefficient (ODE).</summary>
        public double OdeBounce { get; set; }

        /// <summary>Maximum force (ODE).</summary>
        public double OdeMaxForce { get; set; }

        /// <summary>Velocity (ODE).</summary>
        public double OdeVelocity { get; set; }

        // ODE limit params
        /// <summary>Limit CFM (ODE).</summary>
        public double OdeLimitCfm { get; set; }

        /// <summary>Limit ERP (ODE).</summary>
        public double OdeLimitErp { get; set; } = 0.2;

        // ODE suspension
        /// <summary>Suspension CFM (ODE).</summary>
        public double OdeSuspensionCfm { get; set; }

        /// <summary>Suspension ERP (ODE).</summary>
        public double OdeSuspensionErp { get; set; } = 0.2;

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;

            var provideFeedback = sdf.FindElement("provide_feedback");
            if (provideFeedback?.Value != null) ProvideFeedback = provideFeedback.Value.BoolValue;

            // Simbody
            var simbody = sdf.FindElement("simbody");
            if (simbody != null)
            {
                var mustBeLoop = simbody.FindElement("must_be_loop_joint");
                if (mustBeLoop?.Value != null) SimbodyMustBeLoopJoint = mustBeLoop.Value.BoolValue;
            }

            // ODE
            var ode = sdf.FindElement("ode");
            if (ode != null)
            {
                var cfmDamping = ode.FindElement("cfm_damping");
                if (cfmDamping?.Value != null) OdeCfmDamping = cfmDamping.Value.BoolValue;
                var implicitSpring = ode.FindElement("implicit_spring_damper");
                if (implicitSpring?.Value != null) OdeImplicitSpringDamper = implicitSpring.Value.BoolValue;
                var fudge = ode.FindElement("fudge_factor");
                if (fudge?.Value != null) OdeFudgeFactor = fudge.Value.DoubleValue;
                var cfm = ode.FindElement("cfm");
                if (cfm?.Value != null) OdeCfm = cfm.Value.DoubleValue;
                var erp = ode.FindElement("erp");
                if (erp?.Value != null) OdeErp = erp.Value.DoubleValue;
                var bounce = ode.FindElement("bounce");
                if (bounce?.Value != null) OdeBounce = bounce.Value.DoubleValue;
                var maxForce = ode.FindElement("max_force");
                if (maxForce?.Value != null) OdeMaxForce = maxForce.Value.DoubleValue;
                var vel = ode.FindElement("velocity");
                if (vel?.Value != null) OdeVelocity = vel.Value.DoubleValue;

                var limit = ode.FindElement("limit");
                if (limit != null)
                {
                    var limitCfm = limit.FindElement("cfm");
                    if (limitCfm?.Value != null) OdeLimitCfm = limitCfm.Value.DoubleValue;
                    var limitErp = limit.FindElement("erp");
                    if (limitErp?.Value != null) OdeLimitErp = limitErp.Value.DoubleValue;
                }

                var suspension = ode.FindElement("suspension");
                if (suspension != null)
                {
                    var susCfm = suspension.FindElement("cfm");
                    if (susCfm?.Value != null) OdeSuspensionCfm = susCfm.Value.DoubleValue;
                    var susErp = suspension.FindElement("erp");
                    if (susErp?.Value != null) OdeSuspensionErp = susErp.Value.DoubleValue;
                }
            }

            return errors;
        }

        /// <summary>
        /// Convert to an SDF element. The physics element is written whenever this object exists;
        /// its parameters only when they differ from the SDF defaults.
        /// </summary>
        public Element ToElement()
        {
            var elem = new Element { Name = "physics" };

            if (ProvideFeedback)
                elem.AddValueElement("provide_feedback", true);

            if (SimbodyMustBeLoopJoint)
            {
                var simbody = new Element { Name = "simbody" };
                simbody.AddValueElement("must_be_loop_joint", true);
                elem.InsertElement(simbody);
            }

            var ode = new Element { Name = "ode" };
            if (OdeCfmDamping)
                ode.AddValueElement("cfm_damping", true);
            if (OdeImplicitSpringDamper)
                ode.AddValueElement("implicit_spring_damper", true);
            if (OdeFudgeFactor != 0.0)
                ode.AddValueElement("fudge_factor", OdeFudgeFactor);
            if (OdeCfm != 0.0)
                ode.AddValueElement("cfm", OdeCfm);
            if (OdeErp != 0.2)
                ode.AddValueElement("erp", OdeErp);
            if (OdeBounce != 0.0)
                ode.AddValueElement("bounce", OdeBounce);
            if (OdeMaxForce != 0.0)
                ode.AddValueElement("max_force", OdeMaxForce);
            if (OdeVelocity != 0.0)
                ode.AddValueElement("velocity", OdeVelocity);

            if (OdeLimitCfm != 0.0 || OdeLimitErp != 0.2)
            {
                var limit = new Element { Name = "limit" };
                if (OdeLimitCfm != 0.0)
                    limit.AddValueElement("cfm", OdeLimitCfm);
                if (OdeLimitErp != 0.2)
                    limit.AddValueElement("erp", OdeLimitErp);
                ode.InsertElement(limit);
            }

            if (OdeSuspensionCfm != 0.0 || OdeSuspensionErp != 0.2)
            {
                var suspension = new Element { Name = "suspension" };
                if (OdeSuspensionCfm != 0.0)
                    suspension.AddValueElement("cfm", OdeSuspensionCfm);
                if (OdeSuspensionErp != 0.2)
                    suspension.AddValueElement("erp", OdeSuspensionErp);
                ode.InsertElement(suspension);
            }

            if (ode.Children.Count > 0)
                elem.InsertElement(ode);

            return elem;
        }
    }
}
