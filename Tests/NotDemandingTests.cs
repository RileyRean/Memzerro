using StandbyApp;
using Xunit;

namespace StandbyCore.Tests
{
    public class NotDemandingTests
    {
        [Theory]
        [InlineData("msiexec", true)]
        [InlineData("Setup", true)]
        [InlineData("Memzerro-Setup", true)]
        [InlineData("is-ABC12.tmp", true)]
        [InlineData("GoogleUpdater", true)]
        [InlineData("vcredist_x64", true)]
        [InlineData("steam", true)]
        [InlineData("steamgame", false)]
        [InlineData("blender", false)]
        [InlineData("Cinebench", false)]
        public void Installers_do_not_count(string name, bool installer) { Assert.Equal(installer, NotDemanding.Installer(name)); }
    }
}
