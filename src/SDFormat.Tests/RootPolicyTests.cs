using System.IO;
using System.Linq;
using SDFormat;
using Xunit;

namespace SDFormat.Tests
{
    public class RootPolicyTests
    {
        private const string Typo =
            "<sdf version='1.12'><model name='m'><link name='l'><stdev>1</stdev></link></model></sdf>";

        [Fact]
        public void LoadSdfString_DefaultConfig_ReportsUnknownElementAsWarningOnly()
        {
            var root = new Root();
            var errors = root.LoadSdfString(Typo);

            Assert.DoesNotContain(errors, e => e.HasError);
            Assert.Contains(root.Warnings, w => w.Message.Contains("stdev"));
        }

        [Fact]
        public void LoadSdfString_ErrPolicy_ReportsUnknownElementAsError()
        {
            var config = new ParserConfig { UnrecognizedElementsPolicy = EnforcementPolicy.Err };
            var errors = new Root().LoadSdfString(Typo, config);

            Assert.Contains(errors, e => e.HasError && e.Message.Contains("stdev"));
        }

        [Fact]
        public void Load_File_UsesThePassedConfig()
        {
            var path = Path.Combine(Path.GetTempPath(), $"sdf_policy_{System.Guid.NewGuid():N}.sdf");
            File.WriteAllText(path, Typo);
            try
            {
                var config = new ParserConfig { UnrecognizedElementsPolicy = EnforcementPolicy.Err };
                var errors = new Root().Load(path, config);
                Assert.Contains(errors, e => e.HasError && e.Message.Contains("stdev"));

                var logRoot = new Root();
                var logErrors = logRoot.Load(path, new ParserConfig { UnrecognizedElementsPolicy = EnforcementPolicy.Log });
                Assert.DoesNotContain(logErrors, e => e.Message.Contains("stdev"));
                Assert.Empty(logRoot.Warnings);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void Warnings_AreReplacedByTheNextLoad()
        {
            var root = new Root();
            root.LoadSdfString(Typo);
            Assert.NotEmpty(root.Warnings);

            root.LoadSdfString("<sdf version='1.12'><model name='m2'><link name='l'/></model></sdf>");
            Assert.Empty(root.Warnings);
        }
    }
}
