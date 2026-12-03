using FluentAssertions;
using UnityProjectLauncher.Core.Git;

namespace UnityProjectLauncher.Tests.Git;

public sealed class RecentItemsHelperTests
{
    [Fact]
    public void Remember_MovesExistingItemToFrontAndCapsSize()
    {
        var items = new List<string> { "a/one", "b/two", "c/three" };

        RecentItemsHelper.Remember(items, "b/two", maxItems: 3);
        items.Should().Equal("b/two", "a/one", "c/three");

        RecentItemsHelper.Remember(items, "d/four", maxItems: 3);
        items.Should().Equal("d/four", "b/two", "a/one");
    }
}
