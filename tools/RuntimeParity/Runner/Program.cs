// Runtime parity runner.
//
// The same file is compiled twice: as a .NET 8 console app (Runner.csproj) and with Mono's C# compiler (run.sh).
// Both reference the netstandard2.1 SDFormat.dll, the build Unity consumes. The output is deterministic text;
// run.sh requires it to be byte-identical between the runtimes.
//
// Keep this file to C# 7.3 syntax and to APIs present in both the .NET 8 BCL and the Mono 4.5 profile.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SDFormat;
using SDFormat.Math;

namespace RuntimeParity
{
    public static class Program
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string _dataDir = "";

        public static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                Console.Error.WriteLine("usage: Runner <examples/data dir> <output file>");
                return 2;
            }

            _dataDir = Path.GetFullPath(args[0]);
            var cultureNames = new[] { "", "de-DE", "tr-TR" };

            // w: the library workload, compared strictly. bcl: raw BCL formatting probes, informational only:
            // they show where the runtimes differ, but the library is only affected where w differs too.
            using (var w = new StreamWriter(args[1], false, new UTF8Encoding(false)))
            using (var bcl = new StreamWriter(args[1] + ".bcl", false, new UTF8Encoding(false)))
            {
                w.NewLine = "\n";
                bcl.NewLine = "\n";
                foreach (var name in cultureNames)
                {
                    CultureInfo culture;
                    try { culture = new CultureInfo(name); }
                    catch (CultureNotFoundException)
                    {
                        // A runtime without that culture would silently skip the check, so fail instead.
                        Console.Error.WriteLine("culture not available: " + name);
                        return 3;
                    }

                    CultureInfo.CurrentCulture = culture;
                    CultureInfo.CurrentUICulture = culture;
                    CultureInfo.DefaultThreadCurrentCulture = culture;
                    CultureInfo.DefaultThreadCurrentUICulture = culture;

                    var header = "######## culture=" + (name.Length == 0 ? "invariant" : name)
                        + " (current=" + CultureInfo.CurrentCulture.Name + ")";
                    w.WriteLine(header);
                    bcl.WriteLine(header);
                    BclProbes(bcl);
                    FormattingProbes(w);
                    SdfStringProbes(w);
                    FileWorkload(w);
                }
            }
            return 0;
        }

        // ---------------------------------------------------------------- helpers

        private static string D(double v)
        {
            // The bits, so a parse difference shows even where the runtimes would print the number differently.
            return "0x" + BitConverter.DoubleToInt64Bits(v).ToString("x16", Inv);
        }

        private static string F(float v)
        {
            return "0x" + BitConverter.ToInt32(BitConverter.GetBytes(v), 0).ToString("x8", Inv);
        }

        private static string Show(string s)
        {
            var sb = new StringBuilder("'");
            foreach (var c in s)
            {
                if (c >= 0x20 && c < 0x7f && c != '\\') sb.Append(c);
                else sb.Append("\\u").Append(((int)c).ToString("x4", Inv));
            }
            return sb.Append('\'').ToString();
        }

        private static string Try<T>(Func<T> f)
        {
            try { return Convert.ToString(f(), Inv); }
            catch (Exception e) { return "EXC " + e.GetType().FullName; }
        }

        // ---------------------------------------------------------------- formatting / parsing probes

        // Mono's double parser is not correctly rounded for subnormals (e.g. "9.88131291682493E-324" reads back as
        // a neighbouring value) and for inputs longer than 17 significant digits, and Math.Sin/Cos/Atan2 may differ in
        // the last ulp between runtimes. None of these occur in SDF files, so the compared probes skip subnormals,
        // over-long inputs, and print transcendental results rounded to 12 significant digits. AllDoubles still feeds
        // the informational BCL probes.
        private static bool IsSubnormal(double d) => d != 0.0 && System.Math.Abs(d) < 2.2250738585072014E-308;

        private static bool AnySubnormal(params double[] values) => Array.Exists(values, IsSubnormal);

        private static string G12(Quaterniond q) =>
            q.W.ToString("G12", Inv) + " " + q.X.ToString("G12", Inv) + " " + q.Y.ToString("G12", Inv) + " "
            + q.Z.ToString("G12", Inv);

        private static readonly double[] AllDoubles =
        {
            0.0, -0.0, 1.0, -1.0, 0.1, 0.2, 0.3, 0.1 + 0.2, 1.0 / 3.0, 2.0 / 3.0, 1e-7, 1e-5, 1e-4, 1e-6, 1e15, 1e16,
            1e21, 1e22, 1e100, 1e-100, 123456789.123456789, 1234567890123456789.0, double.MaxValue, double.MinValue,
            double.Epsilon, -double.Epsilon, 2.2250738585072014E-308, 2.2250738585072009E-308, 4.9406564584124654E-324,
            1e-310, 1e-320, double.PositiveInfinity, double.NegativeInfinity, double.NaN,
            System.Math.PI, System.Math.E, System.Math.PI / 2, -System.Math.PI / 2, System.Math.PI / 4, System.Math.Sqrt(2.0), 1.7976931348623157E+308,
            0.30000000000000004, 0.1234567890123456, 0.12345678901234567, 12345678901234567.0, 9007199254740993.0,
            9007199254740992.0, 100.0, 1e2, 1.5e300, 5e-324, 123456.789e3, 4.35, 2.675, 1.005, 8.41, 0.7, 0.57,
            255.0 / 256.0, 1.0 - 1e-16, 1.0 + 2.220446049250313e-16, 0.5, 1.0e-3, 12.0, 3.14159, 6.02214076e23,
            299792458.0, 9.80665, -9.81, 0.001, 0.0001, 1e-9
        };

        // Declared after AllDoubles: static initializers run in text order.
        private static readonly double[] Doubles = Array.FindAll(AllDoubles, d => !IsSubnormal(d));

        private static readonly float[] Floats =
        {
            0f, 0.1f, 1f / 3f, 1e-7f, 1e10f, 3.4028235e38f, 1.401298E-45f, 0.7f, 123456.789f, 16777217f, 0.2f, 1.1f
        };

        private static readonly string[] ParseStrings =
        {
            "0", "-0", "+0", "0.1", ".5", "5.", "-.5", "+1.5", "1e-7", "1E-7", "1e+7", "1e21", "1e400", "-1e400", "1e-400",
            "1.7976931348623157E+308", "1.7976931348623159E+308", "2.2250738585072014E-308", "0.30000000000000004", "9007199254740993",
            "123456789012345678901234567890", "0.1234567890123456789012345678901234567890",
            "8.5e-5", "3.14159265358979323846", "2.718281828459045235360287", " 3.5 ", "\t7\t", "1,5", "1.5,", "1 5",
            "0x10", "1e", "e1", "", " ", "-", ".", "1_000", "1.5f", "1.5d", "inf", "-inf", "+inf", "Inf", "INF", "Infinity",
            "-Infinity", "NaN", "nan", "-nan", "١٢٣", "１２", "1 000", "1.5\u0000",
            "00000000000000000000000000001", "1e0000000000000000005", "1e-0000000000000000005",
            "340282346638528859811704183484516925440", "340282356779733661637539395458142568448", "1.17549435E-38",
            "16777217", "0.7", "4294967295", "4294967296", "-1", "65535", "65536", "2147483647", "2147483648",
            "-2147483648", "9223372036854775807", "true", "True", "TRUE", "false", "1.0", "0.0"
        };

        // Raw BCL formatting, for information. Not compared: the library does not use most of these.
        private static void BclProbes(TextWriter w)
        {
            w.WriteLine("== bcl: double formatting");
            foreach (var d in AllDoubles)
            {
                w.WriteLine("double " + D(d)
                    + " | R=" + d.ToString("R", Inv)
                    + " | G17=" + d.ToString("G17", Inv)
                    + " | G15=" + d.ToString("G15", Inv)
                    + " | E16=" + d.ToString("E16", Inv)
                    + " | F3=" + d.ToString("F3", Inv)
                    + " | def=" + d.ToString(Inv)
                    + " | interp=" + FormattableString.Invariant($"{d}"));
            }

            w.WriteLine("== bcl: float formatting");
            foreach (var f in Floats)
                w.WriteLine("float " + F(f) + " | def=" + f.ToString(Inv) + " | R=" + f.ToString("R", Inv));
        }

        private static void FormattingProbes(TextWriter w)
        {
            w.WriteLine("== probes: double through the library");
            foreach (var d in Doubles)
            {
                w.WriteLine("double " + D(d)
                    + " | Element.FormatDouble=" + Element.FormatDouble(d)
                    + " | Vector3d=" + new Vector3d(d, d, d)
                    + " | Quaterniond=" + new Quaterniond(d, d, d, d)
                    + " | Vector2d=" + new Vector2d(d, d)
                    + " | Angle=" + new Angle(d));
            }

            w.WriteLine("== probes: float through the library");
            foreach (var f in Floats)
                w.WriteLine("float " + F(f) + " | Color=" + new Color(f, f, f, f));

            w.WriteLine("== probes: Param typed getters");
            foreach (var s in ParseStrings)
            {
                var p = new Param("probe", "string", "0", false);
                p.SetFromString(s);
                w.WriteLine("param " + Show(s)
                    + " | Double=" + D(p.DoubleValue)
                    + " | Int=" + p.IntValue
                    + " | UInt=" + p.UIntValue
                    + " | Bool=" + p.BoolValue
                    + " | Vec3=" + Try(() => p.Vector3dValue.ToString())
                    + " | Pose=" + Try(() => p.Pose3dValue.ToString())
                    + " | Color=" + Try(() => p.ColorValue.ToString())
                    + " | Get<double>=" + GetTyped<double>(p)
                    + " | Get<float>=" + GetTyped<float>(p)
                    + " | Get<int>=" + GetTyped<int>(p)
                    + " | Get<uint>=" + GetTyped<uint>(p)
                    + " | Get<long>=" + GetTyped<long>(p)
                    + " | Get<bool>=" + GetTyped<bool>(p)
                    + " | Get<string>=" + GetTyped<string>(p));
            }

            w.WriteLine("== probes: Param.Set<T>");
            foreach (var d in Doubles)
            {
                var p = new Param("probe", "double", "0", false);
                p.Set(d);
                w.WriteLine("set<double> " + D(d) + " -> " + Show(p.GetAsString()));
            }
            foreach (var f in Floats)
            {
                var p = new Param("probe", "float", "0", false);
                p.Set(f);
                w.WriteLine("set<float> " + F(f) + " -> " + Show(p.GetAsString()));
            }
            SetOne(w, 42);
            SetOne(w, -7L);
            SetOne(w, 4294967295u);
            SetOne(w, true);
            SetOne(w, 'x');
            SetOne(w, "text");
            SetOne(w, 1.5m);
            SetOne(w, new Vector3d(0.1, 1.0 / 3.0, 1e-7));

            w.WriteLine("== probes: math types ToString/Parse");
            for (var i = 0; i < Doubles.Length; i++)
            {
                var a = Doubles[i];
                var b = Doubles[(i * 7 + 3) % Doubles.Length];
                var c = Doubles[(i * 13 + 5) % Doubles.Length];
                var v3 = new Vector3d(a, b, c);
                w.WriteLine("vec3 " + v3 + " -> " + Try(() => Vector3d.Parse(v3.ToString()).ToString())
                    + " | v2=" + new Vector2d(a, b) + " -> " + Try(() => Vector2d.Parse(new Vector2d(a, b).ToString()).ToString()));

                var q = new Quaterniond(a, b, c, Doubles[(i * 3 + 1) % Doubles.Length]);
                w.WriteLine("quat " + q + " -> " + Try(() => Quaterniond.Parse(q.ToString()).ToString()));

                if (IsFinite(a) && IsFinite(b) && IsFinite(c) && !AnySubnormal(a * 1e-3, b * 1e-3, c * 1e-3))
                {
                    var pose = new Pose3d(a, b, c, a * 1e-3, b * 1e-3, c * 1e-3);
                    w.WriteLine("pose " + pose + " -> " + Try(() => Pose3d.Parse(pose.ToString()).ToString())
                        + " | euler=" + pose.Rotation.ToEuler());
                    w.WriteLine("quat-from-euler " + G12(Quaterniond.FromEuler(a * 1e-3, b * 1e-3, c * 1e-3)));
                }

                var col = new Color((float)a, (float)b, (float)c, (float)Doubles[(i * 3 + 1) % Doubles.Length]);
                w.WriteLine("color " + col + " -> " + Try(() => Color.Parse(col.ToString()).ToString()));
            }

            w.WriteLine("== probes: Angle/Temperature/StateTime");
            foreach (var d in Doubles)
                w.WriteLine("angle " + new Angle(d) + " | "
                    + (AnySubnormal(d * System.Math.PI / 180.0) ? "skipped (subnormal)" : Try(() => Angle.FromDegrees(d).ToString())));

            w.WriteLine("== probes: Element attribute/value formatting");
            foreach (var d in Doubles)
            {
                var e = new Element();
                e.Name = "probe";
                e.AddValueElement("v", d);
                e.SetAttributeValue("a", d);
                w.WriteLine(Show(e.ToString()));
            }
        }

        private static string GetTyped<T>(Param p)
        {
            T value;
            bool ok = p.Get(out value);
            if (!ok) return "fail";
            // Floating point as bits: the runtimes print the same number differently, which the BCL probes cover.
            object boxed = value;
            if (boxed is double) return "ok:" + D((double)boxed);
            if (boxed is float) return "ok:" + F((float)boxed);
            return "ok:" + Convert.ToString(boxed, Inv);
        }

        private static void SetOne<T>(TextWriter w, T value)
        {
            var p = new Param("probe", "string", "", false);
            var ok = p.Set(value);
            w.WriteLine("set<" + typeof(T).Name + "> " + ok + " -> " + Show(p.GetAsString()));
        }

        private static bool IsFinite(double d)
        {
            return !double.IsNaN(d) && !double.IsInfinity(d);
        }

        // ---------------------------------------------------------------- inline SDF probes (XML parser)

        private static readonly string[] SdfStrings =
        {
            // Numbers at the edges of double, inside real elements.
            "<sdf version='1.12'><model name='m'><pose>0.1 1e-7 1e21 0.30000000000000004 -0.0 3.141592653589793</pose>"
            + "<link name='l'><inertial><mass>1e-320</mass><inertia><ixx>1.7976931348623157E+308</ixx><iyy>0.1</iyy>"
            + "<izz>0.3333333333333333</izz></inertia></inertial></link></model></sdf>",
            // Infinity and NaN spelled the way libsdformat allows.
            "<sdf version='1.12'><world name='w'><gravity>0 0 -9.80665</gravity><physics type='ode'>"
            + "<max_step_size>0.001</max_step_size><real_time_factor>inf</real_time_factor></physics></world></sdf>",
            // XML features: entities, CDATA, comments, character references, BOM-less UTF-8 text, whitespace.
            "<?xml version='1.0' encoding='UTF-8'?>\n<!-- c --><sdf version='1.12'><model name='m&amp;n&#x41;&#66;'>"
            + "<link name='lé中\U0001F600'><visual name='v'><geometry><mesh><uri><![CDATA[file://a b/<x>.dae]]></uri>"
            + "<scale>1   2\t3\n4</scale></mesh></geometry></visual></link></model></sdf>",
            "<sdf version='1.12'><model name='Iİiı'><link name='LINK'/><static>TRUE</static></model></sdf>",
            "<sdf version=\"1.12\"><model name=\"m\"><pose degrees='true' relative_to='x'>1 2 3 90 45 -30</pose><link name=\"l\"/></model></sdf>",
            // Older version, exercises the converter.
            "<sdf version='1.4'><model name='m'><link name='l'><pose>0 0 0.1 0 0 0</pose></link></model></sdf>",
            // Bit masks and surface numbers parsed through ushort/uint.TryParse.
            "<sdf version='1.12'><model name='m'><link name='l'><collision name='c'><geometry><box><size>1 2 3</size></box></geometry>"
            + "<surface><contact><collide_bitmask>0xff</collide_bitmask></contact></surface></collision></link></model></sdf>",
            "<sdf version='1.12'><model name='m'><link name='l'><collision name='c'><geometry><box><size>1 2 3</size></box></geometry>"
            + "<surface><contact><collide_bitmask>65535</collide_bitmask></contact></surface></collision></link></model></sdf>",
            // Malformed input: error text and line numbers.
            "<sdf version='1.12'><model name='m'></sdf>",
            "<sdf version='1.12'><model name='m' name='n'/></sdf>",
            "not xml at all",
            "",
            "<sdf version='1.12'>",
            "<sdf version='1.12'><model name='m'><link name='l'></model></sdf>",
            "<sdf version='1.12'>&unknown;</sdf>",
            "<sdf version='1.12'><model name='m\u0001'/></sdf>",
            "<root/>",
            "<sdf/>",
            "<sdf version='99.0'><model name='m'/></sdf>",
            "<sdf version='1.12'><model name='m'><pose>1 2 three 4 5 6</pose><link name='l'/></model></sdf>",
            "<sdf version='1.12'><world name='w'><light name='L' type='point'><diffuse>0.1 0.2 0.3 1e0</diffuse></light></world></sdf>",
        };

        private static void SdfStringProbes(TextWriter w)
        {
            w.WriteLine("== probes: Root.LoadSdfString");
            for (var i = 0; i < SdfStrings.Length; i++)
            {
                w.WriteLine("--- sdf-string #" + i + " " + Show(SdfStrings[i].Substring(0, System.Math.Min(60, SdfStrings[i].Length))));
                LoadAndDump(w, null, SdfStrings[i]);
            }
        }

        // ---------------------------------------------------------------- the example files

        private static void FileWorkload(TextWriter w)
        {
            w.WriteLine("== files under examples/data");
            var files = Directory.EnumerateFiles(_dataDir, "*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".sdf", StringComparison.Ordinal) || f.EndsWith(".world", StringComparison.Ordinal))
                .Select(f => f.Substring(_dataDir.Length).TrimStart('/', '\\').Replace('\\', '/'))
                .OrderBy(f => f, StringComparer.Ordinal)
                .ToList();

            foreach (var rel in files)
            {
                w.WriteLine("--- file " + rel);
                LoadAndDump(w, Path.Combine(_dataDir, rel), null);
            }
        }

        private static string Normalize(string s)
        {
            return s.Replace(_dataDir, "<data>").Replace('\\', '/');
        }

        private static void PrintErrors(TextWriter w, string label, List<SdfError> errors)
        {
            w.WriteLine(label + " errors: " + errors.Count);
            foreach (var e in errors)
                w.WriteLine("  " + Normalize(e.ToString()));
        }

        // Load (from a file or a string), print errors and the element tree, then load that output again.
        private static void LoadAndDump(TextWriter w, string path, string text)
        {
            var root = new Root();
            List<SdfError> errors;
            try { errors = path != null ? root.Load(path) : root.LoadSdfString(text); }
            catch (Exception e)
            {
                w.WriteLine("load EXC " + e.GetType().FullName);
                return;
            }
            PrintErrors(w, "load", errors);

            string first;
            try { first = root.ToElement().ToString(); }
            catch (Exception e)
            {
                w.WriteLine("ToElement EXC " + e.GetType().FullName);
                return;
            }
            w.WriteLine("output:");
            w.WriteLine(Normalize(first));
            w.WriteLine("end-output");

            var again = new Root();
            List<SdfError> errors2;
            try { errors2 = again.LoadSdfString(first); }
            catch (Exception e)
            {
                w.WriteLine("reload EXC " + e.GetType().FullName);
                return;
            }
            PrintErrors(w, "reload", errors2);
            w.WriteLine("reloaded output:");
            w.WriteLine(Normalize(again.ToElement().ToString()));
            w.WriteLine("end-reloaded");
            w.WriteLine("reload-identical: " + (again.ToElement().ToString() == first));
        }
    }
}
