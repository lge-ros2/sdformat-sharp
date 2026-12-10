// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// Opt-in corpus test: loads every .sdf / .world file under the directories named by SDFORMAT_REALDATA_DIRS
// (separated by the platform path separator, ':' on Linux and macOS) and checks that
//   - nothing crashes (Load, ToElement, ToString, re-Load),
//   - every load error is in the allow-list below (a new kind of error is a regression),
//   - re-loading ToElement().ToString() adds no errors,
//   - the DOM of the re-loaded text equals the DOM of the original,
//   - serializing the re-loaded DOM gives the same text again (idempotence).
// Without the variable the test is skipped, so CI and a plain `dotnet test` do not need the resources:
//
//   SDFORMAT_REALDATA_DIRS=/path/cloi_resources:/path/world_resources \
//     dotnet test src/SDFormat.Tests --filter "FullyQualifiedName~RealData" --logger "console;verbosity=detailed"
//
// The per-file summary (counts per known error, every other error kind, every failing file) is printed when the test
// fails, and also when it passes if the logger verbosity is "detailed".
//
// SDFORMAT_REALDATA_MODEL_PATH (optional) adds model:// search directories for models the corpus includes but does not hold.
//
// <include model://name> is resolved like CLOiSim does with CLOISIM_MODEL_PATH: the given directories and every
// directory named "models" below them (up to three levels deep) are searched for the model directory.

using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using SDFormat;
using Xunit;
using Xunit.Abstractions;

namespace SDFormat.Tests
{
    /// <summary>A fact that is skipped unless SDFORMAT_REALDATA_DIRS names at least one directory.</summary>
    public sealed class RealDataFactAttribute : FactAttribute
    {
        public RealDataFactAttribute()
        {
            if (RealDataTests.ConfiguredDirectories().Count == 0)
                Skip = $"Opt-in corpus test: set {RealDataTests.EnvironmentVariable}=/path/a{Path.PathSeparator}/path/b " +
                       "to load every .sdf/.world file below those directories.";
        }
    }

    public class RealDataTests
    {
        public const string EnvironmentVariable = "SDFORMAT_REALDATA_DIRS";

        /// <summary>Optional extra model:// search directories (CLOISIM_MODEL_PATH style), searched after the corpus.</summary>
        public const string ModelPathVariable = "SDFORMAT_REALDATA_MODEL_PATH";

        private readonly ITestOutputHelper _output;

        public RealDataTests(ITestOutputHelper output) => _output = output;

        internal static List<string> ConfiguredDirectories() =>
            (Environment.GetEnvironmentVariable(EnvironmentVariable) ?? "")
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(Path.GetFullPath)
                .ToList();

        // ---- Allow-list of known load errors -------------------------------------------------------------
        // An error that matches no entry fails the test. Every entry names the files it may occur in (a regex on
        // the path with '/' separators) and the error text ("<ErrorCode>: <message>"), and says why it is known.
        // Fix the cause (library or resource) and delete the entry rather than widening it.

        private sealed record KnownError(string Name, string FilePattern, string MessagePattern, string Why)
        {
            public bool Matches(string path, string text) =>
                Regex.IsMatch(path, FilePattern) && Regex.IsMatch(text, MessagePattern, RegexOptions.Singleline);
        }

        private static readonly KnownError[] KnownErrors =
        {
            new("malformed XML",
                @"/(lgrs_resource/worlds/seocho_tower\.world|world_resources/smallhouse/\.history/worlds/small_house_with_r7_20251125161303\.world)$",
                @"^FileRead: (Error parsing XML in file|Unable to read file)",
                "Two resources are not well-formed XML; loading them must fail with an error, not a crash."),

            // The three entries below are not limited to files: an error of an included model is reported for every file
            // that includes it, so the same error shows up in the model and in each world using it.
            new("pose with five values", @"\.(sdf|world)$",
                @"^ParameterError: The value for //pose\[@rotation_format='euler_rpy'\] must have 6 values, but 5 were found in '(26\.1 39\.25 0 0 0|67\.338 64\.569 0 0 0\.5|0 0 -8\.5 0 0)'",
                "Three <pose> elements (in L9S_FieldTest_LeeHeeJin.world, demo_0510.world and CJ_GONJIAM_WALL) have five numbers: a typo in the resource."),

            new("pose relative_to outside the model", @"/lgrs_resource/worlds/backup/[^/]+\.world$",
                @"^ConversionError: Pose attribute 'relative_to' does not start with ",
                "An SDF 1.6 pose/@frame names a frame outside the model it is in; the converter rejects it."),

            new("include of a model outside the corpus", @"\.(sdf|world)$",
                @"^UriLookup: Unable to find uri\[(model://[^\]]+|ParkingPole)\] for <include>",
                "Some resources include models (ground_plane, ICNPT3, R9, ...) that live in model directories other than the " +
                "given ones; the yangjae resources include <uri>ParkingPole</uri>, which is no URI at all. " +
                "Set SDFORMAT_REALDATA_MODEL_PATH to resolve the first kind."),

            new("duplicate include names", @"\.(sdf|world)$",
                @"^DuplicateName: Non-unique name '[^']+' detected: the include of 'model://[^']+' collides with another element in model",
                "Some resources include the same model several times without <name>, or name an include like a joint " +
                "(CLOi_ROID, logistics_*, YangjaeTreeGroup02); libsdformat requires unique names, CLOiSim tolerates them."),
        };

