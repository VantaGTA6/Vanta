using System.Linq;
using System.Windows.Forms;
using Vanta.Forms.Explorer;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Explorer;

public sealed class ExplorerFormsTests
{
    [Fact]
    public void A_label_wraps_together_with_its_control()
    {
        using var bar = new FlowLayoutPanel();
        var (lod, value, check, status) = (new Label(), new TextBox(), new CheckBox(), new Label());
        bar.Controls.AddRange([lod, value, check, status]);
        bar.SetFlowBreak(check, true);

        bar.KeepPairs();

        Assert.Equal(3, bar.Controls.Count);
        Assert.Equal(new Control[] { lod, value }, bar.Controls[0].Controls.Cast<Control>());
        Assert.False(((FlowLayoutPanel)bar.Controls[0]).WrapContents);
        Assert.Same(check, bar.Controls[1]);
        Assert.True(bar.GetFlowBreak(check));
        Assert.Same(status, bar.Controls[2]);
    }

    [Theory]
    [InlineData("a.pso", true)]
    [InlineData("A.RBF", true)]
    [InlineData("a.xml", true)]
    [InlineData("a.ydr", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Metadata_section_lists_only_what_it_reads(string? name, bool listed) =>
        Assert.Equal(listed, MetadataViewerForm.IsMetadata(name));
}
