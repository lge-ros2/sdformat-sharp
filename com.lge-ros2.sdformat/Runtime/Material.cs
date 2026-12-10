// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - Material.hh, Pbr.hh

#nullable enable

using System.Collections.Generic;
using SDFormat.Math;

namespace SDFormat
{
    /// <summary>
    /// PBR workflow properties (metallic or specular).
    /// </summary>
    public class PbrWorkflow : SdfElement
    {
        public PbrWorkflowType Type { get; set; } = PbrWorkflowType.None;
        public string AlbedoMap { get; set; } = string.Empty;
        public string NormalMap { get; set; } = string.Empty;
        public NormalMapSpace NormalMapType { get; set; } = NormalMapSpace.Tangent;
        public string EnvironmentMap { get; set; } = string.Empty;
        public string AmbientOcclusionMap { get; set; } = string.Empty;
        public string RoughnessMap { get; set; } = string.Empty;
        public string MetalnessMap { get; set; } = string.Empty;
        public string EmissiveMap { get; set; } = string.Empty;
        public string LightMap { get; set; } = string.Empty;
        public uint LightMapTexCoordSet { get; set; }
        public double Metalness { get; set; } = 0.5;
        public double Roughness { get; set; } = 0.5;
        public string GlossinessMap { get; set; } = string.Empty;
        public double Glossiness { get; set; }
        public string SpecularMap { get; set; } = string.Empty;

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;

            var albedo = sdf.FindElement("albedo_map");
            if (albedo?.Value != null) AlbedoMap = albedo.Value.GetAsString();
            var normal = sdf.FindElement("normal_map");
            if (normal?.Value != null)
            {
                NormalMap = normal.Value.GetAsString();
                var typeAttr = normal.GetAttribute("type");
                if (typeAttr != null)
                {
                    NormalMapType = typeAttr.GetAsString().ToLowerInvariant() switch
                    {
                        "object" => NormalMapSpace.Object,
                        _ => NormalMapSpace.Tangent,
                    };
                }
            }
            var envMap = sdf.FindElement("environment_map");
            if (envMap?.Value != null) EnvironmentMap = envMap.Value.GetAsString();
            var aoMap = sdf.FindElement("ambient_occlusion_map");
            if (aoMap?.Value != null) AmbientOcclusionMap = aoMap.Value.GetAsString();
            var roughMap = sdf.FindElement("roughness_map");
            if (roughMap?.Value != null) RoughnessMap = roughMap.Value.GetAsString();
            var metalMap = sdf.FindElement("metalness_map");
            if (metalMap?.Value != null) MetalnessMap = metalMap.Value.GetAsString();
            var emissiveMap = sdf.FindElement("emissive_map");
            if (emissiveMap?.Value != null) EmissiveMap = emissiveMap.Value.GetAsString();
            var lightMap = sdf.FindElement("light_map");
            if (lightMap?.Value != null)
            {
                LightMap = lightMap.Value.GetAsString();
                var uvSet = lightMap.GetAttribute("uv_set");
                if (uvSet != null && uint.TryParse(uvSet.GetAsString(), out var uv))
                    LightMapTexCoordSet = uv;
            }
            var metalness = sdf.FindElement("metalness");
            if (metalness?.Value != null) Metalness = metalness.Value.DoubleValue;
            var roughness = sdf.FindElement("roughness");
            if (roughness?.Value != null) Roughness = roughness.Value.DoubleValue;
            var glossMap = sdf.FindElement("glossiness_map");
            if (glossMap?.Value != null) GlossinessMap = glossMap.Value.GetAsString();
            var glossiness = sdf.FindElement("glossiness");
            if (glossiness?.Value != null) Glossiness = glossiness.Value.DoubleValue;
            var specMap = sdf.FindElement("specular_map");
            if (specMap?.Value != null) SpecularMap = specMap.Value.GetAsString();

            return errors;
        }

