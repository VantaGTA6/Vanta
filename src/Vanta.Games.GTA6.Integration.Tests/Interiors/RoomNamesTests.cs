using System.Linq;
using Vanta.Games.GTA6.Integration.Interiors;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Interiors;

public class RoomNamesTests
{
    [Fact]
    public void EveryRoomNameAnswersToItsHash()
    {
        var names = RoomNames.All;
        Assert.True(names.Length > 900);
        Assert.Equal(names.Length, names.Select(NameHash.Joaat).Distinct().Count());
        Assert.All(names, n => Assert.Equal(n.ToLowerInvariant(), n));
        Assert.All(names, n => Assert.Equal(n, Meta7a.LookupName(NameHash.Joaat(n)), ignoreCase: true));
    }

    [Fact]
    public void AnUnknownHashKeepsNoName() => Assert.Null(Meta7a.LookupName(NameHash.Joaat("vanta_no_such_room_1")));
}
