// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - Converter.hh / Converter.cc
//
// Upgrades an SDF <sdf version="..."> Element tree to the latest supported
// spec version before any DOM class (Root, Model, Joint, ...) parses it.
// Mirrors libsdformat's declarative ".convert" rule files (sdf/<N>/<M>.convert)
// applied one version-step at a time. Supported input range: 1.3 - 1.12
// (1.0 - 1.2 is not supported; those steps are legacy and out of scope).

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SDFormat
{
    /// <summary>
    /// Converts an SDF Element tree from an older declared version up to the
    /// latest supported version, using the same declarative rule set as
    /// upstream libsdformat's Converter class.
    /// </summary>
    public static class Converter
    {
        // ---- Rule text for each version step (verbatim ports of upstream
        // sdf/<N>/<M>.convert files, with attribute quoting changed from " to '
        // so they can be embedded as plain C# verbatim strings). Steps with no
        // rule text are no-ops (upstream's corresponding .convert file is empty). ----

        private const string Rules_1_3_to_1_4 = @"
<convert name='sdf'>
  <convert name='world'>
    <convert name='physics'>
      <move>
        <from element='update_rate'/>
        <to element='real_time_update_rate'/>
      </move>
      <move>
        <from element='ode::solver::dt'/>
        <to element='max_step_size'/>
      </move>
      <move>
        <from element='bullet::dt'/>
        <to element='max_step_size'/>
      </move>
    </convert>
  </convert>
</convert>
";

        private const string Rules_1_4_to_1_5 = @"
<convert name='sdf'>

  <convert name='world'>
    <convert name='model'>
      <convert name='joint'>
        <convert name='axis'>
          <add element='use_parent_model_frame' value='true'/>
        </convert>
        <convert name='axis2'>
          <add element='use_parent_model_frame' value='true'/>
        </convert>
      </convert>
    </convert>

    <convert name='actor'>
      <rename>
        <from attribute='static'/>
        <to element='static'/>
      </rename>
    </convert>
  </convert>

  <convert name='model'>
    <convert name='joint'>
      <convert name='axis'>
        <add element='use_parent_model_frame' value='true'/>
      </convert>
      <convert name='axis2'>
        <add element='use_parent_model_frame' value='true'/>
      </convert>
    </convert>

    <convert name='actor'>
      <rename>
        <from attribute='static'/>
        <to element='static'/>
      </rename>
    </convert>
  </convert>

</convert>
";

        private const string Rules_1_5_to_1_6 = @"
<convert name='sdf'>

  <convert name='world'>
    <move>
      <from element='physics::gravity'/>
      <to element='gravity'/>
    </move>
    <move>
      <from element='physics::magnetic_field'/>
      <to element='magnetic_field'/>
    </move>
  </convert>

  <convert name='world'>
    <convert name='model'>
      <convert name='link'>
        <convert name='sensor'>
          <convert name='imu'>
            <add element='angular_velocity'/>
            <add element='linear_acceleration'/>

            <copy>
              <from element='noise::type'/>
              <to element='angular_velocity::x::noise' attribute='type'/>
            </copy>
            <copy>
              <from element='noise::type'/>
              <to element='angular_velocity::y::noise' attribute='type'/>
            </copy>
            <copy>
              <from element='noise::type'/>
              <to element='angular_velocity::z::noise' attribute='type'/>
            </copy>

            <copy>
              <from element='noise::type'/>
              <to element='linear_acceleration::x::noise' attribute='type'/>
            </copy>
            <copy>
              <from element='noise::type'/>
              <to element='linear_acceleration::y::noise' attribute='type'/>
            </copy>
            <move>
              <from element='noise::type'/>
              <to element='linear_acceleration::z::noise' attribute='type'/>
            </move>

            <copy>
              <from element='noise::rate::mean'/>
              <to element='angular_velocity::x::noise::mean'/>
            </copy>
            <copy>
              <from element='noise::rate::mean'/>
              <to element='angular_velocity::y::noise::mean'/>
            </copy>
            <move>
              <from element='noise::rate::mean'/>
              <to element='angular_velocity::z::noise::mean'/>
            </move>

            <copy>
              <from element='noise::rate::stddev'/>
              <to element='angular_velocity::x::noise::stddev'/>
            </copy>
            <copy>
              <from element='noise::rate::stddev'/>
              <to element='angular_velocity::y::noise::stddev'/>
            </copy>
            <move>
              <from element='noise::rate::stddev'/>
              <to element='angular_velocity::z::noise::stddev'/>
            </move>

            <copy>
              <from element='noise::rate::bias_mean'/>
              <to element='angular_velocity::x::noise::bias_mean'/>
            </copy>
            <copy>
              <from element='noise::rate::bias_mean'/>
              <to element='angular_velocity::y::noise::bias_mean'/>
            </copy>
            <move>
              <from element='noise::rate::bias_mean'/>
              <to element='angular_velocity::z::noise::bias_mean'/>
            </move>

            <copy>
              <from element='noise::rate::bias_stddev'/>
              <to element='angular_velocity::x::noise::bias_stddev'/>
            </copy>
            <copy>
              <from element='noise::rate::bias_stddev'/>
              <to element='angular_velocity::y::noise::bias_stddev'/>
            </copy>
            <move>
              <from element='noise::rate::bias_stddev'/>
              <to element='angular_velocity::z::noise::bias_stddev'/>
            </move>

            <copy>
              <from element='noise::accel::mean'/>
              <to element='linear_acceleration::x::noise::mean'/>
            </copy>
            <copy>
              <from element='noise::accel::mean'/>
              <to element='linear_acceleration::y::noise::mean'/>
            </copy>
            <move>
              <from element='noise::accel::mean'/>
              <to element='linear_acceleration::z::noise::mean'/>
            </move>

            <copy>
              <from element='noise::accel::stddev'/>
              <to element='linear_acceleration::x::noise::stddev'/>
            </copy>
            <copy>
              <from element='noise::accel::stddev'/>
              <to element='linear_acceleration::y::noise::stddev'/>
            </copy>
            <move>
              <from element='noise::accel::stddev'/>
              <to element='linear_acceleration::z::noise::stddev'/>
            </move>

            <copy>
              <from element='noise::accel::bias_mean'/>
              <to element='linear_acceleration::x::noise::bias_mean'/>
            </copy>
            <copy>
              <from element='noise::accel::bias_mean'/>
              <to element='linear_acceleration::y::noise::bias_mean'/>
            </copy>
            <move>
              <from element='noise::accel::bias_mean'/>
              <to element='linear_acceleration::z::noise::bias_mean'/>
            </move>

            <copy>
              <from element='noise::accel::bias_stddev'/>
              <to element='linear_acceleration::x::noise::bias_stddev'/>
            </copy>
            <copy>
              <from element='noise::accel::bias_stddev'/>
              <to element='linear_acceleration::y::noise::bias_stddev'/>
            </copy>
            <move>
              <from element='noise::accel::bias_stddev'/>
              <to element='linear_acceleration::z::noise::bias_stddev'/>
            </move>

            <remove element='noise'/>
          </convert>
        </convert>
      </convert>
    </convert>
  </convert>

  <convert name='model'>
    <convert name='link'>
      <convert name='sensor'>
        <convert name='imu'>
          <add element='angular_velocity'/>
          <add element='linear_acceleration'/>

          <copy>
            <from element='noise::type'/>
            <to element='angular_velocity::x::noise' attribute='type'/>
          </copy>
          <copy>
            <from element='noise::type'/>
            <to element='angular_velocity::y::noise' attribute='type'/>
          </copy>
          <copy>
            <from element='noise::type'/>
            <to element='angular_velocity::z::noise' attribute='type'/>
          </copy>

          <copy>
            <from element='noise::type'/>
            <to element='linear_acceleration::x::noise' attribute='type'/>
          </copy>
          <copy>
            <from element='noise::type'/>
            <to element='linear_acceleration::y::noise' attribute='type'/>
          </copy>
          <move>
            <from element='noise::type'/>
            <to element='linear_acceleration::z::noise' attribute='type'/>
          </move>

          <copy>
            <from element='noise::rate::mean'/>
            <to element='angular_velocity::x::noise::mean'/>
          </copy>
          <copy>
            <from element='noise::rate::mean'/>
            <to element='angular_velocity::y::noise::mean'/>
          </copy>
          <move>
            <from element='noise::rate::mean'/>
            <to element='angular_velocity::z::noise::mean'/>
          </move>

          <copy>
            <from element='noise::rate::stddev'/>
            <to element='angular_velocity::x::noise::stddev'/>
          </copy>
          <copy>
            <from element='noise::rate::stddev'/>
            <to element='angular_velocity::y::noise::stddev'/>
          </copy>
          <move>
            <from element='noise::rate::stddev'/>
            <to element='angular_velocity::z::noise::stddev'/>
          </move>

          <copy>
            <from element='noise::rate::bias_mean'/>
            <to element='angular_velocity::x::noise::bias_mean'/>
          </copy>
          <copy>
            <from element='noise::rate::bias_mean'/>
            <to element='angular_velocity::y::noise::bias_mean'/>
          </copy>
          <move>
            <from element='noise::rate::bias_mean'/>
            <to element='angular_velocity::z::noise::bias_mean'/>
          </move>

          <copy>
            <from element='noise::rate::bias_stddev'/>
            <to element='angular_velocity::x::noise::bias_stddev'/>
          </copy>
          <copy>
            <from element='noise::rate::bias_stddev'/>
            <to element='angular_velocity::y::noise::bias_stddev'/>
          </copy>
          <move>
            <from element='noise::rate::bias_stddev'/>
            <to element='angular_velocity::z::noise::bias_stddev'/>
          </move>

          <copy>
            <from element='noise::accel::mean'/>
            <to element='linear_acceleration::x::noise::mean'/>
          </copy>
          <copy>
            <from element='noise::accel::mean'/>
            <to element='linear_acceleration::y::noise::mean'/>
          </copy>
          <move>
            <from element='noise::accel::mean'/>
            <to element='linear_acceleration::z::noise::mean'/>
          </move>

          <copy>
            <from element='noise::accel::stddev'/>
            <to element='linear_acceleration::x::noise::stddev'/>
          </copy>
          <copy>
            <from element='noise::accel::stddev'/>
            <to element='linear_acceleration::y::noise::stddev'/>
          </copy>
          <move>
            <from element='noise::accel::stddev'/>
            <to element='linear_acceleration::z::noise::stddev'/>
          </move>

          <copy>
            <from element='noise::accel::bias_mean'/>
            <to element='linear_acceleration::x::noise::bias_mean'/>
          </copy>
          <copy>
            <from element='noise::accel::bias_mean'/>
            <to element='linear_acceleration::y::noise::bias_mean'/>
          </copy>
          <move>
            <from element='noise::accel::bias_mean'/>
            <to element='linear_acceleration::z::noise::bias_mean'/>
          </move>

          <copy>
            <from element='noise::accel::bias_stddev'/>
            <to element='linear_acceleration::x::noise::bias_stddev'/>
          </copy>
          <copy>
            <from element='noise::accel::bias_stddev'/>
            <to element='linear_acceleration::y::noise::bias_stddev'/>
          </copy>
          <move>
            <from element='noise::accel::bias_stddev'/>
            <to element='linear_acceleration::z::noise::bias_stddev'/>
          </move>

          <remove element='noise'/>
        </convert>
      </convert>
    </convert>
  </convert>
</convert>
";

        private const string Rules_1_6_to_1_7 = @"
<convert name='sdf'>

  <convert descendant_name='pose'>
    <move>
      <from attribute='frame'/>
      <to attribute='relative_to'/>
    </move>
  </convert>

  <convert descendant_name='joint'>
    <convert name='axis'>
      <map>
        <from name='use_parent_model_frame'>
          <value>true</value>
          <value>True</value>
          <value>TRUE</value>
          <value>1</value>
        </from>
        <to name='xyz/@expressed_in'>
          <value>__model__</value>
        </to>
      </map>
      <remove element='use_parent_model_frame'/>
    </convert>
    <convert name='axis2'>
      <map>
        <from name='use_parent_model_frame'>
          <value>true</value>
          <value>True</value>
          <value>TRUE</value>
          <value>1</value>
        </from>
        <to name='xyz/@expressed_in'>
          <value>__model__</value>
        </to>
      </map>
      <remove element='use_parent_model_frame'/>
    </convert>
  </convert>

</convert>
";

        private const string Rules_1_7_to_1_8 = @"
<convert name='sdf'>

  <convert name='world'>
    <convert name='model'>
      <unflatten/>
    </convert>
  </convert>

  <convert descendant_name='inertial'>
    <convert name='pose'>
      <remove_empty attribute='relative_to' />
    </convert>
  </convert>

</convert>
";


        // Fixed, ordered version chain. Steps with a null rule set are no-ops
        // (upstream's own .convert file for that step is empty).
        private static readonly (string From, string To, string? RuleXml)[] VersionChain =
        {
            ("1.3", "1.4", Rules_1_3_to_1_4),
            ("1.4", "1.5", Rules_1_4_to_1_5),
            ("1.5", "1.6", Rules_1_5_to_1_6),
            ("1.6", "1.7", Rules_1_6_to_1_7),
            ("1.7", "1.8", Rules_1_7_to_1_8),
            ("1.8", "1.9", null),
            ("1.9", "1.10", null),
            ("1.10", "1.11", null),
            ("1.11", "1.12", null),
        };

        private static readonly HashSet<string> FlattenableTags =
            new() { "frame", "joint", "link", "model", "gripper" };

        /// <summary>Convert an `&lt;sdf&gt;` Element tree in-place up to the latest supported version.</summary>
        public static List<SdfError> ConvertToLatest(Element sdfRoot) =>
            Convert(sdfRoot, SdfDocument.DefaultVersion);

        /// <summary>
        /// Convert an `&lt;sdf&gt;` Element tree in-place up to the given target version.
        /// An unknown original version, a missing version attribute, or a target that cannot
        /// be reached from the original version is reported as an error and leaves the tree
        /// untouched.
        /// </summary>
        public static List<SdfError> Convert(Element sdfRoot, string toVersion)
        {
            if (sdfRoot == null) throw new ArgumentNullException(nameof(sdfRoot));
            if (toVersion == null) throw new ArgumentNullException(nameof(toVersion));

            var errors = new List<SdfError>();

            // Not an SDF document (e.g. a bare fragment): nothing to convert.
            if (sdfRoot.Name != "sdf") return errors;

            var versionAttr = sdfRoot.GetAttribute("version");
            if (versionAttr == null)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError,
                    "Unable to determine original SDF version"));
                return errors;
            }

            string origVersion = versionAttr.GetAsString();
            if (origVersion == toVersion) return errors;

            // Locate the first step to run and the last one, before touching anything.
            int first = -1;
            int last = -1;
            for (int i = 0; i < VersionChain.Length; i++)
            {
                if (first < 0 && VersionChain[i].From == origVersion) first = i;
                if (VersionChain[i].To == toVersion) last = i;
            }

            if (first < 0 || last < first)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError,
                    $"Unable to convert from SDF version {origVersion} to {toVersion}"));
                return errors;
            }

            // Stamp the target version before converting, mirroring upstream behavior.
            versionAttr.SetFromString(toVersion);

            for (int i = first; i <= last; i++)
            {
                var ruleXml = VersionChain[i].RuleXml;
                if (ruleXml == null) continue;

                var (ruleRoot, parseErrors) = new SdfParser().Parse(ruleXml);
                errors.AddRange(parseErrors);
                if (ruleRoot != null)
                    ConvertImpl(sdfRoot, ruleRoot, null, errors);
            }

            return errors;
        }

        /// <summary>
        /// Apply an arbitrary conversion document (a root `&lt;convert&gt;` element holding
        /// rename/move/copy/map/add/remove/remove_empty/unflatten operations and nested
        /// `&lt;convert name=...&gt;` / `&lt;convert descendant_name=...&gt;` blocks) to
        /// <paramref name="elem"/> in-place. This is the equivalent of upstream's
        /// <c>Converter::Convert(errors, doc, convertDoc, config)</c>.
        /// The root convert element's own attributes are not matched against
        /// <paramref name="elem"/>; its operations apply directly to it.
        /// With <c>WarningsPolicy == Err</c>, `&lt;deprecated&gt;` entries are reported as errors.
        /// </summary>
        public static List<SdfError> Convert(Element elem, Element convertRoot, ParserConfig? config = null)
        {
            if (elem == null) throw new ArgumentNullException(nameof(elem));
            if (convertRoot == null) throw new ArgumentNullException(nameof(convertRoot));

            var errors = new List<SdfError>();
            ConvertImpl(elem, convertRoot, config, errors);
            return errors;
        }

        // ---- Core recursive engine ----

        private static void ConvertImpl(Element elem, Element convertElem, ParserConfig? config, List<SdfError> errors)
        {
            CheckDeprecation(elem, convertElem, config, errors);

            // Pass 1: recurse into nested <convert> blocks first.
            var nested = convertElem.FindElement("convert");
            while (nested != null)
            {
                var nameAttr = nested.GetAttribute("name");
                if (nameAttr != null)
                {
                    string name = nameAttr.GetAsString();
                    var e = elem.FindElement(name);
                    while (e != null)
                    {
                        ConvertImpl(e, nested, config, errors);
                        e = e.GetNextElement(name);
                    }
                }

                if (nested.GetAttribute("descendant_name") != null)
                    ConvertDescendantsImpl(elem, nested, config, errors);

                nested = nested.GetNextElement("convert");
            }

            // Pass 2: apply this level's own operations to `elem`.
            foreach (var op in convertElem.Children.ToList())
            {
                switch (op.Name)
                {
                    case "convert": break; // handled above
                    case "rename": Rename(elem, op, errors); break;
                    case "copy": Move(elem, op, true, errors); break;
                    case "move": Move(elem, op, false, errors); break;
                    case "map": Map(elem, op, errors); break;
                    case "add": Add(elem, op, errors); break;
                    case "remove": Remove(elem, op, false, errors); break;
                    case "remove_empty": Remove(elem, op, true, errors); break;
                    case "unflatten": Unflatten(elem, errors); break;
                    default:
                        // Note: like upstream, <deprecated> is not exempt here.
                        errors.Add(new SdfError(ErrorCode.ConversionError,
                            $"Unknown convert element[{op.Name}]"));
                        break;
                }
            }
        }

        private static void ConvertDescendantsImpl(Element elem, Element convertElem, ParserConfig? config, List<SdfError> errors)
        {
            var descAttr = convertElem.GetAttribute("descendant_name");
            if (descAttr == null) return;
            if (elem.Name == "plugin") return;
            if (elem.Name.Contains(':')) return;

            string descendantName = descAttr.GetAsString();
            foreach (var child in elem.Children.ToList())
            {
                if (child.Name == descendantName)
                    ConvertImpl(child, convertElem, config, errors);
                ConvertDescendantsImpl(child, convertElem, config, errors);
            }
        }

        private static void CheckDeprecation(Element elem, Element convertElem, ParserConfig? config, List<SdfError> errors)
        {
            var deprecated = convertElem.FindElement("deprecated");
            while (deprecated != null)
            {
                // Mirrors upstream: the path is walked only to print what was found; the
                // warning itself is emitted for every <deprecated> entry.
                string path = deprecated.Value?.GetAsString() ?? string.Empty;
                var tokens = path.Split('/');

                bool found = false;
                var current = elem;
                var stream = new StringBuilder();
                string prefix = string.Empty;
                for (int i = 0; i < tokens.Length && !found; i++)
                {
                    var child = current.FindElement(tokens[i]);
                    if (child != null)
                    {
                        if (stream.Length != 0)
                        {
                            stream.Append(">\n");
                            prefix += "  ";
                        }
                        stream.Append(prefix).Append('<').Append(tokens[i]);
                        current = child;
                    }
                    else
                    {
                        var attr = current.GetAttribute(tokens[i]);
                        if (attr != null)
                        {
                            stream.Append(' ').Append(tokens[i]).Append("='").Append(attr.GetAsString()).Append('\'');
                            found = true;
                        }
                    }
                }

                // Upstream routes this through ParserConfig::WarningsPolicy: only the ERR
                // policy surfaces it in the error list (WARN/LOG only print there).
                if (config != null && config.WarningsPolicy == EnforcementPolicy.Err)
                {
                    errors.Add(new SdfError(ErrorCode.Warning,
                        "Deprecated SDF Values in original file: \n" + stream + "\n"));
                }

                deprecated = deprecated.GetNextElement("deprecated");
            }
        }

        // ---- Small tree helpers ----

        // Text of an element, or null when it has none (tinyxml2's GetText()).
        private static string? TextOf(Element e)
        {
            string? text = e.Value?.GetAsString();
            return string.IsNullOrEmpty(text) ? null : text;
        }

        // Value resolution (mirrors upstream Converter::GetValue).
        private static string? GetValue(string? elementName, string? attributeName, Element elem)
        {
            if (elementName != null)
            {
                var child = elem.FindElement(elementName);
                if (child == null) return null;
                if (attributeName != null)
                    return child.GetAttribute(attributeName)?.GetAsString();
                return TextOf(child);
            }

            if (attributeName != null)
                return elem.GetAttribute(attributeName)?.GetAsString();

            return null;
        }

        private static void SetAttribute(Element elem, string name, string value)
        {
            var attr = elem.GetAttribute(name);
            if (attr == null)
            {
                elem.AddAttribute(name, "string", "", false);
                attr = elem.GetAttribute(name)!;
            }
            attr.SetFromString(value);
        }

        private static Element NewTextElement(string name, string value)
        {
            var e = new Element { Name = name };
            e.AddValue("string", "", false);
            e.Set(value);
            return e;
        }

        // Insert `newChild` right after `after` (tinyxml2's InsertAfterChild).
        private static void InsertAfter(Element parent, Element after, Element newChild)
        {
            var tail = new List<Element>();
            bool seen = false;
            foreach (var c in parent.Children)
            {
                if (seen) tail.Add(c);
                else if (ReferenceEquals(c, after)) seen = true;
            }

            foreach (var c in tail) parent.RemoveChild(c);
            parent.InsertElement(newChild);
            foreach (var c in tail) parent.InsertElement(c);
        }

        // ---- <rename> ----

        private static void Rename(Element elem, Element renameElem, List<SdfError> errors)
        {
            var fromElem = renameElem.FindElement("from");
            if (fromElem == null)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError, "No 'from' element name specified"));
                return;
            }
            var toElem = renameElem.FindElement("to");

            string? fromElemName = fromElem.GetAttribute("element")?.GetAsString();
            string? fromAttrName = fromElem.GetAttribute("attribute")?.GetAsString();

            string? value = GetValue(fromElemName, fromAttrName, elem);
            if (value == null) return; // source doesn't exist in this document: silent no-op

            string? toElemName = toElem?.GetAttribute("element")?.GetAsString();
            string? toAttrName = toElem?.GetAttribute("attribute")?.GetAsString();
            if (toElemName == null)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError, "No 'to' element name specified"));
                return;
            }

            Element replacement;
            if (toAttrName != null)
            {
                replacement = new Element { Name = toElemName };
                SetAttribute(replacement, toAttrName, value);
            }
            else
            {
                replacement = NewTextElement(toElemName, value);
            }

            if (fromElemName != null)
            {
                var oldChild = elem.FindElement(fromElemName);
                if (oldChild != null)
                {
                    InsertAfter(elem, oldChild, replacement);
                    elem.RemoveChild(oldChild);
                }
            }
            else if (fromAttrName != null)
            {
                elem.RemoveAttribute(fromAttrName);
                elem.InsertElement(replacement);
            }
        }

        // ---- <add> ----

        private static void Add(Element elem, Element addElem, List<SdfError> errors)
        {
            string? elementName = addElem.GetAttribute("element")?.GetAsString();
            string? attributeName = addElem.GetAttribute("attribute")?.GetAsString();
            string? value = addElem.GetAttribute("value")?.GetAsString();

            bool hasElement = !string.IsNullOrEmpty(elementName);
            bool hasAttribute = !string.IsNullOrEmpty(attributeName);
            if (hasElement == hasAttribute)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError,
                    "Exactly one 'element' or 'attribute' must be specified in <add>"));
                return;
            }

            if (hasAttribute)
            {
                if (value == null)
                {
                    errors.Add(new SdfError(ErrorCode.ConversionError, "No 'value' specified in <add>"));
                    return;
                }
                SetAttribute(elem, attributeName!, value);
            }
            else
            {
                elem.InsertElement(value != null
                    ? NewTextElement(elementName!, value)
                    : new Element { Name = elementName! });
            }
        }

        // ---- <remove> / <remove_empty> ----

        private static void Remove(Element elem, Element removeElem, bool onlyEmpty, List<SdfError> errors)
        {
            string? elementName = removeElem.GetAttribute("element")?.GetAsString();
            string? attributeName = removeElem.GetAttribute("attribute")?.GetAsString();

            bool hasElement = !string.IsNullOrEmpty(elementName);
            bool hasAttribute = !string.IsNullOrEmpty(attributeName);
            if (hasElement == hasAttribute)
            {
                // Upstream words this message for <remove> even when raised by <remove_empty>.
                errors.Add(new SdfError(ErrorCode.ConversionError,
                    "Exactly one 'element' or 'attribute' must be specified in <remove>"));
                return;
            }

            if (hasAttribute)
            {
                var attr = elem.GetAttribute(attributeName!);
                if (attr != null && (!onlyEmpty || attr.GetAsString().Length == 0))
                    elem.RemoveAttribute(attributeName!);
            }
            else
            {
                var child = elem.FindElement(elementName!);
                while (child != null)
                {
                    var next = child.GetNextElement(elementName!);
                    bool isEmpty = child.AttributeCount == 0 && child.Children.Count == 0 &&
                                   TextOf(child) == null;
                    if (!onlyEmpty || isEmpty)
                        elem.RemoveChild(child);
                    child = next;
                }
            }
        }

        // ---- <map> ----

        private static void Map(Element elem, Element mapElem, List<SdfError> errors)
        {
            var fromConvert = mapElem.FindElement("from");
            var toConvert = mapElem.FindElement("to");
            if (fromConvert == null)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError,
                    "<map> element requires a <from> child element."));
                return;
            }
            if (toConvert == null)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError,
                    "<map> element requires a <to> child element."));
                return;
            }

            string? fromName = fromConvert.GetAttribute("name")?.GetAsString();
            string? toName = toConvert.GetAttribute("name")?.GetAsString();
            if (string.IsNullOrEmpty(fromName))
            {
                errors.Add(new SdfError(ErrorCode.ConversionError,
                    "Map: <from> element requires a non-empty name attribute."));
                return;
            }
            if (string.IsNullOrEmpty(toName))
            {
                errors.Add(new SdfError(ErrorCode.ConversionError,
                    "Map: <to> element requires a non-empty name attribute."));
                return;
            }

            // Build the from -> to value table. When there are fewer <to> values than
            // <from> values the last <to> value is reused; for duplicate <from> values the
            // later entry wins.
            var fromValueElem = fromConvert.FindElement("value");
            var toValueElem = toConvert.FindElement("value");
            if (fromValueElem == null)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError,
                    "Map: <from> element requires at least one <value> element"));
                return;
            }
            if (toValueElem == null)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError,
                    "Map: <to> element requires at least one <value> element."));
                return;
            }

            var valueMap = new Dictionary<string, string>();
            while (true)
            {
                string? fromText = TextOf(fromValueElem);
                string? toText = TextOf(toValueElem);
                if (fromText == null)
                {
                    errors.Add(new SdfError(ErrorCode.ConversionError, "Map: from value must not be empty."));
                    return;
                }
                if (toText == null)
                {
                    errors.Add(new SdfError(ErrorCode.ConversionError, "Map: to value must not be empty."));
                    return;
                }
                valueMap[fromText] = toText;

                var nextFrom = fromValueElem.GetNextElement("value");
                if (nextFrom == null) break;
                fromValueElem = nextFrom;
                toValueElem = toValueElem.GetNextElement("value") ?? toValueElem;
            }

            // Resolve the 'from' path ("/"-separated; the leaf may be "@attribute").
            var fromTokens = fromName!.Split('/');
            var fromParent = elem;
            for (int i = 0; i < fromTokens.Length - 1; i++)
            {
                var next = fromParent.FindElement(fromTokens[i]);
                if (next == null) return; // path not present in this document: silent no-op
                fromParent = next;
            }

            string fromLeaf = fromTokens[fromTokens.Length - 1];
            if (fromLeaf.Length == 0 || fromLeaf == "@")
            {
                errors.Add(new SdfError(ErrorCode.ConversionError, "Map: <from> has invalid name attribute"));
                return;
            }

            string? fromValue = fromLeaf[0] == '@'
                ? GetValue(null, fromLeaf.Substring(1), fromParent)
                : GetValue(fromLeaf, null, fromParent);
            if (fromValue == null || !valueMap.TryGetValue(fromValue, out var toValue))
                return; // no match, no message

            // Validate the 'to' path before creating anything.
            var toTokens = toName!.Split('/');
            string toLeaf = toTokens[toTokens.Length - 1];
            bool invalid = toLeaf.Length == 0 || toLeaf == "@";
            for (int i = 0; i < toTokens.Length - 1 && !invalid; i++)
                invalid = toTokens[i].Length == 0;
            if (invalid)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError, "Map: <to> has invalid name attribute"));
                return;
            }

            var toParent = elem;
            for (int i = 0; i < toTokens.Length - 1; i++)
            {
                var next = toParent.FindElement(toTokens[i]);
                if (next == null)
                {
                    next = new Element { Name = toTokens[i] };
                    toParent.InsertElement(next);
                }
                toParent = next;
            }

            if (toLeaf[0] == '@')
            {
                SetAttribute(toParent, toLeaf.Substring(1), toValue!);
            }
            else
            {
                var leaf = toParent.FindElement(toLeaf);
                if (leaf == null)
                    toParent.InsertElement(NewTextElement(toLeaf, toValue!));
                else
                {
                    if (leaf.Value == null) leaf.AddValue("string", "", false);
                    leaf.Set(toValue!);
                }
            }
        }

        // ---- <move> / <copy> ----

        private static void Move(Element elem, Element opElem, bool copy, List<SdfError> errors)
        {
            var fromConvert = opElem.FindElement("from");
            var toConvert = opElem.FindElement("to");
            if (fromConvert == null)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError, "No 'from' element specified"));
                return;
            }
            if (toConvert == null)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError, "No 'to' element specified"));
                return;
            }

            string? fromElemStr = fromConvert.GetAttribute("element")?.GetAsString();
            string? fromAttrStr = fromConvert.GetAttribute("attribute")?.GetAsString();
            string? toElemStr = toConvert.GetAttribute("element")?.GetAsString();
            string? toAttrStr = toConvert.GetAttribute("attribute")?.GetAsString();

            if (toElemStr == null && toAttrStr == null)
            {
                errors.Add(new SdfError(ErrorCode.ConversionError,
                    "No 'to' element or attribute specified"));
                return;
            }

            // "::"-separated paths; the leaf is the element/attribute being moved.
            var fromTokens = (fromElemStr ?? fromAttrStr ?? string.Empty).Split(new[] { "::" }, StringSplitOptions.None);
            var toTokens = (toElemStr ?? toAttrStr)!.Split(new[] { "::" }, StringSplitOptions.None);

            var fromParent = elem;
            for (int i = 0; i < fromTokens.Length - 1; i++)
            {
                var next = fromParent.FindElement(fromTokens[i]);
                if (next == null) return; // path not present in this document: silent no-op
                fromParent = next;
            }
            string fromName = fromTokens[fromTokens.Length - 1];

            // Destination: an element leaf under a path, an attribute on the element
            // named by the whole path (to element + attribute), or an attribute leaf
            // under a path (to attribute only).
            bool bothGiven = toElemStr != null && toAttrStr != null;
            int pathLength = bothGiven ? toTokens.Length : toTokens.Length - 1;
            for (int i = 0; i < pathLength; i++)
            {
                if (toTokens[i].Length == 0) return;
            }

            // Like upstream, missing destination elements are created even when the
            // source turns out to be absent.
            var toParent = elem;
            for (int i = 0; i < pathLength; i++)
            {
                var next = toParent.FindElement(toTokens[i]);
                if (next == null)
                {
                    next = new Element { Name = toTokens[i] };
                    toParent.InsertElement(next);
                }
                toParent = next;
            }
            string toLeaf = toTokens[toTokens.Length - 1];
            string? toAttrName = bothGiven ? toAttrStr : (toElemStr == null ? toLeaf : null);

            if (fromElemStr != null)
            {
                var moveFrom = fromParent.FindElement(fromName);
                if (moveFrom == null) return;

                if (toAttrName == null)
                {
                    var clone = moveFrom.Clone();
                    clone.Name = toLeaf;
                    toParent.InsertElement(clone);
                }
                else
                {
                    string? value = TextOf(moveFrom);
                    if (value == null) return;
                    SetAttribute(toParent, toAttrName, value);
                }

                if (!copy)
                    fromParent.RemoveChild(moveFrom);
            }
            else if (fromAttrStr != null)
            {
                var attr = fromParent.GetAttribute(fromName);
                if (attr == null) return;
                string value = attr.GetAsString();

                if (toAttrName == null)
                    toParent.InsertElement(NewTextElement(toLeaf, value));
                else
                    SetAttribute(toParent, toAttrName, value);

                if (!copy)
                    fromParent.RemoveAttribute(fromName);
            }
        }

        // ---- <unflatten> ----
        // Reconstructs "::"-flattened submodel names (e.g. "A::B::link") back
        // into real nested <model> elements. The one genuinely non-declarative
        // operation in this DSL; ported function-for-function from upstream
        // Converter::Unflatten / FindNewModelElements / UpdatePose. Deviations
        // from upstream: SDF_ASSERT invariant violations become recoverable
        // SdfErrors instead of thrown exceptions, and a name only counts as being
        // inside a new model when it starts with "<model>::" (upstream compares the bare
        // model name as a prefix, which mis-nests e.g. a link "wheel_left" next to a
        // flattened "wheel::link" and throws std::out_of_range for names shorter than the
        // prefix).

        private static bool IsNotFlattenedElement(string name) => !FlattenableTags.Contains(name);

        // True when `value` starts with "<modelName>::".
        private static bool StartsWithModelPrefix(string value, string modelName) =>
            value.Length >= modelName.Length + 2 &&
            string.CompareOrdinal(value, 0, modelName, 0, modelName.Length) == 0 &&
            value[modelName.Length] == ':' && value[modelName.Length + 1] == ':';

        private static void UpdatePose(Element elem, int childNameIdx, string modelName, List<SdfError> errors)
        {
            var pose = elem.FindElement("pose");
            var relTo = pose?.GetAttribute("relative_to");
            if (relTo != null)
            {
                string poseRelTo = relTo.GetAsString();
                if (StartsWithModelPrefix(poseRelTo, modelName))
                    relTo.SetFromString(poseRelTo.Substring(childNameIdx));
                else
                    errors.Add(new SdfError(ErrorCode.ConversionError,
                        $"Pose attribute 'relative_to' does not start with {modelName}"));
            }

            var camera = elem.FindElement("camera");
            if (camera != null)
                UpdatePose(camera, childNameIdx, modelName, errors);
        }

        private static void Unflatten(Element elem, List<SdfError> errors)
        {
            Element? firstUnflatModel = null;
            var child = elem.GetFirstElement();
            while (child != null)
            {
                // Stop once the first newly created model is reached.
                if (ReferenceEquals(child, firstUnflatModel)) break;

                var next = child.GetNextElement();
                var nameAttr = child.GetAttribute("name");

                if (IsNotFlattenedElement(child.Name) || nameAttr == null)
                {
                    child = next;
                    continue;
                }

                string attrName = nameAttr.GetAsString();
                int found = attrName.IndexOf("::", StringComparison.Ordinal);
                if (found < 0)
                {
                    // Like upstream: recurse into the first plain model and stop scanning.
                    if (child.Name == "model")
                    {
                        Unflatten(child, errors);
                        break;
                    }

                    child = next;
                    continue;
                }

                string newModelName = attrName.Substring(0, found);
                var newModel = new Element { Name = "model" };
                newModel.AddAttribute("name", "string", "", true);
                newModel.GetAttribute("name")!.SetFromString(newModelName);

                if (FindNewModelElements(elem, newModel, found + 2, errors))
                {
                    Unflatten(newModel, errors);
                    elem.InsertElement(newModel);

                    // The new model was appended; rescan from the top.
                    next = elem.GetFirstElement();
                    firstUnflatModel ??= newModel;
                }

                child = next;
            }
        }

        private static bool FindNewModelElements(Element elem, Element newModel, int childNameIdx, List<SdfError> errors)
        {
            bool unflattenedNewModel = false;
            string newModelName = newModel.GetAttribute("name")!.GetAsString();

            var child = elem.GetFirstElement();
            while (child != null)
            {
                var next = child.GetNextElement();
                string elemName = child.Name;
                string elemAttrName = child.GetAttribute("name")?.GetAsString() ?? "";
                bool prefixMatch = StartsWithModelPrefix(elemAttrName, newModelName);

                // A <gripper> name may or may not be prefixed while its children are, so
                // it is never skipped here.
                if ((elemAttrName.Length == 0 || !prefixMatch || IsNotFlattenedElement(elemName))
                    && elemName != "gripper")
                {
                    child = next;
                    continue;
                }

                string childAttrName = "";
                if (prefixMatch)
                {
                    childAttrName = elemAttrName.Substring(childNameIdx);
                    child.GetAttribute("name")!.SetFromString(childAttrName);
                }

                // Strip the new model prefix from //pose/@relative_to.
                var poseElem = child.FindElement("pose");
                var poseRelToAttr = poseElem?.GetAttribute("relative_to");
                if (poseRelToAttr != null && StartsWithModelPrefix(poseRelToAttr.GetAsString(), newModelName))
                    poseRelToAttr.SetFromString(poseRelToAttr.GetAsString().Substring(childNameIdx));

                bool alreadyMoved = false;

                if (elemName == "frame")
                {
                    var attachedToAttr = child.GetAttribute("attached_to");
                    if (attachedToAttr != null)
                    {
                        string attachedTo = attachedToAttr.GetAsString();
                        if (StartsWithModelPrefix(attachedTo, newModelName))
                        {
                            attachedTo = attachedTo.Substring(childNameIdx);
                            attachedToAttr.SetFromString(attachedTo);

                            // <frame name="M::__model__"> becomes the model's canonical_link/pose.
                            if (childAttrName == "__model__")
                            {
                                SetAttribute(newModel, "canonical_link", attachedTo);

                                elem.RemoveChild(child);
                                if (poseElem != null)
                                {
                                    poseElem.RemoveFromParent();
                                    newModel.InsertElement(poseElem);
                                }
                                alreadyMoved = true;
                            }
                        }
                        else
                        {
                            errors.Add(new SdfError(ErrorCode.ConversionError,
                                $"Frame attribute 'attached_to' does not start with {newModelName}"));
                        }
                    }
                }
                else if (elemName == "link")
                {
                    // Strip the prefix from every //link/<element>/pose/@relative_to.
                    foreach (var e in child.Children.ToList())
                        UpdatePose(e, childNameIdx, newModelName, errors);
                }
                else if (elemName == "joint")
                {
                    StripJointPrefixes(child, childNameIdx, newModelName, errors);
                }
                else if (elemName == "gripper")
                {
                    bool hasPrefix = true;
                    var gLink = child.FindElement("gripper_link");
                    while (gLink != null)
                    {
                        string? text = TextOf(gLink);
                        if (text != null)
                        {
                            if (!StartsWithModelPrefix(text, newModelName))
                            {
                                hasPrefix = false;
                                break;
                            }
                            gLink.Set(text.Substring(childNameIdx));
                        }
                        gLink = gLink.GetNextElement("gripper_link");
                    }

                    // A gripper whose links are not in the new model stays where it is.
                    if (!hasPrefix)
                    {
                        child = next;
                        continue;
                    }

                    var palmLink = child.FindElement("palm_link");
                    string? palmText = palmLink == null ? null : TextOf(palmLink);
                    if (palmLink != null && palmText != null)
                    {
                        if (StartsWithModelPrefix(palmText, newModelName))
                            palmLink.Set(palmText.Substring(childNameIdx));
                        else
                            errors.Add(new SdfError(ErrorCode.ConversionError,
                                $"Gripper's <palm_link> value does not start with {newModelName}"));
                    }
                }

                unflattenedNewModel = true;
                if (!alreadyMoved)
                {
                    elem.RemoveChild(child);
                    newModel.InsertElement(child);
                }

                child = next;
            }

            return unflattenedNewModel;
        }

        private static void StripJointPrefixes(Element joint, int childNameIdx, string newModelName, List<SdfError> errors)
        {
            // //joint/parent and //joint/child
            foreach (var tag in new[] { "parent", "child" })
            {
                var e = joint.FindElement(tag);
                string? text = e == null ? null : TextOf(e);
                if (e == null || text == null) continue;

                if (StartsWithModelPrefix(text, newModelName))
                    e.Set(text.Substring(childNameIdx));
                else
                    errors.Add(new SdfError(ErrorCode.ConversionError,
                        $"Joint's <{tag}> value does not start with {newModelName}"));
            }

            // //joint/axis/xyz/@expressed_in and //joint/axis2/xyz/@expressed_in
            foreach (var axisName in new[] { "axis", "axis2" })
            {
                var expressedIn = joint.FindElement(axisName)?.FindElement("xyz")?.GetAttribute("expressed_in");
                if (expressedIn == null) continue;

                string value = expressedIn.GetAsString();
                if (StartsWithModelPrefix(value, newModelName))
                    expressedIn.SetFromString(value.Substring(childNameIdx));
                else
                    errors.Add(new SdfError(ErrorCode.ConversionError,
                        $"<xyz>'s attribute 'expressed_in' does not start with {newModelName}"));
            }

            // //joint/sensor/pose/@relative_to
            var sensor = joint.FindElement("sensor");
            while (sensor != null)
            {
                UpdatePose(sensor, childNameIdx, newModelName, errors);
                sensor = sensor.GetNextElement("sensor");
            }
        }
    }
}