        /// <summary>
        /// Convert to a &lt;metal&gt; or &lt;specular&gt; element, depending on <see cref="Type"/>.
        /// Only the entries that the SDF spec defines for that workflow are written.
        /// </summary>
        public Element ToElement()
        {
            var metal = Type == PbrWorkflowType.Metal;
            var elem = new Element { Name = metal ? "metal" : "specular" };

            AddMap(elem, "albedo_map", AlbedoMap);
            if (metal)
            {
                AddMap(elem, "roughness_map", RoughnessMap);
                elem.AddValueElement("roughness", Roughness);
                AddMap(elem, "metalness_map", MetalnessMap);
                elem.AddValueElement("metalness", Metalness);
            }
            else
            {
                AddMap(elem, "specular_map", SpecularMap);
                AddMap(elem, "glossiness_map", GlossinessMap);
                elem.AddValueElement("glossiness", Glossiness);
            }
            AddMap(elem, "environment_map", EnvironmentMap);
            AddMap(elem, "ambient_occlusion_map", AmbientOcclusionMap);

            if (NormalMap.Length > 0 || NormalMapType != NormalMapSpace.Tangent)
            {
                var normal = elem.AddValueElement("normal_map", NormalMap);
                normal.SetAttributeValue("type", NormalMapType == NormalMapSpace.Object ? "object" : "tangent");
            }

            AddMap(elem, "emissive_map", EmissiveMap);

            if (LightMap.Length > 0 || LightMapTexCoordSet != 0)
            {
                var light = elem.AddValueElement("light_map", LightMap);
                light.SetAttributeValue("uv_set",
                    LightMapTexCoordSet.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            return elem;
        }

        /// <summary>Write a texture map entry; maps that are not set stay out of the output.</summary>
        private static void AddMap(Element parent, string name, string value)
        {
            if (value.Length > 0)
                parent.AddValueElement(name, value);
        }
    }
    public class Pbr : SdfElement
    {
        private readonly Dictionary<PbrWorkflowType, PbrWorkflow> _workflows = new();

        public void SetWorkflow(PbrWorkflowType type, PbrWorkflow workflow)
        {
            workflow.Type = type;
            _workflows[type] = workflow;
        }

        public PbrWorkflow? GetWorkflow(PbrWorkflowType type) =>
            _workflows.TryGetValue(type, out var wf) ? wf : null;

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;

            if (sdf.HasElement("metal"))
            {
                var metal = new PbrWorkflow { Type = PbrWorkflowType.Metal };
                errors.AddRange(metal.Load(sdf.FindElement("metal")!));
                _workflows[PbrWorkflowType.Metal] = metal;
            }

            if (sdf.HasElement("specular"))
            {
                var spec = new PbrWorkflow { Type = PbrWorkflowType.Specular };
                errors.AddRange(spec.Load(sdf.FindElement("specular")!));
                _workflows[PbrWorkflowType.Specular] = spec;
            }

            return errors;
        }

        /// <summary>Convert to a &lt;pbr&gt; element holding the metal and/or specular workflow.</summary>
        public Element ToElement()
        {
            var elem = new Element { Name = "pbr" };
            if (_workflows.TryGetValue(PbrWorkflowType.Metal, out var metal))
            {
                metal.Type = PbrWorkflowType.Metal;
                elem.InsertElement(metal.ToElement());
            }
            if (_workflows.TryGetValue(PbrWorkflowType.Specular, out var specular))
            {
                specular.Type = PbrWorkflowType.Specular;
                elem.InsertElement(specular.ToElement());
            }
            return elem;
        }
    }

    /// <summary>
    /// Visual material properties, including color, shader, and PBR settings.
    /// </summary>
    public class Material : SdfElement
    {
        /// <summary>Ambient color.</summary>
        public Color Ambient { get; set; } = new(0f, 0f, 0f, 1f);

        /// <summary>Diffuse color.</summary>
        public Color Diffuse { get; set; } = new(1f, 1f, 1f, 1f);

        /// <summary>Specular color.</summary>
        public Color Specular { get; set; } = new(0f, 0f, 0f, 1f);

        /// <summary>Shininess exponent.</summary>
        public double Shininess { get; set; }

        /// <summary>Emissive color.</summary>
        public Color Emissive { get; set; } = new(0f, 0f, 0f, 1f);

        /// <summary>Render order (lower = earlier).</summary>
        public float RenderOrder { get; set; }

        /// <summary>Whether lighting is applied.</summary>
        public bool Lighting { get; set; } = true;

        /// <summary>Whether the material is double-sided.</summary>
        public bool DoubleSided { get; set; }

        /// <summary>
        /// All <c>&lt;uri&gt;</c> children of the Ogre material <c>&lt;script&gt;</c>, in document order (CLOiSim
        /// materials list a scripts directory and a textures directory). libsdformat keeps just one.
        /// </summary>
        public List<string> ScriptUris { get; } = new();

        /// <summary>
        /// The first of <see cref="ScriptUris"/> (empty when there is none), which is the script URI of libsdformat.
        /// Setting it replaces the first entry (adds one when the list is empty); setting an empty string removes it.
        /// </summary>
        public string ScriptUri
        {
            get => ScriptUris.Count > 0 ? ScriptUris[0] : string.Empty;
            set
            {
                if (value.Length == 0)
                {
                    if (ScriptUris.Count > 0) ScriptUris.RemoveAt(0);
                }
                else if (ScriptUris.Count == 0)
                {
                    ScriptUris.Add(value);
                }
                else
                {
                    ScriptUris[0] = value;
                }
            }
        }

        /// <summary>Script name for Ogre material scripts.</summary>
        public string ScriptName { get; set; } = string.Empty;

        /// <summary>Shader type.</summary>
        public ShaderType Shader { get; set; } = ShaderType.Pixel;

        /// <summary>Normal map URI.</summary>
        public string NormalMap { get; set; } = string.Empty;

