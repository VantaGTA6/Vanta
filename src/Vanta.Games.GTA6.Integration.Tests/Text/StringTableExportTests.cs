#nullable enable
using System.Collections.Generic;
using System.Text.Json;
using Vanta.Core.Engine;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Text;

/// <summary>CSV/JSON export of the Explorer text viewer, on invented strings.</summary>
public class StringTableExportTests
{
    static readonly StringTable[] Tables =
    {
        new StringTable
        {
            Name = "table_a",
            Rows = new List<StringTableRow>
            {
                new(0x0000_0001, "VANTA_LABEL", "plain"),
                new(0xdead_beef, null!, "comma, \"quote\"\nline ~n~ é"),
            },
        },
    };

    [Fact]
    public void Csv_QuotesOnlyWhenNeeded()
    {
        var csv = StringTableExport.ToCsv(Tables);
        Assert.Equal("table,hash,label,text\r\n" +
                     "table_a,00000001,VANTA_LABEL,plain\r\n" +
                     "table_a,deadbeef,,\"comma, \"\"quote\"\"\nline ~n~ é\"\r\n", csv);
    }

    [Fact]
    public void Json_RoundTrips()
    {
        using var doc = JsonDocument.Parse(StringTableExport.ToJson(Tables));
        var t = doc.RootElement.GetProperty("tables")[0];
        Assert.Equal("table_a", t.GetProperty("name").GetString());
        var s = t.GetProperty("strings");
        Assert.Equal("00000001", s[0].GetProperty("hash").GetString());
        Assert.Equal("VANTA_LABEL", s[0].GetProperty("label").GetString());
        Assert.Equal(JsonValueKind.Null, s[1].GetProperty("label").ValueKind);
        Assert.Equal("comma, \"quote\"\nline ~n~ é", s[1].GetProperty("text").GetString());
    }
}
