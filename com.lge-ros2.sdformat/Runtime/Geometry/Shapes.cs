// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Ported from libsdformat (C++) - Box.hh, Sphere.hh, Cylinder.hh, Capsule.hh,
// Cone.hh, Ellipsoid.hh, Plane.hh, Mesh.hh, Heightmap.hh, Polyline.hh

#nullable enable

using System;
using System.Collections.Generic;
using SDFormat.Math;

namespace SDFormat
{
    /// <summary>Box geometry defined by its three dimensions.</summary>
    public class Box : SdfElement
    {
        /// <summary>The three dimensional size of the box (x, y, z).</summary>
        public Vector3d Size { get; set; } = new(1, 1, 1);

        /// <summary>Load from an SDF element.</summary>
        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;
            var sizeElem = sdf.FindElement("size");
            if (sizeElem?.Value != null)
                Size = sizeElem.Value.Vector3dValue;
            return errors;
        }

        /// <summary>Convert to an SDF element.</summary>
        public Element ToElement()
        {
            var elem = new Element { Name = "box" };
            elem.AddValueElement("size", Size.ToString());
            return elem;
        }
    }

    /// <summary>Sphere geometry defined by its radius.</summary>
    public class Sphere : SdfElement
    {
        /// <summary>The radius of the sphere in meters.</summary>
        public double Radius { get; set; } = 1.0;

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;
            var radiusElem = sdf.FindElement("radius");
            if (radiusElem?.Value != null)
                Radius = radiusElem.Value.DoubleValue;
            return errors;
        }

        public Element ToElement()
        {
            var elem = new Element { Name = "sphere" };
            elem.AddValueElement("radius", Radius);
            return elem;
        }
    }

    /// <summary>Cylinder geometry defined by radius and length.</summary>
    public class Cylinder : SdfElement
    {
        /// <summary>The radius of the cylinder in meters.</summary>
        public double Radius { get; set; } = 0.5;

        /// <summary>The length of the cylinder in meters.</summary>
        public double Length { get; set; } = 1.0;

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;
            var r = sdf.FindElement("radius");
            if (r?.Value != null) Radius = r.Value.DoubleValue;
            var l = sdf.FindElement("length");
            if (l?.Value != null) Length = l.Value.DoubleValue;
            return errors;
        }

        public Element ToElement()
        {
            var elem = new Element { Name = "cylinder" };
            elem.AddValueElement("radius", Radius);
            elem.AddValueElement("length", Length);
            return elem;
        }
    }

    /// <summary>Capsule geometry (cylinder with hemispherical end caps).</summary>
    public class Capsule : SdfElement
    {
        /// <summary>The radius of the capsule in meters.</summary>
        public double Radius { get; set; } = 0.5;

        /// <summary>The length of the cylindrical portion in meters.</summary>
        public double Length { get; set; } = 1.0;

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;
            var r = sdf.FindElement("radius");
            if (r?.Value != null) Radius = r.Value.DoubleValue;
            var l = sdf.FindElement("length");
            if (l?.Value != null) Length = l.Value.DoubleValue;
            return errors;
        }

        public Element ToElement()
        {
            var elem = new Element { Name = "capsule" };
            elem.AddValueElement("radius", Radius);
            elem.AddValueElement("length", Length);
            return elem;
        }
    }

    /// <summary>Cone geometry defined by radius and length.</summary>
    public class Cone : SdfElement
    {
        /// <summary>The radius of the cone base in meters.</summary>
        public double Radius { get; set; } = 0.5;

        /// <summary>The length (height) of the cone in meters.</summary>
        public double Length { get; set; } = 1.0;

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;
            var r = sdf.FindElement("radius");
            if (r?.Value != null) Radius = r.Value.DoubleValue;
            var l = sdf.FindElement("length");
            if (l?.Value != null) Length = l.Value.DoubleValue;
            return errors;
        }

        public Element ToElement()
        {
            var elem = new Element { Name = "cone" };
            elem.AddValueElement("radius", Radius);
            elem.AddValueElement("length", Length);
            return elem;
        }
    }

    /// <summary>Ellipsoid geometry defined by its three radii.</summary>
    public class Ellipsoid : SdfElement
    {
        /// <summary>The three radii of the ellipsoid (x, y, z).</summary>
        public Vector3d Radii { get; set; } = new(1, 1, 1);

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;
            var r = sdf.FindElement("radii");
            if (r?.Value != null) Radii = r.Value.Vector3dValue;
            return errors;
        }

        public Element ToElement()
        {
            var elem = new Element { Name = "ellipsoid" };
            elem.AddValueElement("radii", Radii.ToString());
            return elem;
        }
    }

    /// <summary>Plane geometry defined by a normal vector and a size.</summary>
    public class Plane : SdfElement
    {
        /// <summary>The normal direction of the plane.</summary>
        public Vector3d Normal { get; set; } = Vector3d.UnitZ;

        /// <summary>The 2D size of the plane (width and height).</summary>
        public Vector2d Size { get; set; } = new(1, 1);

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;
            var n = sdf.FindElement("normal");
            if (n?.Value != null) Normal = n.Value.Vector3dValue;
            var s = sdf.FindElement("size");
            if (s?.Value != null)
            {
                try { Size = Vector2d.Parse(s.Value.GetAsString()); }
                catch { /* ignore parse errors */ }
            }
            return errors;
        }

        public Element ToElement()
        {
            var elem = new Element { Name = "plane" };
            elem.AddValueElement("normal", Normal.ToString());
            elem.AddValueElement("size", Size.ToString());
            return elem;
        }
    }

    /// <summary>Mesh geometry referencing an external mesh file.</summary>
    public class Mesh : SdfElement
    {
        /// <summary>The URI of the mesh file.</summary>
        public string Uri { get; set; } = string.Empty;

        /// <summary>The submesh name to use.</summary>
        public string Submesh { get; set; } = string.Empty;

        /// <summary>Whether to center the submesh.</summary>
        public bool CenterSubmesh { get; set; }

        /// <summary>The scale applied to the mesh.</summary>
        public Vector3d Scale { get; set; } = Vector3d.One;

        /// <summary>The file path for resolved URI.</summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>Optimization level (none, convex_decomposition, convex_hull).</summary>
        public string OptimizationStr { get; set; } = string.Empty;

        /// <summary>Convex decomposition parameters (when optimization is convex_decomposition).</summary>
        public ConvexDecomposition? ConvexDecomp { get; set; }

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;

            var optAttr = sdf.GetAttribute("optimization");
            if (optAttr != null) OptimizationStr = optAttr.GetAsString();

            var uriElem = sdf.FindElement("uri");
            if (uriElem?.Value != null) Uri = uriElem.Value.GetAsString();

            var scaleElem = sdf.FindElement("scale");
            if (scaleElem?.Value != null) Scale = scaleElem.Value.Vector3dValue;

            var submeshElem = sdf.FindElement("submesh");
            if (submeshElem != null)
            {
                var nameElem = submeshElem.FindElement("name");
                if (nameElem?.Value != null) Submesh = nameElem.Value.GetAsString();
                var centerElem = submeshElem.FindElement("center");
                if (centerElem?.Value != null) CenterSubmesh = centerElem.Value.BoolValue;
            }

            // Convex decomposition
            if (sdf.HasElement("convex_decomposition"))
            {
                ConvexDecomp = new ConvexDecomposition();
                errors.AddRange(ConvexDecomp.Load(sdf.FindElement("convex_decomposition")!));
            }

            return errors;
        }

        public Element ToElement()
        {
            var elem = new Element { Name = "mesh" };

            if (!string.IsNullOrEmpty(OptimizationStr))
                elem.SetAttributeValue("optimization", OptimizationStr);

            if (ConvexDecomp != null)
                elem.InsertElement(ConvexDecomp.ToElement());

            elem.AddValueElement("uri", Uri);

            if (!string.IsNullOrEmpty(Submesh))
            {
                var submesh = new Element { Name = "submesh" };
                submesh.AddValueElement("name", Submesh);
                submesh.AddValueElement("center", CenterSubmesh);
                elem.InsertElement(submesh);
            }

            elem.AddValueElement("scale", Scale.ToString());

            return elem;
        }
    }

    /// <summary>Heightmap geometry (terrain from heightmap image).</summary>
    public class Heightmap : SdfElement
    {
        /// <summary>The URI of the heightmap image.</summary>
        public string Uri { get; set; } = string.Empty;

        /// <summary>The file path for the resolved URI.</summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>The size of the heightmap (x, y, z).</summary>
        public Vector3d Size { get; set; } = new(1, 1, 1);

        /// <summary>The position offset.</summary>
        public Vector3d Position { get; set; } = Vector3d.Zero;

        /// <summary>Whether to use terrain paging.</summary>
        public bool UseTerrainPaging { get; set; }

        /// <summary>Sampling rate for the heightmap.</summary>
        public uint Sampling { get; set; } = 1;

        /// <summary>Heightmap texture blend specification.</summary>
        public class Texture
        {
            public string Diffuse { get; set; } = string.Empty;
            public string Normal { get; set; } = string.Empty;
            public double Size { get; set; } = 10;
        }

        /// <summary>Heightmap blend specification.</summary>
        public class Blend
        {
            public double MinHeight { get; set; }
            public double FadeDistance { get; set; }
        }

        public List<Texture> Textures { get; } = new();
        public List<Blend> Blends { get; } = new();

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;
            var uriElem = sdf.FindElement("uri");
            if (uriElem?.Value != null) Uri = uriElem.Value.GetAsString();
            var sizeElem = sdf.FindElement("size");
            if (sizeElem?.Value != null) Size = sizeElem.Value.Vector3dValue;
            var posElem = sdf.FindElement("pos");
            if (posElem?.Value != null) Position = posElem.Value.Vector3dValue;
            var samplingElem = sdf.FindElement("sampling");
            if (samplingElem?.Value != null) Sampling = samplingElem.Value.UIntValue;

            var useTerrainPaging = sdf.FindElement("use_terrain_paging");
            if (useTerrainPaging?.Value != null) UseTerrainPaging = useTerrainPaging.Value.BoolValue;

            var texElem = sdf.FindElement("texture");
            while (texElem != null)
            {
                var tex = new Texture();
                var diffuse = texElem.FindElement("diffuse");
                if (diffuse?.Value != null) tex.Diffuse = diffuse.Value.GetAsString();
                var normal = texElem.FindElement("normal");
                if (normal?.Value != null) tex.Normal = normal.Value.GetAsString();
                var texSize = texElem.FindElement("size");
                if (texSize?.Value != null) tex.Size = texSize.Value.DoubleValue;
                Textures.Add(tex);
                texElem = texElem.GetNextElement("texture");
            }

            var blendElem = sdf.FindElement("blend");
            while (blendElem != null)
            {
                var blend = new Blend();
                var minH = blendElem.FindElement("min_height");
                if (minH?.Value != null) blend.MinHeight = minH.Value.DoubleValue;
                var fade = blendElem.FindElement("fade_dist");
                if (fade?.Value != null) blend.FadeDistance = fade.Value.DoubleValue;
                Blends.Add(blend);
                blendElem = blendElem.GetNextElement("blend");
            }

            return errors;
        }

        public Element ToElement()
        {
            var elem = new Element { Name = "heightmap" };
            elem.AddValueElement("uri", Uri);
            elem.AddValueElement("size", Size.ToString());
            elem.AddValueElement("pos", Position.ToString());
            elem.AddValueElement("use_terrain_paging", UseTerrainPaging);
            elem.AddValueElement("sampling", (ulong)Sampling);

            foreach (var tex in Textures)
            {
                var texElem = new Element { Name = "texture" };
                texElem.AddValueElement("size", tex.Size);
                texElem.AddValueElement("diffuse", tex.Diffuse);
                texElem.AddValueElement("normal", tex.Normal);
                elem.InsertElement(texElem);
            }

            foreach (var blend in Blends)
            {
                var blendElem = new Element { Name = "blend" };
                blendElem.AddValueElement("min_height", blend.MinHeight);
                blendElem.AddValueElement("fade_dist", blend.FadeDistance);
                elem.InsertElement(blendElem);
            }

            return elem;
        }
    }

    /// <summary>A 2D polyline defined by a series of points and a height.</summary>
    public class Polyline : SdfElement
    {
        /// <summary>The height of the polyline extrusion.</summary>
        public double Height { get; set; } = 1.0;

        /// <summary>The 2D points of the polyline.</summary>
        public List<Vector2d> Points { get; } = new();

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;
            var heightElem = sdf.FindElement("height");
            if (heightElem?.Value != null) Height = heightElem.Value.DoubleValue;

            var pointElem = sdf.FindElement("point");
            while (pointElem != null)
            {
                if (pointElem.Value != null)
                {
                    try
                    {
                        Points.Add(Vector2d.Parse(pointElem.Value.StringValue));
                    }
                    catch (System.FormatException ex)
                    {
                        errors.Add(new SdfError(ErrorCode.ElementInvalid,
                            $"Failed to parse polyline point: {ex.Message}"));
                    }
                }
                pointElem = pointElem.GetNextElement("point");
            }
            return errors;
        }

        /// <summary>Convert to an SDF element.</summary>
        public Element ToElement()
        {
            var elem = new Element { Name = "polyline" };
            elem.AddValueElement("height", Height);
            foreach (var point in Points)
                elem.AddValueElement("point", point.ToString());
            return elem;
        }
    }

    /// <summary>Convex decomposition parameters for mesh optimization.</summary>
    public class ConvexDecomposition : SdfElement
    {
        /// <summary>Maximum number of convex hulls to generate.</summary>
        public uint MaxConvexHulls { get; set; } = 16;

        /// <summary>Voxel resolution for decomposition.</summary>
        public uint VoxelResolution { get; set; } = 200000;

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;
            var maxHulls = sdf.FindElement("max_convex_hulls");
            if (maxHulls?.Value != null) MaxConvexHulls = maxHulls.Value.UIntValue;
            var voxelRes = sdf.FindElement("voxel_resolution");
            if (voxelRes?.Value != null) VoxelResolution = voxelRes.Value.UIntValue;
            return errors;
        }

        /// <summary>Convert to an SDF element.</summary>
        public Element ToElement()
        {
            var elem = new Element { Name = "convex_decomposition" };
            elem.AddValueElement("max_convex_hulls", (ulong)MaxConvexHulls);
            elem.AddValueElement("voxel_resolution", (ulong)VoxelResolution);
            return elem;
        }
    }

    /// <summary>Image-based geometry — extrudes boxes from a grayscale image.</summary>
    public class ImageShape : SdfElement
    {
        /// <summary>URI of the grayscale image.</summary>
        public string Uri { get; set; } = string.Empty;

        /// <summary>Scale of the image in meters/pixel.</summary>
        public double Scale { get; set; } = 1.0;

        /// <summary>Grayscale threshold [0..255].</summary>
        public int Threshold { get; set; } = 200;

        /// <summary>Height of extruded boxes.</summary>
        public double Height { get; set; } = 1.0;

        /// <summary>Granularity of the image in pixels.</summary>
        public int Granularity { get; set; } = 1;

        public List<SdfError> Load(Element sdf)
        {
            var errors = new List<SdfError>();
            Element = sdf;
            var uri = sdf.FindElement("uri");
            if (uri?.Value != null) Uri = uri.Value.GetAsString();
            var scale = sdf.FindElement("scale");
            if (scale?.Value != null) Scale = scale.Value.DoubleValue;
            var threshold = sdf.FindElement("threshold");
            if (threshold?.Value != null) Threshold = threshold.Value.IntValue;
            var height = sdf.FindElement("height");
            if (height?.Value != null) Height = height.Value.DoubleValue;
            var granularity = sdf.FindElement("granularity");
            if (granularity?.Value != null) Granularity = granularity.Value.IntValue;
            return errors;
        }

        /// <summary>Convert to an SDF element.</summary>
        public Element ToElement()
        {
            var elem = new Element { Name = "image" };
            elem.AddValueElement("uri", Uri);
            elem.AddValueElement("scale", Scale);
            elem.AddValueElement("threshold", (long)Threshold);
            elem.AddValueElement("height", Height);
            elem.AddValueElement("granularity", (long)Granularity);
            return elem;
        }
    }
}