        /// <summary>PBR material properties.</summary>
        public Pbr? PbrMaterial { get; set; }

        /// <summary>The file path.</summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>Load from an SDF element.</summary>
        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;

            var ambient = sdf.FindElement("ambient");
            if (ambient?.Value != null) Ambient = ambient.Value.ColorValue;
            var diffuse = sdf.FindElement("diffuse");
            if (diffuse?.Value != null) Diffuse = diffuse.Value.ColorValue;
            var specular = sdf.FindElement("specular");
            if (specular?.Value != null) Specular = specular.Value.ColorValue;
            var emissive = sdf.FindElement("emissive");
            if (emissive?.Value != null) Emissive = emissive.Value.ColorValue;
            var lighting = sdf.FindElement("lighting");
            if (lighting?.Value != null) Lighting = lighting.Value.BoolValue;
            var doubleSided = sdf.FindElement("double_sided");
            if (doubleSided?.Value != null) DoubleSided = doubleSided.Value.BoolValue;
            var shininess = sdf.FindElement("shininess");
            if (shininess?.Value != null) Shininess = shininess.Value.DoubleValue;
            var renderOrder = sdf.FindElement("render_order");
            if (renderOrder?.Value != null) RenderOrder = (float)renderOrder.Value.DoubleValue;

            // Parse <script> element for Ogre material scripts
            var scriptElem = sdf.FindElement("script");
            if (scriptElem != null)
            {
                var uriElem = scriptElem.FindElement("uri");
                while (uriElem != null)
                {
                    var uri = uriElem.Value?.StringValue;
                    if (!string.IsNullOrEmpty(uri)) ScriptUris.Add(uri!);
                    uriElem = uriElem.GetNextElement("uri");
                }
                var nameElem = scriptElem.FindElement("name");
                if (nameElem?.Value != null) ScriptName = nameElem.Value.StringValue;
            }

            // Parse <shader> element
            var shaderElem = sdf.FindElement("shader");
            if (shaderElem != null)
            {
                var typeAttr = shaderElem.GetAttribute("type");
                if (typeAttr != null)
                {
                    var typeStr = typeAttr.GetAsString();
                    Shader = typeStr switch
                    {
                        "vertex" => ShaderType.Vertex,
                        // The SDF spec spells these with an underscore; the old spelling is kept for old files.
                        "normal_map_object_space" or "normal_map_objectspace" => ShaderType.NormalMapObjectSpace,
                        "normal_map_tangent_space" or "normal_map_tangentspace" => ShaderType.NormalMapTangentSpace,
                        _ => ShaderType.Pixel,
                    };
                }
                var normalMapElem = shaderElem.FindElement("normal_map");
                if (normalMapElem?.Value != null) NormalMap = normalMapElem.Value.StringValue;
            }

            if (sdf.HasElement("pbr"))
            {
                PbrMaterial = new Pbr();
                errors.AddRange(PbrMaterial.Load(sdf.FindElement("pbr")!));
            }

            return errors;
        }

        /// <summary>Convert to an SDF element.</summary>
        public Element ToElement()
        {
            var elem = new Element { Name = "material" };

            elem.AddValueElement("ambient", Ambient.ToString());
            elem.AddValueElement("diffuse", Diffuse.ToString());
            elem.AddValueElement("specular", Specular.ToString());
            elem.AddValueElement("emissive", Emissive.ToString());
            elem.AddValueElement("render_order", SdfFloat.ToDouble(RenderOrder));
            elem.AddValueElement("lighting", Lighting);
            elem.AddValueElement("double_sided", DoubleSided);
            if (Shininess != 0.0)
                elem.AddValueElement("shininess", Shininess);

            // Script, if set
            if (ScriptName.Length > 0 || ScriptUris.Count > 0)
            {
                var script = new Element { Name = "script" };
                if (ScriptUris.Count == 0)
                    script.AddValueElement("uri", string.Empty);
                foreach (var uri in ScriptUris)
                    script.AddValueElement("uri", uri);
                script.AddValueElement("name", ScriptName);
                elem.InsertElement(script);
            }

            // Shader properties
            var shader = new Element { Name = "shader" };
            switch (Shader)
            {
                case ShaderType.Vertex:
                    shader.SetAttributeValue("type", "vertex");
                    break;
                case ShaderType.NormalMapObjectSpace:
                    shader.SetAttributeValue("type", "normal_map_object_space");
                    break;
                case ShaderType.NormalMapTangentSpace:
                    shader.SetAttributeValue("type", "normal_map_tangent_space");
                    break;
                default:
                    shader.SetAttributeValue("type", "pixel");
                    break;
            }
            if (NormalMap.Length > 0)
                shader.AddValueElement("normal_map", NormalMap);
            elem.InsertElement(shader);

            if (PbrMaterial != null)
                elem.InsertElement(PbrMaterial.ToElement());

            return elem;
        }
    }
}
