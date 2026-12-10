using SDFormat;
using SDFormat.Math;
using Xunit;

namespace SDFormat.Tests
{
    public class RootCloneAndIncludePoseTests
    {
        [Fact]
        public void Clone_OfARootBuiltInCode_KeepsItsContents()
        {
            var model = new Model { Name = "built" };
            model.AddLink(new Link { Name = "base" });
            var root = new Root { StandaloneModel = model };

            var clone = root.Clone();

            Assert.NotNull(clone.StandaloneModel);
            Assert.Equal("built", clone.StandaloneModel!.Name);
            Assert.Equal("base", Assert.Single(clone.StandaloneModel.Links).Name);
        }

        [Fact]
        public void Clone_KeepsEditsMadeAfterLoading_AndIsIndependent()
        {
            var root = new Root();
            Assert.Empty(root.LoadSdfString(
                "<sdf version='1.12'><model name='m'><link name='l'/></model></sdf>"));
            root.StandaloneModel!.Name = "renamed";
            root.StandaloneModel.RawPose = new Pose3d(1, 2, 3, 0, 0, 0.5);

            var clone = root.Clone();
            root.StandaloneModel.Name = "changed-after-clone";

            Assert.Equal("renamed", clone.StandaloneModel!.Name);
            Assert.Equal("1 2 3 0 0 0.5", clone.StandaloneModel.RawPose.ToString());
        }

        [Fact]
        public void Clone_OfAnEmptyRoot_IsEmpty()
        {
            var clone = new Root().Clone();
            Assert.Null(clone.StandaloneModel);
            Assert.Equal(0, clone.WorldCount);
        }

        [Fact]
        public void IncludePose_WithoutText_KeepsRelativeTo()
        {
            var parsed = new SdfParser().Parse(
                "<sdf version='1.12'><world name='w'><include><uri>model://x</uri>" +
                "<pose relative_to='frame_a'/></include></world></sdf>");
            var includeElem = parsed.Item1!.FindElement("world")!.FindElement("include")!;

            var (inc, _) = Include.Load(includeElem);

            Assert.True(inc.HasPose);
            Assert.Equal("frame_a", inc.PoseRelativeTo);
            Assert.Equal(Pose3d.Zero, inc.RawPose);
        }
    }
}