        // ---- Corpus ------------------------------------------------------------------------------------

        private static IEnumerable<string> CorpusFiles(IEnumerable<string> dirs) =>
            dirs.SelectMany(d => Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
                .Where(f => f.EndsWith(".sdf", StringComparison.Ordinal) || f.EndsWith(".world", StringComparison.Ordinal))
                .Distinct()
                .OrderBy(f => f, StringComparer.Ordinal);

        /// <summary>The model:// search path of CLOISIM_MODEL_PATH: the given directories and their "models" directories.</summary>
        private static ParserConfig CreateConfig(IEnumerable<string> dirs)
        {
            var extra = (Environment.GetEnvironmentVariable(ModelPathVariable) ?? "")
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            // "models" directories first: a corpus directory that is a world pack (worlds/ + models/) must not shadow a model.
            var search = new List<string>();
            foreach (var dir in dirs)
                search.AddRange(ModelsDirectories(dir, 3));
            search.AddRange(extra);
            search.AddRange(dirs);

            var config = new ParserConfig();
            config.AddUriPath("model://", string.Join(Path.PathSeparator, search.Distinct()));
            return config;
        }

        private static IEnumerable<string> ModelsDirectories(string dir, int depth)
        {
            if (depth == 0)
                yield break;
            IEnumerable<string> children;
            try { children = Directory.EnumerateDirectories(dir).OrderBy(d => d, StringComparer.Ordinal).ToList(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { yield break; }

            foreach (var child in children)
            {
                if (Path.GetFileName(child) == "models")
                    yield return child;
                foreach (var nested in ModelsDirectories(child, depth - 1))
                    yield return nested;
            }
        }

        // ---- Per-file result -----------------------------------------------------------------------------

        private sealed class FileResult
        {
            public string Path = "";
            public string Display = "";
            public List<string> Errors = new();        // "<Code>: <message>" of the first load
            public List<string> Failures = new();      // what is wrong with this file
            public bool RoundTripped;
        }

        private static string ErrorText(SdfError e) => $"{e.Code}: {e.Message}";

        /// <summary>The error with names, numbers and paths blanked, to compare errors of two loads.</summary>
        private static string ErrorKind(SdfError e) => ErrorKind(ErrorText(e));

        private static string ErrorKind(string text) =>
            Regex.Replace(text, @"\[[^\]]*\]|'[^']*'|""[^""]*""|[-+]?\d+(\.\d+)?", "#");

        private static string Short(string s) => s.Length <= 300 ? s : s.Substring(0, 300) + "...";

        private static FileResult Check(string file, string displayRoot, ParserConfig config)
        {
            var result = new FileResult { Path = file, Display = Path.GetRelativePath(displayRoot, file).Replace('\\', '/') };
            var display = file.Replace('\\', '/');

            var original = new Root();
            List<SdfError> errors;
            try
            {
                errors = original.Load(file, config);
            }
            catch (Exception e)
            {
                result.Failures.Add($"Load crashed: {e.GetType().Name}: {e.Message}");
                return result;
            }

            result.Errors = errors.Select(ErrorText).ToList();
            foreach (var text in result.Errors)
                if (!KnownErrors.Any(k => k.Matches(display, text)))
                    result.Failures.Add($"new error kind: {Short(text)}");

            bool hasContent = original.Worlds.Count > 0 || original.StandaloneModel != null ||
                              original.StandaloneLight != null || original.StandaloneActor != null;
            if (!hasContent)
                return result;      // the file is not loadable (known errors above); nothing to serialize

            string first;
            Root reloaded;
            List<SdfError> reloadErrors;
            try
            {
                first = original.ToElement().ToString();
                reloaded = new Root();
                reloadErrors = reloaded.LoadSdfString(first, config);
            }
            catch (Exception e)
            {
                result.Failures.Add($"serialize / re-load crashed: {e.GetType().Name}: {e.Message}");
                return result;
            }

            result.RoundTripped = true;

            // Re-loading may repeat the errors of the first load (they come from the same content), never add new ones.
            var budget = errors.GroupBy(ErrorKind).ToDictionary(g => g.Key, g => g.Count());
            foreach (var e in reloadErrors)
            {
                var kind = ErrorKind(e);
                if (budget.TryGetValue(kind, out var left) && left > 0)
                    budget[kind] = left - 1;
                else
                    result.Failures.Add($"re-load added an error: {Short(ErrorText(e))}");
            }

            try
            {
                var before = DomDump.Describe(original);
                var after = DomDump.Describe(reloaded);
                if (before != after)
                    result.Failures.Add("DOM differs after the round trip: " + DomDump.FirstDifference(before, after));

                var second = reloaded.ToElement().ToString();
                if (first != second)
                    result.Failures.Add("serialization is not idempotent: " + DomDump.FirstDifference(first, second));
            }
            catch (Exception e)
            {
                result.Failures.Add($"DOM comparison crashed: {e.GetType().Name}: {e.Message}");
            }

            return result;
        }

        // ---- The test ------------------------------------------------------------------------------------

        [RealDataFact]
        public void Corpus_LoadsAndRoundTripsCleanly()
        {
            var dirs = ConfiguredDirectories();
            var missing = dirs.Where(d => !Directory.Exists(d)).ToList();
            Assert.True(missing.Count == 0, $"{EnvironmentVariable} names directories that do not exist: {string.Join(", ", missing)}");

            var config = CreateConfig(dirs);
            var files = CorpusFiles(dirs).ToList();
            Assert.True(files.Count > 0, $"no .sdf/.world files below {string.Join(", ", dirs)}");

            var results = new List<FileResult>();
            foreach (var file in files)
            {
                var root = dirs.FirstOrDefault(d => file.StartsWith(d + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                           ?? Path.GetDirectoryName(file)!;
                var parent = Path.GetDirectoryName(root) ?? root;
                results.Add(Check(file, parent, config));
            }

            var summary = Summarize(results);
            _output.WriteLine(summary);

            var failed = results.Where(r => r.Failures.Count > 0).ToList();
            Assert.True(failed.Count == 0,
                $"{failed.Count} of {results.Count} files failed:\n" +
                string.Join("\n", failed.Select(r => $"  {r.Display}\n" + string.Join("\n", r.Failures.Select(f => "      " + f)))) +
                "\n\n" + summary);
        }

        private static string Summarize(List<FileResult> results)
        {
            var sb = new StringBuilder();
            int withErrors = results.Count(r => r.Errors.Count > 0);
            sb.AppendLine($"Real data: {results.Count} files, {results.Count(r => r.RoundTripped)} round-tripped, " +
                          $"{withErrors} with load errors ({results.Sum(r => r.Errors.Count)} errors), " +
                          $"{results.Count(r => r.Failures.Count > 0)} failing.");

            foreach (var known in KnownErrors)
            {
                var hits = results
                    .SelectMany(r => r.Errors.Where(e => known.Matches(r.Path.Replace('\\', '/'), e)).Select(e => (r, e)))
                    .ToList();
                sb.AppendLine($"  known '{known.Name}': {hits.Count} errors in {hits.Select(h => h.r.Path).Distinct().Count()} files");
            }

            foreach (var group in results.SelectMany(r => r.Errors.Select(e => (r, e))).GroupBy(x => ErrorKind(x.e)))
                sb.AppendLine($"  error kind x{group.Count()} in {group.Select(x => x.r.Path).Distinct().Count()} files: " +
                              $"{Short(group.First().e)}  [{group.First().r.Display}]");

            foreach (var r in results.Where(r => r.Failures.Count > 0))
                sb.AppendLine($"  FAIL {r.Display}: {string.Join(" | ", r.Failures.Select(Short))}");
            return sb.ToString();
        }

        // ---- DOM comparison ------------------------------------------------------------------------------

        /// <summary>
        /// Describes a DOM by walking the public properties of its classes. Raw Element back references, resolved
        /// file paths and the parent link are skipped: they differ between loading a file and loading its text.
        /// </summary>
        private static class DomDump
        {
            private static readonly HashSet<string> SkippedProperties = new(StringComparer.Ordinal)
            {
                "Element", "IncludeElement", "Parent", "FilePath",
                // Provenance of <include> (resolved or not, explicit pose or not); the included models themselves are
                // compared as Models/Links/..., and an unresolved include is compared through its error.
                "Includes",
            };

            // Model.Uri names the include a model came from; ToElement() writes the included model in place (the
            // default of PrintConfig.PreserveIncludes), so the re-loaded model has no URI.
            // Root.Warnings are findings of the load (e.g. elements the spec does not define, which ToElement() does not
            // write back), not part of the DOM.
            private static readonly HashSet<string> SkippedTypedProperties = new(StringComparer.Ordinal)
            {
                "Model.Uri", "Root.Warnings",
            };

            private static readonly Regex Number = new(@"[-+]?(\d+\.?\d*|\.\d+)([eE][-+]?\d+)?", RegexOptions.Compiled);

            public static string Describe(Root root)
            {
                var sb = new StringBuilder();
                Write(sb, root, "root", 0, new List<object>());
                return sb.ToString();
            }

            private static void Write(StringBuilder sb, object? value, string name, int depth, List<object> ancestors)
            {
                var pad = new string(' ', depth);
                switch (value)
                {
                    case null:
                        sb.Append(pad).Append(name).AppendLine(" = null");
                        return;
                    case string s:
                        sb.Append(pad).Append(name).Append(" = '").Append(s).AppendLine("'");
                        return;
                    case bool or Enum or char:
                        sb.Append(pad).Append(name).Append(" = ").AppendLine(value.ToString());
                        return;
                    case double d:
                        sb.Append(pad).Append(name).Append(" = ").AppendLine(d.ToString("G9", CultureInfo.InvariantCulture));
                        return;
                    case float f:
                        sb.Append(pad).Append(name).Append(" = ").AppendLine(f.ToString("G6", CultureInfo.InvariantCulture));
                        return;
                    case IConvertible c when value.GetType().IsPrimitive:
                        sb.Append(pad).Append(name).Append(" = ").AppendLine(c.ToString(CultureInfo.InvariantCulture));
                        return;
                    case Element element:
                        sb.Append(pad).Append(name).Append(" = ").AppendLine(Regex.Replace(element.ToString().Trim(), @"\s*\r?\n\s*", ""));
                        return;
                }

                var type = value.GetType();
                if (type.IsValueType)
                {
                    // Vectors, poses, colors, angles: compare the printed numbers, rounded (a pose near gimbal lock moves ~1e-11).
                    sb.Append(pad).Append(name).Append(" = ")
                        .AppendLine(Number.Replace(value.ToString() ?? "", m =>
                            (System.Math.Round(double.Parse(m.Value, CultureInfo.InvariantCulture), 6) + 0.0).ToString(CultureInfo.InvariantCulture)));
                    return;
                }

                if (depth > 40 || ancestors.Any(a => ReferenceEquals(a, value)))
                {
                    sb.Append(pad).Append(name).AppendLine(" = <cycle>");
                    return;
                }

                ancestors.Add(value);
                try
                {
                    if (value is IEnumerable items)
                    {
                        sb.Append(pad).Append(name).AppendLine(" = [");
                        int i = 0;
                        foreach (var item in items)
                            Write(sb, item, "#" + i++, depth + 1, ancestors);
                        sb.Append(pad).AppendLine("]");
                        return;
                    }

                    sb.Append(pad).Append(name).Append(" : ").AppendLine(type.Name);
                    foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                                 .Where(p => p.GetIndexParameters().Length == 0 && p.CanRead && !SkippedProperties.Contains(p.Name) &&
                                             !SkippedTypedProperties.Contains(type.Name + "." + p.Name))
                                 .OrderBy(p => p.Name, StringComparer.Ordinal))
                    {
                        object? child;
                        try { child = property.GetValue(value); }
                        catch (Exception e) { child = "<throws " + (e.InnerException ?? e).GetType().Name + ">"; }
                        Write(sb, child, property.Name, depth + 1, ancestors);
                    }
                }
                finally
                {
                    ancestors.RemoveAt(ancestors.Count - 1);
                }
            }

            /// <summary>The first line where two texts differ, with a few lines of context from the first.</summary>
            public static string FirstDifference(string a, string b)
            {
                var la = a.Split('\n');
                var lb = b.Split('\n');
                for (int i = 0; i < System.Math.Max(la.Length, lb.Length); i++)
                {
                    string x = i < la.Length ? la[i].TrimEnd('\r') : "<end>";
                    string y = i < lb.Length ? lb[i].TrimEnd('\r') : "<end>";
                    if (x != y)
                        return $"line {i + 1}: '{x.Trim()}' vs '{y.Trim()}'";
                }
                return "<none>";
            }
        }
    }
}
