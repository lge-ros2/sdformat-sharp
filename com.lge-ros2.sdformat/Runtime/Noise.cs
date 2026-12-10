// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - Noise.hh

#nullable enable

using System.Collections.Generic;

namespace SDFormat
{
    /// <summary>
    /// A noise model, used by sensors to add noise to readings.
    /// </summary>
    public class Noise : SdfElement
    {
        /// <summary>Type of noise model.</summary>
        public NoiseType Type { get; set; } = NoiseType.None;

        /// <summary>Mean of the Gaussian noise distribution.</summary>
        public double Mean { get; set; }

        /// <summary>Standard deviation of the Gaussian noise distribution.</summary>
        public double StdDev { get; set; }

        /// <summary>Mean of the noise bias.</summary>
        public double BiasMean { get; set; }

        /// <summary>Standard deviation of the noise bias.</summary>
        public double BiasStdDev { get; set; }

        /// <summary>Precision of quantized noise output.</summary>
        public double Precision { get; set; }

        /// <summary>Standard deviation of the dynamic bias.</summary>
        public double DynamicBiasStdDev { get; set; }

        /// <summary>Correlation time of the dynamic bias in seconds.</summary>
        public double DynamicBiasCorrelationTime { get; set; }

        /// <summary>Load from an SDF element.</summary>
        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;

            // The type is an attribute in noise.sdf, but the noise of a camera or lidar carries it
            // as a <type> child.
            var typeStr = sdf.GetAttribute("type")?.GetAsString();
            if (typeStr == null)
                typeStr = sdf.FindElement("type")?.Value?.GetAsString();
            if (typeStr != null)
                Type = ParseType(typeStr);

            var mean = sdf.FindElement("mean");
            if (mean?.Value != null) Mean = mean.Value.DoubleValue;
            var stddev = sdf.FindElement("stddev");
            if (stddev?.Value != null) StdDev = stddev.Value.DoubleValue;
            var bm = sdf.FindElement("bias_mean");
            if (bm?.Value != null) BiasMean = bm.Value.DoubleValue;
            var bs = sdf.FindElement("bias_stddev");
            if (bs?.Value != null) BiasStdDev = bs.Value.DoubleValue;
            var prec = sdf.FindElement("precision");
            if (prec?.Value != null) Precision = prec.Value.DoubleValue;
            var dynStdDev = sdf.FindElement("dynamic_bias_stddev");
            if (dynStdDev?.Value != null) DynamicBiasStdDev = dynStdDev.Value.DoubleValue;
            var dynCorr = sdf.FindElement("dynamic_bias_correlation_time");
            if (dynCorr?.Value != null) DynamicBiasCorrelationTime = dynCorr.Value.DoubleValue;

            return errors;
        }

        private static NoiseType ParseType(string type) => type switch
        {
            "gaussian" => NoiseType.Gaussian,
            "gaussian_quantized" => NoiseType.GaussianQuantized,
            _ => NoiseType.None,
        };

        private string TypeString => Type switch
        {
            NoiseType.Gaussian => "gaussian",
            NoiseType.GaussianQuantized => "gaussian_quantized",
            _ => "none",
        };

        /// <summary>True if all fields have the same values as in <paramref name="other"/>.</summary>
        public bool Equals(Noise? other) =>
            other != null &&
            Type == other.Type &&
            Mean == other.Mean &&
            StdDev == other.StdDev &&
            BiasMean == other.BiasMean &&
            BiasStdDev == other.BiasStdDev &&
            Precision == other.Precision &&
            DynamicBiasStdDev == other.DynamicBiasStdDev &&
            DynamicBiasCorrelationTime == other.DynamicBiasCorrelationTime;

        /// <summary>True if this is a default noise (type none, all values zero).</summary>
        public bool IsDefault => Equals(new Noise());

        /// <summary>
        /// Convert to an SDF element (noise.sdf): the type attribute and all noise parameters,
        /// like libsdformat's Noise::ToElement().
        /// </summary>
        public Element ToElement()
        {
            var elem = new Element { Name = "noise" };
            elem.AddAttribute("type", "string", "none", true);
            elem.GetAttribute("type")!.SetFromString(TypeString);
            elem.AddValueElement("mean", Mean);
            elem.AddValueElement("stddev", StdDev);
            elem.AddValueElement("bias_mean", BiasMean);
            elem.AddValueElement("bias_stddev", BiasStdDev);
            elem.AddValueElement("dynamic_bias_stddev", DynamicBiasStdDev);
            elem.AddValueElement("dynamic_bias_correlation_time", DynamicBiasCorrelationTime);
            elem.AddValueElement("precision", Precision);
            return elem;
        }

        /// <summary>
        /// Convert to the &lt;noise&gt; of a camera or lidar. Those have their own description in the spec:
        /// the type is a &lt;type&gt; child instead of an attribute and only mean and stddev are defined,
        /// like libsdformat's Camera/Lidar::ToElement(). The other parameters are written only when they
        /// are set, so that no loaded field is lost.
        /// </summary>
        internal Element ToCameraLidarElement()
        {
            var elem = new Element { Name = "noise" };
            elem.AddValueElement("type", TypeString);
            elem.AddValueElement("mean", Mean);
            elem.AddValueElement("stddev", StdDev);
            if (BiasMean != 0) elem.AddValueElement("bias_mean", BiasMean);
            if (BiasStdDev != 0) elem.AddValueElement("bias_stddev", BiasStdDev);
            if (DynamicBiasStdDev != 0) elem.AddValueElement("dynamic_bias_stddev", DynamicBiasStdDev);
            if (DynamicBiasCorrelationTime != 0)
                elem.AddValueElement("dynamic_bias_correlation_time", DynamicBiasCorrelationTime);
            if (Precision != 0) elem.AddValueElement("precision", Precision);
            return elem;
        }
    }
}
