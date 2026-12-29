using Vanta.Forms;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Forms;

public sealed class AppVersionTests
{
    [Theory]
    [InlineData("0.5.1", "Vanta Explorer 0.5.1")]
    [InlineData("0.6.0-beta.1", "Vanta Explorer 0.6.0-beta.1")]
    [InlineData("0.5.1+46f547b", "Vanta Explorer 0.5.1")]
    [InlineData(AppVersion.Unreleased, "Vanta Explorer")]
    [InlineData("", "Vanta Explorer")]
    [InlineData(null, "Vanta Explorer")]
    public void The_window_says_the_version_of_a_release(string version, string title)
    {
        Assert.Equal(title, AppVersion.Title("Vanta Explorer", version));
    }
}
